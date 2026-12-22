using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Plans;

namespace OpenSlot.Api.Api;

public record SmsAccountDto(string? UserCode, string? Password, string? Header, bool Enabled = true);
public record SmsTestDto(string? Phone);

public static class SmsAccountRules
{
    public const int MaxHeader = 11;

    /// <summary>Kayıt doğrulaması. İlk kayıtta şifre zorunlu; sonrasında boş şifre = kayıtlı şifreyi koru.</summary>
    public static string? Validate(SmsAccountDto dto, bool hasSavedPassword)
    {
        if (string.IsNullOrWhiteSpace(dto.UserCode)) return "Netgsm kullanıcı kodunu yazın.";
        if (dto.UserCode.Trim().Length > 50) return "Netgsm kullanıcı kodu en fazla 50 karakter olabilir.";
        if (string.IsNullOrWhiteSpace(dto.Password) && !hasSavedPassword) return "Netgsm şifresini yazın.";
        if (dto.Password is { Length: > 200 }) return "Netgsm şifresi en fazla 200 karakter olabilir.";
        if (string.IsNullOrWhiteSpace(dto.Header)) return "Onaylı gönderici adını (başlık) yazın.";
        if (dto.Header.Trim().Length > MaxHeader) return $"Gönderici adı en fazla {MaxHeader} karakter olabilir.";
        return null;
    }
}

/// <summary>
/// İşletmenin kendi Netgsm hesabı (Ayarlar → Bildirimler). Yalnızca işletme sahibi. Şifre hiçbir cevapta dönmez.
/// </summary>
public static class SmsEndpoints
{
    public static void MapSmsAccount(this RouteGroupBuilder t)
    {
        t.MapGet("/sms", async (HttpContext http, OpenSlotDbContext db) =>
        {
            var a = await db.TenantSmsAccounts.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == http.TenantId());
            return Results.Ok(a is null
                ? new { connected = false, enabled = false, userCode = (string?)null, header = (string?)null, hasPassword = false, updatedAt = (DateTime?)null }
                : new { connected = true, enabled = a.Enabled, userCode = (string?)a.UserCode, header = (string?)a.Header, hasPassword = true, updatedAt = (DateTime?)a.UpdatedAt });
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        t.MapPut("/sms", async (SmsAccountDto dto, HttpContext http, OpenSlotDbContext db, SmsAccounts sms, TimeProvider clock) =>
        {
            var tenantId = http.TenantId();
            var a = await db.TenantSmsAccounts.FirstOrDefaultAsync(x => x.TenantId == tenantId);
            if (SmsAccountRules.Validate(dto, a is not null) is { } error) return Results.BadRequest(new { error });
            if (a is null)
            {
                a = new TenantSmsAccount { TenantId = tenantId };
                db.TenantSmsAccounts.Add(a);
            }
            a.UserCode = dto.UserCode!.Trim();
            a.Header = dto.Header!.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Password)) a.ProtectedPassword = sms.Protect(dto.Password);
            a.Enabled = dto.Enabled;
            a.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        t.MapDelete("/sms", async (HttpContext http, OpenSlotDbContext db) =>
        {
            await db.TenantSmsAccounts.Where(x => x.TenantId == http.TenantId()).ExecuteDeleteAsync();
            return Results.NoContent();
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        // Deneme SMS'i: gerçek gönderimdir, işletmenin Netgsm hesabından düşer. Kapalı hesapla da denenebilir.
        t.MapPost("/sms/test", async (SmsTestDto dto, HttpContext http, OpenSlotDbContext db, SmsAccounts sms, NetgsmClient netgsm,
            CancellationToken ct) =>
        {
            if (Validation.ValidateOwnerPhone(dto.Phone) is not null)
                return Results.BadRequest(new { error = "Deneme için geçerli bir telefon numarası yazın." });
            var tenantId = http.TenantId();
            var account = await sms.ForTenantAsync(tenantId, ct, includeDisabled: true);
            if (account is null) return Results.Conflict(new { error = "Önce Netgsm hesabınızı kaydedin." });
            var name = await db.Tenants.AsNoTracking().Where(x => x.Id == tenantId).Select(x => x.Name).FirstAsync(ct);
            try
            {
                await netgsm.SendAsync(account, dto.Phone!.Trim(), $"{name}: OpenSlot deneme mesajıdır. SMS bildirimleriniz bu hesaptan gönderilecek.", ct);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            return Results.Ok(new { ok = true });
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner).RequirePro("SMS").RequireRateLimiting(RateLimits.PublicWrite);
    }
}
