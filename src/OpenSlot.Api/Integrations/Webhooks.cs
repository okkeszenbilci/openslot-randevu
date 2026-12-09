using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Integrations;

/// <summary>appsettings "Webhooks" bölümü.</summary>
public class WebhookOptions
{
    public bool WorkerEnabled { get; set; } = true;
    public int WorkerIntervalSeconds { get; set; } = 5;
    public int TimeoutSeconds { get; set; } = 10;
    /// <summary>Üretimde false: yalnızca https adreslere gönderilir.</summary>
    public bool AllowHttp { get; set; }
    /// <summary>
    /// Üretimde false: webhook isteği yerel ağdaki/sunucunun kendisindeki adreslere (127.0.0.1, 10.x, 192.168.x,
    /// bulut metadata adresi…) gidemez (SSRF koruması). Yerel demo ve testlerde açılır.
    /// </summary>
    public bool AllowPrivateNetworks { get; set; }
    /// <summary>
    /// ENT-03: başarısız gönderimden sonra beklenecek süreler (saniye, virgülle). Varsayılan 1 dk, 5 dk, 30 dk, 2 sa, 6 sa:
    /// ilk deneme + 5 yeniden deneme. Sonra kayıt "Başarısız" olur; panelden elle yeniden gönderilebilir.
    /// </summary>
    public string RetrySchedule { get; set; } = "60,300,1800,7200,21600";

    public TimeSpan[] RetryDelays() => RetrySchedule.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(x => int.TryParse(x, out var s) && s > 0 ? TimeSpan.FromSeconds(s) : (TimeSpan?)null)
        .OfType<TimeSpan>().ToArray();
}

/// <summary>
/// ENT-03: HMAC-SHA256 imzası. Alıcı, gövdenin OpenSlot'tan geldiğini ve yolda değişmediğini doğrular.
/// Başlık: <c>X-OpenSlot-Signature: t=1765000000,v1=&lt;hex&gt;</c>; imzalanan metin <c>"{t}.{gövde}"</c>.
/// Zaman damgası imzaya dahil olduğu için eski bir isteğin tekrar gönderilmesi (replay) alıcıda reddedilebilir.
/// </summary>
public static class WebhookSignature
{
    public const string Header = "X-OpenSlot-Signature";
    public const string SecretPrefix = "whsec_";

    public static string NewSecret() => SecretPrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    public static string Compute(string secret, long timestamp, string payload)
    {
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{payload}"));
        return Convert.ToHexString(mac).ToLowerInvariant();
    }

    public static string HeaderValue(string secret, long timestamp, string payload) => $"t={timestamp},v1={Compute(secret, timestamp, payload)}";

    /// <summary>Alıcı tarafı doğrulama (README'deki örnekle aynı). Sabit zamanlı karşılaştırma yapar.</summary>
    public static bool Verify(string secret, string? header, string payload, DateTimeOffset now, TimeSpan tolerance)
    {
        if (string.IsNullOrEmpty(header)) return false;
        var parts = header.Split(',').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToLookup(p => p[0].Trim(), p => p[1].Trim());
        if (!long.TryParse(parts["t"].FirstOrDefault(), out var t)) return false;
        if ((now - DateTimeOffset.FromUnixTimeSeconds(t)).Duration() > tolerance) return false;
        var expected = Encoding.ASCII.GetBytes(Compute(secret, t, payload));
        return parts["v1"].Any(v => CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(v)));
    }
}

/// <summary>ENT-02: webhook olayları.</summary>
public static class WebhookEvents
{
    public const string BookingCreated = "booking.created";
    public const string BookingCancelled = "booking.cancelled";
    public const string BookingRescheduled = "booking.rescheduled";
    /// <summary>HİZ-07: onay bekleyen talep işletme tarafından onaylandı.</summary>
    public const string BookingConfirmed = "booking.confirmed";
    /// <summary>Panelden "Test gönder": adresin çalıştığını denemek için.</summary>
    public const string Ping = "ping";

    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        [BookingCreated] = "Rezervasyon oluşturuldu",
        [BookingCancelled] = "Rezervasyon iptal edildi",
        [BookingRescheduled] = "Rezervasyon saati değişti",
        [BookingConfirmed] = "Onay bekleyen talep onaylandı"
    };

    public static IReadOnlyList<string> Parse(string events) => events.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}

public static class WebhookRules
{
    /// <summary>Adres geçerli mi? Geçerliyse null, değilse hata mesajı. Ağ kontrolü gönderim anında yapılır.</summary>
    public static string? ValidateUrl(string? url, bool allowHttp)
    {
        if (string.IsNullOrWhiteSpace(url)) return "Adres zorunlu.";
        if (url.Trim().Length > 500) return "Adres en fazla 500 karakter olabilir.";
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return "Geçerli bir adres girin (https://…).";
        if (uri.Scheme != Uri.UriSchemeHttps && !(allowHttp && uri.Scheme == Uri.UriSchemeHttp))
            return allowHttp ? "Adres http:// veya https:// ile başlamalı." : "Adres https:// ile başlamalı.";
        if (!string.IsNullOrEmpty(uri.UserInfo)) return "Adreste kullanıcı adı/şifre olamaz.";
        return null;
    }

    /// <summary>
    /// ENT-03: başarısız gönderim yeniden denenmeli mi? Ağ hatası, zaman aşımı, 5xx, 408 ve 429 geçicidir.
    /// Diğer 4xx (ör. 404, 410: adres yanlış) kalıcı kabul edilir: tekrar denemek sonucu değiştirmez.
    /// </summary>
    public static bool IsTransient(int? status) => status is null or >= 500 or 408 or 429;

    /// <summary>attemptsSoFar: bu deneme dahil yapılan deneme sayısı. Yeniden denenecekse bekleme süresi, yoksa null.</summary>
    public static TimeSpan? NextRetry(int? status, int attemptsSoFar, IReadOnlyList<TimeSpan> schedule) =>
        IsTransient(status) && attemptsSoFar >= 1 && attemptsSoFar <= schedule.Count ? schedule[attemptsSoFar - 1] : null;

    public static string? ValidateEvents(IReadOnlyCollection<string>? events)
    {
        if (events is null || events.Count == 0) return "En az bir olay seçin.";
        var unknown = events.FirstOrDefault(e => !WebhookEvents.All.ContainsKey(e));
        return unknown is null ? null : $"Bilinmeyen olay: {unknown}";
    }

    /// <summary>SSRF koruması: yerel, özel ağ, bağlantı-yerel (169.254.x: bulut metadata) ve ayrılmış adresler.</summary>
    public static bool IsPrivate(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) return true;
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 10 || b[0] == 0 || b[0] >= 224
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127); // CGNAT
        }
        return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast || ip.IsIPv6UniqueLocal;
    }
}

/// <summary>
/// ENT-02: olayı, o olaya abone olan etkin her webhook için giden kutusuna ekler. SaveChanges çağırmaz: rezervasyon
/// değişikliğiyle aynı işlemde kaydedilir (rezervasyon olur da webhook kaybolmaz, ya da tersi).
/// </summary>
public class WebhookOutbox(OpenSlotDbContext db, TimeProvider clock)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task EnqueueAsync(Booking booking, string evt, CancellationToken ct = default)
    {
        var hooks = await db.Webhooks.AsNoTracking()
            .Where(w => w.TenantId == booking.TenantId && w.IsActive)
            .Select(w => new { w.Id, w.Events })
            .ToListAsync(ct);
        var targets = hooks.Where(w => WebhookEvents.Parse(w.Events).Contains(evt)).ToList();
        if (targets.Count == 0) return;

        var tenant = await db.Tenants.AsNoTracking().Where(t => t.Id == booking.TenantId)
            .Select(t => new { t.Slug, t.TimeZone }).FirstAsync(ct);
        var serviceName = booking.Service?.Name
            ?? await db.Services.Where(s => s.Id == booking.ServiceId).Select(s => s.Name).FirstAsync(ct);
        var ids = booking.Resources.Select(r => r.ResourceId).ToList();
        var names = await db.Resources.Where(r => ids.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Name, ct);

        var payload = JsonSerializer.Serialize(new
        {
            Event = evt,
            OccurredAt = clock.GetUtcNow().UtcDateTime,
            Tenant = tenant.Slug,
            Data = new
            {
                booking.Id, booking.Code, Status = booking.Status.ToString(), booking.ServiceId, ServiceName = serviceName,
                Start = booking.Start.ToString("yyyy-MM-ddTHH:mm:ss"), End = booking.End.ToString("yyyy-MM-ddTHH:mm:ss"), tenant.TimeZone,
                Customer = new { Name = booking.CustomerName, Phone = booking.CustomerPhone, Email = booking.CustomerEmail },
                booking.Note,
                Resources = booking.Resources.Select(r => new { Id = r.ResourceId, Name = names.GetValueOrDefault(r.ResourceId), r.Quantity })
            }
        }, Json);

        foreach (var t in targets)
            db.WebhookDeliveries.Add(new WebhookDelivery { TenantId = booking.TenantId, WebhookId = t.Id, Event = evt, Payload = payload });
    }

    /// <summary>"Test gönder": rezervasyondan bağımsız ping olayı.</summary>
    public void EnqueuePing(int tenantId, string tenantSlug, int webhookId) =>
        db.WebhookDeliveries.Add(new WebhookDelivery
        {
            TenantId = tenantId, WebhookId = webhookId, Event = WebhookEvents.Ping,
            Payload = JsonSerializer.Serialize(new { Event = WebhookEvents.Ping, OccurredAt = clock.GetUtcNow().UtcDateTime, Tenant = tenantSlug,
                Data = new { Message = "OpenSlot webhook testi" } }, Json)
        });
}

/// <summary>Tek bir webhook isteği gönderir. Yönlendirme izlenmez; özel ağ adresleri bağlantı anında engellenir.</summary>
public class WebhookSender
{
    private readonly HttpClient _http;

    public WebhookSender(IOptions<WebhookOptions> options)
    {
        var o = options.Value;
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            // DNS çözümlemesi burada yapılır ve bağlanılan adres kontrol edilir: ad önce genel, sonra yerel
            // adrese çözülse bile (DNS rebinding) iç ağa istek gidemez.
            ConnectCallback = async (ctx, ct) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
                var allowed = o.AllowPrivateNetworks ? addresses : addresses.Where(a => !WebhookRules.IsPrivate(a)).ToArray();
                if (allowed.Length == 0)
                    throw new HttpRequestException("Adres yerel/özel bir ağa çözülüyor; güvenlik nedeniyle gönderilmedi.");
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(allowed, ctx.DnsEndPoint.Port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(Math.Clamp(o.TimeoutSeconds, 1, 60)) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("OpenSlot-Webhook/1.0");
    }

    public record Result(bool Ok, int? Status, int DurationMs, string? Error);

    public async Task<Result> SendAsync(string url, string secret, long deliveryId, string evt, string payload, long timestamp, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            req.Headers.Add("X-OpenSlot-Event", evt);
            req.Headers.Add("X-OpenSlot-Delivery", deliveryId.ToString());
            req.Headers.Add("X-OpenSlot-Timestamp", timestamp.ToString());
            req.Headers.Add(WebhookSignature.Header, WebhookSignature.HeaderValue(secret, timestamp, payload));
            using var res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            var code = (int)res.StatusCode;
            return res.IsSuccessStatusCode
                ? new Result(true, code, (int)sw.ElapsedMilliseconds, null)
                : new Result(false, code, (int)sw.ElapsedMilliseconds, $"Alıcı {code} döndü (2xx bekleniyordu).");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            var message = ex is TaskCanceledException ? "Zaman aşımı: alıcı yanıt vermedi." : ex.GetBaseException().Message;
            return new Result(false, null, (int)sw.ElapsedMilliseconds, message);
        }
    }
}

/// <summary>
/// Bekleyen webhook kayıtlarını gönderir (HMAC imzalı). Geçici hatada artan aralıklarla yeniden dener (ENT-03);
/// deneme hakkı biten veya kalıcı hata alan kayıt "Başarısız" olur ve panelden elle yeniden gönderilebilir.
/// </summary>
public class WebhookWorker(IServiceScopeFactory scopes, IOptions<WebhookOptions> options, WebhookSender sender,
    TimeProvider clock, ILogger<WebhookWorker> logger) : BackgroundService
{
    private const int BatchSize = 25;
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.WorkerEnabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.Value.WorkerIntervalSeconds)));
        do
        {
            try { await RunOnceAsync(stoppingToken); }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Webhook görevi çalışırken hata oluştu");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
        var now = clock.GetUtcNow().UtcDateTime;
        var delays = options.Value.RetryDelays();
        var due = await db.WebhookDeliveries.AsNoTracking()
            .Where(d => d.Status == WebhookDeliveryStatus.Pending && d.NextAttemptAt <= now)
            .OrderBy(d => d.NextAttemptAt).Take(BatchSize)
            .Select(d => new { d.Id, d.NextAttemptAt, d.Attempts, d.Event, d.Payload, d.Webhook!.Url, d.Webhook.Secret })
            .ToListAsync(ct);

        foreach (var d in due)
        {
            // Kira: kaydı önce bu sunucuya ayır; başka bir sunucu aldıysa atla.
            var leased = await db.WebhookDeliveries
                .Where(x => x.Id == d.Id && x.Status == WebhookDeliveryStatus.Pending && x.NextAttemptAt == d.NextAttemptAt)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.NextAttemptAt, now + Lease), ct);
            if (leased != 1) continue;

            var r = await sender.SendAsync(d.Url, d.Secret, d.Id, d.Event, d.Payload, clock.GetUtcNow().ToUnixTimeSeconds(), ct);
            var error = r.Error is { Length: > 1000 } e ? e[..1000] : r.Error;
            var attempts = d.Attempts + 1;
            var retryIn = r.Ok ? null : WebhookRules.NextRetry(r.Status, attempts, delays);
            var after = clock.GetUtcNow().UtcDateTime;
            var status = r.Ok ? WebhookDeliveryStatus.Sent
                : retryIn is null ? WebhookDeliveryStatus.Failed : WebhookDeliveryStatus.Pending;
            var next = after + (retryIn ?? TimeSpan.Zero);
            await db.WebhookDeliveries.Where(x => x.Id == d.Id).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, status)
                .SetProperty(x => x.NextAttemptAt, next)
                .SetProperty(x => x.Attempts, attempts)
                .SetProperty(x => x.ResponseStatus, r.Status)
                .SetProperty(x => x.DurationMs, r.DurationMs)
                .SetProperty(x => x.LastError, error)
                .SetProperty(x => x.SentAt, clock.GetUtcNow().UtcDateTime), ct);
            if (!r.Ok) logger.LogWarning("Webhook #{Id} gönderilemedi ({Attempt}. deneme{Retry}): {Error}", d.Id, attempts,
                retryIn is { } w2 ? $", {w2.TotalMinutes:0.#} dk sonra yeniden denenecek" : ", vazgeçildi", error);
        }
    }
}
