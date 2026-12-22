using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Signup;
using OpenSlot.Api.Sites;
using OpenSlot.Api.Templates;

namespace OpenSlot.Api.Api;

public record SignupDto(string? BusinessName, string? Slug, string? Template, string? OwnerName, string? Email,
    string? Password, bool AcceptTerms = false, string? SitePlan = null, string? Phone = null, string? Domain = null);
public record VerifySignupDto(string? Token);

/// <summary>
/// İşletmenin kendi kendine kaydı. Akış: POST /api/signup → doğrulama e-postası → POST /api/signup/verify →
/// işletme (seçilen şablonla) ve işletme sahibi hesabı tek işlemde oluşur. Doğrulanmamış hiçbir şey hesap değildir.
/// </summary>
public static class SignupEndpoints
{
    public static void MapSignup(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/signup").WithTags("Signup");

        // Kayıt ekranının ihtiyacı: kayıt açık mı ve hangi sektör şablonları var.
        g.MapGet("/config", (SignupMailer mailer, IOptions<SignupOptions> options, IOptionsMonitor<PricingOptions> pricing) => new
        {
            enabled = mailer.SignupOpen,
            tokenHours = options.Value.TokenHours,
            passwordReset = mailer.CanSendLinks,
            // Kayıt formundaki paket adımı: fiyatlar ayardan (boşsa null → "Bilgi alın").
            prices = new { pro = pricing.CurrentValue.Pro, proSite = pricing.CurrentValue.ProSite },
            trialDays = OpenSlot.Api.Plans.PlanRules.TrialDays,
            freeBookings = OpenSlot.Api.Plans.PlanRules.FreeMonthlyBookings,
            templates = SectorTemplates.All.Select(x => new
            {
                x.Key, x.Name, x.Icon, x.Description, x.Theme,
                Resources = x.Resources.Select(r => r.Capacity > 1 ? $"{r.Name} ({r.Capacity})" : r.Name),
                Services = x.Services.Select(s => $"{s.Name} · {s.DurationMinutes} dk")
            })
        }).RequireRateLimiting(RateLimits.PublicRead);

        // Kısa ad uygun mu (formda anında geri bildirim). Kısa adlar zaten herkese açık adreslerde görünür.
        g.MapGet("/slug", async (string? value, OpenSlotDbContext db, TimeProvider clock) =>
        {
            if (Validation.ValidateSlug(value) is { } error) return Results.Ok(new { available = false, error });
            var slug = value!.Trim().ToLowerInvariant();
            var now = clock.GetUtcNow().UtcDateTime;
            var taken = await db.Tenants.AnyAsync(t => t.Slug == slug)
                        || await db.SignupRequests.AnyAsync(r => r.Slug == slug && r.ExpiresAt > now);
            return Results.Ok(new { available = !taken, error = taken ? SlugTaken : null });
        }).RequireRateLimiting(RateLimits.PublicRead);

        // Pro + Site isteyenin yazdığı alan adı alınmış mı, boşta mı (formda anında geri bildirim).
        g.MapGet("/domain", async (string? value, IDomainRegistry registry, IOptionsMonitor<SiteOptions> sites, CancellationToken ct) =>
        {
            if (!DomainRegistry.TryRegistrable(value, sites.CurrentValue.NormalizedBaseDomain, out var domain, out var error))
                return Results.Ok(new { ok = false, domain = (string?)null, status = (string?)null, error = (string?)error });
            var status = await registry.CheckAsync(domain, ct);
            return Results.Ok(new { ok = true, domain = (string?)DomainNames.Display(domain), status = (string?)DomainRegistry.Name(status), error = (string?)null });
        }).RequireRateLimiting(RateLimits.PublicRead);

        g.MapPost("/", async (SignupDto dto, HttpContext http, OpenSlotDbContext db, SignupMailer mailer,
            IOptions<SignupOptions> options, PasswordService passwords, TimeProvider clock, ILogger<SignupMailerLog> log,
            IDomainRegistry registry, IOptionsMonitor<SiteOptions> sites) =>
        {
            if (!mailer.SignupOpen)
                return Results.Json(new { error = "Kendi kendine kayıt bu kurulumda kapalı. Platform yöneticisiyle iletişime geçin.", code = "signup_disabled" },
                    statusCode: StatusCodes.Status503ServiceUnavailable);

            var error = Validate(dto);
            if (error is not null) return Results.BadRequest(new { error });

            // Alan adı (yalnızca Pro + Site): durum sunucuda yeniden sorulur; dış servis hatası kaydı engellemez.
            string? requestedDomain = null;
            DomainRegistration? domainStatus = null;
            if (!string.IsNullOrWhiteSpace(dto.Domain))
            {
                if (!DomainRegistry.TryRegistrable(dto.Domain, sites.CurrentValue.NormalizedBaseDomain, out var d, out var domainError))
                    return Results.BadRequest(new { error = domainError });
                requestedDomain = d;
                try { domainStatus = await registry.CheckAsync(d, http.RequestAborted); }
                catch (Exception ex) when (ex is not OperationCanceledException) { domainStatus = DomainRegistration.Unknown; }
            }

            var o = options.Value;
            var now = clock.GetUtcNow().UtcDateTime;
            var slug = dto.Slug!.Trim().ToLowerInvariant();
            var email = Validation.NormalizeEmail(dto.Email);
            var template = SectorTemplates.Find(dto.Template);

            // Süresi dolan istekler kısa adı ve e-postayı serbest bırakır.
            await db.SignupRequests.Where(r => r.ExpiresAt <= now).ExecuteDeleteAsync();

            var pending = await db.SignupRequests.FirstOrDefaultAsync(r => r.Email == email);
            if (pending is not null && pending.CreatedAt > now.AddSeconds(-o.ResendSeconds))
                return Results.Json(new { error = "Bu adrese az önce bir doğrulama bağlantısı gönderdik. Lütfen gelen kutunuzu (ve istenmeyen klasörünü) kontrol edin ya da bir dakika sonra tekrar deneyin.", code = "too_soon" },
                    statusCode: StatusCodes.Status429TooManyRequests);

            if (await db.Tenants.AnyAsync(t => t.Slug == slug)
                || await db.SignupRequests.AnyAsync(r => r.Slug == slug && r.Email != email))
                return Results.Conflict(new { error = SlugTaken, code = "slug_taken" });

            var accepted = new { email, expiresAt = now.AddHours(o.TokenHours) };
            var baseUrl = o.PublicBaseUrl!.TrimEnd('/');

            // E-posta zaten bir hesaba aitse yanıt değişmez (adres sorgulanamasın); sahibine bilgi e-postası gider.
            if (await db.Users.AnyAsync(u => u.Email == email))
            {
                if (pending is not null) db.SignupRequests.Remove(pending);
                await db.SaveChangesAsync();
                try
                {
                    await mailer.SendAsync(await PlatformEmails.RenderAsync(db, PlatformEmailKind.AlreadyRegistered, email,
                        new Dictionary<string, string> { ["{baglanti}"] = $"{baseUrl}/panel/" }, http.RequestAborted), http.RequestAborted);
                }
                catch (Exception ex) { log.LogWarning(ex, "Kayıt bilgi e-postası gönderilemedi."); }
                return Results.Accepted(value: accepted);
            }

            var token = SignupTokens.NewToken();
            var request = new SignupRequest
            {
                BusinessName = dto.BusinessName!.Trim(),
                Slug = slug,
                Template = template?.Key,
                RequestedSitePlan = SitePlanRequests.TryParse(dto.SitePlan, legacy: false, out var sitePlan) ? sitePlan : null,
                TermsVersion = OpenSlot.Api.Legal.LegalPages.Version,
                OwnerName = dto.OwnerName!.Trim(),
                OwnerPhone = dto.Phone!.Trim(),
                RequestedDomain = requestedDomain,
                RequestedDomainStatus = domainStatus,
                Email = email,
                PasswordHash = passwords.Hash(new User { Email = email }, dto.Password!),
                TokenHash = SignupTokens.Hash(token),
                IpAddress = http.Connection.RemoteIpAddress?.ToString(),
                CreatedAt = now,
                ExpiresAt = accepted.expiresAt
            };
            // Aynı e-postanın önceki isteği (bekleme süresi geçmişse) yenisiyle değişir: eski bağlantı geçersiz olur.
            if (pending is not null) db.SignupRequests.Remove(pending);
            db.SignupRequests.Add(request);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                // Aynı anda aynı kısa adı / e-postayı isteyen başka bir kayıt (benzersiz indeks).
                return Results.Conflict(new { error = SlugTaken, code = "slug_taken" });
            }

            try
            {
                await mailer.SendAsync(await PlatformEmails.RenderAsync(db, PlatformEmailKind.SignupVerify, email, new Dictionary<string, string>
                {
                    ["{ad}"] = request.OwnerName, ["{isletme}"] = request.BusinessName,
                    ["{baglanti}"] = SignupTokens.VerifyLink(baseUrl, token), ["{sure}"] = o.TokenHours.ToString()
                }, http.RequestAborted), http.RequestAborted);
            }
            catch (Exception ex)
            {
                // İstek silinmez: platform yöneticisi "Kayıt istekleri" ekranından onaylayabilir (bağlantı süresi boyunca).
                log.LogError(ex, "Kayıt doğrulama e-postası gönderilemedi; istek yönetici onayına kaldı.");
                return Results.Accepted(value: new { accepted.email, accepted.expiresAt, mailFailed = true });
            }
            return Results.Accepted(value: new { accepted.email, accepted.expiresAt, mailFailed = false });
        }).RequireRateLimiting(RateLimits.Signup);

        g.MapPost("/verify", async (VerifySignupDto dto, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var invalid = Results.BadRequest(new
            {
                error = "Doğrulama bağlantısı geçersiz, kullanılmış ya da süresi dolmuş. Lütfen yeniden kayıt olun.",
                code = "invalid_token"
            });
            if (!SignupTokens.LooksValid(dto.Token)) return invalid;

            var now = clock.GetUtcNow().UtcDateTime;
            var hash = SignupTokens.Hash(dto.Token!);
            var req = await db.SignupRequests.FirstOrDefaultAsync(r => r.TokenHash == hash);
            if (req is null) return invalid;
            if (req.ExpiresAt <= now)
            {
                db.SignupRequests.Remove(req);
                await db.SaveChangesAsync();
                return invalid;
            }

            return await CompleteAsync(db, http, req, byAdmin: false) switch
            {
                { Tenant: { } t, Owner: { } o } => Results.Created($"/api/t/{t.Slug}", new { t.Slug, t.Name, email = o.Email }),
                { Conflict: { } c } => c,
                _ => invalid
            };
        }).RequireRateLimiting(RateLimits.Signup);
    }

    public sealed record Completion(Tenant? Tenant = null, User? Owner = null, IResult? Conflict = null);

    /// <summary>
    /// Kayıt isteğini işletmeye dönüştürür: işletme, şablon içeriği ve sahibi birlikte oluşur ya da hiçbiri oluşmaz;
    /// istek aynı işlemde silinir. E-postadaki bağlantı (byAdmin: false) ve platform yöneticisinin onayı
    /// (byAdmin: true) aynı yolu kullanır. Yönetici onayı oturumlu olduğundan denetim kaydına ara katman yazar.
    /// Boş sonuç: istek bu arada kullanıldı (aynı anda iki kez açıldı).
    /// </summary>
    public static async Task<Completion> CompleteAsync(OpenSlotDbContext db, HttpContext http, SignupRequest req, bool byAdmin)
    {
        // Bekleme sırasında kısa ad (platform yöneticisi) ya da e-posta başka yoldan alınmış olabilir.
        if (await db.Tenants.AnyAsync(t => t.Slug == req.Slug))
        {
            db.SignupRequests.Remove(req);
            await db.SaveChangesAsync();
            return new(Conflict: Results.Conflict(new
            {
                error = byAdmin
                    ? $"\"{req.Slug}\" kısa adı bu arada başka bir işletmeye verildi; kayıt isteği silindi. Başvurana farklı bir kısa adla yeniden kaydolmasını söyleyin."
                    : "Bu kısa ad siz doğrulamadan önce başka bir işletmeye verildi. Lütfen farklı bir kısa adla yeniden kayıt olun.",
                code = "slug_taken"
            }));
        }
        if (await db.Users.AnyAsync(u => u.Email == req.Email))
        {
            db.SignupRequests.Remove(req);
            await db.SaveChangesAsync();
            return new(Conflict: Results.Conflict(new
            {
                error = byAdmin
                    ? $"{req.Email} adresiyle zaten bir hesap var; kayıt isteği silindi."
                    : "Bu e-posta adresiyle zaten bir hesap var. Giriş yapabilirsiniz.",
                code = "email_taken"
            }));
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        // Her kayıt kartsız Pro denemesiyle başlar. Web sitesi kapalıdır; yönetici paket satılınca açar.
        var tenant = new Tenant
        {
            Name = req.BusinessName, Slug = req.Slug, SitePlan = SitePlan.None,
            Plan = TenantPlan.Trial, PlanUntil = SitePaymentEndpoints.Today(http.RequestServices.GetRequiredService<TimeProvider>()).AddDays(OpenSlot.Api.Plans.PlanRules.TrialDays),
            RequestedSitePlan = req.RequestedSitePlan,
            SitePlanRequestedAt = req.RequestedSitePlan is null ? null : DateTime.UtcNow,
            RequestedDomain = req.RequestedDomain, RequestedDomainStatus = req.RequestedDomainStatus,
            TermsVersion = req.TermsVersion, TermsAcceptedAt = req.TermsVersion is null ? null : req.CreatedAt
        };
        SectorTemplates.Find(req.Template)?.ApplyTo(tenant);
        db.Tenants.Add(tenant);
        db.SignupRequests.Remove(req);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            // Aynı istek aynı anda iki kez işlendi ya da kısa ad tam o anda alındı.
            return new();
        }
        var owner = new User { TenantId = tenant.Id, Email = req.Email, Name = req.OwnerName, Phone = req.OwnerPhone, Role = UserRole.Owner, PasswordHash = req.PasswordHash };
        db.Users.Add(owner);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            return new(Conflict: Results.Conflict(new { error = "Bu e-posta adresiyle zaten bir hesap var.", code = "email_taken" }));
        }
        if (byAdmin) http.Items["TenantId"] = tenant.Id; // ara katmanın denetim kaydı yeni işletmeye bağlansın
        else Audit.Signup(db, http, owner);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        await http.RequestServices.GetRequiredService<OpenSlot.Api.Telegram.TelegramAlerts>().SignupAsync(tenant.Id, tenant.Name,
            SectorTemplates.Find(req.Template)?.Name, tenant.RequestedSitePlan is { } p ? SitePlanRequests.Label(p) : null);
        if (tenant.RequestedSitePlan is { } wanted)
            await SitePlanRequests.NotifyAsync(http.RequestServices, tenant, owner.Name, owner.Email, owner.Phone, wanted, atSignup: true, http.RequestAborted);
        return new(tenant, owner);
    }

    public const string SlugTaken = "Bu kısa ad kullanılıyor; lütfen başka bir kısa ad seçin.";

    /// <summary>Kayıt formunun doğrulaması (saf fonksiyon; birim testli).</summary>
    public static string? Validate(SignupDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.BusinessName) || dto.BusinessName.Trim().Length > 200)
            return "İşletme adı zorunlu (en fazla 200 karakter).";
        if (Validation.ValidateSlug(dto.Slug) is { } slugError) return slugError;
        if (!string.IsNullOrWhiteSpace(dto.Template) && SectorTemplates.Find(dto.Template) is null)
            return "Bilinmeyen sektör şablonu.";
        if (!SitePlanRequests.TryParse(dto.SitePlan, legacy: false, out var plan)) return SitePlanRequests.InvalidMessage;
        if (!string.IsNullOrWhiteSpace(dto.Domain))
        {
            if (plan != PlanRequest.ProSite) return "Kendi alan adınız yalnızca Pro + Site pakette kullanılabilir.";
            if (!DomainRegistry.TryRegistrable(dto.Domain, null, out _, out var domainError)) return domainError;
        }
        return Validation.ValidateTenantUser(dto.OwnerName, UserRole.Owner)
               ?? Validation.ValidateOwnerPhone(dto.Phone)
               ?? Validation.ValidateEmail(dto.Email)
               ?? Validation.ValidatePassword(dto.Password)
               ?? (dto.AcceptTerms ? null : "Devam etmek için kullanım koşullarını ve gizlilik politikasını onaylayın.");
    }
}

/// <summary>Log kategorisi.</summary>
public sealed class SignupMailerLog;
