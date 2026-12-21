using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Api.Api;

/// <summary>REZ-11: dolu günler için bekleme listesi.</summary>
public static class WaitlistEndpoints
{
    public static void MapWaitlist(this RouteGroupBuilder t)
    {
        // Widget: ayın dolu günleri (çalışılan ama boş saati kalmamış). Bu günlere bekleme listesi açılabilir.
        t.MapGet("/services/{serviceId:int}/full-days", async (int serviceId, DateOnly from, DateOnly to, HttpContext http, BookingEngine engine) =>
        {
            if (to < from || to.DayNumber - from.DayNumber > 61)
                return Results.BadRequest(new { error = "Aralık 1-62 gün olmalı." });
            var days = await engine.GetFullDaysAsync(http.TenantId(), serviceId, from, to);
            return days is null ? Results.NotFound(new { error = "Hizmet bulunamadı." }) : Results.Ok(days);
        }).WithTags("Bekleme listesi").RequireRateLimiting(RateLimits.PublicRead);

        // Widget (girişsiz): dolu güne bekleme kaydı. KVKK onayı zorunlu; aynı kişi aynı güne bir kez yazılır.
        t.MapPost("/waitlist", async (JoinWaitlistDto dto, HttpContext http, OpenSlotDbContext db, BookingEngine engine,
            IEnumerable<INotificationChannel> channels, SmsAccounts sms) =>
        {
            var tid = http.TenantId();
            var tenant = await db.Tenants.AsNoTracking().Where(x => x.Id == tid)
                .Select(x => new { x.PrivacyNoticeVersion, x.NotificationsEnabled, x.SuspendedAt }).FirstAsync();
            if (tenant.SuspendedAt is not null)
                return Results.Conflict(new { error = BookingEngine.SuspendedMessage });
            if (!tenant.NotificationsEnabled
                || !(channels.Any(c => c.IsConfigured && c.Kind != NotificationChannelKind.Sms) || await sms.SmsAvailableAsync(tid)))
                return Results.Conflict(new { error = "Bu işletme bekleme listesi kullanmıyor.", code = "waitlist_unavailable" });
            if (Validation.ValidateCustomer(dto.CustomerName, dto.CustomerPhone, null, dto.CustomerEmail) is { } invalid)
                return Results.BadRequest(new { error = invalid });
            if (dto.ConsentVersion != tenant.PrivacyNoticeVersion)
                return Results.BadRequest(new
                {
                    error = "Bekleme listesi için aydınlatma metnini okuyup onaylamanız gerekiyor.",
                    code = "consent_required",
                    privacyNoticeVersion = tenant.PrivacyNoticeVersion
                });
            var key = BookingEngine.PhoneKey(dto.CustomerPhone);
            if (await db.Customers.AnyAsync(c => c.TenantId == tid && c.PhoneKey == key && c.BlockedAt != null))
                return Results.Json(new
                {
                    error = "Bu telefon numarasıyla çevrimiçi rezervasyon yapılamıyor. Lütfen işletmeyle iletişime geçin.",
                    code = "customer_blocked"
                }, statusCode: StatusCodes.Status403Forbidden);
            if (!await db.Services.AnyAsync(s => s.Id == dto.ServiceId && s.TenantId == tid && s.IsActive))
                return Results.NotFound(new { error = "Hizmet bulunamadı." });

            var full = await engine.GetFullDaysAsync(tid, dto.ServiceId, dto.Date, dto.Date);
            if (full is not [_])
            {
                var open = await engine.GetAvailabilityAsync(tid, dto.ServiceId, dto.Date);
                return open is { Count: > 0 }
                    ? Results.Conflict(new { error = "Bu gün için boş saat var; doğrudan rezervasyon yapabilirsiniz.", code = "has_slots" })
                    : Results.BadRequest(new { error = "Bu gün için bekleme listesi açılamaz (kapalı gün veya rezervasyon aralığı dışında)." });
            }

            var existing = await db.WaitlistEntries.FirstOrDefaultAsync(w => w.TenantId == tid && w.ServiceId == dto.ServiceId
                                                                             && w.Date == dto.Date && w.PhoneKey == key);
            var ip = http.Connection.RemoteIpAddress;
            if (ip is { IsIPv4MappedToIPv6: true }) ip = ip.MapToIPv4();
            var email = Validation.Clean(dto.CustomerEmail) is { } e ? Validation.NormalizeEmail(e) : null;
            if (existing is null)
                db.WaitlistEntries.Add(existing = new WaitlistEntry { TenantId = tid, ServiceId = dto.ServiceId, Date = dto.Date, PhoneKey = key });
            // Yeniden yazılan kişi (daha önce bildirilmiş olsa da) tekrar bekleyenlere katılır.
            existing.CustomerName = dto.CustomerName.Trim();
            existing.CustomerPhone = dto.CustomerPhone.Trim();
            existing.CustomerEmail = email;
            existing.ConsentVersion = tenant.PrivacyNoticeVersion;
            existing.IpAddress = ip?.ToString();
            existing.Status = WaitlistStatus.Waiting;
            existing.NotifiedAt = null;
            existing.HoldStart = existing.HoldEnd = existing.HoldUntil = null;
            existing.HoldResources = existing.HoldToken = null;
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Aynı kişi aynı anda iki kez gönderdi: ikinci kayıt benzersiz index'e takılır, ilki geçerli.
                return Results.Ok(new { joined = true });
            }
            var ahead = await db.WaitlistEntries.CountAsync(w => w.TenantId == tid && w.ServiceId == dto.ServiceId && w.Date == dto.Date
                                                                 && w.Status == WaitlistStatus.Waiting && w.Id != existing.Id);
            return Results.Ok(new { joined = true, waiting = ahead + 1 });
        }).WithTags("Bekleme listesi").RequireRateLimiting(RateLimits.PublicWrite);

        // Panel: bekleme listesi (varsayılan: bugünden itibaren).
        t.MapGet("/waitlist", async (DateOnly? from, bool? includeClosed, HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            var start = from ?? DateOnly.FromDateTime(http.TenantNow());
            var q = db.WaitlistEntries.AsNoTracking().Where(w => w.TenantId == tid && w.Date >= start);
            if (includeClosed != true) q = q.Where(w => w.Status != WaitlistStatus.Booked);
            return await q.OrderBy(w => w.Date).ThenBy(w => w.CreatedAt).Take(500)
                .Select(w => new WaitlistView(w.Id, w.ServiceId, w.Service!.Name, w.Date, w.CustomerName, w.CustomerPhone,
                    w.CustomerEmail, w.Status.ToString(), w.CreatedAt, w.NotifiedAt,
                    w.Status == WaitlistStatus.Offered ? w.HoldStart : null,
                    w.Status == WaitlistStatus.Offered ? w.HoldUntil : null))
                .ToListAsync();
        }).WithTags("Bekleme listesi").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        t.MapDelete("/waitlist/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var affected = await db.WaitlistEntries.Where(w => w.Id == id && w.TenantId == http.TenantId()).ExecuteDeleteAsync();
            if (affected != 1) return Results.NotFound(new { error = "Kayıt bulunamadı." });
            await http.NotifyWaitlistAsync(); // kaldırılan kayıt bir saati tutuyorduysa sıradakine geçer
            return Results.NoContent();
        }).WithTags("Bekleme listesi").RequireTenantRole(UserRole.Owner, UserRole.Staff);
    }

    /// <summary>
    /// REZ-13: sıradaki kişiye giden onay bağlantısının arka ucu (girişsiz). Anahtar adresin # kısmındadır; sayfa
    /// (bekleme.html) bunu okuyup buraya gönderir. Onaylanınca ayrılan saat normal rezervasyona dönüşür.
    /// </summary>
    public static void MapWaitlistHolds(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/waitlist-holds").WithTags("Bekleme listesi");

        g.MapGet("/{token}", async (string token, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var h = await FindHoldAsync(db, token);
            if (h is null) return Results.NotFound(new { error = "Bağlantı geçersiz." });
            var zone = TenantTime.Find(h.TimeZone) ?? TimeZoneInfo.Utc;
            return Results.Ok(new
            {
                tenant = h.TenantName, h.PrimaryColor, service = h.ServiceName, start = h.Entry.HoldStart, end = h.Entry.HoldEnd,
                holdUntil = h.Entry.HoldUntil is { } u ? TimeZoneInfo.ConvertTimeFromUtc(u, zone) : (DateTime?)null,
                firstName = h.Entry.CustomerName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "",
                status = HoldState(h.Entry, clock.GetUtcNow().UtcDateTime)
            });
        }).RequireRateLimiting(RateLimits.PublicRead);

        g.MapPost("/{token}", async (string token, OpenSlotDbContext db, BookingEngine engine, TimeProvider clock) =>
        {
            var h = await FindHoldAsync(db, token);
            if (h is null) return Results.NotFound(new { error = "Bağlantı geçersiz." });
            var state = HoldState(h.Entry, clock.GetUtcNow().UtcDateTime);
            if (state == "booked") return Results.Conflict(new { error = "Bu randevuyu zaten aldınız.", code = "already_booked" });
            if (state != "active")
                return Results.Json(new { error = "Ayrılan saatin onay süresi doldu; yer sıradaki kişiye verildi.", code = "expired" },
                    statusCode: StatusCodes.Status410Gone);
            var e = h.Entry;
            if (await db.Customers.AnyAsync(c => c.TenantId == e.TenantId && c.PhoneKey == e.PhoneKey && c.BlockedAt != null))
                return Results.Json(new { error = "Bu telefon numarasıyla çevrimiçi rezervasyon yapılamıyor. Lütfen işletmeyle iletişime geçin.",
                    code = "customer_blocked" }, statusCode: StatusCodes.Status403Forbidden);

            var request = new BookingRequest(e.ServiceId, e.HoldStart!.Value, e.CustomerName, e.CustomerPhone,
                PreferredResourceIds: BookingEngine.ParseHoldResources(e.HoldResources).Select(r => r.ResourceId).ToList(),
                ConsentVersion: e.ConsentVersion, CustomerEmail: e.CustomerEmail);
            var result = await engine.CreateAsync(e.TenantId, request, new ConsentInfo(e.ConsentVersion, e.IpAddress));
            if (!result.Success)
                return Results.Conflict(new { error = result.Message, code = result.Error.ToString() });
            var b = result.Booking!;
            return Results.Ok(new { code = b.Code, start = b.Start, end = b.End, pending = b.Status == BookingStatus.Pending });
        }).RequireRateLimiting(RateLimits.PublicWrite);
    }

    private static string HoldState(WaitlistEntry e, DateTime nowUtc) => e.Status switch
    {
        WaitlistStatus.Booked => "booked",
        WaitlistStatus.Offered when e.HoldUntil > nowUtc => "active",
        _ => "expired"
    };

    private record HoldInfo(WaitlistEntry Entry, string TenantName, string PrimaryColor, string? TimeZone, string ServiceName);

    private static async Task<HoldInfo?> FindHoldAsync(OpenSlotDbContext db, string token)
    {
        if (!Signup.SignupTokens.LooksValidLink(token)) return null;
        return await db.WaitlistEntries.AsNoTracking()
            .Where(w => w.HoldToken == token)
            .Join(db.Tenants, w => w.TenantId, t => t.Id, (w, t) => new HoldInfo(w, t.Name, t.PrimaryColor, t.TimeZone, w.Service!.Name))
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Yer açabilecek bir işlemden (iptal, ret, saat değişikliği, kapalı dönemin silinmesi, özel saat) sonra bekleyenleri
    /// kontrol eder. Asıl işlem çoktan kaydedildiği için hata yalnızca loglanır; arka plan görevi sonra tekrar dener.
    /// </summary>
    public static async Task NotifyWaitlistAsync(this HttpContext http)
    {
        try
        {
            await http.RequestServices.GetRequiredService<WaitlistNotifier>().CheckTenantAsync(http.TenantId(), http.RequestAborted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            http.RequestServices.GetRequiredService<ILogger<WaitlistNotifier>>().LogWarning(ex, "Bekleme listesi kontrolü başarısız");
        }
    }
}
