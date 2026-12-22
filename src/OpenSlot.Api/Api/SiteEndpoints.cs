using System.Net;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Sites;

namespace OpenSlot.Api.Api;

public record AddDomainDto(string? Host);
public record SitePlanDto(string? Plan);
public record SitePlanRequestDto(string? Plan);

/// <summary>
/// İşletme sitelerinin alan adları.
/// <list type="bullet">
/// <item>Platform yöneticisi işletmeye alan adı ekler, DNS'i doğrular, siler (<c>/api/admin/...</c>, denetim kaydına düşer).</item>
/// <item>Site şablonu gelen alan adından işletmeyi bulur (<c>GET /api/sites/resolve?host=</c>, herkese açık).</item>
/// <item>Ters vekil (Caddy) sertifika almadan önce alan adının bize ait olup olmadığını sorar
/// (<c>GET /internal/domains/check?domain=</c>, yalnızca iç ağdan). Böylece başkası kendi alan adını sunucumuza
/// yönlendirip sertifika aldıramaz.</item>
/// </list>
/// </summary>
public static class SiteEndpoints
{
    public static void MapSites(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization();

        admin.MapGet("/tenants/{id:int}/domains", async (int id, OpenSlotDbContext db, IOptionsMonitor<SiteOptions> options) =>
        {
            var t = await db.Tenants.AsNoTracking().Where(x => x.Id == id)
                .Select(x => new { x.Id, x.Slug, x.SitePlan, x.RequestedSitePlan, x.SitePlanRequestedAt }).FirstOrDefaultAsync();
            if (t is null) return Results.NotFound(new { error = "İşletme bulunamadı." });
            var domains = await db.TenantDomains.AsNoTracking().Where(d => d.TenantId == id).OrderBy(d => d.Host).ToListAsync();
            var o = options.CurrentValue;
            var baseDomain = o.NormalizedBaseDomain;
            var primary = t.SitePlan == SitePlan.None ? null : PrimaryHost(t.Slug, domains, o);
            return Results.Ok(new
            {
                plan = PlanName(t.SitePlan),
                requested = t.RequestedSitePlan is { } r ? SitePlanRequests.Name(r) : null,
                requestedAt = t.SitePlanRequestedAt,
                domains = domains.Select(Row),
                setup = new
                {
                    addresses = o.Addresses.Select(a => a.ToString()),
                    cnameTarget = o.CnameTarget,
                    subdomain = baseDomain is null ? null : $"{t.Slug}.{baseDomain}",
                    maxDomains = o.MaxDomainsPerTenant,
                    // Bağlantılar için kök adres biçimi: {host} yerine alan adı yazılır (protokol ve port ayardan).
                    urlTemplate = o.SiteUrl("{host}"),
                    siteUrl = primary is null ? null : o.SiteUrl(primary),
                    adminUrl = primary is null ? null : o.SiteUrl(primary) + "/yonetim"
                }
            });
        }).RequireRole(UserRole.PlatformAdmin);

        admin.MapPost("/tenants/{id:int}/domains", async (int id, AddDomainDto dto, HttpContext http, OpenSlotDbContext db,
            DomainVerifier verifier, IOptionsMonitor<SiteOptions> options, TimeProvider clock, CancellationToken ct) =>
        {
            var plan = await db.Tenants.AsNoTracking().Where(x => x.Id == id).Select(x => (SitePlan?)x.SitePlan).FirstOrDefaultAsync(ct);
            if (plan is null) return Results.NotFound(new { error = "İşletme bulunamadı." });
            if (plan != SitePlan.Professional)
                return Results.BadRequest(new { error = "Kendi alan adı Pro + Site (eski koşullarda Profesyonel) pakette kullanılabilir. Önce işletmenin paketini değiştirin.", code = "plan" });
            http.Items["TenantId"] = id;
            return await AddDomainAsync(id, dto.Host, db, verifier, options.CurrentValue, clock,
                d => $"/api/admin/domains/{d.Id}", ct);
        }).RequireRole(UserRole.PlatformAdmin);

        // Site paketi (eski koşullardaki işletmeler; yeni paketler PUT .../plan ile açılır): Profesyonel pakette işletme sahibi kendi alan adını ekleyebilir. Ödeme sistem dışında alınır.
        admin.MapPut("/tenants/{id:int}/site-plan", async (int id, SitePlanDto dto, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
        {
            if (!Enum.TryParse<SitePlan>(dto.Plan, ignoreCase: true, out var plan) || !Enum.IsDefined(plan) || int.TryParse(dto.Plan, out _))
                return Results.BadRequest(new { error = "Paket None, Basic ya da Professional olmalı." });
            var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Id == id, ct);
            if (tenant is null) return Results.NotFound(new { error = "İşletme bulunamadı." });
            // Profesyonel'den inerken kendi alan adları önce silinmeli: aksi halde site ücretli adreste açık kalırdı.
            if (plan != SitePlan.Professional && await db.TenantDomains.AnyAsync(d => d.TenantId == id, ct))
                return Results.Conflict(new { error = plan == SitePlan.None
                    ? "Siteyi kapatmadan önce işletmenin kendi alan adlarını silin."
                    : "Temel pakete geçmeden önce işletmenin kendi alan adlarını silin.", code = "domains" });
            tenant.SitePlan = plan;
            // Yönetici paketi belirledi: işletmenin bekleyen talebi karşılandı (ya da reddedildi) sayılır.
            tenant.RequestedSitePlan = null;
            tenant.SitePlanRequestedAt = null;
            http.Items["TenantId"] = id;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { plan = PlanName(plan) });
        }).RequireRole(UserRole.PlatformAdmin);

        admin.MapPost("/domains/{id:int}/verify", async (int id, HttpContext http, OpenSlotDbContext db, DomainVerifier verifier,
            TimeProvider clock, CancellationToken ct) =>
        {
            var domain = await db.TenantDomains.FirstOrDefaultAsync(d => d.Id == id, ct);
            if (domain is null) return Results.NotFound(new { error = "Alan adı bulunamadı." });
            await ApplyCheckAsync(domain, verifier, clock, ct);
            http.Items["TenantId"] = domain.TenantId;
            await db.SaveChangesAsync(ct);
            return Results.Ok(Row(domain));
        }).RequireRole(UserRole.PlatformAdmin);

        admin.MapDelete("/domains/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
        {
            var domain = await db.TenantDomains.FirstOrDefaultAsync(d => d.Id == id, ct);
            if (domain is null) return Results.NotFound(new { error = "Alan adı bulunamadı." });
            db.TenantDomains.Remove(domain);
            http.Items["TenantId"] = domain.TenantId;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin);

        app.MapGet("/api/sites/resolve", async (string? host, OpenSlotDbContext db, IOptionsMonitor<SiteOptions> options, CancellationToken ct) =>
        {
            var site = await ResolveAsync(host, db, options.CurrentValue, ct);
            if (site is null) return Results.NotFound(new { error = "Bu alan adına bağlı bir işletme yok." });
            return Results.Ok(site);
        }).WithTags("Siteler").RequireRateLimiting(RateLimits.PublicRead);

        app.MapGet("/internal/domains/check", async (string? domain, HttpContext http, OpenSlotDbContext db,
            IOptionsMonitor<SiteOptions> options, CancellationToken ct) =>
        {
            if (!IsInternal(http.Connection.RemoteIpAddress)) return Results.NotFound();
            return await ResolveAsync(domain, db, options.CurrentValue, ct) is null ? Results.NotFound() : Results.Ok();
        }).ExcludeFromDescription();

        // İşletme sitesinin içeriği tek seferde: işletme bilgileri, hizmetler ve fiyatlar, ekip, çalışma saatleri, puan.
        // Hepsi zaten widget'ta ya da işletmenin kendi yayınladığı bilgiler; müşteri verisi (ad, yorum metni) içermez.
        // Tanıtım sayfası: paketlerin fiyatı (ayardan; boşsa null), sınırlar ve canlı önizlemenin adresi.
        app.MapGet("/api/pricing", (IOptionsMonitor<PricingOptions> pricing, IOptionsMonitor<SiteOptions> sites) =>
        {
            var p = pricing.CurrentValue;
            return Results.Ok(new
            {
                currency = "TRY",
                proMonthly = p.Pro,
                proSiteMonthly = p.ProSite,
                trialDays = OpenSlot.Api.Plans.PlanRules.TrialDays,
                freeBookings = OpenSlot.Api.Plans.PlanRules.FreeMonthlyBookings,
                contactEmail = string.IsNullOrWhiteSpace(p.ContactEmail) ? null : p.ContactEmail.Trim(),
                maxDomains = sites.CurrentValue.MaxDomainsPerTenant,
                previewUrl = sites.CurrentValue.PreviewOrigin
            });
        }).WithTags("Siteler").RequireRateLimiting(RateLimits.PublicRead);

        var tenant = app.MapGroup("/api/t/{slug}").AddEndpointFilter<TenantFilter>();
        tenant.MapGet("/site", async (HttpContext http, OpenSlotDbContext db, TimeProvider clock, CancellationToken ct) =>
                Results.Ok(await SiteProfileAsync(http.TenantId(), db, clock, ct)))
            .WithTags("Siteler").RequireRateLimiting(RateLimits.PublicRead);

        // İşletme sahibinin panelinde "Web sitem": sitenin açıldığı adresler ve site yönetimi bağlantısı.
        tenant.MapGet("/site/addresses", async (HttpContext http, OpenSlotDbContext db, IOptionsMonitor<SiteOptions> options,
            IOptionsMonitor<PricingOptions> pricingOptions, CancellationToken ct) =>
        {
            var tid = http.TenantId();
            var info = await db.Tenants.AsNoTracking().Where(t => t.Id == tid)
                .Select(t => new { t.Slug, t.Plan, t.SitePlan, t.RequestedSitePlan, t.SitePlanRequestedAt, t.SitePaidUntil }).FirstAsync(ct);
            var slug = info.Slug;
            var domains = await db.TenantDomains.AsNoTracking().Where(d => d.TenantId == tid)
                .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id).ToListAsync(ct);
            var o = options.CurrentValue;
            var baseDomain = o.NormalizedBaseDomain;
            var subdomain = baseDomain is null ? null : $"{slug}.{baseDomain}";
            var open = info.SitePlan != SitePlan.None;
            var primary = open ? PrimaryHost(slug, domains, o) : null;
            var pricing = pricingOptions.CurrentValue;
            return Results.Ok(new
            {
                url = primary is null ? null : o.SiteUrl(primary),
                adminUrl = primary is null ? null : o.SiteUrl(primary) + "/yonetim",
                subdomain = subdomain is null || !open ? null : new { host = subdomain, url = o.SiteUrl(subdomain) },
                plan = PlanName(info.SitePlan),
                // Eski koşullar: site paketleri Temel / Profesyonel, bugünkü fiyatıyla. Diğerlerinde site Pro + Site ile gelir.
                legacy = info.Plan == TenantPlan.Legacy,
                requested = info.RequestedSitePlan is { } r ? SitePlanRequests.Name(r) : null,
                requestedAt = info.SitePlanRequestedAt,
                // Paketin ödendiği son gün (yönetici ödemeyi kaydettiyse).
                paidUntil = open ? info.SitePaidUntil : null,
                previewUrl = o.PreviewOrigin,
                // Site kapalıyken sahibe paketler ve iletişim gösterilir (fiyat girilmemişse null).
                prices = new
                {
                    basic = pricing.SiteBasicMonthly is > 0 ? pricing.SiteBasicMonthly : null,
                    professional = pricing.SiteProfessionalMonthly is > 0 ? pricing.SiteProfessionalMonthly : null,
                    proSite = pricing.ProSite,
                    contactEmail = string.IsNullOrWhiteSpace(pricing.ContactEmail) ? null : pricing.ContactEmail.Trim()
                },
                domains = domains.Select(d => new
                {
                    d.Id, d.Host, display = DomainNames.Display(d.Host),
                    status = d.Status == DomainStatus.Active ? "active" : "pending",
                    url = o.SiteUrl(d.Host), d.LastCheckedAt, d.LastError
                }),
                setup = new
                {
                    addresses = o.Addresses.Select(a => a.ToString()),
                    cnameTarget = o.CnameTarget,
                    maxDomains = o.MaxDomainsPerTenant
                }
            });
        }).WithTags("Siteler").RequireTenantRole(UserRole.Owner);

        // İşletme sahibi paket (Pro, Pro + Site; eski koşullarda site paketi) ister ya da talebini geri alır ("none"). Ödeme sistemde alınmaz: talep konsolda görünür,
        // satış e-postası ayarlıysa oraya da bildirilir; yönetici paketi açınca talep kapanır.
        tenant.MapPut("/site/request", async (SitePlanRequestDto dto, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
        {
            var tid = http.TenantId();
            var t = await db.Tenants.FirstAsync(x => x.Id == tid, ct);
            if (!SitePlanRequests.TryParse(dto.Plan, t.Plan == TenantPlan.Legacy, out var wanted))
                return Results.BadRequest(new { error = SitePlanRequests.InvalidMessage });
            if (wanted is { } w && SitePlanRequests.IsCurrent(w, t.Plan, t.SitePlan))
                return Results.BadRequest(new { error = $"İşletmeniz zaten {SitePlanRequests.Label(w)} pakette.", code = "same" });
            var changed = t.RequestedSitePlan != wanted;
            t.RequestedSitePlan = wanted;
            t.SitePlanRequestedAt = wanted is null ? null : changed ? DateTime.UtcNow : t.SitePlanRequestedAt;
            await db.SaveChangesAsync(ct);
            if (changed && wanted is { } plan)
            {
                var me = await db.Users.AsNoTracking().Where(u => u.Id == http.UserId()).Select(u => new { u.Name, u.Email, u.Phone }).FirstAsync(ct);
                await http.RequestServices.GetRequiredService<OpenSlot.Api.Telegram.TelegramAlerts>().PlanRequestAsync(t.Id, t.Name, SitePlanRequests.Label(plan));
                await SitePlanRequests.NotifyAsync(http.RequestServices, t, me.Name, me.Email, me.Phone, plan, atSignup: false, ct);
            }
            return Results.Ok(new { requested = wanted is { } r ? SitePlanRequests.Name(r) : null, requestedAt = t.SitePlanRequestedAt });
        }).WithTags("Siteler").RequireTenantRole(UserRole.Owner).RequireRateLimiting(RateLimits.PublicWrite);

        // İşletme sahibi kendi alan adını ekler, DNS'ini denetler, siler (yalnızca Profesyonel paket; silmek her pakette).
        // DNS sorgusu yaptığı için ekleme ve denetleme hız sınırlı.
        tenant.MapPost("/site/domains", async (AddDomainDto dto, HttpContext http, OpenSlotDbContext db, DomainVerifier verifier,
            IOptionsMonitor<SiteOptions> options, TimeProvider clock, CancellationToken ct) =>
        {
            var tid = http.TenantId();
            var plan = await db.Tenants.AsNoTracking().Where(t => t.Id == tid).Select(t => t.SitePlan).FirstAsync(ct);
            if (plan != SitePlan.Professional)
                return Results.Json(new { error = "Kendi alan adınızı kullanmak için Pro + Site (eski koşullarda Profesyonel) pakete geçmeniz gerekir.", code = "plan" },
                    statusCode: StatusCodes.Status403Forbidden);
            return await AddDomainAsync(tid, dto.Host, db, verifier, options.CurrentValue, clock, d => $"{http.Request.Path}/{d.Id}", ct);
        }).WithTags("Siteler").RequireTenantRole(UserRole.Owner).RequireRateLimiting(RateLimits.PublicWrite);

        tenant.MapPost("/site/domains/{id:int}/verify", async (int id, HttpContext http, OpenSlotDbContext db, DomainVerifier verifier,
            TimeProvider clock, CancellationToken ct) =>
        {
            var domain = await db.TenantDomains.FirstOrDefaultAsync(d => d.Id == id && d.TenantId == http.TenantId(), ct);
            if (domain is null) return Results.NotFound(new { error = "Alan adı bulunamadı." });
            await ApplyCheckAsync(domain, verifier, clock, ct);
            await db.SaveChangesAsync(ct);
            return Results.Ok(Row(domain));
        }).WithTags("Siteler").RequireTenantRole(UserRole.Owner).RequireRateLimiting(RateLimits.PublicWrite);

        tenant.MapDelete("/site/domains/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
        {
            var domain = await db.TenantDomains.FirstOrDefaultAsync(d => d.Id == id && d.TenantId == http.TenantId(), ct);
            if (domain is null) return Results.NotFound(new { error = "Alan adı bulunamadı." });
            db.TenantDomains.Remove(domain);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).WithTags("Siteler").RequireTenantRole(UserRole.Owner);
    }

    /// <summary>Site şablonlarının kullandığı herkese açık işletme profili.</summary>
    public static async Task<object> SiteProfileAsync(int tenantId, OpenSlotDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var t = await db.Tenants.AsNoTracking().FirstAsync(x => x.Id == tenantId, ct);
        var services = await db.Services.AsNoTracking().Where(x => x.TenantId == tenantId && x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.Description, x.DurationMinutes, x.Price, TypeIds = x.Requirements.Select(r => r.ResourceTypeId).ToList() })
            .ToListAsync(ct);
        var requiredTypes = services.SelectMany(s => s.TypeIds).ToHashSet();
        var resources = await db.Resources.AsNoTracking()
            .Where(r => r.TenantId == tenantId && r.IsActive && requiredTypes.Contains(r.ResourceTypeId))
            .OrderBy(r => r.SortOrder).ThenBy(r => r.Id)
            .Select(r => new { r.Id, r.Name, r.Description, r.PhotoUrl, r.ResourceTypeId, Type = r.ResourceType!.Name })
            .ToListAsync(ct);
        // Ücretsiz pakette yeni randevu almayan kişi sitede de gösterilmez.
        var locked = await OpenSlot.Api.Plans.PlanAccess.LockedResourcesAsync(db, clock, tenantId, ct);
        resources.RemoveAll(r => locked.Contains(r.Id));

        // Ekip: hizmetlerin gerektirdiği türlerden en kalabalığı (berberde "Usta", klinikte "Doktor").
        // Tek kişilik işletmede de o kişi gösterilir. Oda, koltuk gibi türler ekipte yer almaz.
        var teamType = resources.GroupBy(r => r.ResourceTypeId)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => (int?)g.Key).FirstOrDefault();
        var team = resources.Where(r => r.ResourceTypeId == teamType).ToList();

        // Çalışma saatleri: ekibin (yoksa gerekli tüm kaynakların) günlük en erken açılış ve en geç kapanışı.
        var hourIds = (team.Count > 0 ? team : resources).Select(r => r.Id).ToList();
        var hours = await db.WorkingHours.AsNoTracking().Where(w => hourIds.Contains(w.ResourceId))
            .Select(w => new { w.ResourceId, w.DayOfWeek, w.StartTime, w.EndTime }).ToListAsync(ct);
        // Ekipten her kişinin kendi haftası (sitedeki kişi sayfası).
        var memberHours = hours.GroupBy(h => h.ResourceId).ToDictionary(g => g.Key, g => g.GroupBy(h => h.DayOfWeek)
            .Select(d => new { Day = d.Key == DayOfWeek.Sunday ? 7 : (int)d.Key, Open = d.Min(x => x.StartTime), Close = d.Max(x => x.EndTime) })
            .OrderBy(x => x.Day).Select(x => new { day = x.Day, open = x.Open.ToString("HH:mm"), close = x.Close.ToString("HH:mm") }).ToList());
        var opening = hours.GroupBy(h => h.DayOfWeek)
            .Select(g => new { Day = g.Key == DayOfWeek.Sunday ? 7 : (int)g.Key, Open = g.Min(x => x.StartTime), Close = g.Max(x => x.EndTime) })
            .OrderBy(x => x.Day)
            .Select(x => new { x.Day, open = x.Open.ToString("HH:mm"), close = x.Close.ToString("HH:mm") })
            .ToList();

        // Puan: yalnızca özet (en az 3 değerlendirme). Yorum metinleri müşteriye ait olduğu için sitede yayınlanmaz.
        var ratings = await db.Reviews.AsNoTracking().Where(r => r.TenantId == tenantId).Select(r => r.Rating).ToListAsync(ct);

        return new
        {
            business = new
            {
                t.Name, t.Slug, t.Theme, t.LogoUrl, t.PrimaryColor, t.Currency, t.TimeZone,
                t.ContactPhone, t.ContactEmail, t.Address, t.PrivacyNotice,
                // Sitede "hatırlatma mesajı gelir" yalnızca işletme hatırlatmayı kapatmadıysa yazılır.
                reminders = t.ReminderHours > 0,
                // Müşteri randevuda ekipten kişi seçebiliyor mu (sitede "bu kişiden randevu al").
                resourceChoice = t.AllowResourceChoice
            },
            // team: hizmet ekipten biriyle verilir (sitede kişi sayfasında listelenir, kişiye göre boş saat aranır).
            services = services.Select(s => new { s.Id, s.Name, s.Description, s.DurationMinutes, s.Price,
                team = teamType is { } tt && s.TypeIds.Contains(tt) }),
            team = new
            {
                typeName = team.FirstOrDefault()?.Type,
                members = team.Select(r => new { r.Id, r.Name, r.Description, r.PhotoUrl,
                    hours = memberHours.TryGetValue(r.Id, out var mh) ? (object)mh : Array.Empty<object>() })
            },
            hours = opening,
            rating = ratings.Count >= 3 ? new { average = Math.Round(ratings.Average(), 1), count = ratings.Count } : null,
            suspended = t.SuspendedAt is not null
        };
    }

    /// <summary>Herkese açık site bilgisi. Site şablonu kanonik adres farklıysa ziyaretçiyi oraya yönlendirir.</summary>
    public sealed record SiteInfo(string Slug, string Name, bool Suspended, string Host, string Kind, string CanonicalHost);

    public static async Task<SiteInfo?> ResolveAsync(string? input, OpenSlotDbContext db, SiteOptions o, CancellationToken ct)
    {
        // Yerel adlar da çözülür (geliştirmede *.openslot.localhost); kendi alan adı kaydında .localhost zaten reddedildiği için
        // veritabanında böyle bir alan adı bulunmaz, yalnızca site alan adının altındaki adresler eşleşir.
        if (!DomainNames.TryNormalize(input, allowLocal: true, out var host, out _)) return null;
        var baseDomain = o.NormalizedBaseDomain;

        int tenantId;
        string kind;
        if (DomainNames.IsUnder(host, baseDomain))
        {
            // Yalnızca tek seviyeli alt alan adı: {slug}.base. Kök alan adı OpenSlot'un kendisidir.
            var label = host == baseDomain ? "" : host[..^(baseDomain!.Length + 1)];
            if (label.Length == 0 || label.Contains('.')) return null;
            // Canlı önizleme: örnek işletmelerle çizilen sektör tasarımları (sites/src/Samples.php). İşletmeye bağlı değildir.
            if (label == SiteOptions.PreviewLabel) return new SiteInfo("", "Önizleme", false, host, "preview", host);
            var id = await db.Tenants.AsNoTracking().Where(t => t.Slug == label).Select(t => (int?)t.Id).FirstOrDefaultAsync(ct);
            if (id is null) return null;
            tenantId = id.Value;
            kind = "subdomain";
        }
        else
        {
            var id = await db.TenantDomains.AsNoTracking().Where(d => d.Host == host && d.Status == DomainStatus.Active)
                .Select(d => (int?)d.TenantId).FirstOrDefaultAsync(ct);
            if (id is null) return null;
            tenantId = id.Value;
            kind = "custom";
        }

        var tenant = await db.Tenants.AsNoTracking().Where(t => t.Id == tenantId)
            .Select(t => new { t.Slug, t.Name, Suspended = t.SuspendedAt != null, t.SitePlan }).FirstAsync(ct);
        // Site paketi kapalıysa site hiçbir adreste açılmaz (sertifika da alınmaz).
        if (tenant.SitePlan == SitePlan.None) return null;
        var active = await db.TenantDomains.AsNoTracking().Where(d => d.TenantId == tenantId && d.Status == DomainStatus.Active)
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id).Select(d => d.Host).ToListAsync(ct);
        // Kendi alan adı varsa o esas alınır; www'siz olan tercih edilir.
        var canonical = active.FirstOrDefault(h => !h.StartsWith("www.", StringComparison.Ordinal)) ?? active.FirstOrDefault()
            ?? (baseDomain is null ? host : $"{tenant.Slug}.{baseDomain}");
        return new SiteInfo(tenant.Slug, tenant.Name, tenant.Suspended, host, kind, canonical);
    }

    public static string PlanName(SitePlan plan) => plan switch
    {
        SitePlan.Professional => "professional",
        SitePlan.None => "none",
        _ => "basic"
    };

    /// <summary>Alan adı ekleme: biçim, ayrılmış adres, başka işletmede kayıt ve sayı sınırı denetlenir; DNS hemen bir kez denenir.</summary>
    private static async Task<IResult> AddDomainAsync(int tenantId, string? input, OpenSlotDbContext db, DomainVerifier verifier,
        SiteOptions o, TimeProvider clock, Func<TenantDomain, string> location, CancellationToken ct)
    {
        if (!DomainNames.TryNormalize(input, out var host, out var error))
            return Results.BadRequest(new { error, code = "invalid" });
        if (DomainNames.IsUnder(host, o.NormalizedBaseDomain))
            return Results.BadRequest(new { error = $"{o.NormalizedBaseDomain} altındaki adresler her işletmeye kendiliğinden verilir; eklenmesi gerekmez.", code = "reserved" });

        var owner = await db.TenantDomains.AsNoTracking().Where(d => d.Host == host).Select(d => (int?)d.TenantId).FirstOrDefaultAsync(ct);
        if (owner == tenantId) return Results.Conflict(new { error = "Bu alan adı bu işletmede zaten kayıtlı.", code = "duplicate" });
        if (owner is not null) return Results.Conflict(new { error = "Bu alan adı başka bir işletmeye kayıtlı.", code = "taken" });
        if (await db.TenantDomains.CountAsync(d => d.TenantId == tenantId, ct) >= o.MaxDomainsPerTenant)
            return Results.BadRequest(new { error = $"Bir işletmeye en fazla {o.MaxDomainsPerTenant} alan adı eklenebilir.", code = "limit" });

        var domain = new TenantDomain { TenantId = tenantId, Host = host, CreatedAt = clock.GetUtcNow().UtcDateTime };
        // DNS önceden ayarlanmış olabilir: hemen bir kez denenir; olmazsa "bekliyor" olarak kalır.
        await ApplyCheckAsync(domain, verifier, clock, ct);
        db.TenantDomains.Add(domain);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { error = "Bu alan adı bu arada başka bir kayda eklendi.", code = "taken" });
        }
        return Results.Created(location(domain), Row(domain));
    }

    /// <summary>
    /// Sitenin esas adresi (diğer adresler buraya yönlenir): en eski etkin kendi alan adı, www'siz olan tercih edilir;
    /// yoksa alt alan adı. <see cref="ResolveAsync"/> ile aynı kural. Hiçbiri yoksa null (site yayında değil).
    /// </summary>
    private static string? PrimaryHost(string slug, IEnumerable<TenantDomain> domains, SiteOptions o)
    {
        var active = domains.Where(d => d.Status == DomainStatus.Active).OrderBy(d => d.CreatedAt).ThenBy(d => d.Id)
            .Select(d => d.Host).ToList();
        return active.FirstOrDefault(h => !h.StartsWith("www.", StringComparison.Ordinal)) ?? active.FirstOrDefault()
            ?? (o.NormalizedBaseDomain is { } b ? $"{slug}.{b}" : null);
    }

    private static async Task ApplyCheckAsync(TenantDomain domain, DomainVerifier verifier, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var check = await verifier.CheckAsync(domain.Host, ct);
        domain.LastCheckedAt = now;
        domain.LastError = check.Error;
        // Etkin bir alan adı, tek bir başarısız denetimde kapatılmaz (geçici DNS sorunu siteyi düşürmesin);
        // yönetici hatayı görür, gerekirse alan adını siler.
        if (check.Ok && domain.Status != DomainStatus.Active)
        {
            domain.Status = DomainStatus.Active;
            domain.VerifiedAt = now;
        }
    }

    private static object Row(TenantDomain d) => new
    {
        d.Id, d.Host, display = DomainNames.Display(d.Host),
        status = d.Status == DomainStatus.Active ? "active" : "pending",
        d.CreatedAt, d.VerifiedAt, d.LastCheckedAt, d.LastError
    };

    /// <summary>Yalnızca yerel makine ve özel ağlar (Docker iç ağı, Caddy). İnternetten gelen istek ters vekilden
    /// geçtiğinde gerçek istemci IP'si görülür (ForwardedHeaders), dolayısıyla reddedilir.</summary>
    public static bool IsInternal(IPAddress? ip)
    {
        if (ip is null) return false;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return true;
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
        }
        return ip.AddressFamily == AddressFamily.InterNetworkV6 && (ip.GetAddressBytes()[0] & 0xFE) == 0xFC;
    }
}
