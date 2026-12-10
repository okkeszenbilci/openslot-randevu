using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Engine;

/// <summary>
/// REZ-11 / REZ-13: bir gün için yer açılınca bekleme listesindekilere haber verir. Bir iptal / ret / saat değişikliğinden
/// hemen sonra çağrılır; ayrıca bildirim görevi düzenli aralıklarla tüm işletmeler için çalıştırır (kapalı dönem silinmesi,
/// özel saat, yeni kaynak gibi başka nedenlerle açılan yerler de yakalansın).
///
/// Süreli yer ayırma açıksa (varsayılan; herkese açık adres yapılandırılmış olmalı) açılan saat sıradaki kişiye
/// <see cref="HoldMinutes"/> dakika ayrılır ve ona onay bağlantısı gider; süresinde onaylamazsa yer bir sonrakine geçer.
/// Kapalıysa eski davranış: bekleyenlerin hepsine bir kez "yer açıldı" mesajı gider, ilk rezervasyon yapan alır.
/// Her kayıt yalnızca bir kez işlenir: durum koşullu güncellenir, böylece iki sunucu aynı kaydı iki kez işleyemez.
/// </summary>
public class WaitlistNotifier(OpenSlotDbContext db, BookingEngine engine, NotificationOutbox outbox, TimeProvider clock,
    IConfiguration config, IOptions<SignupOptions> signup, ILogger<WaitlistNotifier> logger)
{
    /// <summary>Sıradaki kişiye ayrılan sürenin varsayılanı (dakika). Yapılandırma: Waitlist:HoldMinutes (0 = kapalı).</summary>
    public const int DefaultHoldMinutes = 30;

    private int HoldMinutes => Math.Clamp(config.GetValue("Waitlist:HoldMinutes", DefaultHoldMinutes), 0, 24 * 60);
    private string? BaseUrl => Uri.TryCreate(signup.Value.PublicBaseUrl, UriKind.Absolute, out _) ? signup.Value.PublicBaseUrl : null;

    /// <summary>Süreli yer ayırma kullanılıyor mu? (Onay bağlantısı için herkese açık adres gerekir.)</summary>
    public bool HoldsEnabled => HoldMinutes > 0 && BaseUrl is not null;

    public static string HoldLink(string baseUrl, string token) => $"{baseUrl.TrimEnd('/')}/bekleme.html#{token}";

    /// <summary>İşletmenin bugünden itibaren bekleyen kayıtlarını kontrol eder; haber verilen kayıt sayısını döner.</summary>
    public async Task<int> CheckTenantAsync(int tenantId, CancellationToken ct = default)
    {
        await ExpireHoldsAsync(ct, tenantId); // süresi dolan ayırma varsa yer hemen sıradakine geçsin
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
            notified += HoldsEnabled
                ? await OfferHoldsAsync(tenantId, g.ServiceId, g.Date, tz, ct)
                : await BroadcastAsync(tenantId, g.ServiceId, g.Date, ct);
            db.ChangeTracker.Clear();
        }
        if (notified > 0) logger.LogInformation("Bekleme listesi: {Count} kişiye haber verildi", notified);
        return notified;
    }

    /// <summary>REZ-13: boş saat kaldıkça sıradaki kişiye (kayıt sırasıyla) bir saat ayırır ve onay bağlantısı gönderir.</summary>
    private async Task<int> OfferHoldsAsync(int tenantId, int serviceId, DateOnly date, string? tz, CancellationToken ct)
    {
        var count = 0;
        var serviceName = await db.Services.Where(s => s.Id == serviceId).Select(s => s.Name).FirstAsync(ct);
        var zone = TenantTime.Find(tz) ?? TimeZoneInfo.Utc;
        for (var i = 0; i < 50; i++)
        {
            var next = await db.WaitlistEntries.AsNoTracking()
                .Where(w => w.TenantId == tenantId && w.ServiceId == serviceId && w.Date == date && w.Status == WaitlistStatus.Waiting)
                .OrderBy(w => w.CreatedAt).ThenBy(w => w.Id).FirstOrDefaultAsync(ct);
            if (next is null) break;

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var hold = await engine.TryHoldForWaitlistAsync(next, TimeSpan.FromMinutes(HoldMinutes), ct);
            if (hold is null) break; // boş saat kalmadı (ya da kayıt başka bir sunucuda işlendi)
            var deadline = TimeZoneInfo.ConvertTimeFromUtc(hold.HoldUntilUtc, zone);
            await outbox.EnqueueWaitlistAsync(next, serviceName, hold.Start, hold.End, ct,
                NotificationKind.WaitlistHoldOffered, HoldLink(BaseUrl!, hold.Token), deadline);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
            count++;
        }
        return count;
    }

    /// <summary>REZ-11 (yer ayırma kapalıyken): bekleyenlerin hepsine bir kez "yer açıldı"; ilk rezervasyon yapan alır.</summary>
    private async Task<int> BroadcastAsync(int tenantId, int serviceId, DateOnly date, CancellationToken ct)
    {
        var slots = await engine.GetAvailabilityAsync(tenantId, serviceId, date, ct: ct);
        if (slots is not { Count: > 0 }) return 0;
        var first = slots[0];
        var serviceName = await db.Services.Where(s => s.Id == serviceId).Select(s => s.Name).FirstAsync(ct);
        var entries = await db.WaitlistEntries
            .Where(w => w.TenantId == tenantId && w.ServiceId == serviceId && w.Date == date && w.Status == WaitlistStatus.Waiting)
            .OrderBy(w => w.CreatedAt).ToListAsync(ct);
        var notified = 0;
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
        return notified;
    }

    /// <summary>
    /// REZ-13: süresi dolan ayırmaları kapatır ("Süre doldu"); ayrılan saat yeniden boşa çıkar ve sonraki kontrolde
    /// sıradaki kişiye ayrılır. Kapatılan kayıt sayısını döner.
    /// </summary>
    public async Task<int> ExpireHoldsAsync(CancellationToken ct = default, int? tenantId = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expired = await db.WaitlistEntries
            .Where(w => w.Status == WaitlistStatus.Offered && w.HoldUntil <= now && (tenantId == null || w.TenantId == tenantId))
            .ExecuteUpdateAsync(u => u.SetProperty(w => w.Status, WaitlistStatus.Expired), ct);
        if (expired > 0) logger.LogInformation("Bekleme listesi: {Count} ayrılan saatin süresi doldu", expired);
        return expired;
    }
}
