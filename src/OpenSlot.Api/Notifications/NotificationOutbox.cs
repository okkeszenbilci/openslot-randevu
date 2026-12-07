using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Notifications;

/// <summary>Zamanlama kuralları (saf fonksiyonlar).</summary>
public static class NotificationRules
{
    /// <summary>BİL-05: en fazla bu kadar deneme; sonra kayıt "Başarısız" olur.</summary>
    public const int MaxAttempts = 5;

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
public class NotificationOutbox(OpenSlotDbContext db, IEnumerable<INotificationChannel> channels)
{
    public async Task EnqueueAsync(Booking booking, NotificationKind kind, CancellationToken ct = default)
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
            booking.Code, resourceNames, tenant.ContactPhone, tenant.Address);

        foreach (var channel in channels.Where(c => c.IsConfigured))
        {
            var recipient = channel.Kind switch
            {
                NotificationChannelKind.Email => booking.CustomerEmail,
                NotificationChannelKind.Sms => booking.CustomerPhone,
                _ => null
            };
            if (string.IsNullOrWhiteSpace(recipient)) continue;

            var (subject, body) = NotificationTemplates.Render(kind, channel.Kind, data);
            db.NotificationLogs.Add(new NotificationLog
            {
                TenantId = booking.TenantId,
                Booking = booking,
                BookingId = booking.Id,
                Kind = kind,
                Channel = channel.Kind,
                Recipient = recipient.Trim(),
                Subject = subject,
                Body = body
            });
        }
    }
}
