using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Api;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Signup;
using OpenSlot.Api.Sites;

namespace OpenSlot.Api.Plans;

/// <summary>
/// Paket bilgi e-postaları: deneme bitiyor / bitti, eski koşullar bitiyor, Ücretsiz pakette aylık randevu sayısı aşıldı.
/// Paketi değiştirmez: denemenin bitişi her istekte tarihten hesaplanır (<see cref="PlanRules.IsPro"/>).
/// Ayarlar: Plans__WorkerEnabled (varsayılan true), Plans__WorkerIntervalSeconds (varsayılan 600).
/// </summary>
public class PlanWorker(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock, ILogger<PlanWorker> logger) : BackgroundService
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Plans:WorkerEnabled", true)) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, config.GetValue("Plans:WorkerIntervalSeconds", 600))));
        do
        {
            try { await RunOnceAsync(stoppingToken); }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Paket bilgilendirme görevi çalışırken hata oluştu");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var mailer = scope.ServiceProvider.GetRequiredService<SignupMailer>();
        // Gönderilemiyorsa işaretlenmez de: e-posta ayarlandığında gider.
        if (!mailer.CanSendLinks) return;
        var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
        await using var exclusive = await Hosting.DistributedLock.TryAcquireAsync(db, Hosting.DistributedLock.Names.Plans, ct: ct);
        if (exclusive is null) return;

        var baseUrl = scope.ServiceProvider.GetRequiredService<IOptions<SignupOptions>>().Value.PublicBaseUrl!.TrimEnd('/');
        var sales = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<PricingOptions>>().CurrentValue.ContactEmail?.Trim();
        var today = SitePaymentEndpoints.Today(clock);
        var month = new DateOnly(today.Year, today.Month, 1);
        var tenants = await db.Tenants.AsNoTracking().Where(t => t.Plan != TenantPlan.Pro && t.SuspendedAt == null)
            .Select(t => new { t.Id, t.Name, t.Plan, t.PlanUntil, t.PlanNoticesSent, t.FreeLimitNoticeMonth, t.TimeZone }).ToListAsync(ct);

        foreach (var t in tenants)
        {
            var values = new Dictionary<string, string>
            {
                ["{isletme}"] = t.Name, ["{baglanti}"] = $"{baseUrl}/panel/#/paket",
                ["{tarih}"] = t.PlanUntil?.ToString("d MMMM yyyy", Tr) ?? ""
            };
            if (PlanRules.DueNotice(t.Plan, t.PlanUntil, t.PlanNoticesSent, today) is { } notice)
            {
                var kind = notice switch
                {
                    PlanNotices.TrialEnding => PlatformEmailKind.TrialEnding,
                    PlanNotices.TrialEnded => PlatformEmailKind.TrialEnded,
                    _ => PlatformEmailKind.LegacyEnding
                };
                if (await SendAsync(db, mailer, t.Id, kind, values, notice == PlanNotices.LegacyEnding ? sales : null, ct))
                    await db.Tenants.Where(x => x.Id == t.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.PlanNoticesSent, t.PlanNoticesSent | notice), ct);
            }

            if (t.FreeLimitNoticeMonth != month && !PlanRules.IsPro(t.Plan, t.PlanUntil, today))
            {
                var count = await PlanAccess.BookingsThisMonthAsync(db, clock, t.Id, t.TimeZone, ct);
                if (count <= PlanRules.FreeMonthlyBookings) continue;
                values["{sayi}"] = count.ToString(Tr);
                values["{sinir}"] = PlanRules.FreeMonthlyBookings.ToString(Tr);
                if (await SendAsync(db, mailer, t.Id, PlatformEmailKind.FreeLimit, values, null, ct))
                    await db.Tenants.Where(x => x.Id == t.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.FreeLimitNoticeMonth, month), ct);
            }
        }
    }

    /// <summary>Sahiplere (ve verilirse satış adresine) gönderir. En az biri gittiyse ya da alıcı yoksa true: tekrar denenmez.</summary>
    private async Task<bool> SendAsync(OpenSlotDbContext db, SignupMailer mailer, int tenantId, PlatformEmailKind kind,
        Dictionary<string, string> values, string? alsoTo, CancellationToken ct)
    {
        var recipients = await db.Users.AsNoTracking().Where(u => u.TenantId == tenantId && u.Role == UserRole.Owner && u.IsActive)
            .Select(u => new { u.Name, u.Email }).ToListAsync(ct);
        if (!string.IsNullOrEmpty(alsoTo)) recipients.Add(new { Name = "OpenSlot", Email = alsoTo });
        var sent = recipients.Count == 0;
        foreach (var r in recipients)
        {
            try
            {
                values["{ad}"] = r.Name;
                await mailer.SendAsync(await PlatformEmails.RenderAsync(db, kind, r.Email, values, ct), ct);
                sent = true;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "İşletme {TenantId}: {Kind} e-postası gönderilemedi", tenantId, kind);
            }
        }
        return sent;
    }
}
