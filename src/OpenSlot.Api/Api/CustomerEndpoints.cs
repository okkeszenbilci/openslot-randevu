using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Api.Api;

public static class CustomerEndpoints
{
    public const string AnonymousName = "Anonim müşteri";

    // ------------------------------------------------------------------ Müşteri kartı (MÜŞ-01/02, KVK-03)

    public static void MapCustomers(this RouteGroupBuilder t)
    {
        // Liste: ad, telefon (biçimden bağımsız) veya e-postaya göre arama; sayfalı.
        t.MapGet("/customers", async (string? q, string? sort, int? page, int? pageSize, HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            var now = http.TenantNow();
            var query = db.Customers.AsNoTracking().Where(c => c.TenantId == tid);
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
            var dates = await one.Select(c => new { c.CreatedAt, c.AnonymizedAt }).FirstAsync();

            var bookings = await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tid && b.CustomerId == id)
                .OrderByDescending(b => b.Start).Take(500)
                .Select(b => new BookingView(b.Id, b.ServiceId, b.Service!.Name, b.Start, b.End, b.CustomerName,
                    b.CustomerPhone, b.Note, b.Status.ToString(),
                    b.Resources.Select(r => new BookingResourceView(r.ResourceId, r.Resource!.Name, r.Quantity)).ToList(),
                    b.CreatedAt, b.Code, b.CustomerId, b.CustomerEmail))
                .ToListAsync();
            var consents = await db.Consents.CountAsync(c => c.TenantId == tid && c.Booking!.CustomerId == id);
            return Results.Ok(new CustomerCardView(summary, dates.CreatedAt, dates.AnonymizedAt, consents, bookings));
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

        // KVK-03: müşteri talebiyle kişisel verileri anonimleştir. Rezervasyonlar ve durumları (istatistik) korunur;
        // ad, telefon, e-posta, notlar, bildirim içerikleri ve rıza kayıtlarındaki IP silinir. Geri alınamaz.
        t.MapPost("/customers/{id:int}/anonymize", async (int id, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var tid = http.TenantId();
            var now = http.TenantNow();
            var customer = await db.Customers.FirstOrDefaultAsync(c => c.TenantId == tid && c.Id == id);
            if (customer is null) return Results.NotFound(new { error = "Müşteri bulunamadı." });
            if (customer.AnonymizedAt is not null) return Results.NoContent();
            if (await db.Bookings.AnyAsync(b => b.CustomerId == id && b.Status == BookingStatus.Confirmed && b.End > now))
                return Results.Conflict(new { error = "Müşterinin ileri tarihli onaylı rezervasyonu var. Önce bunları iptal edin." });

            await using var tx = await db.Database.BeginTransactionAsync();
            customer.Name = AnonymousName;
            customer.Phone = "";
            customer.Email = null;
            customer.PhoneKey = $"anon-{customer.Id}";
            customer.AnonymizedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync();

            var bookingIds = db.Bookings.Where(b => b.TenantId == tid && b.CustomerId == id).Select(b => b.Id);
            await db.Bookings.Where(b => b.TenantId == tid && b.CustomerId == id).ExecuteUpdateAsync(s => s
                .SetProperty(b => b.CustomerName, AnonymousName)
                .SetProperty(b => b.CustomerPhone, "")
                .SetProperty(b => b.CustomerEmail, (string?)null)
                .SetProperty(b => b.Note, (string?)null));
            await db.NotificationLogs.Where(l => bookingIds.Contains(l.BookingId)).ExecuteUpdateAsync(s => s
                .SetProperty(l => l.Recipient, "(silindi)")
                .SetProperty(l => l.Subject, (string?)null)
                .SetProperty(l => l.Body, "(KVKK talebiyle anonimleştirildi)")
                .SetProperty(l => l.Status, l => l.Status == NotificationStatus.Pending ? NotificationStatus.Failed : l.Status)
                .SetProperty(l => l.LastError, l => l.Status == NotificationStatus.Pending ? "Müşteri verisi anonimleştirildi." : l.LastError));
            await db.Consents.Where(c => bookingIds.Contains(c.BookingId)).ExecuteUpdateAsync(s => s
                .SetProperty(c => c.IpAddress, (string?)null));
            await tx.CommitAsync();
            return Results.NoContent();
        }).WithTags("Müşteriler").RequireTenantRole(UserRole.Owner);
    }

    /// <summary>Kart özeti: sayılar rezervasyonlardan hesaplanır (MÜŞ-02).</summary>
    private static Expression<Func<Customer, CustomerListItem>> Summary(DateTime now) => c => new CustomerListItem(
        c.Id, c.Name, c.Phone, c.Email,
        c.Bookings.Count(),
        c.Bookings.Count(b => b.Status == BookingStatus.Completed),
        c.Bookings.Count(b => b.Status == BookingStatus.NoShow),
        c.Bookings.Count(b => b.Status == BookingStatus.Cancelled),
        c.Bookings.Count(b => b.Status == BookingStatus.Confirmed && b.Start >= now),
        c.Bookings.Where(b => b.Status == BookingStatus.Completed).Max(b => (DateTime?)b.Start),
        c.Bookings.Where(b => b.Status == BookingStatus.Confirmed && b.Start >= now).Min(b => (DateTime?)b.Start),
        c.AnonymizedAt != null);

    // ------------------------------------------------------------------ Bildirimler (BİL-01..05)

    public static void MapNotifications(this RouteGroupBuilder t)
    {
        // Kanal durumu ve son bildirimler (giden kutusu / log). İçerik kişisel veri taşıdığı için yalnızca işletme sahibi.
        t.MapGet("/notifications", async (NotificationStatus? status, int? limit, HttpContext http, OpenSlotDbContext db,
            IEnumerable<INotificationChannel> channels) =>
        {
            var query = db.NotificationLogs.AsNoTracking().Where(l => l.TenantId == http.TenantId());
            if (status is { } st) query = query.Where(l => l.Status == st);
            var items = await query.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
                .Take(Math.Clamp(limit ?? 100, 1, 500))
                .Select(l => new NotificationLogView(l.Id, l.BookingId, l.Booking!.Code, l.Kind.ToString(), l.Channel.ToString(),
                    l.Recipient, l.Subject, l.Body, l.Status.ToString(), l.Attempts, l.LastError, l.CreatedAt, l.SentAt, l.NextAttemptAt))
                .ToListAsync();
            var channelViews = channels.Select(c => new NotificationChannelView(c.Kind.ToString(), c.DisplayName, c.IsConfigured)).ToList();
            return Results.Ok(new NotificationsView(channelViews, items));
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);

        // BİL-05: başarısız bildirimi elle yeniden kuyruğa al.
        t.MapPost("/notifications/{id:int}/retry", async (int id, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var affected = await db.NotificationLogs
                .Where(l => l.TenantId == http.TenantId() && l.Id == id && l.Status == NotificationStatus.Failed && l.Recipient != "(silindi)")
                .ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Status, NotificationStatus.Pending)
                    .SetProperty(l => l.Attempts, 0)
                    .SetProperty(l => l.NextAttemptAt, now));
            return affected == 1 ? Results.NoContent() : Results.NotFound(new { error = "Yeniden denenecek başarısız bildirim bulunamadı." });
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner);
    }
}
