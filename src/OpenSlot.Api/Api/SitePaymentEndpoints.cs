using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Sites;

namespace OpenSlot.Api.Api;

public record SitePaymentDto(decimal? Amount, int? Months, DateOnly? PaidOn, string? Note);

/// <summary>
/// Paketlerin (Pro, Pro + Site, eski site paketleri) ödeme takibi. Online ödeme yok: platform yöneticisi aldığı ödemeyi (havale, nakit) elle
/// kaydeder; her kayıt bir dönemi uzatır. Süresi geçen paket kendiliğinden kapanmaz, konsolda "gecikti" olarak görünür.
/// </summary>
public static class SitePaymentEndpoints
{
    /// <summary>Bitişe bu kadar gün kala "yaklaşıyor" sayılır.</summary>
    public const int SoonDays = 7;

    /// <summary>Ücretli bir paket açık mı: Pro (site olsun olmasın) ya da eski koşullarda site paketi.</summary>
    public static bool Billable(TenantPlan plan, SitePlan site) => plan == TenantPlan.Pro || site != SitePlan.None;

    /// <summary>Ödeme kaydındaki paket: pro, prosite ya da eski site paketleri basic / professional.</summary>
    public static string PackageName(TenantPlan plan, SitePlan site) =>
        plan != TenantPlan.Pro ? SiteEndpoints.PlanName(site) : site == SitePlan.None ? "pro" : "prosite";

    /// <summary>Ödeme durumu: none (ücretli paket yok), unrecorded (ödeme kaydı yok), paid, expiring, overdue.</summary>
    public static string Status(TenantPlan plan, SitePlan site, DateOnly? paidUntil, DateOnly today) =>
        !Billable(plan, site) ? "none"
        : paidUntil is not { } until ? "unrecorded"
        : until < today ? "overdue"
        : until <= today.AddDays(SoonDays) ? "expiring"
        : "paid";

    /// <summary>Platformun bugünü (Türkiye saatiyle).</summary>
    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Zone).DateTime);

    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(Tenant.DefaultTimeZone);

    public static void MapSitePayments(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization();

        admin.MapGet("/tenants/{id:int}/site-payments", async (int id, OpenSlotDbContext db, TimeProvider clock,
            IOptionsMonitor<PricingOptions> pricing, CancellationToken ct) =>
        {
            var t = await db.Tenants.AsNoTracking().Where(x => x.Id == id)
                .Select(x => new { x.Plan, x.SitePlan, x.SitePaidUntil }).FirstOrDefaultAsync(ct);
            if (t is null) return Results.NotFound(new { error = "İşletme bulunamadı." });
            var payments = await db.SitePayments.AsNoTracking().Where(p => p.TenantId == id)
                .OrderByDescending(p => p.ValidUntil).ThenByDescending(p => p.Id).ToListAsync(ct);
            var today = Today(clock);
            var p = pricing.CurrentValue;
            return Results.Ok(new
            {
                plan = PackageName(t.Plan, t.SitePlan),
                paidUntil = t.SitePaidUntil,
                status = Status(t.Plan, t.SitePlan, t.SitePaidUntil, today),
                // Yeni kaydın önerilen tutarı ve başlangıcı (yönetici değiştirebilir).
                monthlyPrice = PackageName(t.Plan, t.SitePlan) switch
                {
                    "pro" => p.Pro,
                    "prosite" => p.ProSite,
                    "basic" => p.SiteBasicMonthly,
                    "professional" => p.SiteProfessionalMonthly,
                    _ => null
                },
                nextFrom = NextFrom(t.SitePaidUntil, today),
                payments = payments.Select(Row)
            });
        }).RequireRole(UserRole.PlatformAdmin);

        admin.MapPost("/tenants/{id:int}/site-payments", async (int id, SitePaymentDto dto, HttpContext http, OpenSlotDbContext db,
            TimeProvider clock, CancellationToken ct) =>
        {
            var tenant = await db.Tenants.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (tenant is null) return Results.NotFound(new { error = "İşletme bulunamadı." });
            if (!Billable(tenant.Plan, tenant.SitePlan))
                return Results.BadRequest(new { error = "Önce işletmenin ücretli paketini açın; ödeme açık pakete kaydedilir.", code = "plan" });
            if (dto.Amount is not { } amount || amount < 0 || amount > 1_000_000)
                return Results.BadRequest(new { error = "Tutar 0 ile 1.000.000 arasında olmalı." });
            if (dto.Months is not { } months || months is < 1 or > 24)
                return Results.BadRequest(new { error = "Süre 1–24 ay olmalı." });
            var today = Today(clock);
            var paidOn = dto.PaidOn ?? today;
            if (paidOn > today || paidOn < today.AddYears(-2))
                return Results.BadRequest(new { error = "Ödeme tarihi bugünden ileri ya da iki yıldan eski olamaz." });
            var note = dto.Note?.Trim();
            if (note is { Length: > 300 }) return Results.BadRequest(new { error = "Not en fazla 300 karakter olabilir." });

            var from = NextFrom(tenant.SitePaidUntil, today);
            var payment = new SitePayment
            {
                TenantId = id, Plan = tenant.SitePlan, TenantPlan = tenant.Plan, Amount = decimal.Round(amount, 2), PaidOn = paidOn,
                ValidFrom = from, ValidUntil = from.AddMonths(months).AddDays(-1),
                Note = string.IsNullOrEmpty(note) ? null : note, RecordedByUserId = http.UserId()
            };
            db.SitePayments.Add(payment);
            tenant.SitePaidUntil = payment.ValidUntil;
            http.Items["TenantId"] = id;
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/admin/site-payments/{payment.Id}", new
            {
                payment = Row(payment), paidUntil = tenant.SitePaidUntil,
                status = Status(tenant.Plan, tenant.SitePlan, tenant.SitePaidUntil, today)
            });
        }).RequireRole(UserRole.PlatformAdmin);

        // Yanlış girilen kaydı silme: geçerlilik kalan kayıtlardan yeniden hesaplanır.
        admin.MapDelete("/site-payments/{pid:int}", async (int pid, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
        {
            var payment = await db.SitePayments.FirstOrDefaultAsync(p => p.Id == pid, ct);
            if (payment is null) return Results.NotFound(new { error = "Ödeme kaydı bulunamadı." });
            var tenant = await db.Tenants.FirstAsync(t => t.Id == payment.TenantId, ct);
            db.SitePayments.Remove(payment);
            tenant.SitePaidUntil = await db.SitePayments.Where(p => p.TenantId == tenant.Id && p.Id != pid)
                .MaxAsync(p => (DateOnly?)p.ValidUntil, ct);
            http.Items["TenantId"] = tenant.Id;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin);
    }

    /// <summary>Yeni dönemin başlangıcı: süre bitmediyse bitişin ertesi günü, bittiyse (ya da hiç yoksa) bugün.</summary>
    private static DateOnly NextFrom(DateOnly? paidUntil, DateOnly today) =>
        paidUntil is { } until && until >= today ? until.AddDays(1) : today;

    private static object Row(SitePayment p) => new
    {
        p.Id, plan = PackageName(p.TenantPlan, p.Plan), p.Amount, p.PaidOn, p.ValidFrom, p.ValidUntil, p.Note, p.CreatedAt
    };
}
