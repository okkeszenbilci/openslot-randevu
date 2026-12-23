using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;

namespace OpenSlot.Api.Privacy;

/// <summary>
/// KVK-03/04: müşteri verisinin anonimleştirilmesi. Hem panelden tek müşteri için (KVKK silme talebi) hem de saklama
/// süresi dolan müşteriler için otomatik çalışır. Rezervasyon kayıtları istatistik için kalır; ad, telefon, e-posta,
/// notlar, bildirim içerikleri, bekleme kayıtları ve rıza kayıtlarındaki IP silinir. Geri alınamaz.
/// </summary>
public static class CustomerPrivacy
{
    public const string AnonymousName = "Anonim müşteri";

    /// <summary>Çağıran işlemi (transaction) açar; burada SaveChanges ve toplu güncellemeler yapılır.</summary>
    public static async Task AnonymizeAsync(OpenSlotDbContext db, int tenantId, Customer customer, DateTime utcNow, CancellationToken ct = default)
    {
        var id = customer.Id;
        // REZ-11: bu telefonla açılmış bekleme kayıtları (ve mesajları) silinir.
        var phoneKey = customer.PhoneKey;
        await db.WaitlistEntries.Where(w => w.TenantId == tenantId && w.PhoneKey == phoneKey).ExecuteDeleteAsync(ct);

        customer.Name = AnonymousName;
        customer.Phone = "";
        customer.Email = null;
        customer.PhoneKey = $"anon-{customer.Id}";
        customer.Note = null;
        customer.BlockReason = null;
        customer.AnonymizedAt = utcNow;
        await db.SaveChangesAsync(ct);

        var bookingIds = db.Bookings.Where(b => b.TenantId == tenantId && b.CustomerId == id).Select(b => b.Id);
        await db.Bookings.Where(b => b.TenantId == tenantId && b.CustomerId == id).ExecuteUpdateAsync(s => s
            .SetProperty(b => b.CustomerName, AnonymousName)
            .SetProperty(b => b.CustomerPhone, "")
            .SetProperty(b => b.CustomerEmail, (string?)null)
            .SetProperty(b => b.Note, (string?)null)
            .SetProperty(b => b.CancelReason, (string?)null), ct);
        await db.NotificationLogs.Where(l => l.BookingId != null && bookingIds.Contains(l.BookingId.Value)).ExecuteUpdateAsync(s => s
            .SetProperty(l => l.Recipient, "(silindi)")
            .SetProperty(l => l.Subject, (string?)null)
            .SetProperty(l => l.TemplateValues, (string?)null)
            .SetProperty(l => l.Body, "(KVKK talebiyle anonimleştirildi)")
            .SetProperty(l => l.Status, l => l.Status == NotificationStatus.Pending ? NotificationStatus.Failed : l.Status)
            .SetProperty(l => l.LastError, l => l.Status == NotificationStatus.Pending ? "Müşteri verisi anonimleştirildi." : l.LastError), ct);
        await db.Consents.Where(c => bookingIds.Contains(c.BookingId)).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.IpAddress, (string?)null), ct);
        // DEĞ-01: puan istatistik için kalır; serbest metin yorum kişisel veri içerebilir, silinir. Bağlantı da geçersizleşir.
        await db.Reviews.Where(r => bookingIds.Contains(r.BookingId)).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.Comment, (string?)null), ct);
        await db.Bookings.Where(b => b.TenantId == tenantId && b.CustomerId == id).ExecuteUpdateAsync(s => s
            .SetProperty(b => b.ReviewToken, (string?)null), ct);
        await db.CustomerPackages.Where(p => p.TenantId == tenantId && p.CustomerId == id).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Note, (string?)null), ct);
    }

    /// <summary>KVK-04: saklama süresi dolan müşteriler: son rezervasyonu (yoksa kayıt tarihi) eşikten eski ve ileri tarihli rezervasyonu yok.</summary>
    public static IQueryable<Customer> Expired(OpenSlotDbContext db, int tenantId, DateTime cutoffLocal, DateTime cutoffUtc) =>
        db.Customers.Where(c => c.TenantId == tenantId && c.AnonymizedAt == null
                                && c.CreatedAt < cutoffUtc
                                && !c.Bookings.Any(b => b.End >= cutoffLocal));

    public static DateTime Cutoff(DateTime now, int months) => now.AddMonths(-months);
}

/// <summary>KVK-04: işletmenin saklama süresini uygular (önizleme veya gerçek çalıştırma).</summary>
public class RetentionService(OpenSlotDbContext db, TimeProvider clock, ILogger<RetentionService> logger)
{
    public const int MaxPerRun = 500;

    public record Result(int Months, DateTime? Cutoff, int Customers, int WaitlistEntries);

    public async Task<Result> RunAsync(int tenantId, bool dryRun, CancellationToken ct = default)
    {
        var tenant = await db.Tenants.AsNoTracking().Where(t => t.Id == tenantId)
            .Select(t => new { t.DataRetentionMonths, t.TimeZone }).FirstAsync(ct);
        if (tenant.DataRetentionMonths <= 0) return new Result(0, null, 0, 0);

        var utcNow = clock.GetUtcNow().UtcDateTime;
        var localNow = TenantTime.LocalNow(clock.GetUtcNow(), tenant.TimeZone);
        var cutoffLocal = CustomerPrivacy.Cutoff(localNow, tenant.DataRetentionMonths);
        var cutoffUtc = CustomerPrivacy.Cutoff(utcNow, tenant.DataRetentionMonths);
        var cutoffDay = DateOnly.FromDateTime(cutoffLocal);
        var expired = CustomerPrivacy.Expired(db, tenantId, cutoffLocal, cutoffUtc);
        var waitlist = db.WaitlistEntries.Where(w => w.TenantId == tenantId && w.Date < cutoffDay);

        if (dryRun)
            return new Result(tenant.DataRetentionMonths, cutoffLocal, await expired.CountAsync(ct), await waitlist.CountAsync(ct));

        var customers = await expired.OrderBy(c => c.Id).Take(MaxPerRun).ToListAsync(ct);
        foreach (var c in customers)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await CustomerPrivacy.AnonymizeAsync(db, tenantId, c, utcNow, ct);
            await tx.CommitAsync(ct);
        }
        var removed = await waitlist.ExecuteDeleteAsync(ct);
        if (customers.Count + removed > 0)
            logger.LogInformation("Saklama süresi: işletme {Tenant}, {Customers} müşteri anonimleştirildi, {Waitlist} bekleme kaydı silindi",
                tenantId, customers.Count, removed);
        return new Result(tenant.DataRetentionMonths, cutoffLocal, customers.Count, removed);
    }
}

/// <summary>KVK-04: saklama süresini günde birkaç kez tüm işletmeler için uygular.</summary>
public class RetentionWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<RetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Privacy:RetentionWorkerEnabled", true)) return;
        var interval = TimeSpan.FromMinutes(Math.Max(1, config.GetValue("Privacy:RetentionIntervalMinutes", 360)));
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
                var service = scope.ServiceProvider.GetRequiredService<RetentionService>();
                await Hosting.DistributedLock.RunExclusiveAsync(db, Hosting.DistributedLock.Names.Retention, async () =>
                {
                    var ids = await db.Tenants.AsNoTracking().Where(t => t.DataRetentionMonths > 0).Select(t => t.Id).ToListAsync(stoppingToken);
                    foreach (var id in ids)
                        await service.RunAsync(id, dryRun: false, stoppingToken);
                }, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Saklama süresi görevi çalışırken hata oluştu");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
