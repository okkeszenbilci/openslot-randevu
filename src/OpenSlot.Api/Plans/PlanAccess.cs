using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Api;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;

namespace OpenSlot.Api.Plans;

/// <summary>Paket kurallarının veritabanı tarafı: işletme Pro mu, hangi kaynaklar açık, bu ay kaç randevu alındı.</summary>
public static class PlanAccess
{
    public static async Task<bool> IsProAsync(OpenSlotDbContext db, TimeProvider clock, int tenantId, CancellationToken ct = default)
    {
        var t = await db.Tenants.AsNoTracking().Where(x => x.Id == tenantId).Select(x => new { x.Plan, x.PlanUntil }).FirstAsync(ct);
        return PlanRules.IsPro(t.Plan, t.PlanUntil, SitePaymentEndpoints.Today(clock));
    }

    /// <summary>Paket yüzünden yeni randevu almayan aktif kaynaklar (Pro'da boş).</summary>
    public static async Task<HashSet<int>> LockedResourcesAsync(OpenSlotDbContext db, TimeProvider clock, int tenantId, CancellationToken ct = default)
    {
        if (await IsProAsync(db, clock, tenantId, ct)) return [];
        var active = await db.Resources.AsNoTracking().Where(r => r.TenantId == tenantId && r.IsActive)
            .Select(r => new { r.Id, r.ResourceTypeId, r.SortOrder }).ToListAsync(ct);
        var open = PlanRules.OpenOnFree(active.Select(r => (r.Id, r.ResourceTypeId, r.SortOrder)));
        return active.Select(r => r.Id).Where(id => !open.Contains(id)).ToHashSet();
    }

    /// <summary>Bu ay oluşturulan ve iptal edilmemiş randevular.</summary>
    public static Task<int> BookingsThisMonthAsync(OpenSlotDbContext db, TimeProvider clock, int tenantId, string timeZone, CancellationToken ct = default)
    {
        var from = PlanRules.MonthStartUtc(clock.GetUtcNow(), TenantTime.Find(timeZone) ?? TimeZoneInfo.Utc);
        return db.Bookings.CountAsync(b => b.TenantId == tenantId && b.CreatedAt >= from && b.Status != BookingStatus.Cancelled, ct);
    }

    /// <summary>Paketin izin vermediği işlem: 403 ve code = "plan" (panel Pro önerisini gösterir).</summary>
    public static IResult Refuse(string message) =>
        Results.Json(new { error = message, code = "plan" }, statusCode: StatusCodes.Status403Forbidden);

    /// <summary>
    /// Ücretsiz pakette aynı türden ikinci aktif kaynağa izin verilmez; engel yoksa null.
    /// <paramref name="exceptId"/>: düzenlenen kaynağın kendisi.
    /// </summary>
    public static async Task<IResult?> CheckResourceLimitAsync(OpenSlotDbContext db, TimeProvider clock, int tenantId, int typeId,
        int? exceptId = null, CancellationToken ct = default)
    {
        if (await IsProAsync(db, clock, tenantId, ct)) return null;
        var type = await db.ResourceTypes.AsNoTracking().Where(x => x.Id == typeId).Select(x => x.Name).FirstOrDefaultAsync(ct);
        return await db.Resources.AnyAsync(r => r.TenantId == tenantId && r.ResourceTypeId == typeId && r.IsActive && r.Id != exceptId, ct)
            ? Refuse($"Ücretsiz pakette her türden bir aktif kaynak olabilir ({type}). Daha fazlası için Pro'ya geçin.")
            : null;
    }

    /// <summary>Yalnızca Pro'da açık olan uç nokta. TenantFilter'dan sonra çalışır.</summary>
    public static RouteHandlerBuilder RequirePro(this RouteHandlerBuilder builder, string feature) =>
        builder.AddEndpointFilter(async (ctx, next) =>
        {
            var http = ctx.HttpContext;
            var services = http.RequestServices;
            return await IsProAsync(services.GetRequiredService<OpenSlotDbContext>(), services.GetRequiredService<TimeProvider>(),
                http.TenantId(), http.RequestAborted)
                ? await next(ctx)
                : Refuse($"{feature} Pro paketinde kullanılabilir.");
        });
}
