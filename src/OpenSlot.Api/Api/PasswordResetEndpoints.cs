using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Api;

public record ForgotPasswordDto(string? Email);
public record CompletePasswordResetDto(string? Token, string? NewPassword);

/// <summary>
/// "Şifremi unuttum": POST /api/auth/forgot-password → e-postaya tek kullanımlık bağlantı →
/// POST /api/auth/reset-password ile yeni şifre. Yanıt, e-postanın kayıtlı olup olmamasından bağımsızdır
/// (kimin hesabı olduğu dışarıdan sorgulanamasın).
/// </summary>
public static class PasswordResetEndpoints
{
    public const string InvalidLink = "Şifre sıfırlama bağlantısı geçersiz, kullanılmış ya da süresi dolmuş. Lütfen yeni bir bağlantı isteyin.";

    /// <summary>
    /// Kullanıcıya yeni sıfırlama bağlantısı üretir ve e-postayla gönderir (önceki bağlantı geçersiz olur).
    /// "Şifremi unuttum" ve platform yöneticisinin "sıfırlama bağlantısı gönder" işlemi birlikte kullanır.
    /// </summary>
    public static async Task<bool> IssueAsync(OpenSlotDbContext db, HttpContext http, SignupMailer mailer, SignupOptions o,
        TimeProvider clock, User user, ILogger log, bool audit = true)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        db.PasswordResetTokens.RemoveRange(await db.PasswordResetTokens.Where(t => t.UserId == user.Id).ToListAsync());
        var token = SignupTokens.NewToken();
        var entry = new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = SignupTokens.Hash(token),
            IpAddress = http.Connection.RemoteIpAddress?.ToString(),
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(o.ResetMinutes)
        };
        db.PasswordResetTokens.Add(entry);
        // Yöneticinin gönderdiği bağlantı kendi işlemi olarak (denetim ara katmanı) kaydedilir; burada ikinci kez yazılmaz.
        if (audit) Audit.PasswordReset(db, http, user, "/api/auth/forgot-password", StatusCodes.Status202Accepted);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return true; } // aynı anda gelen iki istek: biri kazanır, bağlantı zaten gitti

        try
        {
            await mailer.SendAsync(await PlatformEmails.RenderAsync(db, PlatformEmailKind.PasswordReset, user.Email, new Dictionary<string, string>
            {
                ["{ad}"] = user.Name, ["{baglanti}"] = SignupTokens.ResetLink(o.PublicBaseUrl!, token), ["{sure}"] = o.ResetMinutes.ToString()
            }, http.RequestAborted), http.RequestAborted);
            return true;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Şifre sıfırlama e-postası gönderilemedi.");
            await db.PasswordResetTokens.Where(t => t.Id == entry.Id).ExecuteDeleteAsync();
            return false;
        }
    }

    public static void MapPasswordReset(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth").WithTags("Auth");

        g.MapPost("/forgot-password", async (ForgotPasswordDto dto, HttpContext http, OpenSlotDbContext db, SignupMailer mailer,
            IOptions<SignupOptions> options, TimeProvider clock, ILogger<SignupMailerLog> log) =>
        {
            if (!mailer.CanSendLinks)
                return Results.Json(new { error = "Bu kurulumda e-postayla şifre sıfırlama kapalı. Şifrenizi işletme sahibinize ya da platform yöneticisine sıfırlatın.", code = "reset_disabled" },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            if (Validation.ValidateEmail(dto.Email) is { } emailError)
                return Results.BadRequest(new { error = emailError });

            var o = options.Value;
            var now = clock.GetUtcNow().UtcDateTime;
            var email = Validation.NormalizeEmail(dto.Email);
            var accepted = Results.Accepted(value: new { email, minutes = o.ResetMinutes });

            await db.PasswordResetTokens.Where(t => t.ExpiresAt <= now).ExecuteDeleteAsync();

            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email && u.IsActive);
            if (user is null) return accepted;

            var previous = await db.PasswordResetTokens.FirstOrDefaultAsync(t => t.UserId == user.Id);
            // Art arda isteklerde yeni e-posta gönderilmez; önceki bağlantı geçerli kalır. Yanıt yine aynı.
            if (previous is not null && previous.CreatedAt > now.AddSeconds(-o.ResendSeconds)) return accepted;

            if (!await IssueAsync(db, http, mailer, o, clock, user, log))
                return Results.Json(new { error = "E-posta gönderilemedi. Lütfen biraz sonra tekrar deneyin.", code = "mail_failed" },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            return accepted;
        }).RequireRateLimiting(RateLimits.Signup);

        g.MapPost("/reset-password", async (CompletePasswordResetDto dto, HttpContext http, OpenSlotDbContext db,
            PasswordService passwords, TimeProvider clock) =>
        {
            var invalid = Results.BadRequest(new { error = InvalidLink, code = "invalid_token" });
            if (!SignupTokens.LooksValid(dto.Token)) return invalid;

            var now = clock.GetUtcNow().UtcDateTime;
            var hash = SignupTokens.Hash(dto.Token!);
            var entry = await db.PasswordResetTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
            if (entry is null) return invalid;
            if (entry.ExpiresAt <= now)
            {
                db.PasswordResetTokens.Remove(entry);
                await db.SaveChangesAsync();
                return invalid;
            }
            // Şifre kurala uymuyorsa bağlantı harcanmaz; kullanıcı aynı sayfada düzeltir.
            if (Validation.ValidatePassword(dto.NewPassword) is { } error)
                return Results.BadRequest(new { error });

            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == entry.UserId);
            if (user is null || !user.IsActive)
            {
                db.PasswordResetTokens.Remove(entry);
                await db.SaveChangesAsync();
                return invalid;
            }

            user.PasswordHash = passwords.Hash(user, dto.NewPassword!);
            // E-posta sahipliği kanıtlandı: kilit de kalkar.
            user.FailedLoginCount = 0;
            user.LockoutUntil = null;
            db.PasswordResetTokens.Remove(entry);
            Audit.PasswordReset(db, http, user, "/api/auth/reset-password", StatusCodes.Status200OK);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { return invalid; } // aynı bağlantı aynı anda iki kez kullanıldı
            return Results.Ok(new { email = user.Email });
        }).RequireRateLimiting(RateLimits.Signup);
    }
}
