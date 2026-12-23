using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.WhatsApp;

namespace OpenSlot.Api.Notifications;

/// <summary>Zamanlama kuralları (saf fonksiyonlar).</summary>
public static class NotificationRules
{
    /// <summary>BİL-05: en fazla bu kadar deneme; sonra kayıt "Başarısız" olur.</summary>
    public const int MaxAttempts = 5;

    /// <summary>DEĞ-01: değerlendirme isteği randevu bitiminden bu kadar sonra gider.</summary>
    public static readonly TimeSpan ReviewDelay = TimeSpan.FromMinutes(30);

    private static readonly TimeSpan[] Backoff =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(60)];

    /// <summary>n. başarısız denemeden sonra ne kadar beklenecek (artan aralık).</summary>
    public static TimeSpan RetryDelay(int failedAttempts) =>
        Backoff[Math.Clamp(failedAttempts - 1, 0, Backoff.Length - 1)];

    /// <summary>
    /// BİL-02: hatırlatma gönderilmeli mi? Rezervasyon onaylı, henüz başlamamış ve hatırlatma penceresine
    /// (başlangıçtan <paramref name="reminderHours"/> saat önce) girmiş olmalı. Pencere açıldıktan sonra
    /// alınan rezervasyona hatırlatma gitmez: müşteri az önce onay mesajını aldı.
    /// Tüm zamanlar işletmenin yerel saatiyle.
    /// </summary>
    public static bool ShouldRemind(DateTime start, DateTime createdLocal, DateTime nowLocal, int reminderHours)
    {
        if (reminderHours <= 0 || start <= nowLocal) return false;
        var windowOpens = start.AddHours(-reminderHours);
        return nowLocal >= windowOpens && createdLocal < windowOpens;
    }
}

/// <summary>
/// BİL-01/02: bildirimleri giden kutusuna (NotificationLogs) ekler. SaveChanges çağırmaz: çağıran, rezervasyon
/// değişikliğiyle aynı işlemde kaydeder. Böylece rezervasyon kaydedilip bildirimi kaybolmaz (ya da tersi).
/// Gönderimi <see cref="NotificationWorker"/> yapar.
/// </summary>
public class NotificationOutbox(OpenSlotDbContext db, IEnumerable<INotificationChannel> channels, SmsAccounts sms, WhatsAppService whatsApp,
    TimeProvider clock)
{
    /// <summary>
    /// Bu işletme için açık e-posta ve SMS kanalları (WhatsApp'ın kuralı ayrıdır: <see cref="WhatsAppService.EligibleAsync"/>). SMS işletmeye özeldir: kendi Netgsm hesabı açıksa (ya da geliştirmede sahte SMS)
    /// gider; diğer kanallar sunucu ayarıyla açılır.
    /// </summary>
    private async Task<List<NotificationChannelKind>> ActiveKindsAsync(int tenantId, CancellationToken ct)
    {
        var kinds = channels.Where(c => c.IsConfigured && c.Kind != NotificationChannelKind.Sms).Select(c => c.Kind).Distinct().ToList();
        if (await sms.SmsAvailableAsync(tenantId, ct)) kinds.Add(NotificationChannelKind.Sms);
        return kinds;
    }

    /// <summary>
    /// REZ-11: bekleme listesindeki müşteriye "yer açıldı" mesajı ({baslangic} o günün ilk boş saatidir) ya da
    /// REZ-13: "bu saat sizin için ayrıldı" mesajı (<paramref name="kind"/> = WaitlistHoldOffered; bağlantı ve son onay anıyla).
    /// </summary>
    public async Task<int> EnqueueWaitlistAsync(WaitlistEntry entry, string serviceName, DateTime firstFree, DateTime firstFreeEnd,
        CancellationToken ct = default, NotificationKind kind = NotificationKind.WaitlistSlotOpened, string? link = null,
        DateTime? deadline = null)
    {
        var tenant = await db.Tenants.AsNoTracking()
            .Where(t => t.Id == entry.TenantId)
            .Select(t => new { t.Name, t.NotificationsEnabled, t.ContactPhone, t.Address })
            .FirstAsync(ct);
        if (!tenant.NotificationsEnabled) return 0;
        var data = new NotificationData(tenant.Name, entry.CustomerName, serviceName, firstFree, firstFreeEnd, "", [],
            tenant.ContactPhone, tenant.Address, link, deadline);
        var custom = await db.NotificationTemplates.AsNoTracking()
            .Where(x => x.TenantId == entry.TenantId && x.Kind == kind)
            .ToDictionaryAsync(x => x.Channel, x => (x.Subject, x.Body), ct);

        var added = 0;
        foreach (var channelKind in await ActiveKindsAsync(entry.TenantId, ct))
        {
            var recipient = channelKind switch
            {
                NotificationChannelKind.Email => entry.CustomerEmail,
                NotificationChannelKind.Sms => entry.CustomerPhone,
                _ => null
            };
            if (string.IsNullOrWhiteSpace(recipient)) continue;
            var (subject, body) = NotificationTemplates.Render(kind, channelKind, data,
                custom.TryGetValue(channelKind, out var c) ? c : null);
            db.NotificationLogs.Add(new NotificationLog
            {
                TenantId = entry.TenantId, WaitlistEntryId = entry.Id, Kind = kind,
                Channel = channelKind, Recipient = recipient.Trim(), Subject = subject, Body = body
            });
            added++;
        }
        return added;
    }

    /// <summary>Müşteri izin verdiyse mesaj WhatsApp'tan gider ve aynı mesaj SMS olarak gitmez; e-posta her durumda gider.</summary>
    public async Task EnqueueAsync(Booking booking, NotificationKind kind, CancellationToken ct = default, string? link = null)
    {
        var useWhatsApp = await whatsApp.EligibleAsync(booking, kind, ct);
        var kinds = (await ActiveKindsAsync(booking.TenantId, ct)).Where(k => !useWhatsApp || k != NotificationChannelKind.Sms).ToList();
        await EnqueueAsync(booking, kind, kinds, useWhatsApp, link, ct);
    }

    /// <summary>
    /// Kesin olarak iletilemeyen WhatsApp mesajının yerine SMS (işletmenin SMS'i açıksa). Mesaj başına bir kez; SaveChanges çağırır.
    /// </summary>
    public async Task FallBackToSmsAsync(int logId, CancellationToken ct = default)
    {
        var log = await db.NotificationLogs.AsNoTracking().FirstOrDefaultAsync(l => l.Id == logId && l.Channel == NotificationChannelKind.WhatsApp, ct);
        if (log?.BookingId is null || !await sms.SmsAvailableAsync(log.TenantId, ct)) return;
        var booking = await db.Bookings.Include(b => b.Service).Include(b => b.Resources).ThenInclude(r => r.Resource)
            .FirstOrDefaultAsync(b => b.Id == log.BookingId, ct);
        var zone = await db.Tenants.Where(t => t.Id == log.TenantId).Select(t => t.TimeZone).FirstAsync(ct);
        if (booking is null || booking.Start <= Engine.TenantTime.LocalNow(clock.GetUtcNow(), zone)) return;
        // Saat değişikliği birden çok kez olabilir; diğer türlerde randevu başına tek SMS vardır.
        if (await db.NotificationLogs.AnyAsync(l => l.BookingId == log.BookingId && l.Kind == log.Kind && l.Channel == NotificationChannelKind.Sms
                && (log.Kind != NotificationKind.BookingRescheduled || l.CreatedAt >= log.CreatedAt), ct)) return;
        await EnqueueAsync(booking, log.Kind, [NotificationChannelKind.Sms], false, null, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task EnqueueAsync(Booking booking, NotificationKind kind, List<NotificationChannelKind> kinds, bool useWhatsApp, string? link, CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking()
            .Where(t => t.Id == booking.TenantId)
            .Select(t => new { t.Name, t.NotificationsEnabled, t.ReminderHours, t.ContactPhone, t.Address })
            .FirstAsync(ct);
        if (!tenant.NotificationsEnabled) return;
        if (kind == NotificationKind.Reminder && tenant.ReminderHours <= 0) return;

        var serviceName = booking.Service?.Name
            ?? await db.Services.Where(s => s.Id == booking.ServiceId).Select(s => s.Name).FirstAsync(ct);
        var resourceIds = booking.Resources.Select(r => r.ResourceId).ToList();
        var resourceNames = booking.Resources.All(r => r.Resource is not null)
            ? booking.Resources.Select(r => r.Resource!).Where(r => r.Capacity == 1).Select(r => r.Name).ToList()
            : await db.Resources.Where(r => resourceIds.Contains(r.Id) && r.Capacity == 1).Select(r => r.Name).ToListAsync(ct);

        var data = new NotificationData(tenant.Name, booking.CustomerName, serviceName, booking.Start, booking.End,
            booking.Code, resourceNames, tenant.ContactPhone, tenant.Address, link);

        // BİL-04: işletmenin bu tür için yazdığı şablonlar (kanal başına en fazla bir tane).
        var custom = await db.NotificationTemplates.AsNoTracking()
            .Where(x => x.TenantId == booking.TenantId && x.Kind == kind)
            .ToDictionaryAsync(x => x.Channel, x => (x.Subject, x.Body), ct);

        if (useWhatsApp)
        {
            var template = WhatsAppTemplates.Find(kind)!;
            var values = WhatsAppTemplates.Parameters(booking.CustomerName, tenant.Name, booking.Start, tenant.ContactPhone!);
            db.NotificationLogs.Add(new NotificationLog
            {
                TenantId = booking.TenantId, Booking = booking, BookingId = booking.Id, Kind = kind,
                Channel = NotificationChannelKind.WhatsApp, Recipient = PhoneFormat.ToInternational(booking.CustomerPhone),
                Body = WhatsAppTemplates.Fill(template, values), TemplateValues = System.Text.Json.JsonSerializer.Serialize(values)
            });
        }

        foreach (var channelKind in kinds)
        {
            var recipient = channelKind switch
            {
                NotificationChannelKind.Email => booking.CustomerEmail,
                NotificationChannelKind.Sms => booking.CustomerPhone,
                _ => null
            };
            if (string.IsNullOrWhiteSpace(recipient)) continue;

            var (subject, body) = NotificationTemplates.Render(kind, channelKind, data,
                custom.TryGetValue(channelKind, out var c) ? c : null);
            db.NotificationLogs.Add(new NotificationLog
            {
                TenantId = booking.TenantId,
                Booking = booking,
                BookingId = booking.Id,
                Kind = kind,
                Channel = channelKind,
                Recipient = recipient.Trim(),
                Subject = subject,
                Body = body
            });
        }
    }
}
