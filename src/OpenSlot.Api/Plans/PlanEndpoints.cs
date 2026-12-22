using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Api;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Sites;

namespace OpenSlot.Api.Plans;

public record TenantPlanDto(string? Plan, DateOnly? Until);

/// <summary>Randevu sistemi paketi: işletmenin panelinde durum, platform konsolunda değiştirme.</summary>
public static class PlanEndpoints
{
    public static void MapPlans(this IEndpointRouteBuilder app)
    {
        var tenant = app.MapGroup("/api/t/{slug}").AddEndpointFilter<TenantFilter>();
        tenant.MapGet("/plan", async (HttpContext http, OpenSlotDbContext db, TimeProvider clock,
            IOptionsMonitor<PricingOptions> pricing, CancellationToken ct) =>
        {
            var tid = http.TenantId();
            var t = await db.Tenants.AsNoTracking().Where(x => x.Id == tid)
                .Select(x => new { x.Plan, x.PlanUntil, x.SitePlan, x.SitePaidUntil, x.RequestedSitePlan, x.SitePlanRequestedAt, x.TimeZone }).FirstAsync(ct);
            var today = SitePaymentEndpoints.Today(clock);
            var p = pricing.CurrentValue;
            var locked = await PlanAccess.LockedResourcesAsync(db, clock, tid, ct);
            return Results.Ok(new
            {
                plan = PlanRules.Name(t.Plan),
                isPro = PlanRules.IsPro(t.Plan, t.PlanUntil, today),
                until = t.PlanUntil,
                daysLeft = t.PlanUntil is { } u ? Math.Max(0, u.DayNumber - today.DayNumber) : (int?)null,
                site = SiteEndpoints.PlanName(t.SitePlan),
                paidUntil = t.Plan == TenantPlan.Pro ? t.SitePaidUntil : null,
                requested = t.RequestedSitePlan is { } r ? SitePlanRequests.Name(r) : null,
                requestedAt = t.SitePlanRequestedAt,
                bookingsThisMonth = await PlanAccess.BookingsThisMonthAsync(db, clock, tid, t.TimeZone, ct),
                monthlyLimit = PlanRules.FreeMonthlyBookings,
                lockedResources = locked.Count,
                prices = new { pro = p.Pro, proSite = p.ProSite, contactEmail = string.IsNullOrWhiteSpace(p.ContactEmail) ? null : p.ContactEmail.Trim() }
            });
        }).WithTags("Paket").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // Yönetici paketi belirler. Ödeme sistem dışında alınır ve ayrıca kaydedilir (SitePaymentEndpoints).
        app.MapPut("/api/admin/tenants/{id:int}/plan", async (int id, TenantPlanDto dto, HttpContext http, OpenSlotDbContext db,
            TimeProvider clock, CancellationToken ct) =>
        {
            var today = SitePaymentEndpoints.Today(clock);
            (TenantPlan Plan, SitePlan? Site, DateOnly? Until)? wanted = dto.Plan?.Trim().ToLowerInvariant() switch
            {
                "free" => (TenantPlan.Free, SitePlan.None, null),
                "trial" => (TenantPlan.Trial, null, dto.Until ?? today.AddDays(PlanRules.TrialDays)),
                "pro" => (TenantPlan.Pro, SitePlan.None, null),
                "prosite" => (TenantPlan.Pro, SitePlan.Professional, null),
                "legacy" => (TenantPlan.Legacy, null, dto.Until ?? today.AddYears(1)),
                _ => null
            };
            if (wanted is not { } w) return Results.BadRequest(new { error = "Paket free, trial, pro, prosite ya da legacy olmalı." });
            var t = await db.Tenants.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t is null) return Results.NotFound(new { error = "İşletme bulunamadı." });
            if (w.Site == SitePlan.None && await db.TenantDomains.AnyAsync(d => d.TenantId == id, ct))
                return Results.Conflict(new { error = "Bu pakette web sitesi yok. Önce işletmenin kendi alan adlarını silin.", code = "domains" });
            t.Plan = w.Plan;
            t.PlanUntil = w.Until;
            t.PlanNoticesSent = PlanNotices.None;
            if (w.Site is { } site) t.SitePlan = site;
            // Yönetici paketi belirledi: bekleyen talep karşılandı (ya da reddedildi) sayılır.
            t.RequestedSitePlan = null;
            t.SitePlanRequestedAt = null;
            http.Items["TenantId"] = id;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { plan = PlanRules.Name(t.Plan), until = t.PlanUntil, sitePlan = SiteEndpoints.PlanName(t.SitePlan) });
        }).WithTags("Admin").RequireRole(UserRole.PlatformAdmin);
    }
}
