using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Engine;

/// <summary>
/// HİZ-08: düzenli aralıklarla, saati gelmiş ama onaylanmamış talepleri kapatır (<see cref="BookingEngine.ExpireOverduePendingAsync"/>).
/// Ayarlar: Bookings__PendingExpiryEnabled (varsayılan true), Bookings__PendingExpiryIntervalSeconds (varsayılan 60).
/// </summary>
public class PendingExpiryWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<PendingExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Bookings:PendingExpiryEnabled", true)) return;
        var interval = TimeSpan.FromSeconds(Math.Max(1, config.GetValue("Bookings:PendingExpiryIntervalSeconds", 60)));
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Onay talebi zaman aşımı görevi çalışırken hata oluştu");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
        // "Saati geldi mi" işletmenin saat diliminde değerlendirilir; burada yalnızca bekleyen talebi olan işletmeler seçilir.
        await using var exclusive = await Hosting.DistributedLock.TryAcquireAsync(db, Hosting.DistributedLock.Names.PendingExpiry, ct: ct);
        if (exclusive is null) return; // başka bir sunucu çalıştırıyor
        // Masaüstü bildirim olaylarının saklama süresi (7 gün) de burada uygulanır.
        await Api.PanelEvents.PruneAsync(db, DateTime.UtcNow, ct);
        var tenantIds = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == BookingStatus.Pending)
            .Select(b => b.TenantId).Distinct().ToListAsync(ct);
        foreach (var id in tenantIds)
        {
            // Her işletme kendi kapsamında: bir işletmedeki hata diğerlerini durdurmaz.
            using var tenantScope = scopes.CreateScope();
            try
            {
                await tenantScope.ServiceProvider.GetRequiredService<BookingEngine>().ExpireOverduePendingAsync(id, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "İşletme {TenantId}: onay talebi zaman aşımı uygulanamadı", id);
            }
        }
    }
}
