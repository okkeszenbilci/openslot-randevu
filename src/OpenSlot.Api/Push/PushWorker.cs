using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Hosting;

namespace OpenSlot.Api.Push;

/// <summary>
/// Web Push: müşteri işlemlerinin olaylarını (<see cref="PanelEvent"/>) o işletmenin kayıtlı bilgisayarlarına gönderir.
/// Her olay en fazla bir kez işlenir (gönderimden önce işaretlenir): servis hata verirse yeniden denenmez, panel
/// açıldığında yoklamayla zaten görünür. 24 saatten eski olaylar gönderilmeden işaretlenir.
/// Ayarlar: Push__WorkerEnabled (true), Push__IntervalSeconds (5).
/// </summary>
public class PushWorker(IServiceScopeFactory scopes, IOptionsMonitor<PushOptions> options, TimeProvider clock,
    ILogger<PushWorker> logger) : BackgroundService
{
    private const int Batch = 100;
    private const int Parallelism = 8;

    private static readonly string[] Months =
        ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];
    private static readonly string[] Days = ["Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi"];

    /// <summary>Panelin açık penceredeki bildirimiyle aynı metinler (desktop-notify.js).</summary>
    public static string Title(PanelEventKind kind) => kind switch
    {
        PanelEventKind.BookingCreated => "Yeni randevu",
        PanelEventKind.BookingPending => "Onay bekleyen talep",
        PanelEventKind.BookingCancelled => "Randevu iptal edildi",
        PanelEventKind.BookingRescheduled => "Randevu saati değişti",
        _ => "Rezervasyon"
    };

    /// <summary>"Ayşe Kaya · Saç kesimi · 20 Aralık Cumartesi 14:30" (başlangıç işletmenin yerel saatidir).</summary>
    public static string Describe(string customer, string service, DateTime start) =>
        $"{customer} · {service} · {start.Day} {Months[start.Month - 1]} {Days[(int)start.DayOfWeek]} {start:HH':'mm}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.CurrentValue.WorkerEnabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.CurrentValue.IntervalSeconds)));
        do
        {
            try
            {
                while (await RunOnceAsync(stoppingToken) == Batch) { } // birikmiş olay varsa beklemeden devam
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Web Push gönderim görevi çalışırken hata oluştu");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Bir tur: işlenen olay sayısını döner.</summary>
    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
        await using var exclusive = await DistributedLock.TryAcquireAsync(db, DistributedLock.Names.Push, ct: ct);
        if (exclusive is null) return 0; // başka bir sunucu çalıştırıyor

        var events = await db.PanelEvents.Where(e => e.PushedAt == null).OrderBy(e => e.Id).Take(Batch).ToListAsync(ct);
        if (events.Count == 0) return 0;
        var now = clock.GetUtcNow().UtcDateTime;
        var since = now.AddHours(-PanelEventsWindow.Hours);
        // Önce işaretle: gönderim yarıda kalsa da aynı olay iki kez bildirilmez.
        foreach (var e in events) e.PushedAt = now;
        await db.SaveChangesAsync(ct);

        var recent = events.Where(e => e.CreatedAt >= since).ToList();
        var tenantIds = recent.Select(e => e.TenantId).Distinct().ToList();
        if (tenantIds.Count == 0) return events.Count;

        var subs = await db.PushSubscriptions.Where(s => tenantIds.Contains(s.TenantId)).ToListAsync(ct);
        if (subs.Count == 0) return events.Count;

        var userIds = subs.Select(s => s.UserId).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
        var eligible = new List<PushSubscription>();
        foreach (var s in subs)
        {
            if (!users.TryGetValue(s.UserId, out var u) || u.TenantId != s.TenantId) { db.PushSubscriptions.Remove(s); continue; }
            // Şifre değişti: bu bilgisayar eski oturumla kaydedilmişti.
            if (TokenService.PasswordStamp(u) != s.PasswordStamp) { db.PushSubscriptions.Remove(s); continue; }
            if (!u.IsActive || u.Role is not (UserRole.Owner or UserRole.Staff)) continue; // pasif: yeniden açılırsa gelir
            eligible.Add(s);
        }

        var bookingIds = recent.Select(e => e.BookingId).Distinct().ToList();
        var bookings = await db.Bookings.AsNoTracking().Where(b => bookingIds.Contains(b.Id))
            .Select(b => new { b.Id, b.TenantId, b.CustomerName, ServiceName = b.Service!.Name, b.Start })
            .ToDictionaryAsync(b => b.Id, ct);
        var slugs = await db.Tenants.AsNoTracking().Where(t => tenantIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Slug, ct);

        var sender = scope.ServiceProvider.GetRequiredService<PushSender>();
        await scope.ServiceProvider.GetRequiredService<VapidKeys>().GetAsync(db, ct); // anahtar paralel gönderimden önce hazır
        var jobs = new List<(PushSubscription Sub, byte[] Payload)>();
        foreach (var e in recent)
        {
            // Silinen ya da anonimleştirilen rezervasyon bildirilmez.
            if (!bookings.TryGetValue(e.BookingId, out var b) || b.TenantId != e.TenantId) continue;
            var payload = JsonSerializer.SerializeToUtf8Bytes(new
            {
                title = Title(e.Kind), body = Describe(b.CustomerName, b.ServiceName, b.Start), tag = $"openslot-{e.Id}",
                id = e.Id, slug = slugs.GetValueOrDefault(e.TenantId), url = "/panel/#/rezervasyonlar"
            });
            jobs.AddRange(eligible.Where(s => s.TenantId == e.TenantId).Select(s => (s, payload)));
        }

        using var gate = new SemaphoreSlim(Parallelism);
        var results = await Task.WhenAll(jobs.Select(async j =>
        {
            await gate.WaitAsync(ct);
            try { return (j.Sub, Result: await sender.SendAsync(j.Sub, j.Payload, ct)); }
            finally { gate.Release(); }
        }));
        foreach (var (sub, result) in results)
        {
            if (result == PushResult.Ok) sub.LastSuccessAt = now;
            else if (result == PushResult.Gone && db.Entry(sub).State != EntityState.Deleted) db.PushSubscriptions.Remove(sub);
        }
        await db.SaveChangesAsync(ct);
        return events.Count;
    }

    private static class PanelEventsWindow
    {
        public const int Hours = Api.PanelEvents.RecentHours;
    }
}
