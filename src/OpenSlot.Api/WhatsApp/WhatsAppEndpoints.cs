using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Api;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Plans;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.WhatsApp;

public record WhatsAppConnectionDto(string? PhoneNumberId, string? BusinessAccountId, string? AccessToken, string? AppSecret);
public record WhatsAppPinDto(string? Pin);
public record WhatsAppEnabledDto(bool Enabled);
public record WhatsAppTestDto(string? Phone);

/// <summary>Konsol → WhatsApp (numara, şablonlar, deneme), işletmenin WhatsApp kartı ve Meta'nın bildirim adresi.</summary>
public static class WhatsAppEndpoints
{
    public const string WebhookPath = "/api/whatsapp/webhook";
    private const int MaxWebhookBytes = 1024 * 1024;

    public static void MapWhatsApp(this IEndpointRouteBuilder app)
    {
        MapWebhook(app);
        var g = app.MapGroup("/api/admin/whatsapp").WithTags("Admin").RequireAuthorization();

        g.MapGet("", async (HttpContext http, OpenSlotDbContext db, CancellationToken ct) => Results.Ok(await ViewAsync(http, db, ct))).RequireRole(UserRole.PlatformAdmin);

        // Boş bırakılan anahtar kayıtlı olanı korur. Numara Meta'dan doğrulanmadan hiçbir şey kaydedilmez.
        g.MapPut("/connection", (WhatsAppConnectionDto dto, HttpContext http, OpenSlotDbContext db, WhatsAppClient client, WhatsAppService service, CancellationToken ct) => Guard(async () =>
        {
            var (phoneId, accountId, token, secret) = (dto.PhoneNumberId?.Trim(), dto.BusinessAccountId?.Trim(), dto.AccessToken?.Trim(), dto.AppSecret?.Trim());
            if (!IsId(phoneId)) return Error("Telefon numarası kimliği yalnızca rakamlardan oluşur. Telefon numarasının kendisini değil, Meta'daki \"Phone number ID\" değerini yapıştırın.");
            if (!IsId(accountId)) return Error("WhatsApp hesap kimliği yalnızca rakamlardan oluşur (Meta'da \"WhatsApp Business Account ID\").");
            var s = await db.WhatsAppSettings.FirstOrDefaultAsync(ct);
            if (string.IsNullOrEmpty(token) && s is null) return Error("Erişim anahtarını yapıştırın.");
            if (string.IsNullOrEmpty(secret) && s is null) return Error("Uygulama gizli anahtarını yapıştırın.");
            if (token is { Length: > 2000 } || (token ?? "").Any(c => char.IsWhiteSpace(c) || c > 126)) return Error("Erişim anahtarı eksik ya da fazla yapıştırılmış görünüyor.");
            if (!string.IsNullOrEmpty(secret) && (secret.Length > 200 || !secret.All(char.IsAsciiLetterOrDigit))) return Error("Uygulama gizli anahtarı yalnızca harf ve rakamlardan oluşur (Meta'da \"App Secret\").");

            var plain = string.IsNullOrEmpty(token) ? service.Unprotect(s!.ProtectedToken) : token;
            if (await client.GetPhoneAsync(plain, accountId!, phoneId!, ct) is not { } phone)
                return Error("Bu telefon numarası kimliği WhatsApp hesabında bulunamadı. İki kimliği yeniden kontrol edin.");
            await client.SubscribeAsync(plain, accountId!, ct);

            if (s is null) db.WhatsAppSettings.Add(s = new WhatsAppSettings { VerifyToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant() });
            if (s.PhoneNumberId != phoneId || s.BusinessAccountId != accountId) (s.Enabled, s.WebhookVerifiedAt, s.LastSentAt) = (false, null, null);
            (s.PhoneNumberId, s.BusinessAccountId) = (phoneId!, accountId!);
            if (!string.IsNullOrEmpty(token)) s.ProtectedToken = service.Protect(token);
            if (!string.IsNullOrEmpty(secret)) s.ProtectedAppSecret = service.Protect(secret);
            Apply(s, phone);
            s.LastError = null;
            await db.SaveChangesAsync(ct);
            await service.RefreshTemplatesAsync(s, ct);
            return Results.Ok(await ViewAsync(http, db, ct));
        })).RequireRole(UserRole.PlatformAdmin);

        // Yeni numara Cloud API'de bir kez etkinleştirilir. PIN saklanmaz.
        g.MapPost("/register", (WhatsAppPinDto dto, HttpContext http, OpenSlotDbContext db, WhatsAppClient client, WhatsAppService service, CancellationToken ct) => Guard(async () =>
        {
            if (dto.Pin is not { Length: 6 } pin || !pin.All(char.IsAsciiDigit)) return Error("PIN 6 rakam olmalı.");
            if (await db.WhatsAppSettings.FirstOrDefaultAsync(ct) is not { } s) return NotConnected();
            var token = service.Unprotect(s.ProtectedToken);
            await client.RegisterAsync(token, s.PhoneNumberId, pin, ct);
            if (await client.GetPhoneAsync(token, s.BusinessAccountId, s.PhoneNumberId, ct) is { } phone) Apply(s, phone);
            s.LastError = null;
            await db.SaveChangesAsync(ct);
            return Results.Ok(await ViewAsync(http, db, ct));
        })).RequireRole(UserRole.PlatformAdmin);

        // Meta'da olmayan şablonları oluşturur; olanlara dokunmaz.
        g.MapPost("/templates", (HttpContext http, OpenSlotDbContext db, WhatsAppClient client, WhatsAppService service, CancellationToken ct) => Guard(async () =>
        {
            if (await db.WhatsAppSettings.AsNoTracking().FirstOrDefaultAsync(ct) is not { } s) return NotConnected();
            var token = service.Unprotect(s.ProtectedToken);
            var existing = (await client.GetTemplatesAsync(token, s.BusinessAccountId, ct)).Select(t => t.Name).ToHashSet();
            foreach (var t in WhatsAppTemplates.All.Where(t => !existing.Contains(t.Name)))
                await client.CreateTemplateAsync(token, s.BusinessAccountId, t, ct);
            await service.RefreshTemplatesAsync(s, ct);
            return Results.Ok(await ViewAsync(http, db, ct));
        })).RequireRole(UserRole.PlatformAdmin);

        g.MapPost("/refresh", (HttpContext http, OpenSlotDbContext db, WhatsAppClient client, WhatsAppService service, CancellationToken ct) => Guard(async () =>
        {
            if (await db.WhatsAppSettings.FirstOrDefaultAsync(ct) is not { } s) return NotConnected();
            if (await client.GetPhoneAsync(service.Unprotect(s.ProtectedToken), s.BusinessAccountId, s.PhoneNumberId, ct) is { } phone) Apply(s, phone);
            await service.RefreshTemplatesAsync(s, ct);
            return Results.Ok(await ViewAsync(http, db, ct));
        })).RequireRole(UserRole.PlatformAdmin);

        g.MapPut("/enabled", (WhatsAppEnabledDto dto, HttpContext http, OpenSlotDbContext db, CancellationToken ct) => Guard(async () =>
        {
            if (await db.WhatsAppSettings.FirstOrDefaultAsync(ct) is not { } s) return NotConnected();
            if (dto.Enabled)
            {
                // Bildirim adresi doğrulanmadan "DUR" yazanlar öğrenilemez; o yüzden açılmaz.
                if (s.WebhookVerifiedAt is null) return Error("Önce 2. adımdaki bildirim adresini Meta'da doğrulayın. Bu yapılmadan \"DUR\" yazan müşteriler öğrenilemez.");
                if (!await db.WhatsAppTemplates.AnyAsync(t => t.Status == "APPROVED", ct)) return Error("Meta henüz hiçbir şablonu onaylamadı.");
            }
            s.Enabled = dto.Enabled;
            await db.SaveChangesAsync(ct);
            return Results.Ok(await ViewAsync(http, db, ct));
        })).RequireRole(UserRole.PlatformAdmin);

        // Onaylı ilk şablon, örnek değerlerle. Ana düğme kapalıyken de denenebilir.
        g.MapPost("/test", (WhatsAppTestDto dto, HttpContext http, OpenSlotDbContext db, WhatsAppClient client, WhatsAppService service, TimeProvider clock, CancellationToken ct) => Guard(async () =>
        {
            if (Validation.ValidateOwnerPhone(dto.Phone) is not null) return Error("Deneme için geçerli bir telefon numarası yazın.");
            if (await db.WhatsAppSettings.FirstOrDefaultAsync(ct) is not { } s) return NotConnected();
            var approved = await db.WhatsAppTemplates.AsNoTracking().Where(t => t.Status == "APPROVED").Select(t => t.Kind).ToListAsync(ct);
            if (WhatsAppTemplates.All.FirstOrDefault(t => approved.Contains(t.Kind)) is not { } template) return Error("Meta henüz hiçbir şablonu onaylamadı.");
            await client.SendTemplateAsync(service.Unprotect(s.ProtectedToken), s.PhoneNumberId, PhoneFormat.ToInternational(dto.Phone!), template.Name, WhatsAppTemplates.Sample, ct);
            s.LastSentAt = clock.GetUtcNow().UtcDateTime;
            s.LastError = null;
            await db.SaveChangesAsync(ct);
            return Results.Ok(await ViewAsync(http, db, ct));
        })).RequireRole(UserRole.PlatformAdmin);

        // "DUR" yazanların listesi bilerek kalır: yeniden bağlanınca da onlara mesaj gitmez.
        g.MapDelete("", async (OpenSlotDbContext db, CancellationToken ct) =>
        {
            await db.WhatsAppTemplates.ExecuteDeleteAsync(ct);
            await db.WhatsAppSettings.ExecuteDeleteAsync(ct);
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin);
    }

    /// <summary>İşletmenin kartı (Ayarlar → Bildirimler).</summary>
    public static void MapWhatsAppTenant(this RouteGroupBuilder t)
    {
        t.MapGet("/whatsapp", async (HttpContext http, OpenSlotDbContext db, WhatsAppService service, CancellationToken ct) =>
        {
            var tenant = await db.Tenants.AsNoTracking().Where(x => x.Id == http.TenantId())
                .Select(x => new { x.Name, x.ContactPhone, x.WhatsAppEnabled, x.NotificationsEnabled }).FirstAsync(ct);
            var values = WhatsAppTemplates.Parameters(WhatsAppTemplates.Sample[0], tenant.Name, http.TenantNow().Date.AddDays(1).AddHours(14).AddMinutes(30),
                tenant.ContactPhone ?? WhatsAppTemplates.Sample[4]);
            return Results.Ok(new
            {
                available = await service.PlatformEnabledAsync(ct),
                enabled = tenant.WhatsAppEnabled, active = await service.ActiveForAsync(http.TenantId(), ct),
                hasPhone = !string.IsNullOrWhiteSpace(tenant.ContactPhone), notificationsEnabled = tenant.NotificationsEnabled,
                used = await service.UsedThisMonthAsync(http.TenantId(), ct), limit = WhatsAppService.MonthlyLimit,
                examples = WhatsAppTemplates.All.Select(x => new { title = x.Title, body = WhatsAppTemplates.Fill(x, values) })
            });
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        // Kapatmak her pakette serbesttir; açmak Pro ister.
        t.MapPut("/whatsapp", async (WhatsAppEnabledDto dto, HttpContext http, OpenSlotDbContext db, WhatsAppService service, TimeProvider clock, CancellationToken ct) =>
        {
            var tenant = await db.Tenants.FirstAsync(x => x.Id == http.TenantId(), ct);
            if (dto.Enabled)
            {
                if (!await PlanAccess.IsProAsync(db, clock, tenant.Id, ct)) return PlanAccess.Refuse("WhatsApp bildirimi Pro paketinde kullanılabilir.");
                if (!await service.PlatformEnabledAsync(ct)) return Error("WhatsApp bildirimi şu an kullanılamıyor.");
                if (string.IsNullOrWhiteSpace(tenant.ContactPhone)) return Error("Önce Ayarlar → İşletme bölümüne işletme telefonunuzu yazın. Mesajlarda müşterinin arayacağı numara olarak görünür.");
            }
            tenant.WhatsAppEnabled = dto.Enabled;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);
    }

    private static void MapWebhook(IEndpointRouteBuilder app)
    {
        app.MapGet(WebhookPath, async (HttpContext http, OpenSlotDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var q = http.Request.Query;
            var s = await db.WhatsAppSettings.FirstOrDefaultAsync(ct);
            if (s is null || q["hub.mode"] != "subscribe" || !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(q["hub.verify_token"].ToString()), Encoding.UTF8.GetBytes(s.VerifyToken)))
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            s.WebhookVerifiedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
            return Results.Text(q["hub.challenge"].ToString(), "text/plain");
        }).ExcludeFromDescription();

        app.MapPost(WebhookPath, async (HttpContext http, OpenSlotDbContext db, WhatsAppService service, WhatsAppWebhook webhook, CancellationToken ct) =>
        {
            if (await db.WhatsAppSettings.AsNoTracking().FirstOrDefaultAsync(ct) is not { } s) return Results.NotFound();
            if (http.Request.ContentLength is not { } length || length > MaxWebhookBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            var body = new byte[length];
            await http.Request.Body.ReadExactlyAsync(body, ct);
            string secret;
            try { secret = service.Unprotect(s.ProtectedAppSecret); }
            catch (WhatsAppException) { return Results.StatusCode(StatusCodes.Status503ServiceUnavailable); }
            if (!WhatsAppWebhook.ValidSignature(body, http.Request.Headers["X-Hub-Signature-256"], secret)) return Results.Unauthorized();
            JsonDocument json;
            try { json = JsonDocument.Parse(body); }
            catch (JsonException) { return Results.BadRequest(); }
            using (json) await webhook.HandleAsync(json.RootElement, s, ct);
            return Results.Ok();
        }).ExcludeFromDescription();
    }

    private static async Task<object> ViewAsync(HttpContext http, OpenSlotDbContext db, CancellationToken ct)
    {
        var s = await db.WhatsAppSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var states = await db.WhatsAppTemplates.AsNoTracking().ToDictionaryAsync(t => t.Kind, ct);
        var from = WhatsAppService.MonthStart(http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow());
        var usage = await db.NotificationLogs.AsNoTracking()
            .Where(l => l.Channel == NotificationChannelKind.WhatsApp && l.CreatedAt >= from && l.Status != NotificationStatus.Failed)
            .GroupBy(l => l.TenantId).Select(g => new { g.Key, Count = g.Count() })
            .Join(db.Tenants, g => g.Key, t => t.Id, (g, t) => new { t.Id, t.Name, g.Count })
            .OrderByDescending(x => x.Count).Take(100).ToListAsync(ct);
        var configured = http.RequestServices.GetRequiredService<IOptions<SignupOptions>>().Value.PublicBaseUrl?.TrimEnd('/');
        var baseUrl = string.IsNullOrEmpty(configured) ? $"{http.Request.Scheme}://{http.Request.Host}" : configured;
        return new
        {
            connected = s is not null, phoneNumberId = s?.PhoneNumberId, businessAccountId = s?.BusinessAccountId,
            displayPhone = s?.DisplayPhone, verifiedName = s?.VerifiedName, registered = s?.PhoneStatus == "CONNECTED", phoneStatus = s?.PhoneStatus,
            enabled = s?.Enabled ?? false, webhookUrl = baseUrl + WebhookPath, verifyToken = s?.VerifyToken, webhookVerifiedAt = s?.WebhookVerifiedAt,
            lastSentAt = s?.LastSentAt, lastError = s?.LastError,
            templates = WhatsAppTemplates.All.Select(t =>
            {
                var state = states.GetValueOrDefault(t.Kind);
                return new { title = t.Title, name = t.Name, body = $"{t.Body}\n\n{WhatsAppTemplates.Footer}", status = state?.Status, category = state?.Category, reason = state?.Reason };
            }),
            tenantsEnabled = await db.Tenants.CountAsync(t => t.WhatsAppEnabled, ct),
            optedOut = await db.WhatsAppContacts.CountAsync(c => c.OptedOutAt != null, ct),
            limit = WhatsAppService.MonthlyLimit, usage = usage.Select(u => new { u.Id, u.Name, u.Count })
        };
    }

    private static void Apply(WhatsAppSettings s, WhatsAppPhone p) =>
        (s.DisplayPhone, s.VerifiedName, s.PhoneStatus) = (Cut(p.DisplayPhone, 40), Cut(p.VerifiedName, 200), Cut(p.Status, 40));

    private static string Cut(string v, int max) => v.Length > max ? v[..max] : v;
    private static bool IsId(string? v) => v is { Length: >= 5 and <= 40 } && v.All(char.IsAsciiDigit);
    private static IResult Error(string message) => Results.BadRequest(new { error = message });
    private static IResult NotConnected() => Error("Önce WhatsApp numaranızı bağlayın.");

    private static async Task<IResult> Guard(Func<Task<IResult>> work)
    {
        try { return await work(); }
        catch (WhatsAppException ex) { return Error(ex.Message); }
    }
}
