using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Plans;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Api;

/// <summary>
/// Müşteri ilişkisini sürdüren özellikler: tekrarlayan randevu (REZ-12), seans paketi (PKT-01),
/// kaynak takvimi iCal akışı (TAK-01) ve randevu sonrası değerlendirme (DEĞ-01).
/// </summary>
public static class CareEndpoints
{
    public const int MaxSeriesCount = 52;
    public const int MaxPackageSessions = 500;
    /// <summary>Değerlendirme bağlantısı randevunun bitişinden bu kadar gün sonra kapanır.</summary>
    public const int ReviewWindowDays = 30;

    public static string ReviewLink(string baseUrl, string token) => $"{baseUrl.TrimEnd('/')}/d#{token}";
    public static string CalendarLink(string baseUrl, string token) => $"{baseUrl.TrimEnd('/')}/ical/{token}.ics";

    /// <summary>Gizli adresin tamamı gösterilmez: alan adı ve son birkaç karakter yeterli.</summary>
    private static object ExternalView(string? url, DateTime? syncedAt, string? error, int busy) => new
    {
        connected = url is not null,
        url = url is null ? null : MaskUrl(url),
        syncedAt, error, busy
    };

    public static string MaskUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) ? $"{u.Scheme}://{u.Host}/…{(url.Length > 6 ? url[^6..] : "")}" : "…";

    // ------------------------------------------------------------------ İşletmeye ait uç noktalar (/api/t/{slug})

    public static void MapCare(this RouteGroupBuilder t)
    {
        // REZ-12: aynı saatte haftalık (ya da N günde bir) seri. Dolu haftalar atlanır ve listelenir.
        t.MapPost("/bookings/series", async (CreateSeriesDto dto, HttpContext http, BookingEngine engine) =>
        {
            if (dto.IntervalDays is < 1 or > 28)
                return Results.BadRequest(new { error = "Tekrar aralığı 1–28 gün olmalı." });
            if (dto.Count is < 2 or > MaxSeriesCount)
                return Results.BadRequest(new { error = $"Tekrar sayısı 2–{MaxSeriesCount} olmalı." });

            var req = new BookingRequest(dto.ServiceId, dto.Start, dto.CustomerName, dto.CustomerPhone, dto.Note,
                dto.PreferredResourceIds, null, dto.CustomerEmail, dto.WhatsAppConsent);
            var r = await engine.CreateSeriesAsync(http.TenantId(), req, dto.IntervalDays, dto.Count);
            if (r.Failure is { } f)
                return f.Error switch
                {
                    BookingError.ServiceNotFound => Results.NotFound(new { error = f.Message }),
                    BookingError.TenantSuspended => Results.Json(new { error = f.Message, code = "tenant_suspended" }, statusCode: StatusCodes.Status403Forbidden),
                    _ => Results.BadRequest(new { error = f.Message })
                };
            var body = new
            {
                r.SeriesId,
                Created = r.Created.Select(b => new { b.Id, b.Code, b.Start, b.End, Status = b.Status.ToString(), b.PackageId }),
                Skipped = r.Skipped.Select(s => new { s.Start, s.Reason })
            };
            return r.Created.Count == 0
                ? Results.Conflict(new { error = "Serinin hiçbir tarihi alınamadı.", code = "series_empty", body.Skipped })
                : Results.Created($"bookings?series={r.SeriesId}", body);
        }).WithTags("Rezervasyon").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.BookingsWrite);

        // REZ-12: serinin henüz başlamamış randevularını iptal et (geçmiştekiler olduğu gibi kalır).
        t.MapPost("/bookings/series/{seriesId:guid}/cancel", async (Guid seriesId, HttpContext http, OpenSlotDbContext db, BookingEngine engine) =>
        {
            var tid = http.TenantId();
            var now = http.TenantNow();
            var ids = await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tid && b.SeriesId == seriesId && b.Start > now
                            && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending))
                .OrderBy(b => b.Start).Select(b => b.Id).ToListAsync();
            if (ids.Count == 0 && !await db.Bookings.AnyAsync(b => b.TenantId == tid && b.SeriesId == seriesId))
                return Results.NotFound(new { error = "Seri bulunamadı." });
            var cancelled = 0;
            foreach (var id in ids)
            {
                db.ChangeTracker.Clear();
                if (await engine.CancelAsync(tid, id)) cancelled++;
            }
            return Results.Ok(new { cancelled });
        }).WithTags("Rezervasyon").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.BookingsWrite);

        // PKT-01: müşterinin paketleri (kullanılan / kalan hak).
        t.MapGet("/customers/{id:int}/packages", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            if (!await db.Customers.AnyAsync(c => c.TenantId == tid && c.Id == id))
                return Results.NotFound(new { error = "Müşteri bulunamadı." });
            return Results.Ok(await PackagesAsync(db, tid, id, DateOnly.FromDateTime(http.TenantNow())));
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner, UserRole.Staff).AllowApiKey(ApiScopes.CustomersRead);

        t.MapPost("/customers/{id:int}/packages", async (int id, CreatePackageDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            var name = dto.Name?.Trim() ?? "";
            if (name.Length is < 1 or > 200) return Results.BadRequest(new { error = "Paket adı 1–200 karakter olmalı." });
            if (dto.Sessions is < 1 or > MaxPackageSessions)
                return Results.BadRequest(new { error = $"Seans sayısı 1–{MaxPackageSessions} olmalı." });
            var note = Validation.Clean(dto.Note);
            if (note is { Length: > 500 }) return Results.BadRequest(new { error = "Not en fazla 500 karakter olabilir." });
            var today = DateOnly.FromDateTime(http.TenantNow());
            if (dto.ExpiresOn is { } exp && exp < today) return Results.BadRequest(new { error = "Son kullanma tarihi geçmiş olamaz." });
            if (Validation.ValidatePrice(dto.Price) is { } priceError) return Results.BadRequest(new { error = priceError });

            var customer = await db.Customers.AsNoTracking().Where(c => c.TenantId == tid && c.Id == id)
                .Select(c => new { c.AnonymizedAt }).FirstOrDefaultAsync();
            if (customer is null) return Results.NotFound(new { error = "Müşteri bulunamadı." });
            if (customer.AnonymizedAt is not null) return Results.Conflict(new { error = "Anonimleştirilmiş müşteriye paket tanımlanamaz." });
            if (dto.ServiceId is { } sid && !await db.Services.AnyAsync(s => s.TenantId == tid && s.Id == sid))
                return Results.BadRequest(new { error = "Hizmet bulunamadı." });

            var package = new CustomerPackage
            {
                TenantId = tid, CustomerId = id, ServiceId = dto.ServiceId, Name = name, Sessions = dto.Sessions,
                ExpiresOn = dto.ExpiresOn, Note = note, Price = dto.Price
            };
            db.CustomerPackages.Add(package);
            await db.SaveChangesAsync();
            var view = (await PackagesAsync(db, tid, id, today)).First(p => p.Id == package.Id);
            return Results.Created($"customers/{id}/packages/{package.Id}", view);
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner, UserRole.Staff).RequirePro("Yeni seans paketi tanımlama");

        // Kullanılmış paket silinmez (geçmiş rezervasyonlar ona bağlı); yalnızca hiç kullanılmamış ya da tümü iptal edilmişse.
        t.MapDelete("/customers/{id:int}/packages/{packageId:int}", async (int id, int packageId, HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            var package = await db.CustomerPackages.FirstOrDefaultAsync(p => p.TenantId == tid && p.CustomerId == id && p.Id == packageId);
            if (package is null) return Results.NotFound(new { error = "Paket bulunamadı." });
            if (await db.Bookings.AnyAsync(b => b.PackageId == packageId && b.Status != BookingStatus.Cancelled))
                return Results.Conflict(new { error = "Bu paketten seans kullanılmış; silinemez.", code = "package_used" });
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Bookings.Where(b => b.PackageId == packageId).ExecuteUpdateAsync(s => s.SetProperty(b => b.PackageId, (int?)null));
            db.CustomerPackages.Remove(package);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.NoContent();
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // TAK-01: kaynağın (personel, oda, saha) abone olunabilir takvim bağlantısı. Yeniden üretmek eskisini geçersiz kılar.
        t.MapPost("/resources/{id:int}/calendar-feed", async (int id, HttpContext http, OpenSlotDbContext db, IOptions<SignupOptions> options) =>
        {
            if (!TryBaseUrl(options, out var baseUrl))
                return Results.Conflict(new { error = "Sunucunun dış adresi (Signup:PublicBaseUrl) ayarlanmamış.", code = "no_public_url" });
            var resource = await db.Resources.FirstOrDefaultAsync(r => r.TenantId == http.TenantId() && r.Id == id);
            if (resource is null) return Results.NotFound(new { error = "Kaynak bulunamadı." });
            resource.CalendarToken = SignupTokens.NewToken();
            await db.SaveChangesAsync();
            return Results.Ok(FeedView(baseUrl, resource.CalendarToken));
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        t.MapGet("/resources/{id:int}/calendar-feed", async (int id, HttpContext http, OpenSlotDbContext db, IOptions<SignupOptions> options) =>
        {
            var token = await db.Resources.AsNoTracking().Where(r => r.TenantId == http.TenantId() && r.Id == id)
                .Select(r => new { r.CalendarToken }).FirstOrDefaultAsync();
            if (token is null) return Results.NotFound(new { error = "Kaynak bulunamadı." });
            if (token.CalendarToken is null || !TryBaseUrl(options, out var baseUrl)) return Results.Ok(new { enabled = false });
            return Results.Ok(FeedView(baseUrl, token.CalendarToken));
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        t.MapDelete("/resources/{id:int}/calendar-feed", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var n = await db.Resources.Where(r => r.TenantId == http.TenantId() && r.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.CalendarToken, (string?)null));
            return n == 0 ? Results.NotFound(new { error = "Kaynak bulunamadı." }) : Results.NoContent();
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        // TAK-02: iki yönlü takvim. Kişinin dış takvimindeki (Google / Outlook / Apple) meşgul saatler OpenSlot'ta dolu sayılır.
        t.MapGet("/resources/{id:int}/external-calendar", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var r = await db.Resources.AsNoTracking().Where(x => x.TenantId == http.TenantId() && x.Id == id)
                .Select(x => new { x.ExternalCalendarUrl, x.ExternalCalendarSyncedAt, x.ExternalCalendarError }).FirstOrDefaultAsync();
            if (r is null) return Results.NotFound(new { error = "Kaynak bulunamadı." });
            var busy = await db.TimeOffs.CountAsync(x => x.ResourceId == id && x.IsExternal && x.End > http.TenantNow());
            return Results.Ok(ExternalView(r.ExternalCalendarUrl, r.ExternalCalendarSyncedAt, r.ExternalCalendarError, busy));
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        t.MapPut("/resources/{id:int}/external-calendar", async (int id, ExternalCalendarDto dto, HttpContext http, OpenSlotDbContext db,
            Integrations.CalendarSyncService sync, IOptions<Integrations.CalendarSyncOptions> syncOptions) =>
        {
            var (url, error) = Integrations.CalendarSyncService.NormalizeUrl(dto.Url, syncOptions.Value.AllowHttp);
            if (error is not null) return Results.BadRequest(new { error });
            var resource = await db.Resources.FirstOrDefaultAsync(r => r.TenantId == http.TenantId() && r.Id == id);
            if (resource is null) return Results.NotFound(new { error = "Kaynak bulunamadı." });
            resource.ExternalCalendarUrl = url;
            resource.ExternalCalendarError = null;
            await db.SaveChangesAsync();
            var result = await sync.SyncAsync(id);
            return Results.Ok(ExternalView(url, result.SyncedAt, result.Error, result.Busy));
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        t.MapPost("/resources/{id:int}/external-calendar/sync", async (int id, HttpContext http, OpenSlotDbContext db,
            Integrations.CalendarSyncService sync) =>
        {
            var url = await db.Resources.AsNoTracking().Where(r => r.TenantId == http.TenantId() && r.Id == id)
                .Select(r => new { r.ExternalCalendarUrl }).FirstOrDefaultAsync();
            if (url is null) return Results.NotFound(new { error = "Kaynak bulunamadı." });
            if (url.ExternalCalendarUrl is null) return Results.Conflict(new { error = "Dış takvim bağlı değil.", code = "not_connected" });
            var result = await sync.SyncAsync(id);
            await http.NotifyWaitlistAsync(); // kalkan meşguliyetler yer açmış olabilir
            return Results.Ok(ExternalView(url.ExternalCalendarUrl, result.SyncedAt, result.Error, result.Busy));
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        t.MapDelete("/resources/{id:int}/external-calendar", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var n = await db.Resources.Where(r => r.TenantId == http.TenantId() && r.Id == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.ExternalCalendarUrl, (string?)null)
                    .SetProperty(r => r.ExternalCalendarSyncedAt, (DateTime?)null)
                    .SetProperty(r => r.ExternalCalendarError, (string?)null));
            if (n == 0) return Results.NotFound(new { error = "Kaynak bulunamadı." });
            await db.TimeOffs.Where(x => x.ResourceId == id && x.IsExternal).ExecuteDeleteAsync();
            await http.NotifyWaitlistAsync();
            return Results.NoContent();
        }).WithTags("Kaynaklar").RequireTenantRole(UserRole.Owner);

        // DEĞ-01: ortalama puan, 1–5 dağılımı ve son yorumlar.
        t.MapGet("/reviews", async (int? limit, HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            var counts = await db.Reviews.AsNoTracking().Where(r => r.TenantId == tid)
                .GroupBy(r => r.Rating).Select(g => new { Rating = g.Key, Count = g.Count() }).ToListAsync();
            var distribution = new int[5];
            foreach (var c in counts) distribution[c.Rating - 1] = c.Count;
            var total = distribution.Sum();
            double? average = total == 0 ? null : Math.Round(counts.Sum(c => c.Rating * (double)c.Count) / total, 2);
            var items = await db.Reviews.AsNoTracking().Where(r => r.TenantId == tid)
                .OrderByDescending(r => r.CreatedAt).Take(Math.Clamp(limit ?? 50, 1, 200))
                .Select(r => new ReviewItemView(r.Id, r.BookingId, r.Rating, r.Comment, r.Booking!.CustomerName,
                    r.Booking.Service!.Name, r.Booking.Start, r.CreatedAt))
                .ToListAsync();
            return Results.Ok(new ReviewSummaryView(average, total, distribution, items));
        }).WithTags("Değerlendirme").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // DEĞ-01: bildirim kanalı olmayan işletme bağlantıyı kopyalayıp kendisi gönderebilir.
        t.MapPost("/bookings/{id:int}/review-link", async (int id, HttpContext http, OpenSlotDbContext db, IOptions<SignupOptions> options) =>
        {
            if (!TryBaseUrl(options, out var baseUrl))
                return Results.Conflict(new { error = "Sunucunun dış adresi (Signup:PublicBaseUrl) ayarlanmamış.", code = "no_public_url" });
            var booking = await db.Bookings.FirstOrDefaultAsync(b => b.TenantId == http.TenantId() && b.Id == id);
            if (booking is null) return Results.NotFound(new { error = "Rezervasyon bulunamadı." });
            if (booking.Status is BookingStatus.Cancelled or BookingStatus.NoShow)
                return Results.Conflict(new { error = "İptal edilen ya da gelinmeyen randevu değerlendirilemez." });
            booking.ReviewToken ??= SignupTokens.NewShortToken();
            await db.SaveChangesAsync();
            return Results.Ok(new { url = ReviewLink(baseUrl, booking.ReviewToken) });
        }).WithTags("Değerlendirme").RequireTenantRole(UserRole.Owner, UserRole.Staff);
    }

    // ------------------------------------------------------------------ Girişsiz uç noktalar

    public static void MapCarePublic(this IEndpointRouteBuilder app)
    {
        // TAK-01: iCal akışı. Google / Apple / Outlook bu adrese abone olur (birkaç saatte bir yeniler).
        app.MapGet("/ical/{token}.ics", async (string token, OpenSlotDbContext db, TimeProvider clock) =>
        {
            if (!SignupTokens.LooksValid(token)) return Results.NotFound();
            var resource = await db.Resources.AsNoTracking().Where(r => r.CalendarToken == token)
                .Select(r => new { r.Id, r.Name, r.TenantId, Tenant = r.Tenant!.Name, r.Tenant.TimeZone, r.Tenant.SuspendedAt })
                .FirstOrDefaultAsync();
            if (resource is null) return Results.NotFound();

            var nowLocal = TenantTime.LocalNow(clock.GetUtcNow(), resource.TimeZone);
            var from = nowLocal.Date.AddDays(-30);
            var to = nowLocal.Date.AddDays(180);
            var bookings = await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == resource.TenantId && b.Resources.Any(r => r.ResourceId == resource.Id)
                            && b.Start < to && b.End > from && b.Status != BookingStatus.Cancelled)
                .OrderBy(b => b.Start).Take(3000)
                .Select(b => new IcsEvent(b.Id, b.Start, b.End, b.Service!.Name, b.CustomerName, b.CustomerPhone, b.Code, b.Note,
                    b.Status, b.Resources.Where(r => r.ResourceId != resource.Id).Select(r => r.Resource!.Name).ToList(), b.CreatedAt))
                .ToListAsync();
            var zone = TenantTime.Find(resource.TimeZone) ?? TimeZoneInfo.Utc;
            var ics = Ics.Build($"{resource.Name} · {resource.Tenant}", bookings, zone, clock.GetUtcNow().UtcDateTime);
            return Results.Text(ics, "text/calendar", Encoding.UTF8);
        }).WithTags("Takvim").RequireRateLimiting(RateLimits.PublicRead).ExcludeFromDescription();

        var g = app.MapGroup("/api/reviews").WithTags("Değerlendirme");

        g.MapGet("/{token}", async (string token, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var b = await FindReviewableAsync(db, token);
            if (b is null) return Results.NotFound(new { error = "Bağlantı geçersiz." });
            var nowLocal = TenantTime.LocalNow(clock.GetUtcNow(), b.TimeZone);
            return Results.Ok(new
            {
                tenant = b.TenantName, b.PrimaryColor, service = b.ServiceName, b.Start, b.End,
                firstName = b.CustomerName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "",
                reviewed = b.Rating is not null, rating = b.Rating,
                open = b.Rating is null && ReviewOpen(b.End, nowLocal), notYet = b.End > nowLocal
            });
        }).RequireRateLimiting(RateLimits.PublicRead);

        g.MapPost("/{token}", async (string token, SubmitReviewDto dto, OpenSlotDbContext db, TimeProvider clock) =>
        {
            if (dto.Rating is < 1 or > 5) return Results.BadRequest(new { error = "Puan 1 ile 5 arasında olmalı." });
            var comment = Validation.Clean(dto.Comment);
            if (comment is { Length: > 1000 }) return Results.BadRequest(new { error = "Yorum en fazla 1000 karakter olabilir." });
            var b = await FindReviewableAsync(db, token);
            if (b is null) return Results.NotFound(new { error = "Bağlantı geçersiz." });
            if (b.Rating is not null) return Results.Conflict(new { error = "Bu randevu zaten değerlendirildi.", code = "already_reviewed" });
            var nowLocal = TenantTime.LocalNow(clock.GetUtcNow(), b.TimeZone);
            if (b.End > nowLocal) return Results.Conflict(new { error = "Randevu henüz tamamlanmadı.", code = "not_yet" });
            if (!ReviewOpen(b.End, nowLocal)) return Results.Conflict(new { error = "Değerlendirme süresi doldu.", code = "expired" });

            db.Reviews.Add(new Review { TenantId = b.TenantId, BookingId = b.Id, Rating = dto.Rating, Comment = comment });
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Bu randevu zaten değerlendirildi.", code = "already_reviewed" });
            }
            return Results.Created("", new { rating = dto.Rating });
        }).RequireRateLimiting(RateLimits.PublicWrite);
    }

    private static bool ReviewOpen(DateTime end, DateTime nowLocal) => end <= nowLocal && nowLocal <= end.AddDays(ReviewWindowDays);

    private record Reviewable(int Id, int TenantId, string TenantName, string PrimaryColor, string? TimeZone, string ServiceName,
        string CustomerName, DateTime Start, DateTime End, int? Rating);

    private static async Task<Reviewable?> FindReviewableAsync(OpenSlotDbContext db, string token)
    {
        if (!SignupTokens.LooksValidLink(token)) return null;
        return await db.Bookings.AsNoTracking()
            .Where(b => b.ReviewToken == token && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Completed))
            .Join(db.Tenants, b => b.TenantId, t => t.Id, (b, t) => new Reviewable(b.Id, b.TenantId, t.Name, t.PrimaryColor, t.TimeZone,
                b.Service!.Name, b.CustomerName, b.Start, b.End, b.Review != null ? b.Review.Rating : null))
            .FirstOrDefaultAsync();
    }

    private static async Task<List<PackageView>> PackagesAsync(OpenSlotDbContext db, int tenantId, int customerId, DateOnly today)
    {
        var rows = await db.CustomerPackages.AsNoTracking()
            .Where(p => p.TenantId == tenantId && p.CustomerId == customerId)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new
            {
                p.Id, p.Name, p.ServiceId, ServiceName = p.Service != null ? p.Service.Name : null, p.Sessions,
                Used = p.Bookings.Count(b => b.Status != BookingStatus.Cancelled), p.ExpiresOn, p.Note, p.CreatedAt, p.Price
            }).ToListAsync();
        return rows.Select(p =>
        {
            var left = Math.Max(0, p.Sessions - p.Used);
            return new PackageView(p.Id, p.Name, p.ServiceId, p.ServiceName, p.Sessions, p.Used, left, p.ExpiresOn,
                left > 0 && (p.ExpiresOn is null || p.ExpiresOn >= today), p.Note, p.CreatedAt, p.Price);
        }).ToList();
    }

    private static bool TryBaseUrl(IOptions<SignupOptions> options, out string baseUrl)
    {
        baseUrl = options.Value.PublicBaseUrl ?? "";
        return Uri.TryCreate(baseUrl, UriKind.Absolute, out _);
    }

    private static object FeedView(string baseUrl, string token)
    {
        var url = CalendarLink(baseUrl, token);
        var webcal = "webcal://" + url[(url.IndexOf("://", StringComparison.Ordinal) + 3)..];
        return new
        {
            enabled = true, url, webcal,
            google = "https://calendar.google.com/calendar/r?cid=" + Uri.EscapeDataString(webcal)
        };
    }
}

public record IcsEvent(int Id, DateTime Start, DateTime End, string Service, string CustomerName, string CustomerPhone, string Code,
    string? Note, BookingStatus Status, List<string> OtherResources, DateTime CreatedAt);

/// <summary>TAK-01: RFC 5545 iCalendar üretimi. Saatler UTC'ye çevrilir (VTIMEZONE gerekmez). Saf fonksiyon: birim testi kolay.</summary>
public static class Ics
{
    public static string Build(string calendarName, IEnumerable<IcsEvent> events, TimeZoneInfo zone, DateTime utcNow)
    {
        var sb = new StringBuilder();
        void Line(string s) => sb.Append(Fold(s)).Append("\r\n");
        Line("BEGIN:VCALENDAR");
        Line("VERSION:2.0");
        Line("PRODID:-//OpenSlot//Randevu//TR");
        Line("CALSCALE:GREGORIAN");
        Line("METHOD:PUBLISH");
        Line("X-WR-CALNAME:" + Escape(calendarName));
        Line("X-PUBLISHED-TTL:PT1H");
        Line("REFRESH-INTERVAL;VALUE=DURATION:PT1H");
        foreach (var e in events)
        {
            Line("BEGIN:VEVENT");
            Line($"UID:openslot-booking-{e.Id}");
            Line("DTSTAMP:" + Utc(utcNow));
            Line("CREATED:" + Utc(DateTime.SpecifyKind(e.CreatedAt, DateTimeKind.Utc)));
            Line("DTSTART:" + Utc(ToUtc(e.Start, zone)));
            Line("DTEND:" + Utc(ToUtc(e.End, zone)));
            var prefix = e.Status == BookingStatus.Pending ? "[Onay bekliyor] " : e.Status == BookingStatus.NoShow ? "[Gelmedi] " : "";
            Line("SUMMARY:" + Escape($"{prefix}{e.Service} · {e.CustomerName}"));
            var desc = new List<string> { $"Müşteri: {e.CustomerName}" };
            if (!string.IsNullOrWhiteSpace(e.CustomerPhone)) desc.Add($"Telefon: {e.CustomerPhone}");
            desc.Add($"Rezervasyon kodu: {e.Code}");
            if (e.OtherResources.Count > 0) desc.Add($"Diğer kaynaklar: {string.Join(", ", e.OtherResources)}");
            if (!string.IsNullOrWhiteSpace(e.Note)) desc.Add($"Not: {e.Note}");
            Line("DESCRIPTION:" + Escape(string.Join("\n", desc)));
            if (e.OtherResources.Count > 0) Line("LOCATION:" + Escape(string.Join(", ", e.OtherResources)));
            Line("STATUS:" + (e.Status == BookingStatus.Pending ? "TENTATIVE" : "CONFIRMED"));
            Line("TRANSP:OPAQUE");
            Line("END:VEVENT");
        }
        Line("END:VCALENDAR");
        return sb.ToString();
    }

    private static DateTime ToUtc(DateTime local, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone);

    private static string Utc(DateTime utc) => utc.ToString("yyyyMMdd'T'HHmmss'Z'", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>TEXT değerlerinde \ ; , ve satır sonu kaçışlanır.</summary>
    public static string Escape(string s) => s
        .Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,")
        .Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "\\n");

    /// <summary>RFC 5545 3.1: 75 bayttan uzun satırlar katlanır (UTF-8 karakter ortasından bölünmez).</summary>
    public static string Fold(string line)
    {
        if (Encoding.UTF8.GetByteCount(line) <= 75) return line;
        var sb = new StringBuilder();
        var bytes = 0;
        var limit = 75;
        foreach (var rune in line.EnumerateRunes())
        {
            var n = rune.Utf8SequenceLength;
            if (bytes + n > limit)
            {
                sb.Append("\r\n ");
                bytes = 1;
                limit = 75;
            }
            sb.Append(rune.ToString());
            bytes += n;
        }
        return sb.ToString();
    }
}
