using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Privacy;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Api;

public static class CustomerEndpoints
{
    public const string AnonymousName = CustomerPrivacy.AnonymousName;

    // ------------------------------------------------------------------ Müşteri kartı (MÜŞ-01/02, KVK-03)

    public static void MapCustomers(this RouteGroupBuilder t)
    {
        // Liste: ad, telefon (biçimden bağımsız) veya e-postaya göre arama; sayfalı. blocked=true: yalnızca engelliler.
        t.MapGet("/customers", async (string? q, string? sort, int? page, int? pageSize, bool? blocked, HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            var now = http.TenantNow();
            var query = db.Customers.AsNoTracking().Where(c => c.TenantId == tid);
            if (blocked == true) query = query.Where(c => c.BlockedAt != null);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                var digits = new string(term.Where(char.IsDigit).ToArray());
                query = query.Where(c => c.Name.Contains(term)
                                         || (c.Email != null && c.Email.Contains(term))
                                         || (digits.Length >= 3 && c.PhoneKey.Contains(digits)));
            }

            query = sort switch
            {
                "name" => query.OrderBy(c => c.Name).ThenBy(c => c.Id),
                "visits" => query.OrderByDescending(c => c.Bookings.Count(b => b.Status == BookingStatus.Completed)).ThenBy(c => c.Name),
                "noshow" => query.OrderByDescending(c => c.Bookings.Count(b => b.Status == BookingStatus.NoShow)).ThenBy(c => c.Name),
                _ => query.OrderByDescending(c => c.Bookings.Max(b => (DateTime?)b.Start)).ThenBy(c => c.Id)
            };

            var size = Math.Clamp(pageSize ?? 50, 1, 200);
            var skip = (Math.Max(page ?? 1, 1) - 1) * size;
            var total = await query.CountAsync();
            var items = await query.Skip(skip).Take(size).Select(Summary(now)).ToListAsync();
            return Results.Ok(new CustomerListView(total, items));
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.CustomersRead);

        // Kart: özet sayılar + tüm rezervasyon geçmişi (yeniden eskiye).
        t.MapGet("/customers/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            var one = db.Customers.AsNoTracking().Where(c => c.TenantId == tid && c.Id == id);
            var summary = await one.Select(Summary(http.TenantNow())).FirstOrDefaultAsync();
            if (summary is null) return Results.NotFound(new { error = "Müşteri bulunamadı." });
            var dates = await one.Select(c => new { c.CreatedAt, c.AnonymizedAt, c.Note, c.BlockedAt, c.BlockReason }).FirstAsync();

            var bookings = await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tid && b.CustomerId == id)
                .OrderByDescending(b => b.Start).Take(500)
                .Select(b => new BookingView(b.Id, b.ServiceId, b.Service!.Name, b.Start, b.End, b.CustomerName,
                    b.CustomerPhone, b.Note, b.Status.ToString(),
                    b.Resources.Select(r => new BookingResourceView(r.ResourceId, r.Resource!.Name, r.Quantity)).ToList(),
                    b.CreatedAt, b.Code, b.CustomerId, b.CustomerEmail, b.CancelReason, b.SeriesId, b.PackageId,
                    b.Package != null ? b.Package.Name : null, b.Package != null ? b.Package.Sessions : null,
                    b.Package != null ? b.Package.Bookings.Count(x => x.Status != BookingStatus.Cancelled) : null,
                    b.Review != null ? b.Review.Rating : null))
                .ToListAsync();
            var consents = await db.Consents.CountAsync(c => c.TenantId == tid && c.Booking!.CustomerId == id);
            return Results.Ok(new CustomerCardView(summary, dates.CreatedAt, dates.AnonymizedAt, consents, bookings,
                dates.Note, dates.BlockedAt, dates.BlockReason));
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.CustomersRead);

        // Ad / e-posta düzeltme. Geçmiş rezervasyonlardaki ad, alındığı haliyle kalır.
        t.MapPut("/customers/{id:int}", async (int id, UpdateCustomerDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Validation.ValidateCustomerCard(dto.Name, dto.Email) is { } error)
                return Results.BadRequest(new { error });
            var customer = await db.Customers.FirstOrDefaultAsync(c => c.TenantId == http.TenantId() && c.Id == id);
            if (customer is null) return Results.NotFound(new { error = "Müşteri bulunamadı." });
            if (customer.AnonymizedAt is not null)
                return Results.Conflict(new { error = "Anonimleştirilmiş müşteri düzenlenemez." });
            customer.Name = dto.Name.Trim();
            customer.Email = Validation.Clean(dto.Email) is { } e ? Validation.NormalizeEmail(e) : null;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // MÜŞ-03: personel içi not. Müşteriye hiçbir yerde gösterilmez.
        t.MapPut("/customers/{id:int}/note", async (int id, CustomerNoteDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            var note = Validation.Clean(dto.Note);
            if (note?.Length > 2000) return Results.BadRequest(new { error = "Not en fazla 2000 karakter olabilir." });
            var affected = await db.Customers.Where(c => c.TenantId == http.TenantId() && c.Id == id && c.AnonymizedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Note, note));
            return affected == 1 ? Results.NoContent() : Results.NotFound(new { error = "Müşteri bulunamadı veya anonimleştirilmiş." });
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // MÜŞ-04: engelle / engeli kaldır. Engelli müşteri widget'tan (ve API anahtarı olmadan) rezervasyon yapamaz;
        // mevcut rezervasyonları etkilenmez, personel panelden rezervasyon ekleyebilir.
        t.MapPost("/customers/{id:int}/block", async (int id, BlockCustomerDto dto, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var reason = Validation.Clean(dto.Reason);
            if (reason?.Length > 500) return Results.BadRequest(new { error = "Gerekçe en fazla 500 karakter olabilir." });
            var now = clock.GetUtcNow().UtcDateTime;
            var affected = await db.Customers.Where(c => c.TenantId == http.TenantId() && c.Id == id && c.AnonymizedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.BlockedAt, c => c.BlockedAt ?? now)
                    .SetProperty(c => c.BlockReason, reason));
            return affected == 1 ? Results.NoContent() : Results.NotFound(new { error = "Müşteri bulunamadı veya anonimleştirilmiş." });
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        t.MapPost("/customers/{id:int}/unblock", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var affected = await db.Customers.Where(c => c.TenantId == http.TenantId() && c.Id == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.BlockedAt, (DateTime?)null)
                    .SetProperty(c => c.BlockReason, (string?)null));
            return affected == 1 ? Results.NoContent() : Results.NotFound(new { error = "Müşteri bulunamadı." });
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // KVK-03: müşteri talebiyle kişisel verileri anonimleştir. Rezervasyonlar ve durumları (istatistik) korunur;
        // ad, telefon, e-posta, notlar, bildirim içerikleri ve rıza kayıtlarındaki IP silinir. Geri alınamaz.
        t.MapPost("/customers/{id:int}/anonymize", async (int id, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var tid = http.TenantId();
            var now = http.TenantNow();
            var customer = await db.Customers.FirstOrDefaultAsync(c => c.TenantId == tid && c.Id == id);
            if (customer is null) return Results.NotFound(new { error = "Müşteri bulunamadı." });
            if (customer.AnonymizedAt is not null) return Results.NoContent();
            if (await db.Bookings.AnyAsync(b => b.CustomerId == id && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending) && b.End > now))
                return Results.Conflict(new { error = "Müşterinin ileri tarihli onaylı rezervasyonu var. Önce bunları iptal edin." });

            await using var tx = await db.Database.BeginTransactionAsync();
            await CustomerPrivacy.AnonymizeAsync(db, tid, customer, clock.GetUtcNow().UtcDateTime);
            await tx.CommitAsync();
            return Results.NoContent();
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner);
    }

    private record SampleRender(NotificationChannelKind Channel, string? Subject, string Body, EmailBrand Brand, string? Error);

    /// <summary>Taslak şablonu örnek bir rezervasyonla doldurur (önizleme ve deneme için). Şablon yoksa null.</summary>
    private static async Task<SampleRender?> RenderSampleAsync(NotificationTemplatePreviewDto dto, HttpContext http, OpenSlotDbContext db)
    {
        if (!TryParseTemplateKey(dto.Kind, dto.Channel, out var k, out var ch)) return null;
        var tenant = await db.Tenants.AsNoTracking().Where(x => x.Id == http.TenantId())
            .Select(x => new { x.Name, x.ContactPhone, x.Address, x.PrimaryColor }).FirstAsync();
        var brand = new EmailBrand(tenant.Name, tenant.PrimaryColor);
        if (NotificationTemplates.Validate(ch, dto.Subject, dto.Body) is { } error) return new SampleRender(ch, null, "", brand, error);
        var start = http.TenantNow().Date.AddDays(1).AddHours(14).AddMinutes(30);
        var sample = new NotificationData(tenant.Name, "Ayşe Yılmaz", "Örnek hizmet", start, start.AddMinutes(30), "AB12CD34",
            ["Örnek kaynak"], tenant.ContactPhone, tenant.Address, Link: "https://ornek.openslot/d#ornek", Deadline: start.AddHours(-2));
        var (subject, body) = NotificationTemplates.Render(k, ch, sample, (dto.Subject, dto.Body!));
        return new SampleRender(ch, subject, body, brand, null);
    }

    private static bool TryParseTemplateKey(string? kind, string? channel, out NotificationKind k, out NotificationChannelKind ch)
    {
        ch = default;
        return Enum.TryParse(kind, ignoreCase: true, out k) && Enum.IsDefined(k)
               // WhatsApp metinleri Meta onaylı sabit şablonlardır, işletme düzenleyemez.
               && Enum.TryParse(channel, ignoreCase: true, out ch) && Enum.IsDefined(ch) && ch != NotificationChannelKind.WhatsApp;
    }

    /// <summary>Kart özeti: sayılar rezervasyonlardan hesaplanır (MÜŞ-02).</summary>
    private static Expression<Func<Customer, CustomerListItem>> Summary(DateTime now) => c => new CustomerListItem(
        c.Id, c.Name, c.Phone, c.Email,
        c.Bookings.Count(),
        c.Bookings.Count(b => b.Status == BookingStatus.Completed),
        c.Bookings.Count(b => b.Status == BookingStatus.NoShow),
        c.Bookings.Count(b => b.Status == BookingStatus.Cancelled),
        c.Bookings.Count(b => (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending) && b.Start >= now),
        c.Bookings.Where(b => b.Status == BookingStatus.Completed).Max(b => (DateTime?)b.Start),
        c.Bookings.Where(b => (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending) && b.Start >= now).Min(b => (DateTime?)b.Start),
        c.AnonymizedAt != null,
        c.BlockedAt != null,
        // Paket hakları müşterinin kendi rezervasyonlarından düşer: kalan = geçerli paketlerin toplamı − bunlara bağlı aktif kayıtlar.
        c.Packages.Any(p => p.ExpiresOn == null || p.ExpiresOn >= DateOnly.FromDateTime(now))
            ? c.Packages.Where(p => p.ExpiresOn == null || p.ExpiresOn >= DateOnly.FromDateTime(now)).Sum(p => p.Sessions)
              - c.Bookings.Count(b => b.PackageId != null && b.Status != BookingStatus.Cancelled
                                      && (b.Package!.ExpiresOn == null || b.Package.ExpiresOn >= DateOnly.FromDateTime(now)))
            : null);

    // ------------------------------------------------------------------ Bildirimler (BİL-01..05)

    public static void MapNotifications(this RouteGroupBuilder t)
    {
        // Kanal durumu ve son bildirimler (giden kutusu / log). İçerik kişisel veri taşıdığı için yalnızca işletme sahibi.
        t.MapGet("/notifications", async (NotificationStatus? status, int? limit, HttpContext http, OpenSlotDbContext db,
            IEnumerable<INotificationChannel> channels, SmsAccounts sms, WhatsApp.WhatsAppService whatsApp) =>
        {
            var query = db.NotificationLogs.AsNoTracking().Where(l => l.TenantId == http.TenantId());
            if (status is { } st) query = query.Where(l => l.Status == st);
            var items = await query.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
                .Take(Math.Clamp(limit ?? 100, 1, 500))
                .Select(l => new NotificationLogView(l.Id, l.BookingId, l.Booking != null ? l.Booking.Code : null, l.Kind.ToString(), l.Channel.ToString(),
                    l.Recipient, l.Subject, l.Body, l.Status.ToString(), l.Attempts, l.LastError, l.CreatedAt, l.SentAt, l.NextAttemptAt))
                .ToListAsync();
            // Tür başına bir satır: yapılandırılmış sağlayıcı (ör. Netgsm) varsa o, yoksa ilk seçenek "kapalı" olarak.
            // SMS satırı işletmeye özeldir: kendi Netgsm hesabı (açık/kapalı) ya da geliştirmede sahte SMS.
            var channelViews = channels.Where(c => c.Kind != NotificationChannelKind.Sms).GroupBy(c => c.Kind).OrderBy(g => g.Key)
                .Select(g => g.FirstOrDefault(c => c.IsConfigured) ?? g.First())
                .Select(c => new NotificationChannelView(c.Kind.ToString(), c.DisplayName, c.IsConfigured)).ToList();
            // WhatsApp satırı yalnızca platformda açıksa görünür (kullanılamayan kanal gösterilmez).
            if (await whatsApp.PlatformEnabledAsync())
                channelViews.Add(new NotificationChannelView("WhatsApp", "OpenSlot numarası", await whatsApp.ActiveForAsync(http.TenantId())));
            var account = await db.TenantSmsAccounts.AsNoTracking().Where(a => a.TenantId == http.TenantId())
                .Select(a => new { a.Header, a.Enabled }).FirstOrDefaultAsync();
            channelViews.Add(account is not null
                ? new NotificationChannelView("Sms", account.Enabled ? $"Netgsm ({account.Header})" : $"Netgsm ({account.Header}) · kapalı", account.Enabled)
                : sms.LogProviderEnabled ? new NotificationChannelView("Sms", "Sahte SMS (uygulama logu)", true)
                : new NotificationChannelView("Sms", "Netgsm hesabı bağlı değil", false));
            channelViews = channelViews.OrderBy(v => Enum.Parse<NotificationChannelKind>(v.Kind)).ToList();
            return Results.Ok(new NotificationsView(channelViews, items));
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        // BİL-04: bildirim şablonları. Her tür × kanal için işletmenin metni (yoksa varsayılan).
        t.MapGet("/notification-templates", async (HttpContext http, OpenSlotDbContext db) =>
        {
            var custom = await db.NotificationTemplates.AsNoTracking().Where(x => x.TenantId == http.TenantId())
                .ToDictionaryAsync(x => (x.Kind, x.Channel));
            // WhatsApp metinleri sabittir; Ayarlar'daki WhatsApp kartında gösterilir.
            // SMS her zaman listelenir: işletme Netgsm hesabını sonradan bağlayabilir.
            var kinds = Enum.GetValues<NotificationChannelKind>().Where(c => c != NotificationChannelKind.WhatsApp).ToList();
            var items = Enum.GetValues<NotificationKind>().SelectMany(kind => kinds.Select(channel =>
            {
                var def = NotificationTemplates.Default(kind, channel);
                custom.TryGetValue((kind, channel), out var c);
                return new NotificationTemplateView(kind.ToString(), channel.ToString(), c?.Subject ?? def.Subject, c?.Body ?? def.Body,
                    c is not null, def.Subject, def.Body, c?.UpdatedAt,
                    channel == NotificationChannelKind.Email ? NotificationTemplates.MaxEmailBodyLength : NotificationTemplates.MaxSmsBodyLength);
            })).ToList();
            return Results.Ok(new NotificationTemplatesView(
                NotificationTemplates.Placeholders.Select(p => new PlaceholderView(p.Key, p.Description)).ToList(), items));
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        t.MapPut("/notification-templates/{kind}/{channel}", async (string kind, string channel, NotificationTemplateDto dto,
            HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            if (!TryParseTemplateKey(kind, channel, out var k, out var ch))
                return Results.NotFound(new { error = "Şablon bulunamadı." });
            if (NotificationTemplates.Validate(ch, dto.Subject, dto.Body) is { } error)
                return Results.BadRequest(new { error });
            var tid = http.TenantId();
            var row = await db.NotificationTemplates.FirstOrDefaultAsync(x => x.TenantId == tid && x.Kind == k && x.Channel == ch);
            if (row is null) db.NotificationTemplates.Add(row = new NotificationTemplateOverride { TenantId = tid, Kind = k, Channel = ch });
            row.Subject = ch == NotificationChannelKind.Email ? dto.Subject!.Trim() : null;
            row.Body = dto.Body!.Trim().Replace("\r\n", "\n");
            row.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        // Varsayılana dön.
        t.MapDelete("/notification-templates/{kind}/{channel}", async (string kind, string channel, HttpContext http, OpenSlotDbContext db) =>
        {
            if (!TryParseTemplateKey(kind, channel, out var k, out var ch))
                return Results.NotFound(new { error = "Şablon bulunamadı." });
            await db.NotificationTemplates.Where(x => x.TenantId == http.TenantId() && x.Kind == k && x.Channel == ch).ExecuteDeleteAsync();
            return Results.NoContent();
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        // Kaydetmeden önce örnek verilerle önizleme. E-postada tasarımlı hâlin adresi de döner (previewUrl).
        t.MapPost("/notification-templates/preview", async (NotificationTemplatePreviewDto dto, HttpContext http, OpenSlotDbContext db,
            EmailPreviews previews) =>
        {
            if (await RenderSampleAsync(dto, http, db) is not { } r) return Results.NotFound(new { error = "Şablon bulunamadı." });
            if (r.Error is { } error) return Results.BadRequest(new { error });
            var previewUrl = r.Channel == NotificationChannelKind.Email
                ? EmailPreviews.Url(previews.Store(EmailHtml.Render(r.Brand, r.Subject, r.Body)))
                : null;
            return Results.Ok(new { subject = r.Subject, body = r.Body, length = r.Body.Length, previewUrl });
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        // Deneme: örnek verilerle doldurulmuş e-posta, oturumdaki kullanıcının kendi adresine gider.
        t.MapPost("/notification-templates/test", async (NotificationTemplatePreviewDto dto, HttpContext http, OpenSlotDbContext db,
            SignupMailer mailer) =>
        {
            if (await RenderSampleAsync(dto, http, db) is not { } r) return Results.NotFound(new { error = "Şablon bulunamadı." });
            if (r.Error is { } error) return Results.BadRequest(new { error });
            if (r.Channel != NotificationChannelKind.Email) return Results.BadRequest(new { error = "Deneme yalnızca e-posta şablonlarında gönderilebilir." });
            if (!mailer.IsAvailable) return Results.BadRequest(new { error = "E-posta gönderimi ayarlı değil." });
            var me = await db.Users.AsNoTracking().Where(u => u.Id == http.UserId()).Select(u => u.Email).FirstAsync();
            try { await mailer.SendAsync(new OutgoingMessage(me, $"[Deneme] {r.Subject}", r.Body, r.Brand), http.RequestAborted); }
            catch (Exception ex)
            {
                return Results.Json(new { error = $"E-posta gönderilemedi: {ex.GetBaseException().Message}" }, statusCode: StatusCodes.Status502BadGateway);
            }
            return Results.Accepted(value: new { email = me, delivered = mailer.HasSmtp });
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner).RequireRateLimiting(RateLimits.TestEmail);

        // BİL-05: başarısız bildirimi elle yeniden kuyruğa al.
        t.MapPost("/notifications/{id:int}/retry", async (int id, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var affected = await db.NotificationLogs
                .Where(l => l.TenantId == http.TenantId() && l.Id == id && l.Status == NotificationStatus.Failed && l.Recipient != "(silindi)")
                // Yerine SMS gönderilmiş WhatsApp mesajı yeniden denenmez (müşteri aynı mesajı iki kez almasın).
                .Where(l => l.Channel != NotificationChannelKind.WhatsApp || !db.NotificationLogs.Any(x => x.BookingId == l.BookingId
                    && x.Kind == l.Kind && x.Channel == NotificationChannelKind.Sms && x.CreatedAt >= l.CreatedAt))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Status, NotificationStatus.Pending)
                    .SetProperty(l => l.Attempts, 0)
                    .SetProperty(l => l.NextAttemptAt, now));
            return affected == 1 ? Results.NoContent() : Results.NotFound(new { error = "Yeniden denenecek başarısız bildirim bulunamadı." });
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);
    }
}
