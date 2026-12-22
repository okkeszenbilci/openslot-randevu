using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Plans;
using OpenSlot.Api.Signup;
using OpenSlot.Api.Sites;

namespace OpenSlot.Api.Api;

public record SetUserActiveDto(bool IsActive);

/// <summary>
/// Platform konsolu (yalnızca platform yöneticisi): tüm işletmelerin özeti, işletme ayrıntısı, tüm kullanıcılar,
/// bekleyen kayıtlar ve platform geneli denetim kaydı. Yazma işlemleri denetim kaydına düşer.
/// </summary>
public static class AdminEndpoints
{
    public static void MapAdmin(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization();

        g.MapGet("/overview", async (OpenSlotDbContext db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var today = SitePaymentEndpoints.Today(clock);
            var d30 = now.Date.AddDays(-29);
            var tenants = await db.Tenants.AsNoTracking()
                .Select(t => new { t.Id, t.Name, t.Slug, t.Theme, t.CreatedAt, Suspended = t.SuspendedAt != null }).ToListAsync();
            var bookingDays = await db.Bookings.AsNoTracking().Where(b => b.CreatedAt >= d30)
                .GroupBy(b => b.CreatedAt.Date).Select(x => new { Day = x.Key, Count = x.Count() }).ToListAsync();
            var top = await db.Bookings.AsNoTracking().Where(b => b.CreatedAt >= d30)
                .GroupBy(b => b.TenantId).Select(x => new { TenantId = x.Key, Count = x.Count() })
                .OrderByDescending(x => x.Count).Take(5).ToListAsync();
            var recent = await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.Id).Take(8).ToListAsync();
            var names = tenants.ToDictionary(t => t.Id, t => t.Name);
            var themes = tenants.ToDictionary(t => t.Id, t => t.Theme);

            return Results.Ok(new
            {
                tenants = new
                {
                    total = tenants.Count,
                    suspended = tenants.Count(t => t.Suspended),
                    new30 = tenants.Count(t => t.CreatedAt >= d30)
                },
                users = new
                {
                    total = await db.Users.CountAsync(u => u.TenantId != null),
                    active30 = await db.Users.CountAsync(u => u.TenantId != null && u.LastLoginAt >= d30),
                    locked = await db.Users.CountAsync(u => u.LockoutUntil > now)
                },
                bookings = new
                {
                    total = await db.Bookings.CountAsync(),
                    last30 = bookingDays.Sum(x => x.Count),
                    daily = Enumerable.Range(0, 30).Select(i => d30.AddDays(i)).Select(d => new
                    {
                        date = DateOnly.FromDateTime(d),
                        count = bookingDays.FirstOrDefault(x => x.Day == d)?.Count ?? 0
                    })
                },
                pendingSignups = await db.SignupRequests.CountAsync(r => r.ExpiresAt > now),
                // Web sitesi paketi isteyen, yöneticinin henüz paketini belirlemediği işletmeler.
                pendingSiteRequests = await db.Tenants.CountAsync(t => t.RequestedSitePlan != null),
                // Site paketi ödemesi: süresi geçmiş ya da 7 gün içinde bitecek açık siteler.
                sitePayments = new
                {
                    overdue = await db.Tenants.CountAsync(t => (t.SitePlan != SitePlan.None || t.Plan == TenantPlan.Pro) && t.SitePaidUntil != null && t.SitePaidUntil < today),
                    expiring = await db.Tenants.CountAsync(t => (t.SitePlan != SitePlan.None || t.Plan == TenantPlan.Pro) && t.SitePaidUntil >= today
                        && t.SitePaidUntil <= today.AddDays(SitePaymentEndpoints.SoonDays))
                },
                // Yasal metinlerdeki satıcı bilgilerinden eksik olanlar (satıştan önce doldurulmalı).
                legalMissing = (await OpenSlot.Api.Legal.LegalPages.LoadAsync(db)).Missing(),
                sectors = tenants.GroupBy(t => t.Theme).Select(x => new { theme = x.Key, count = x.Count() }).OrderByDescending(x => x.count),
                topTenants = top.Select(x => new { id = x.TenantId, name = names.GetValueOrDefault(x.TenantId), theme = themes.GetValueOrDefault(x.TenantId), count = x.Count }),
                newestTenants = tenants.OrderByDescending(t => t.CreatedAt).Take(5).Select(t => new { t.Id, t.Name, t.Slug, t.Theme, t.CreatedAt }),
                recentActivity = recent.Select(a => AuditRow(a, names))
            });
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapGet("/tenants", async (OpenSlotDbContext db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var d30 = now.Date.AddDays(-29);
            var tenants = await db.Tenants.AsNoTracking().OrderBy(t => t.Name)
                .Select(t => new { t.Id, t.Name, t.Slug, t.Theme, t.PrimaryColor, t.CreatedAt, t.SuspendedAt, t.SuspensionReason,
                    t.SitePlan, t.RequestedSitePlan, t.SitePlanRequestedAt, t.SitePaidUntil, t.Plan, t.PlanUntil }).ToListAsync();
            var today = SitePaymentEndpoints.Today(clock);
            // Ücretsiz paketin aylık randevu sayısını aşanlar listede işaretlenir (Türkiye saatine göre bu ay).
            var monthStart = PlanRules.MonthStartUtc(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(Tenant.DefaultTimeZone));
            var monthCounts = await db.Bookings.AsNoTracking().Where(b => b.CreatedAt >= monthStart && b.Status != BookingStatus.Cancelled)
                .GroupBy(b => b.TenantId).Select(x => new { x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
            var users = await db.Users.AsNoTracking().Where(u => u.TenantId != null).GroupBy(u => u.TenantId!.Value)
                .Select(x => new { TenantId = x.Key, Count = x.Count(), LastLogin = x.Max(u => u.LastLoginAt) }).ToDictionaryAsync(x => x.TenantId);
            var owners = await db.Users.AsNoTracking().Where(u => u.TenantId != null && u.Role == UserRole.Owner)
                .OrderBy(u => u.Id).Select(u => new { TenantId = u.TenantId!.Value, u.Name, u.Email, u.Phone }).ToListAsync();
            var ownerBy = owners.GroupBy(o => o.TenantId).ToDictionary(x => x.Key, x => x.First());
            var bookings = await db.Bookings.AsNoTracking().GroupBy(b => b.TenantId).Select(x => new
            {
                TenantId = x.Key,
                Total = x.Count(),
                Last30 = x.Count(b => b.CreatedAt >= d30),
                Last = x.Max(b => (DateTime?)b.CreatedAt)
            }).ToDictionaryAsync(x => x.TenantId);
            var resources = await db.Resources.AsNoTracking().GroupBy(r => r.TenantId)
                .Select(x => new { x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
            var services = await db.Services.AsNoTracking().GroupBy(r => r.TenantId)
                .Select(x => new { x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);

            return Results.Ok(tenants.Select(t =>
            {
                users.TryGetValue(t.Id, out var u);
                bookings.TryGetValue(t.Id, out var b);
                ownerBy.TryGetValue(t.Id, out var o);
                return new
                {
                    t.Id, t.Name, t.Slug, t.Theme, t.PrimaryColor, t.CreatedAt, t.SuspendedAt, t.SuspensionReason,
                    sitePlan = SiteEndpoints.PlanName(t.SitePlan),
                    plan = PlanRules.Name(t.Plan),
                    isPro = PlanRules.IsPro(t.Plan, t.PlanUntil, today),
                    planUntil = t.PlanUntil,
                    bookingsThisMonth = monthCounts.GetValueOrDefault(t.Id),
                    overFreeLimit = !PlanRules.IsPro(t.Plan, t.PlanUntil, today) && monthCounts.GetValueOrDefault(t.Id) > PlanRules.FreeMonthlyBookings,
                    siteRequest = t.RequestedSitePlan is { } r ? SitePlanRequests.Name(r) : null,
                    siteRequestedAt = t.SitePlanRequestedAt,
                    sitePaidUntil = t.SitePaidUntil,
                    sitePayment = SitePaymentEndpoints.Status(t.Plan, t.SitePlan, t.SitePaidUntil, today),
                    owner = o is null ? null : new { o.Name, o.Email, o.Phone },
                    userCount = u?.Count ?? 0,
                    lastLoginAt = u?.LastLogin,
                    resourceCount = resources.GetValueOrDefault(t.Id),
                    serviceCount = services.GetValueOrDefault(t.Id),
                    bookingCount = b?.Total ?? 0,
                    bookings30 = b?.Last30 ?? 0,
                    lastBookingAt = b?.Last
                };
            }));
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapGet("/tenants/{id:int}", async (int id, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var d30 = now.Date.AddDays(-29);
            var t = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound(new { error = "İşletme bulunamadı." });
            var users = await db.Users.AsNoTracking().Where(u => u.TenantId == id).OrderBy(u => u.Role).ThenBy(u => u.Name)
                .Select(u => new { u.Id, u.Name, u.Email, u.Phone, u.Role, u.IsActive, u.LastLoginAt, u.LockoutUntil, u.CreatedAt }).ToListAsync();
            var audit = await db.AuditLogs.AsNoTracking().Where(a => a.TenantId == id).OrderByDescending(a => a.Id).Take(12).ToListAsync();
            var names = new Dictionary<int, string> { [id] = t.Name };
            return Results.Ok(new
            {
                t.Id, t.Name, t.Slug, t.Theme, t.PrimaryColor, t.TimeZone, t.Currency, t.ContactPhone, t.ContactEmail, t.Address,
                t.CreatedAt, t.SuspendedAt, t.SuspensionReason, t.NotificationsEnabled, t.DataRetentionMonths, t.TermsVersion, t.TermsAcceptedAt,
                plan = PlanRules.Name(t.Plan), planUntil = t.PlanUntil, sitePlan = SiteEndpoints.PlanName(t.SitePlan),
                isPro = PlanRules.IsPro(t.Plan, t.PlanUntil, SitePaymentEndpoints.Today(clock)),
                requestedDomain = t.RequestedDomain is null ? null : DomainNames.Display(t.RequestedDomain),
                requestedDomainStatus = t.RequestedDomainStatus is { } ds ? DomainRegistry.Name(ds) : null,
                stats = new
                {
                    bookings = await db.Bookings.CountAsync(b => b.TenantId == id),
                    bookings30 = await db.Bookings.CountAsync(b => b.TenantId == id && b.CreatedAt >= d30),
                    cancelled30 = await db.Bookings.CountAsync(b => b.TenantId == id && b.CreatedAt >= d30 && b.Status == BookingStatus.Cancelled),
                    customers = await db.Customers.CountAsync(c => c.TenantId == id),
                    resources = await db.Resources.CountAsync(r => r.TenantId == id),
                    services = await db.Services.CountAsync(s => s.TenantId == id),
                    apiKeys = await db.ApiKeys.CountAsync(k => k.TenantId == id),
                    webhooks = await db.Webhooks.CountAsync(w => w.TenantId == id)
                },
                users = users.Select(u => new
                {
                    u.Id, u.Name, u.Email, u.Phone, role = u.Role.ToString(), u.IsActive, u.LastLoginAt, u.CreatedAt,
                    lockedUntil = u.LockoutUntil > now ? u.LockoutUntil : null
                }),
                activity = audit.Select(a => AuditRow(a, names))
            });
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapGet("/users", async (string? q, string? role, string? status, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var query = db.Users.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim().ToLowerInvariant();
                query = query.Where(u => u.Email.Contains(term) || u.Name.ToLower().Contains(term)
                    || (u.TenantId != null && db.Tenants.Any(t => t.Id == u.TenantId && (t.Name.ToLower().Contains(term) || t.Slug.Contains(term)))));
            }
            if (Enum.TryParse<UserRole>(role, true, out var r)) query = query.Where(u => u.Role == r);
            query = status switch
            {
                "locked" => query.Where(u => u.LockoutUntil > now),
                "inactive" => query.Where(u => !u.IsActive),
                "never" => query.Where(u => u.LastLoginAt == null),
                _ => query
            };
            var total = await query.CountAsync();
            var rows = await query.OrderByDescending(u => u.LastLoginAt ?? u.CreatedAt).Take(300)
                .Select(u => new
                {
                    u.Id, u.Name, u.Email, u.Role, u.IsActive, u.LastLoginAt, u.LockoutUntil, u.CreatedAt, u.TenantId,
                    Tenant = db.Tenants.Where(t => t.Id == u.TenantId).Select(t => new { t.Name, t.Slug, t.Theme }).FirstOrDefault()
                }).ToListAsync();
            return Results.Ok(new
            {
                total,
                items = rows.Select(u => new
                {
                    u.Id, u.Name, u.Email, role = u.Role.ToString(), u.IsActive, u.LastLoginAt, u.CreatedAt, u.TenantId, tenant = u.Tenant,
                    lockedUntil = u.LockoutUntil > now ? u.LockoutUntil : null
                })
            });
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapPost("/users/{id:int}/unlock", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var u = await db.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u is null) return Results.NotFound(new { error = "Kullanıcı bulunamadı." });
            http.Items["TenantId"] = u.TenantId;
            u.LockoutUntil = null;
            u.FailedLoginCount = 0;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapPost("/users/{id:int}/active", async (int id, SetUserActiveDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            if (id == http.UserId()) return Results.BadRequest(new { error = "Kendi hesabınızı pasifleştiremezsiniz." });
            var u = await db.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u is null) return Results.NotFound(new { error = "Kullanıcı bulunamadı." });
            http.Items["TenantId"] = u.TenantId;
            u.IsActive = dto.IsActive;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapPost("/users/{id:int}/send-reset", async (int id, HttpContext http, OpenSlotDbContext db, SignupMailer mailer,
            IOptions<SignupOptions> options, TimeProvider clock, ILogger<SignupMailerLog> log) =>
        {
            if (!mailer.CanSendLinks)
                return Results.Json(new { error = "Bu kurulumda e-posta gönderimi yapılandırılmamış." }, statusCode: StatusCodes.Status503ServiceUnavailable);
            var u = await db.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u is null) return Results.NotFound(new { error = "Kullanıcı bulunamadı." });
            if (!u.IsActive) return Results.BadRequest(new { error = "Pasif kullanıcıya sıfırlama bağlantısı gönderilemez; önce etkinleştirin." });
            http.Items["TenantId"] = u.TenantId;
            return await PasswordResetEndpoints.IssueAsync(db, http, mailer, options.Value, clock, u, log, audit: false)
                ? Results.Ok(new { email = u.Email, minutes = options.Value.ResetMinutes })
                : Results.Json(new { error = "E-posta gönderilemedi." }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapGet("/signups", async (OpenSlotDbContext db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var rows = await db.SignupRequests.AsNoTracking().Where(r => r.ExpiresAt > now).OrderByDescending(r => r.CreatedAt)
                .Select(r => new { r.Id, r.BusinessName, r.Slug, r.Template, r.OwnerName, r.Email, r.CreatedAt, r.ExpiresAt, r.RequestedSitePlan,
                    r.OwnerPhone, r.RequestedDomain, r.RequestedDomainStatus })
                .ToListAsync();
            return Results.Ok(rows.Select(r => new
            {
                r.Id, r.BusinessName, r.Slug, r.Template, r.OwnerName, r.Email, r.CreatedAt, r.ExpiresAt,
                sitePlan = r.RequestedSitePlan is { } p ? SitePlanRequests.Name(p) : null,
                phone = r.OwnerPhone,
                domain = r.RequestedDomain is null ? null : DomainNames.Display(r.RequestedDomain),
                domainStatus = r.RequestedDomainStatus is { } ds ? DomainRegistry.Name(ds) : null
            }));
        }).RequireRole(UserRole.PlatformAdmin);

        // E-posta ulaşmadığında ya da işletmeyi yönetici açıyorsa: istek e-posta doğrulaması olmadan işletmeye dönüşür.
        // Başvuranın kayıtta belirlediği şifre geçerlidir; e-posta gönderilebiliyorsa "işletmeniz açıldı" bildirimi gider.
        g.MapPost("/signups/{id:int}/approve", async (int id, HttpContext http, OpenSlotDbContext db, SignupMailer mailer,
            IOptions<SignupOptions> options, TimeProvider clock, ILogger<SignupMailerLog> log) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var req = await db.SignupRequests.FirstOrDefaultAsync(r => r.Id == id);
            if (req is null) return Results.NotFound(new { error = "Kayıt isteği bulunamadı; başvuran bağlantıyı açmış ya da istek silinmiş olabilir." });
            if (req.ExpiresAt <= now)
            {
                db.SignupRequests.Remove(req);
                await db.SaveChangesAsync();
                return Results.BadRequest(new { error = "Kayıt isteğinin süresi dolmuş; başvuranın yeniden kaydolması gerekir.", code = "expired" });
            }

            var done = await SignupEndpoints.CompleteAsync(db, http, req, byAdmin: true);
            if (done.Conflict is { } conflict) return conflict;
            if (done is not { Tenant: { } tenant, Owner: { } owner })
                return Results.NotFound(new { error = "Kayıt isteği bu arada işlendi." });

            var notified = false;
            if (mailer.CanSendLinks)
            {
                try
                {
                    await mailer.SendAsync(await PlatformEmails.RenderAsync(db, PlatformEmailKind.SignupApproved, owner.Email, new Dictionary<string, string>
                    {
                        ["{ad}"] = owner.Name, ["{isletme}"] = tenant.Name, ["{baglanti}"] = $"{options.Value.PublicBaseUrl!.TrimEnd('/')}/panel/"
                    }, http.RequestAborted), http.RequestAborted);
                    notified = true;
                }
                catch (Exception ex) { log.LogWarning(ex, "Onay bildirimi gönderilemedi."); }
            }
            return Results.Ok(new { tenantId = tenant.Id, tenant.Slug, tenant.Name, email = owner.Email, notified });
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapDelete("/signups/{id:int}", async (int id, OpenSlotDbContext db) =>
            await db.SignupRequests.Where(r => r.Id == id).ExecuteDeleteAsync() == 1
                ? Results.NoContent() : Results.NotFound(new { error = "Kayıt isteği bulunamadı." }))
            .RequireRole(UserRole.PlatformAdmin);

        g.MapGet("/audit", async (string? q, int? tenantId, int? page, OpenSlotDbContext db) =>
        {
            const int size = 50;
            var p = Math.Max(1, page ?? 1);
            var query = db.AuditLogs.AsNoTracking().AsQueryable();
            if (tenantId is { } tid) query = query.Where(a => a.TenantId == tid);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(a => a.Actor.Contains(term) || a.Path.Contains(term) || (a.IpAddress != null && a.IpAddress.Contains(term)));
            }
            var total = await query.CountAsync();
            var rows = await query.OrderByDescending(a => a.Id).Skip((p - 1) * size).Take(size).ToListAsync();
            var ids = rows.Where(a => a.TenantId != null).Select(a => a.TenantId!.Value).Distinct().ToList();
            var names = await db.Tenants.AsNoTracking().Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name);
            return Results.Ok(new { total, page = p, pageSize = size, items = rows.Select(a => AuditRow(a, names)) });
        }).RequireRole(UserRole.PlatformAdmin);
    }

    private static object AuditRow(AuditLog a, IReadOnlyDictionary<int, string> tenantNames) => new
    {
        a.Id, a.CreatedAt, a.Actor, label = Audit.Describe(a.Action, a.StatusCode), a.Path, a.StatusCode, a.IpAddress,
        a.TenantId, tenant = a.TenantId is { } t ? tenantNames.GetValueOrDefault(t) : null
    };
}
