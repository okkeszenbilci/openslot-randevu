using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Api;

/// <summary>
/// Masaüstü bildirimleri: panel, müşterinin kendi işlemlerini (<see cref="PanelEvent"/>) "son gördüğümden sonra"
/// diye yoklar. Yalnızca işletme sahibi ve personel; platform yöneticisi işletmeler arasında gezdiği için bildirim almaz.
/// </summary>
public static class PanelEvents
{
    /// <summary>Olaylar bu kadar gün saklanır.</summary>
    public const int RetentionDays = 7;
    /// <summary>Yanıta yalnızca bu kadar saat içindeki olaylar girer (uzun aradan sonra eski olaylar bildirilmez).</summary>
    public const int RecentHours = 24;
    public const int MaxItems = 50;

    public static void MapPanelEvents(this RouteGroupBuilder t)
    {
        // after yoksa yalnızca başlangıç noktası (lastId) döner; panel ilk açılışta geçmişi bildirmez.
        t.MapGet("/events", async (long? after, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            if (http.User.FindFirst(Claims.Role)?.Value == nameof(UserRole.PlatformAdmin))
                return Results.Json(new { error = "Masaüstü bildirimleri yalnızca işletme kullanıcıları içindir." }, statusCode: StatusCodes.Status403Forbidden);

            var tenantId = http.TenantId();
            var events = db.PanelEvents.AsNoTracking().Where(e => e.TenantId == tenantId);
            if (after is not { } from)
                return Results.Ok(new { lastId = await events.MaxAsync(e => (long?)e.Id) ?? 0 });

            var since = clock.GetUtcNow().UtcDateTime.AddHours(-RecentHours);
            var rows = await events
                .Where(e => e.Id > from && e.CreatedAt >= since)
                .OrderBy(e => e.Id)
                .Take(MaxItems)
                .Select(e => new { e.Id, e.Kind, e.BookingId, e.CreatedAt })
                .ToListAsync();
            var ids = rows.Select(r => r.BookingId).Distinct().ToList();
            var bookings = await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tenantId && ids.Contains(b.Id))
                .Select(b => new { b.Id, b.CustomerName, ServiceName = b.Service!.Name, b.Start, b.Status })
                .ToDictionaryAsync(b => b.Id);

            // Silinen/anonimleştirilen rezervasyonun olayı atlanır; lastId yine de ilerler (tekrar sorulmasın).
            var items = rows.Where(r => bookings.ContainsKey(r.BookingId)).Select(r =>
            {
                var b = bookings[r.BookingId];
                return new
                {
                    id = r.Id, kind = r.Kind.ToString(), bookingId = r.BookingId, createdAt = r.CreatedAt,
                    customerName = b.CustomerName, serviceName = b.ServiceName, start = b.Start, status = b.Status.ToString()
                };
            }).ToList();
            return Results.Ok(new { lastId = rows.Count > 0 ? rows[^1].Id : from, items });
        }).WithTags("Bildirimler").RequireTenantRole(UserRole.Owner, UserRole.Staff);
    }

    /// <summary>Saklama süresi dolan olayları siler (PendingExpiryWorker her turda çağırır).</summary>
    public static Task<int> PruneAsync(OpenSlotDbContext db, DateTime utcNow, CancellationToken ct) =>
        db.PanelEvents.Where(e => e.CreatedAt < utcNow.AddDays(-RetentionDays)).ExecuteDeleteAsync(ct);
}
