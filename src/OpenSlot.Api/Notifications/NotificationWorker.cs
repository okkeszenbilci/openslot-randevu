using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Signup;
using OpenSlot.Api.Api;
using OpenSlot.Api.WhatsApp;

namespace OpenSlot.Api.Notifications;

/// <summary>
/// Arka plan görevi: düzenli aralıklarla (1) hatırlatma zamanı gelen rezervasyonları giden kutusuna ekler (BİL-02),
/// (2) zamanı gelmiş bekleyen bildirimleri gönderir, başarısız olanları artan aralıklarla yeniden dener (BİL-05).
/// Birden fazla sunucu çalışsa bile her kayıt kısa süreli bir "kira" ile tek bir sunucu tarafından gönderilir.
/// </summary>
public class NotificationWorker(IServiceScopeFactory scopes, IOptions<NotificationOptions> options,
    TimeProvider clock, ILogger<NotificationWorker> logger) : BackgroundService
{
    private const int BatchSize = 25;
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.WorkerEnabled) return;
        var interval = TimeSpan.FromSeconds(Math.Max(5, options.Value.WorkerIntervalSeconds));
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Bildirim görevi çalışırken hata oluştu");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
        // Kuyruğa ekleme adımları ("henüz eklenmemiş mi?" diye bakıp ekler) birden fazla sunucuda aynı anda çalışırsa
        // aynı hatırlatma iki kez eklenebilir; bu yüzden tek sunucuda çalışır. Gönderim satır kiralamasıyla zaten güvenli.
        await Hosting.DistributedLock.RunExclusiveAsync(db, Hosting.DistributedLock.Names.NotificationScheduling, async () =>
        {
            await EnqueueRemindersAsync(db, scope.ServiceProvider.GetRequiredService<NotificationOutbox>(), ct);
            await EnqueueReviewRequestsAsync(db, scope.ServiceProvider.GetRequiredService<NotificationOutbox>(),
                scope.ServiceProvider.GetServices<INotificationChannel>(), scope.ServiceProvider.GetRequiredService<IOptions<SignupOptions>>().Value, ct);
            await scope.ServiceProvider.GetRequiredService<WaitlistNotifier>().ExpireHoldsAsync(ct);
            await CheckWaitlistsAsync(db, scope.ServiceProvider.GetRequiredService<WaitlistNotifier>(), ct);
        }, ct);
        await SendDueAsync(scope.ServiceProvider, ct);
    }

    /// <summary>
    /// Zamanı gelen bekleyen bildirimleri gönderir. <paramref name="tenantId"/> verilirse yalnızca o işletmeninkiler
    /// (testte diğer işletmelerin kuyruğuna dokunmamak için).
    /// </summary>
    public async Task SendDueAsync(IServiceProvider services, CancellationToken ct, int? tenantId = null) =>
        await SendDueAsync(services.GetRequiredService<OpenSlotDbContext>(), services.GetServices<INotificationChannel>().ToList(),
            services.GetRequiredService<SmsAccounts>(), services.GetRequiredService<NetgsmClient>(),
            services.GetRequiredService<WhatsAppService>(), services.GetRequiredService<NotificationOutbox>(), ct, tenantId);

    /// <summary>REZ-11: bekleyen kaydı olan işletmelerde yer açıldı mı? (İptal anındaki kontrolün yedeği.)</summary>
    private static async Task CheckWaitlistsAsync(OpenSlotDbContext db, WaitlistNotifier notifier, CancellationToken ct)
    {
        var tenantIds = await db.WaitlistEntries.AsNoTracking()
            .Where(w => w.Status == WaitlistStatus.Waiting)
            .Select(w => w.TenantId).Distinct().ToListAsync(ct);
        foreach (var id in tenantIds)
            await notifier.CheckTenantAsync(id, ct);
    }

    private async Task EnqueueRemindersAsync(OpenSlotDbContext db, NotificationOutbox outbox, CancellationToken ct)
    {
        var tenants = await db.Tenants.AsNoTracking()
            .Where(t => t.NotificationsEnabled && t.ReminderHours > 0)
            .Select(t => new { t.Id, t.TimeZone, t.ReminderHours, t.Plan, t.PlanUntil })
            .ToListAsync(ct);
        // Hatırlatma Pro özelliğidir.
        var today = SitePaymentEndpoints.Today(clock);
        tenants.RemoveAll(t => !Plans.PlanRules.IsPro(t.Plan, t.PlanUntil, today));

        var added = 0;
        foreach (var t in tenants)
        {
            var zone = TenantTime.Find(t.TimeZone) ?? TimeZoneInfo.Utc;
            var nowLocal = TenantTime.LocalNow(clock.GetUtcNow(), t.TimeZone);
            var windowEnd = nowLocal.AddHours(t.ReminderHours);

            var due = await db.Bookings
                .Include(b => b.Service).Include(b => b.Resources).ThenInclude(r => r.Resource)
                .Where(b => b.TenantId == t.Id && b.Status == BookingStatus.Confirmed
                            && b.Start > nowLocal && b.Start <= windowEnd
                            && !db.NotificationLogs.Any(l => l.BookingId == b.Id && l.Kind == NotificationKind.Reminder))
                .OrderBy(b => b.Start).Take(200)
                .ToListAsync(ct);

            foreach (var b in due)
            {
                var createdLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(b.CreatedAt, DateTimeKind.Utc), zone);
                if (!NotificationRules.ShouldRemind(b.Start, createdLocal, nowLocal, t.ReminderHours)) continue;
                await outbox.EnqueueAsync(b, NotificationKind.Reminder, ct);
                added++;
            }
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("{Count} rezervasyon için hatırlatma kuyruğa alındı", added);
        }
        db.ChangeTracker.Clear();
    }

    /// <summary>
    /// DEĞ-01: randevu bittikten <see cref="NotificationRules.ReviewDelay"/> sonra (en geç 2 gün içinde) müşteriye
    /// değerlendirme bağlantısı. Rezervasyon başına bir kez; iptal ve "gelmedi" hariç.
    /// </summary>
    private async Task EnqueueReviewRequestsAsync(OpenSlotDbContext db, NotificationOutbox outbox, IEnumerable<INotificationChannel> channels,
        SignupOptions options, CancellationToken ct)
    {
        if (!Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out _)
            || !(channels.Any(c => c.IsConfigured) || await db.TenantSmsAccounts.AnyAsync(a => a.Enabled, ct))) return;
        var tenants = await db.Tenants.AsNoTracking()
            .Where(t => t.NotificationsEnabled && t.ReviewRequestsEnabled && t.SuspendedAt == null)
            .Select(t => new { t.Id, t.TimeZone })
            .ToListAsync(ct);

        var added = 0;
        foreach (var t in tenants)
        {
            var nowLocal = TenantTime.LocalNow(clock.GetUtcNow(), t.TimeZone);
            var latestEnd = nowLocal - NotificationRules.ReviewDelay;
            var earliestEnd = nowLocal.AddDays(-2);
            var due = await db.Bookings
                .Include(b => b.Service).Include(b => b.Resources).ThenInclude(r => r.Resource)
                .Where(b => b.TenantId == t.Id && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Completed)
                            && b.End <= latestEnd && b.End > earliestEnd && b.Review == null
                            && !db.NotificationLogs.Any(l => l.BookingId == b.Id && l.Kind == NotificationKind.ReviewRequest))
                .OrderBy(b => b.End).Take(200)
                .ToListAsync(ct);
            foreach (var b in due)
            {
                b.ReviewToken ??= SignupTokens.NewShortToken();
                await outbox.EnqueueAsync(b, NotificationKind.ReviewRequest, ct, CareEndpoints.ReviewLink(options.PublicBaseUrl!, b.ReviewToken));
                added++;
            }
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("{Count} rezervasyon için değerlendirme isteği kuyruğa alındı", added);
        }
        db.ChangeTracker.Clear();
    }

    private async Task<bool> StartedAsync(OpenSlotDbContext db, NotificationLog log, CancellationToken ct)
    {
        var b = await db.Bookings.AsNoTracking().Where(x => x.Id == log.BookingId)
            .Select(x => new { x.Start, Zone = db.Tenants.Where(t => t.Id == x.TenantId).Select(t => t.TimeZone).First() }).FirstOrDefaultAsync(ct);
        return b is not null && b.Start <= TenantTime.LocalNow(clock.GetUtcNow(), b.Zone);
    }

    private async Task SendDueAsync(OpenSlotDbContext db, List<INotificationChannel> channels, SmsAccounts sms, NetgsmClient netgsm,
        WhatsAppService whatsApp, NotificationOutbox outbox, CancellationToken ct, int? tenantId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var due = await db.NotificationLogs.AsNoTracking()
            .Where(l => l.Status == NotificationStatus.Pending && l.NextAttemptAt <= now)
            .Where(l => tenantId == null || l.TenantId == tenantId)
            .OrderBy(l => l.NextAttemptAt).Take(BatchSize)
            .ToListAsync(ct);

        // E-postada işletmenin adı ve rengi görünür.
        var tenantIds = due.Where(l => l.Channel == NotificationChannelKind.Email).Select(l => l.TenantId).Distinct().ToList();
        var brands = tenantIds.Count == 0 ? new Dictionary<int, EmailBrand>() : await db.Tenants.AsNoTracking()
            .Where(t => tenantIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => new EmailBrand(t.Name, t.PrimaryColor), ct);

        foreach (var log in due)
        {
            // Kira: kaydı önce bu sunucuya ayır. Başka bir sunucu aynı kaydı aldıysa atla.
            var leased = await db.NotificationLogs
                .Where(l => l.Id == log.Id && l.Status == NotificationStatus.Pending && l.NextAttemptAt == log.NextAttemptAt)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.NextAttemptAt, now + Lease), ct);
            if (leased != 1) continue;

            // SMS işletmenin kendi Netgsm hesabıyla gider (geliştirmede hesap yoksa sahte SMS); diğer kanallar sunucu ayarıyla.
            // WhatsApp platformun numarasından; kurallar ve hata ayrımı WhatsAppService'te.
            Func<Task>? send = null;
            string? error = null, externalId = null;
            bool permanent = false, obsolete = false;
            try
            {
                if (log.Kind == NotificationKind.Reminder && await StartedAsync(db, log, ct))
                    (error, permanent, obsolete) = ("Randevu saati geçtiği için gönderilmedi.", true, true);
                else if (log.Channel == NotificationChannelKind.WhatsApp)
                    send = async () => externalId = await whatsApp.SendAsync(log, ct);
                else if (log.Channel == NotificationChannelKind.Sms && await sms.ForTenantAsync(log.TenantId, ct) is { } account)
                    send = () => netgsm.SendAsync(account, log.Recipient, log.Body, ct);
                else if (channels.FirstOrDefault(c => c.Kind == log.Channel && c.IsConfigured) is { } channel)
                    send = () => channel.SendAsync(new OutgoingMessage(log.Recipient, log.Subject, log.Body, brands.GetValueOrDefault(log.TenantId)), ct);
                else
                    error = log.Channel == NotificationChannelKind.Sms ? "SMS hesabı bağlı değil." : "Kanal yapılandırılmamış.";
                if (send is not null) await send();
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                error = ex.GetBaseException().Message;
                if (ex is WhatsAppException w) (permanent, obsolete) = (w.Permanent, w.Obsolete);
            }

            var attempts = log.Attempts + 1;
            var sentAt = clock.GetUtcNow().UtcDateTime;
            if (error is null)
            {
                await db.NotificationLogs.Where(l => l.Id == log.Id).ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Status, NotificationStatus.Sent)
                    .SetProperty(l => l.Attempts, attempts)
                    .SetProperty(l => l.SentAt, sentAt)
                    .SetProperty(l => l.ExternalId, string.IsNullOrEmpty(externalId) ? null : externalId)
                    .SetProperty(l => l.LastError, (string?)null), ct);
            }
            else
            {
                var failed = permanent || send is null || attempts >= NotificationRules.MaxAttempts;
                var next = sentAt + NotificationRules.RetryDelay(attempts);
                var message = error.Length > 1000 ? error[..1000] : error;
                await db.NotificationLogs.Where(l => l.Id == log.Id).ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Status, failed ? NotificationStatus.Failed : NotificationStatus.Pending)
                    .SetProperty(l => l.Attempts, attempts)
                    .SetProperty(l => l.NextAttemptAt, next)
                    .SetProperty(l => l.LastError, message), ct);
                logger.LogWarning("Bildirim #{Id} gönderilemedi (deneme {Attempt}): {Error}", log.Id, attempts, message);
                if (failed && !obsolete && log.Channel == NotificationChannelKind.WhatsApp)
                {
                    await outbox.FallBackToSmsAsync(log.Id, ct);
                    db.ChangeTracker.Clear();
                }
            }
        }
    }
}
