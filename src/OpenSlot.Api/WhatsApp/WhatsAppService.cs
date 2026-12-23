using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Plans;

namespace OpenSlot.Api.WhatsApp;

public static class WhatsAppServices
{
    public static IServiceCollection AddWhatsApp(this IServiceCollection services)
    {
        services.AddHttpClient(nameof(WhatsAppClient), c => c.Timeout = TimeSpan.FromSeconds(15)).RemoveAllLoggers();
        services.AddSingleton<WhatsAppClient>();
        services.AddScoped<WhatsAppService>();
        services.AddScoped<WhatsAppWebhook>();
        return services;
    }
}

/// <summary>
/// WhatsApp bildirimlerinin kuralları. Mesaj ancak ana düğme, işletmenin düğmesi, Pro paket, müşterinin izni, onaylı şablon ve
/// aylık sınır birlikte uygunsa kuyruğa girer; uygun değilse çağıran SMS ve e-postayla devam eder.
/// </summary>
public sealed class WhatsAppService(OpenSlotDbContext db, WhatsAppClient client, IDataProtectionProvider protection, TimeProvider clock)
{
    /// <summary>Mesaj ücreti platformdadır: işletme başına aylık üst sınır.</summary>
    public const int MonthlyLimit = 1000;

    private IDataProtector Protector => protection.CreateProtector("OpenSlot.WhatsApp.v1");
    public string Protect(string secret) => Protector.Protect(secret);
    public string Unprotect(string value)
    {
        try { return Protector.Unprotect(value); }
        catch (CryptographicException) { throw new WhatsAppException("Kayıtlı WhatsApp anahtarı okunamadı. Anahtarları yeniden girin.", true, true); }
    }

    public Task<WhatsAppSettings?> SettingsAsync(CancellationToken ct = default) => db.WhatsAppSettings.AsNoTracking().FirstOrDefaultAsync(ct);

    /// <summary>Ana düğme açık ve en az bir şablon onaylı.</summary>
    public Task<bool> PlatformEnabledAsync(CancellationToken ct = default) =>
        db.WhatsAppSettings.AnyAsync(s => s.Enabled && db.WhatsAppTemplates.Any(t => t.Status == "APPROVED"), ct);

    /// <summary>Bu işletmenin randevu formunda WhatsApp izni sorulsun mu.</summary>
    public async Task<bool> ActiveForAsync(int tenantId, CancellationToken ct = default) =>
        await PlatformEnabledAsync(ct)
        && await db.Tenants.AnyAsync(t => t.Id == tenantId && t.WhatsAppEnabled && t.NotificationsEnabled && t.ContactPhone != null && t.ContactPhone != "", ct)
        && await PlanAccess.IsProAsync(db, clock, tenantId, ct);

    /// <summary>Bu ay kuyruğa giren mesajlar (başarısız olanlar sayılmaz).</summary>
    public async Task<int> UsedThisMonthAsync(int tenantId, CancellationToken ct = default)
    {
        var from = MonthStart(clock.GetUtcNow());
        return await db.NotificationLogs.CountAsync(l => l.TenantId == tenantId && l.Channel == NotificationChannelKind.WhatsApp
            && l.CreatedAt >= from && l.Status != NotificationStatus.Failed, ct);
    }

    /// <summary>Ay başı, Türkiye saatiyle (yöneticinin ve işletmenin gördüğü sayı aynı olsun).</summary>
    public static DateTime MonthStart(DateTimeOffset now) => PlanRules.MonthStartUtc(now, TenantTime.Find("Europe/Istanbul") ?? TimeZoneInfo.Utc);

    public async Task<bool> EligibleAsync(Booking booking, NotificationKind kind, CancellationToken ct)
    {
        if (booking.WhatsAppConsentAt is null || WhatsAppTemplates.Find(kind) is null) return false;
        var phone = PhoneFormat.ToInternational(booking.CustomerPhone);
        return phone.Length is >= 10 and <= 15
            && await ActiveForAsync(booking.TenantId, ct)
            && await db.WhatsAppTemplates.AnyAsync(t => t.Kind == kind && t.Status == "APPROVED", ct)
            && !await db.WhatsAppContacts.AnyAsync(c => c.Phone == phone && c.OptedOutAt != null, ct)
            && await UsedThisMonthAsync(booking.TenantId, ct) + QueuedNow(booking.TenantId) < MonthlyLimit;
    }

    /// <summary>Aynı işlemde eklenmiş ama henüz kaydedilmemiş mesajlar (seri randevu, toplu hatırlatma).</summary>
    private int QueuedNow(int tenantId) => db.ChangeTracker.Entries<NotificationLog>()
        .Count(e => e.State == EntityState.Added && e.Entity.TenantId == tenantId && e.Entity.Channel == NotificationChannelKind.WhatsApp);

    /// <summary>Kuyruktaki mesajı gönderir. Beklerken koşullar değiştiyse (kapatıldı, DUR yazıldı, saat geçti) göndermez.</summary>
    public async Task<string> SendAsync(NotificationLog log, CancellationToken ct)
    {
        if (await SettingsAsync(ct) is not { Enabled: true } s) throw new WhatsAppException("WhatsApp gönderimi kapalı.", true);
        if (!await ActiveForAsync(log.TenantId, ct)) throw new WhatsAppException("İşletmede WhatsApp bildirimi kapalı.", true);
        if (log.TemplateValues is null || WhatsAppTemplates.Find(log.Kind) is not { } template)
            throw new WhatsAppException("Bu mesaj WhatsApp'tan gönderilemiyor.", true);
        if (await db.WhatsAppContacts.AnyAsync(c => c.Phone == log.Recipient && c.OptedOutAt != null, ct))
            throw new WhatsAppException("Müşteri WhatsApp mesajı istemiyor (DUR yazdı).", true);
        var booking = await db.Bookings.AsNoTracking().Where(b => b.Id == log.BookingId).Select(b => new { b.Start, b.Status }).FirstOrDefaultAsync(ct);
        var zone = await db.Tenants.Where(t => t.Id == log.TenantId).Select(t => t.TimeZone).FirstOrDefaultAsync(ct);
        if (booking is null || booking.Start <= TenantTime.LocalNow(clock.GetUtcNow(), zone))
            throw new WhatsAppException("Randevu saati geçtiği için gönderilmedi.", true, obsolete: true);
        if (booking.Status == BookingStatus.Cancelled && log.Kind != NotificationKind.BookingCancelled)
            throw new WhatsAppException("Randevu iptal edildiği için gönderilmedi.", true, obsolete: true);
        var values = JsonSerializer.Deserialize<string[]>(log.TemplateValues)!;
        if (values[2] != NotificationTemplates.FormatDate(booking.Start) || values[3] != booking.Start.ToString("HH:mm"))
            throw new WhatsAppException("Randevu saati değiştiği için gönderilmedi.", true, obsolete: true);
        try
        {
            var id = await client.SendTemplateAsync(Unprotect(s.ProtectedToken), s.PhoneNumberId, log.Recipient, template.Name,
                values, ct);
            var now = clock.GetUtcNow().UtcDateTime;
            await db.WhatsAppSettings.ExecuteUpdateAsync(u => u.SetProperty(x => x.LastSentAt, now).SetProperty(x => x.LastError, (string?)null), ct);
            return id;
        }
        catch (WhatsAppException ex) when (ex.Account)
        {
            await SetErrorAsync(ex.Message, ct);
            throw;
        }
    }

    public Task SetErrorAsync(string message, CancellationToken ct)
    {
        var text = message.Length > 500 ? message[..500] : message;
        return db.WhatsAppSettings.ExecuteUpdateAsync(u => u.SetProperty(x => x.LastError, text), ct);
    }

    /// <summary>Şablon durumlarını Meta'dan alır.</summary>
    public async Task RefreshTemplatesAsync(WhatsAppSettings s, CancellationToken ct)
    {
        var remote = await client.GetTemplatesAsync(Unprotect(s.ProtectedToken), s.BusinessAccountId, ct);
        var rows = await db.WhatsAppTemplates.ToListAsync(ct);
        foreach (var t in WhatsAppTemplates.All)
        {
            var state = remote.FirstOrDefault(r => r.Name == t.Name);
            var row = rows.FirstOrDefault(r => r.Kind == t.Kind);
            if (state is null) { if (row is not null) db.WhatsAppTemplates.Remove(row); continue; }
            if (row is null) db.WhatsAppTemplates.Add(row = new WhatsAppTemplate { Kind = t.Kind });
            (row.Status, row.Category, row.Reason) = (Cut(state.Status, 40)!, Cut(state.Category, 40)!, Cut(state.Reason, 300));
        }
        await db.SaveChangesAsync(ct);
    }

    private static string? Cut(string? s, int max) => s is { } v && v.Length > max ? v[..max] : s;
}
