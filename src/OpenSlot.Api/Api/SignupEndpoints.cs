using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Signup;
using OpenSlot.Api.Templates;

namespace OpenSlot.Api.Api;

public record SignupDto(string? BusinessName, string? Slug, string? Template, string? OwnerName, string? Email,
    string? Password, bool AcceptTerms = false);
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
        g.MapGet("/config", (SignupMailer mailer, IOptions<SignupOptions> options) => new
        {
            enabled = mailer.SignupOpen,
            tokenHours = options.Value.TokenHours,
            passwordReset = mailer.CanSendLinks,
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

        g.MapPost("/", async (SignupDto dto, HttpContext http, OpenSlotDbContext db, SignupMailer mailer,
            IOptions<SignupOptions> options, PasswordService passwords, TimeProvider clock, ILogger<SignupMailerLog> log) =>
        {
            if (!mailer.SignupOpen)
                return Results.Json(new { error = "Kendi kendine kayıt bu kurulumda kapalı. Platform yöneticisiyle iletişime geçin.", code = "signup_disabled" },
                    statusCode: StatusCodes.Status503ServiceUnavailable);

            var error = Validate(dto);
            if (error is not null) return Results.BadRequest(new { error });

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
                try { await mailer.SendAsync(SignupMessages.AlreadyRegistered(email, $"{baseUrl}/panel/"), http.RequestAborted); }
                catch (Exception ex) { log.LogWarning(ex, "Kayıt bilgi e-postası gönderilemedi."); }
                return Results.Accepted(value: accepted);
            }

            var token = SignupTokens.NewToken();
            var request = new SignupRequest
            {
                BusinessName = dto.BusinessName!.Trim(),
                Slug = slug,
                Template = template?.Key,
                OwnerName = dto.OwnerName!.Trim(),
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
                await mailer.SendAsync(SignupMessages.Verify(email, request.OwnerName, request.BusinessName,
                    SignupTokens.VerifyLink(baseUrl, token), o.TokenHours), http.RequestAborted);
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Kayıt doğrulama e-postası gönderilemedi.");
                await db.SignupRequests.Where(r => r.Id == request.Id).ExecuteDeleteAsync();
                return Results.Json(new { error = "Doğrulama e-postası gönderilemedi. Lütfen biraz sonra tekrar deneyin.", code = "mail_failed" },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            return Results.Accepted(value: accepted);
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

            // Bekleme sırasında kısa ad (platform yöneticisi) ya da e-posta başka yoldan alınmış olabilir.
            if (await db.Tenants.AnyAsync(t => t.Slug == req.Slug))
            {
                db.SignupRequests.Remove(req);
                await db.SaveChangesAsync();
                return Results.Conflict(new { error = "Bu kısa ad siz doğrulamadan önce başka bir işletmeye verildi. Lütfen farklı bir kısa adla yeniden kayıt olun.", code = "slug_taken" });
            }
            if (await db.Users.AnyAsync(u => u.Email == req.Email))
            {
                db.SignupRequests.Remove(req);
                await db.SaveChangesAsync();
                return Results.Conflict(new { error = "Bu e-posta adresiyle zaten bir hesap var. Giriş yapabilirsiniz.", code = "email_taken" });
            }

            // İşletme, şablon içeriği ve sahibi birlikte oluşur ya da hiçbiri oluşmaz; istek aynı işlemde silinir.
            await using var tx = await db.Database.BeginTransactionAsync();
            var tenant = new Tenant { Name = req.BusinessName, Slug = req.Slug };
            SectorTemplates.Find(req.Template)?.ApplyTo(tenant);
            db.Tenants.Add(tenant);
            db.SignupRequests.Remove(req);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                // Aynı bağlantı aynı anda iki kez açıldı ya da kısa ad tam o anda alındı.
                return invalid;
            }
            var owner = new User { TenantId = tenant.Id, Email = req.Email, Name = req.OwnerName, Role = UserRole.Owner, PasswordHash = req.PasswordHash };
            db.Users.Add(owner);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "Bu e-posta adresiyle zaten bir hesap var. Giriş yapabilirsiniz.", code = "email_taken" });
            }
            Audit.Signup(db, http, owner);
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return Results.Created($"/api/t/{tenant.Slug}", new { tenant.Slug, tenant.Name, email = owner.Email });
        }).RequireRateLimiting(RateLimits.Signup);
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
        return Validation.ValidateTenantUser(dto.OwnerName, UserRole.Owner)
               ?? Validation.ValidateEmail(dto.Email)
               ?? Validation.ValidatePassword(dto.Password)
               ?? (dto.AcceptTerms ? null : "Devam etmek için bilgilerinizin hesap oluşturmak amacıyla işlenmesini onaylayın.");
    }
}

/// <summary>Log kategorisi.</summary>
public sealed class SignupMailerLog;
