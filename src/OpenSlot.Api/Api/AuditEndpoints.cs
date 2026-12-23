using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Privacy;

namespace OpenSlot.Api.Api;

/// <summary>
/// KVK-05: denetim kaydı. Giriş yapmış kullanıcının (veya API anahtarının) her değişikliği ve kişisel veri dışa
/// aktarımı, uç nokta sonuçlandıktan sonra ayrı bir kapsamda kaydedilir: asıl işlemin değişiklik izleyicisine
/// dokunulmaz. Gövde saklanmaz. Yetkisiz deneme (403) de kaydedilir; doğrulama hataları (400, 409) kaydedilmez.
/// Müşterinin widget'tan yaptığı işlemler (girişsiz) kapsam dışıdır: onların izi rezervasyon ve rıza kaydındadır.
/// </summary>
public static partial class Audit
{
    [GeneratedRegex(@":[a-zA-Z]+(\([^)]*\))?\}")]
    private static partial Regex RouteConstraint();

    public static IApplicationBuilder UseAudit(this IApplicationBuilder app) => app.Use(async (ctx, next) =>
    {
        await next();
        if (ctx.GetEndpoint() is not RouteEndpoint ep || ctx.User.Identity?.IsAuthenticated != true) return;
        var method = ctx.Request.Method;
        var pattern = RouteConstraint().Replace(ep.RoutePattern.RawText ?? "", "}");
        var write = method is "POST" or "PUT" or "PATCH" or "DELETE";
        var export = method == "GET" && pattern.EndsWith("/reports/export", StringComparison.Ordinal);
        if (!write && !export) return;
        if (pattern.EndsWith("/notification-templates/preview", StringComparison.Ordinal)
            || pattern.EndsWith("/email-templates/preview", StringComparison.Ordinal)) return; // salt okuma
        var status = ctx.Response.StatusCode;
        if (status >= 400 && status != StatusCodes.Status403Forbidden) return;

        try
        {
            var tenantId = ctx.Items.TryGetValue("TenantId", out var tid) && tid is int t ? t
                : pattern.StartsWith("/api/tenants/{id}", StringComparison.Ordinal) && int.TryParse(ctx.Request.RouteValues["id"]?.ToString(), out var routeTenant) ? routeTenant
                : int.TryParse(ctx.User.FindFirst(Claims.TenantId)?.Value, out var own) ? own // ör. şifre değiştirme
                : (int?)null;
            using var scope = ctx.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
            db.AuditLogs.Add(new AuditLog
            {
                TenantId = tenantId,
                UserId = int.TryParse(ctx.User.FindFirst(Claims.UserId)?.Value, out var uid) ? uid : null,
                ApiKeyId = int.TryParse(ctx.User.FindFirst(Claims.ApiKeyId)?.Value, out var kid) ? kid : null,
                Actor = Actor(ctx),
                Action = $"{method} {pattern}",
                Path = Truncate(ctx.Request.Path + (export ? ctx.Request.QueryString.Value : ""), 400)!,
                EntityId = Truncate(ctx.Request.RouteValues["id"]?.ToString(), 50),
                StatusCode = status,
                IpAddress = Ip(ctx)
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Denetim kaydı yazılamadı diye kullanıcının işlemi geri alınmaz; ama iz kaybı loglanır.
            ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Audit").LogError(ex, "Denetim kaydı yazılamadı");
        }
    });

    /// <summary>Giriş denemeleri (başarılı / başarısız / kilitli). Kullanıcı henüz kimliksiz olduğu için açıkça yazılır.</summary>
    public static void Login(OpenSlotDbContext db, HttpContext http, string email, User? user, int status) =>
        db.AuditLogs.Add(new AuditLog
        {
            TenantId = user?.TenantId,
            UserId = user?.Id,
            Actor = Truncate(email, 256) ?? "",
            Action = "POST /api/auth/login",
            Path = "/api/auth/login",
            StatusCode = status,
            IpAddress = Ip(http)
        });

    /// <summary>İşletmenin kendi kendine kaydı e-postayla doğrulandı (kullanıcı henüz oturumsuz).</summary>
    public static void Signup(OpenSlotDbContext db, HttpContext http, User owner) =>
        db.AuditLogs.Add(new AuditLog
        {
            TenantId = owner.TenantId,
            UserId = owner.Id,
            Actor = Truncate(owner.Email, 256) ?? "",
            Action = "POST /api/signup/verify",
            Path = "/api/signup/verify",
            EntityId = owner.TenantId?.ToString(),
            StatusCode = StatusCodes.Status201Created,
            IpAddress = Ip(http)
        });

    /// <summary>Şifre sıfırlama isteği ya da tamamlanması (kullanıcı oturumsuz).</summary>
    public static void PasswordReset(OpenSlotDbContext db, HttpContext http, User user, string path, int status) =>
        db.AuditLogs.Add(new AuditLog
        {
            TenantId = user.TenantId,
            UserId = user.Id,
            Actor = Truncate(user.Email, 256) ?? "",
            Action = $"POST {path}",
            Path = path,
            EntityId = user.Id.ToString(),
            StatusCode = status,
            IpAddress = Ip(http)
        });

    private static string Actor(HttpContext ctx) =>
        ctx.User.FindFirst(Claims.ApiKeyId)?.Value is { } key ? $"API anahtarı #{key}"
        : ctx.User.FindFirst(Claims.Email)?.Value ?? $"Kullanıcı #{ctx.User.FindFirst(Claims.UserId)?.Value}";

    private static string? Ip(HttpContext http)
    {
        var ip = http.Connection.RemoteIpAddress;
        if (ip is { IsIPv4MappedToIPv6: true }) ip = ip.MapToIPv4();
        return ip?.ToString();
    }

    private static string? Truncate(string? s, int max) => s is null ? null : s.Length <= max ? s : s[..max];

    /// <summary>Panelde gösterilen Türkçe açıklama. Bilinmeyen uç nokta için ham eylem gösterilir.</summary>
    public static string Describe(string action, int status)
    {
        if (action == "POST /api/auth/login")
            return status switch { 200 => "Giriş yapıldı", 423 => "Hesap kilitlendi (çok sayıda hatalı şifre)", _ => "Hatalı giriş denemesi" };
        var key = action.Replace("/api/t/{slug}", "", StringComparison.Ordinal);
        var label = Labels.GetValueOrDefault(key) ?? action;
        return status == StatusCodes.Status403Forbidden ? $"Yetkisiz deneme: {label}" : label;
    }

    private static readonly Dictionary<string, string> Labels = new()
    {
        ["POST /api/signup/verify"] = "İşletme kaydı e-postayla doğrulandı",
        ["POST /api/auth/forgot-password"] = "Şifre sıfırlama bağlantısı istendi",
        ["POST /api/admin/users/{id}/unlock"] = "Platform yöneticisi hesap kilidini açtı",
        ["POST /api/admin/users/{id}/active"] = "Platform yöneticisi kullanıcı durumunu değiştirdi",
        ["POST /api/admin/users/{id}/send-reset"] = "Platform yöneticisi şifre sıfırlama bağlantısı gönderdi",
        ["DELETE /api/admin/signups/{id}"] = "Platform yöneticisi bekleyen kaydı sildi",
        ["PUT /api/auth/me/phone"] = "Kullanıcı telefon numarasını ekledi",
        ["PUT /sms"] = "SMS (Netgsm) hesabı kaydedildi",
        ["DELETE /sms"] = "SMS (Netgsm) hesabı kaldırıldı",
        ["POST /sms/test"] = "Deneme SMS'i gönderildi",
        ["POST /support"] = "Destek talebi açıldı",
        ["POST /support/{id}/messages"] = "Destek talebine mesaj yazıldı",
        ["POST /api/admin/support/{id}/messages"] = "OpenSlot ekibi destek talebini yanıtladı",
        ["POST /api/admin/support/{id}/close"] = "Destek talebi kapatıldı",
        ["POST /api/admin/support/{id}/reopen"] = "Destek talebi yeniden açıldı",
        ["POST /api/admin/signups/{id}/approve"] = "Platform yöneticisi kaydı e-posta doğrulaması olmadan onayladı",
        ["POST /api/admin/tenants/{id}/domains"] = "Platform yöneticisi alan adı ekledi",
        ["POST /api/admin/domains/{id}/verify"] = "Platform yöneticisi alan adının DNS kaydını denetledi",
        ["DELETE /api/admin/domains/{id}"] = "Platform yöneticisi alan adını sildi",
        ["PUT /api/admin/tenants/{id}/plan"] = "Platform yöneticisi işletmenin paketini değiştirdi",
        ["POST /resources/{id}/keep-open"] = "Yeni randevu alacak kaynak seçildi",
        ["PUT /site/request"] = "Paket talebi güncellendi",
        ["PUT /api/admin/tenants/{id}/site-plan"] = "Platform yöneticisi site paketini değiştirdi",
        ["POST /site/domains"] = "Web sitesine alan adı eklendi",
        ["POST /site/domains/{id}/verify"] = "Alan adının DNS kaydı denetlendi",
        ["DELETE /site/domains/{id}"] = "Web sitesinden alan adı kaldırıldı",
        ["POST /api/auth/reset-password"] = "Şifre e-postadaki bağlantıyla yenilendi",
        ["POST /bookings"] = "Rezervasyon eklendi",
        ["POST /bookings/{id}/cancel"] = "Rezervasyon iptal edildi",
        ["PATCH /bookings/{id}/status"] = "Rezervasyon durumu işaretlendi",
        ["POST /bookings/{id}/reschedule"] = "Rezervasyon saati değiştirildi",
        ["POST /bookings/{id}/approve"] = "Talep onaylandı",
        ["POST /bookings/{id}/reject"] = "Talep reddedildi",
        ["POST /bookings/series"] = "Tekrarlayan randevu serisi eklendi",
        ["POST /bookings/series/{seriesId}/cancel"] = "Serinin kalan randevuları iptal edildi",
        ["POST /bookings/{id}/review-link"] = "Değerlendirme bağlantısı oluşturuldu",
        ["POST /customers/{id}/packages"] = "Seans paketi tanımlandı",
        ["DELETE /customers/{id}/packages/{packageId}"] = "Seans paketi silindi",
        ["POST /resources/{id}/calendar-feed"] = "Takvim bağlantısı oluşturuldu",
        ["DELETE /resources/{id}/calendar-feed"] = "Takvim bağlantısı kapatıldı",
        ["PUT /customers/{id}"] = "Müşteri bilgisi düzenlendi",
        ["PUT /customers/{id}/note"] = "Müşteri notu düzenlendi",
        ["POST /customers/{id}/block"] = "Müşteri engellendi",
        ["POST /customers/{id}/unblock"] = "Müşteri engeli kaldırıldı",
        ["POST /customers/{id}/anonymize"] = "Müşteri anonimleştirildi (KVKK)",
        ["GET /reports/export"] = "Rapor / liste dışa aktarıldı (CSV)",
        ["POST /resources"] = "Kaynak eklendi",
        ["PUT /resources/{id}"] = "Kaynak düzenlendi",
        ["DELETE /resources/{id}"] = "Kaynak silindi / pasife alındı",
        ["POST /resource-types"] = "Kaynak türü eklendi",
        ["PUT /resource-types/{id}"] = "Kaynak türü düzenlendi",
        ["DELETE /resource-types/{id}"] = "Kaynak türü silindi",
        ["POST /services"] = "Hizmet eklendi",
        ["PUT /services/{id}"] = "Hizmet düzenlendi",
        ["DELETE /services/{id}"] = "Hizmet silindi / pasife alındı",
        ["POST /time-offs"] = "Kapalı dönem eklendi",
        ["POST /time-offs/holidays"] = "Resmi tatiller eklendi",
        ["DELETE /time-offs/{id}"] = "Kapalı dönem silindi",
        ["PUT /special-hours"] = "Özel gün saatleri kaydedildi",
        ["DELETE /special-hours"] = "Özel gün silindi",
        ["DELETE /waitlist/{id}"] = "Bekleme kaydı kaldırıldı",
        ["PUT /settings"] = "İşletme ayarları değiştirildi",
        ["POST /privacy/retention/run"] = "Saklama süresi elle uygulandı",
        ["POST /users"] = "Kullanıcı eklendi",
        ["PUT /users/{id}"] = "Kullanıcı düzenlendi",
        ["POST /users/{id}/reset-password"] = "Kullanıcı şifresi sıfırlandı",
        ["POST /api/auth/change-password"] = "Şifre değiştirildi",
        ["PUT /notification-templates/{kind}/{channel}"] = "Mesaj şablonu düzenlendi",
        ["DELETE /notification-templates/{kind}/{channel}"] = "Mesaj şablonu varsayılana döndü",
        ["POST /notification-templates/test"] = "Deneme e-postası gönderildi",
        ["PUT /api/admin/email-templates/{key}"] = "Platform e-postası düzenlendi",
        ["PUT /api/admin/telegram/token"] = "Telegram botu bağlandı",
        ["PUT /api/admin/telegram/chat"] = "Telegram bildirimlerinin gideceği sohbet seçildi",
        ["PUT /api/admin/telegram/events"] = "Telegram bildirim seçenekleri değiştirildi",
        ["POST /api/admin/telegram/test"] = "Telegram deneme mesajı gönderildi",
        ["DELETE /api/admin/telegram"] = "Telegram bağlantısı kaldırıldı",
        ["PUT /api/admin/whatsapp/connection"] = "WhatsApp numarası bağlandı",
        ["POST /api/admin/whatsapp/register"] = "WhatsApp numarası etkinleştirildi",
        ["POST /api/admin/whatsapp/templates"] = "WhatsApp şablonları Meta onayına gönderildi",
        ["POST /api/admin/whatsapp/refresh"] = "WhatsApp durumu Meta'dan yenilendi",
        ["PUT /api/admin/whatsapp/enabled"] = "WhatsApp gönderimi açıldı ya da kapatıldı",
        ["POST /api/admin/whatsapp/test"] = "WhatsApp deneme mesajı gönderildi",
        ["DELETE /api/admin/whatsapp"] = "WhatsApp bağlantısı kaldırıldı",
        ["PUT /whatsapp"] = "WhatsApp bildirimi açıldı ya da kapatıldı",
        ["PUT /api/admin/sales-contact"] = "Satış e-postası değiştirildi",
        ["PUT /api/admin/legal"] = "Yasal metinlerdeki satıcı bilgileri düzenlendi",
        ["DELETE /api/admin/email-templates/{key}"] = "Platform e-postası varsayılana döndü",
        ["POST /api/admin/email-templates/test"] = "Platform e-postası denemesi gönderildi",
        ["POST /notifications/{id}/retry"] = "Bildirim yeniden gönderildi",
        ["POST /api-keys"] = "API anahtarı oluşturuldu",
        ["POST /api-keys/{id}/revoke"] = "API anahtarı iptal edildi",
        ["POST /webhooks"] = "Webhook eklendi",
        ["PUT /webhooks/{id}"] = "Webhook düzenlendi",
        ["DELETE /webhooks/{id}"] = "Webhook silindi",
        ["POST /webhooks/{id}/rotate-secret"] = "Webhook anahtarı yenilendi",
        ["POST /webhooks/{id}/test"] = "Webhook test edildi",
        ["POST /webhooks/deliveries/{id}/retry"] = "Webhook gönderimi yeniden denendi",
        ["POST /api/tenants"] = "İşletme oluşturuldu",
        ["POST /api/tenants/{id}/suspend"] = "İşletme askıya alındı",
        ["POST /api/tenants/{id}/resume"] = "İşletme askıdan çıkarıldı",
        ["DELETE /api/tenants/{id}"] = "İşletme silindi",
    };

    public static void MapAuditAndPrivacy(this RouteGroupBuilder t)
    {
        // KVK-05: işletmenin denetim kaydı (yalnızca sahip). En yeni önce, sayfalı.
        t.MapGet("/audit", async (DateOnly? from, DateOnly? to, string? q, int? page, HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            var query = db.AuditLogs.AsNoTracking().Where(a => a.TenantId == tid);
            // Tarihler UTC gün sınırları (kayıt zamanı UTC).
            if (from is { } f) { var fs = f.ToDateTime(TimeOnly.MinValue); query = query.Where(a => a.CreatedAt >= fs); }
            if (to is { } tt) { var te = tt.AddDays(1).ToDateTime(TimeOnly.MinValue); query = query.Where(a => a.CreatedAt < te); }
            if (!string.IsNullOrWhiteSpace(q)) { var term = q.Trim(); query = query.Where(a => a.Actor.Contains(term)); }
            const int size = 50;
            var p = Math.Max(1, page ?? 1);
            var total = await query.CountAsync();
            var rows = await query.OrderByDescending(a => a.Id).Skip((p - 1) * size).Take(size).ToListAsync();
            return Results.Ok(new
            {
                Total = total, Page = p, PageSize = size,
                Items = rows.Select(a => new
                {
                    a.Id, a.CreatedAt, a.Actor, a.Action, Label = Describe(a.Action, a.StatusCode), a.Path, a.EntityId,
                    a.StatusCode, a.IpAddress
                })
            });
        }).WithTags("KVKK").RequireTenantRole(UserRole.Owner);

        // KVK-04: saklama süresi önizlemesi ve elle uygulama.
        t.MapGet("/privacy/retention", async (HttpContext http, RetentionService retention) =>
            Results.Ok(await retention.RunAsync(http.TenantId(), dryRun: true)))
            .WithTags("KVKK").RequireTenantRole(UserRole.Owner);

        t.MapPost("/privacy/retention/run", async (HttpContext http, RetentionService retention) =>
        {
            var result = await retention.RunAsync(http.TenantId(), dryRun: false);
            return result.Months == 0
                ? Results.Conflict(new { error = "Önce ayarlardan bir saklama süresi seçin." })
                : Results.Ok(result);
        }).WithTags("KVKK").RequireTenantRole(UserRole.Owner);
    }
}
