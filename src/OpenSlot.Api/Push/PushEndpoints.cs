using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Api;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Push;

public record PushKeysDto(string? P256dh, string? Auth);
public record PushSubscriptionDto(string? Endpoint, PushKeysDto? Keys);
public record PushUnsubscribeDto(string? Endpoint);

/// <summary>
/// Web Push aboneliği: panel, bildirim izni olan bilgisayarı kaydeder; çıkışta ve ayar kapatılınca siler.
/// Yalnızca işletme sahibi ve personel (platform yöneticisi bildirim almaz).
/// </summary>
public static class PushEndpoints
{
    private static IResult? AdminForbidden(HttpContext http) =>
        http.User.FindFirst(Claims.Role)?.Value == nameof(UserRole.PlatformAdmin)
            ? Results.Json(new { error = "Masaüstü bildirimleri yalnızca işletme kullanıcıları içindir." }, statusCode: StatusCodes.Status403Forbidden)
            : null;

    private static IResult Invalid(string message) => Results.BadRequest(new { error = message });

    public static string Hash(string endpoint) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));

    public static void MapPush(this RouteGroupBuilder t)
    {
        t.MapGet("/push/key", async (HttpContext http, OpenSlotDbContext db, VapidKeys keys, CancellationToken ct) =>
        {
            if (AdminForbidden(http) is { } forbidden) return forbidden;
            var (_, pub) = await keys.GetAsync(db, ct);
            return Results.Ok(new { publicKey = Base64Url.Encode(pub) });
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // Aynı tarayıcı (aynı uç nokta) yeniden kaydolursa kayıt güncellenir; başka kullanıcı giriş yaptıysa ona geçer.
        t.MapPut("/push/subscription", async (PushSubscriptionDto dto, HttpContext http, OpenSlotDbContext db,
            IOptionsMonitor<PushOptions> options, TimeProvider clock, CancellationToken ct) =>
        {
            if (AdminForbidden(http) is { } forbidden) return forbidden;
            var endpoint = dto.Endpoint?.Trim();
            if (!PushSender.IsAllowedEndpoint(endpoint, options.CurrentValue))
                return Invalid("Bu tarayıcının bildirim adresi desteklenmiyor.");
            if (!ValidKeys(dto.Keys?.P256dh, dto.Keys?.Auth))
                return Invalid("Bildirim anahtarları geçersiz.");

            var userId = http.UserId();
            var tenantId = http.TenantId();
            var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
            var hash = Hash(endpoint!);
            var sub = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.EndpointHash == hash, ct);
            if (sub is null)
            {
                sub = new PushSubscription { Endpoint = endpoint!, EndpointHash = hash, CreatedAt = clock.GetUtcNow().UtcDateTime };
                db.PushSubscriptions.Add(sub);
            }
            sub.UserId = userId;
            sub.TenantId = tenantId;
            sub.P256dh = dto.Keys!.P256dh!.Trim();
            sub.Auth = dto.Keys.Auth!.Trim();
            sub.PasswordStamp = TokenService.PasswordStamp(user);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { return Results.Conflict(new { error = "Bu bilgisayar az önce kaydedildi; tekrar deneyin." }); }

            // Kullanıcı başına en fazla N bilgisayar: en eski kayıtlar düşer.
            var extra = await db.PushSubscriptions.Where(s => s.UserId == userId).OrderByDescending(s => s.Id)
                .Skip(PushOptions.MaxPerUser).Select(s => s.Id).ToListAsync(ct);
            if (extra.Count > 0) await db.PushSubscriptions.Where(s => extra.Contains(s.Id)).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner, UserRole.Staff).RequireRateLimiting(RateLimits.PublicWrite);

        // Yalnızca kendi kaydını siler; bilinmeyen adres de 204 (çıkış akışı hata göstermesin).
        t.MapPost("/push/unsubscribe", async (PushUnsubscribeDto dto, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
        {
            if (AdminForbidden(http) is { } forbidden) return forbidden;
            if (string.IsNullOrWhiteSpace(dto.Endpoint)) return Invalid("Bildirim adresi gerekli.");
            var hash = Hash(dto.Endpoint.Trim());
            var userId = http.UserId();
            await db.PushSubscriptions.Where(s => s.EndpointHash == hash && s.UserId == userId).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner, UserRole.Staff).RequireRateLimiting(RateLimits.PublicWrite);
    }

    /// <summary>p256dh: P-256 üzerinde geçerli bir nokta (65 bayt); auth: 16 bayt.</summary>
    private static bool ValidKeys(string? p256dh, string? auth)
    {
        if (string.IsNullOrWhiteSpace(p256dh) || string.IsNullOrWhiteSpace(auth) || p256dh.Length > 100 || auth.Length > 40) return false;
        try
        {
            var pub = Base64Url.Decode(p256dh);
            if (pub.Length != 65 || pub[0] != 0x04 || Base64Url.Decode(auth).Length != 16) return false;
            using var key = ECDiffieHellman.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = pub[1..33], Y = pub[33..65] }
            });
            return true;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return false;
        }
    }
}
