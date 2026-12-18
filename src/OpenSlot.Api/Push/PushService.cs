using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Push;

/// <summary>Web Push ayarları ("Push" bölümü).</summary>
public class PushOptions
{
    /// <summary>Arka plan gönderim görevi açık mı.</summary>
    public bool WorkerEnabled { get; set; } = true;
    /// <summary>Görevin yeni olaylara bakma aralığı (saniye).</summary>
    public int IntervalSeconds { get; set; } = 5;
    /// <summary>
    /// Kabul edilen push servisi ana makineleri (kendisi ya da alt alan adı). Boşsa <see cref="DefaultHosts"/>.
    /// Sunucu yalnızca bunlara istek atar (SSRF koruması).
    /// </summary>
    public string[]? AllowedHosts { get; set; }
    /// <summary>Yalnızca test: http ve her ana makine kabul edilir.</summary>
    public bool AllowInsecureEndpoints { get; set; }
    /// <summary>VAPID "sub" (https:// ya da mailto:). Boşsa Signup:PublicBaseUrl.</summary>
    public string? Subject { get; set; }

    /// <summary>Chrome (Google), Firefox (Mozilla), Edge (Microsoft), Safari (Apple).</summary>
    public static readonly string[] DefaultHosts =
        ["fcm.googleapis.com", "push.services.mozilla.com", "notify.windows.com", "push.apple.com"];

    public const int TtlSeconds = 86400;
    public const int MaxPerUser = 10;
}

/// <summary>
/// Sunucunun VAPID anahtar çifti: ilk ihtiyaçta üretilip <see cref="PlatformSecret"/> ("vapid") olarak saklanır,
/// sonra süreç boyunca bellekte tutulur. İki sunucu aynı anda üretirse ilk yazılan kazanır.
/// </summary>
public sealed class VapidKeys
{
    private const string Name = "vapid";
    private readonly SemaphoreSlim gate = new(1, 1);
    private (byte[] Private, byte[] Public)? cached;

    public async Task<(byte[] Private, byte[] Public)> GetAsync(OpenSlotDbContext db, CancellationToken ct)
    {
        if (cached is { } c) return c;
        await gate.WaitAsync(ct);
        try
        {
            if (cached is { } again) return again;
            var stored = await db.PlatformSecrets.AsNoTracking().Where(s => s.Name == Name).Select(s => s.Value).FirstOrDefaultAsync(ct);
            if (stored is null)
            {
                using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var p = key.ExportParameters(true);
                var value = $"{Base64Url.Encode(p.D)}|{Base64Url.Encode([0x04, .. p.Q.X!, .. p.Q.Y!])}";
                db.PlatformSecrets.Add(new PlatformSecret { Name = Name, Value = value });
                try
                {
                    await db.SaveChangesAsync(ct);
                    stored = value;
                }
                catch (DbUpdateException)
                {
                    db.ChangeTracker.Clear();
                    stored = await db.PlatformSecrets.AsNoTracking().Where(s => s.Name == Name).Select(s => s.Value).FirstAsync(ct);
                }
            }
            var parts = stored.Split('|');
            cached = (Base64Url.Decode(parts[0]), Base64Url.Decode(parts[1]));
            return cached.Value;
        }
        finally { gate.Release(); }
    }
}

public enum PushResult { Ok, Gone, Failed }

/// <summary>Tek bir aboneliğe şifreli bildirim gönderir (RFC 8030 + 8291 + 8292).</summary>
public sealed class PushSender(OpenSlotDbContext db, IHttpClientFactory http, VapidKeys keys, IOptionsMonitor<PushOptions> options,
    IOptions<SignupOptions> signup, ILogger<PushSender> logger)
{
    public const string ClientName = "push";

    /// <summary>Uç nokta kabul edilebilir mi (https + izinli push servisi; testte ayarla gevşer).</summary>
    public static bool IsAllowedEndpoint(string? endpoint, PushOptions o)
    {
        if (string.IsNullOrWhiteSpace(endpoint) || endpoint.Length > 2000) return false;
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)) return false;
        if (o.AllowInsecureEndpoints) return uri.Scheme is "https" or "http";
        if (uri.Scheme != "https" || !uri.IsDefaultPort) return false;
        var host = uri.Host.ToLowerInvariant();
        var allowed = o.AllowedHosts is { Length: > 0 } a ? a : PushOptions.DefaultHosts;
        return allowed.Any(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal));
    }

    public async Task<PushResult> SendAsync(PushSubscription sub, byte[] payload, CancellationToken ct)
    {
        var o = options.CurrentValue;
        if (!IsAllowedEndpoint(sub.Endpoint, o)) return PushResult.Gone; // ayar değişti: artık izinli değil
        var uri = new Uri(sub.Endpoint);
        var (priv, pub) = await keys.GetAsync(db, ct);
        byte[] body;
        try
        {
            body = WebPushCrypto.Encrypt(payload, Base64Url.Decode(sub.P256dh), Base64Url.Decode(sub.Auth));
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or CryptographicException)
        {
            logger.LogWarning(ex, "Push aboneliği {Id}: anahtarlar geçersiz, siliniyor", sub.Id);
            return PushResult.Gone;
        }

        using var signer = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256, D = priv,
            Q = new ECPoint { X = pub[1..33], Y = pub[33..65] }
        });
        var audience = uri.GetLeftPart(UriPartial.Authority);
        var subject = Subject(o);
        using var req = new HttpRequestMessage(HttpMethod.Post, uri) { Content = new ByteArrayContent(body) };
        req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        req.Content.Headers.ContentEncoding.Add("aes128gcm");
        req.Headers.TryAddWithoutValidation("TTL", PushOptions.TtlSeconds.ToString());
        req.Headers.TryAddWithoutValidation("Urgency", "high");
        req.Headers.TryAddWithoutValidation("Authorization",
            WebPushCrypto.VapidHeader(audience, subject, signer, pub, DateTimeOffset.UtcNow.AddHours(12)));
        try
        {
            using var res = await http.CreateClient(ClientName).SendAsync(req, ct);
            if (res.IsSuccessStatusCode) return PushResult.Ok;
            if (res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return PushResult.Gone;
            logger.LogWarning("Push aboneliği {Id}: servis {Status} döndü", sub.Id, (int)res.StatusCode);
            return PushResult.Failed;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Push aboneliği {Id}: servise ulaşılamadı", sub.Id);
            return PushResult.Failed;
        }
    }

    private string Subject(PushOptions o)
    {
        if (!string.IsNullOrWhiteSpace(o.Subject)) return o.Subject.Trim();
        var site = signup.Value.PublicBaseUrl?.TrimEnd('/');
        return site is { Length: > 0 } && site.StartsWith("https://", StringComparison.Ordinal) ? site : "mailto:push@openslot.invalid";
    }
}
