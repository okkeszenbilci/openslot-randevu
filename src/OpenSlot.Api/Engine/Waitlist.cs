using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Api.Engine;

/// <summary>
/// REZ-11: bekleyenlere "yer açıldı" mesajı. Bir iptal / ret / saat değişikliğinden hemen sonra çağrılır; ayrıca
/// bildirim görevi düzenli aralıklarla tüm işletmeler için çalıştırır (kapalı dönem silinmesi, özel saat, yeni kaynak
/// gibi başka nedenlerle açılan yerler de yakalansın). Her kayıt yalnızca bir kez bildirilir: durum koşullu güncellenir,
/// böylece iki sunucu aynı kaydı iki kez bildiremez.
/// </summary>
public class WaitlistNotifier(OpenSlotDbContext db, BookingEngine engine, NotificationOutbox outbox, TimeProvider clock,
    ILogger<WaitlistNotifier> logger)
{
    /// <summary>İşletmenin bugünden itibaren bekleyen kayıtlarını kontrol eder; bildirilen kayıt sayısını döner.</summary>
    public async Task<int> CheckTenantAsync(int tenantId, CancellationToken ct = default)
    {
        var tz = await db.Tenants.AsNoTracking().Where(t => t.Id == tenantId).Select(t => t.TimeZone).FirstOrDefaultAsync(ct);
        var today = DateOnly.FromDateTime(TenantTime.LocalNow(clock.GetUtcNow(), tz));
        var groups = await db.WaitlistEntries.AsNoTracking()
            .Where(w => w.TenantId == tenantId && w.Status == WaitlistStatus.Waiting && w.Date >= today)
            .GroupBy(w => new { w.ServiceId, w.Date })
            .Select(g => g.Key)
            .Take(100)
            .ToListAsync(ct);

        var notified = 0;
        foreach (var g in groups)
        {
            var slots = await engine.GetAvailabilityAsync(tenantId, g.ServiceId, g.Date, ct: ct);
            if (slots is not { Count: > 0 }) continue;
            var first = slots[0];
            var serviceName = await db.Services.Where(s => s.Id == g.ServiceId).Select(s => s.Name).FirstAsync(ct);
            var entries = await db.WaitlistEntries
                .Where(w => w.TenantId == tenantId && w.ServiceId == g.ServiceId && w.Date == g.Date && w.Status == WaitlistStatus.Waiting)
                .OrderBy(w => w.CreatedAt).ToListAsync(ct);
            foreach (var entry in entries)
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var claimed = await db.WaitlistEntries
                    .Where(w => w.Id == entry.Id && w.Status == WaitlistStatus.Waiting)
                    .ExecuteUpdateAsync(u => u
                        .SetProperty(w => w.Status, WaitlistStatus.Notified)
                        .SetProperty(w => w.NotifiedAt, clock.GetUtcNow().UtcDateTime), ct);
                if (claimed == 0) continue; // başka bir sunucu bildirdi
                await outbox.EnqueueWaitlistAsync(entry, serviceName, first.Start, first.End, ct);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                notified++;
            }
            db.ChangeTracker.Clear();
        }
        if (notified > 0) logger.LogInformation("Bekleme listesi: {Count} kişiye yer açıldı mesajı kuyruğa alındı", notified);
        return notified;
    }
}
