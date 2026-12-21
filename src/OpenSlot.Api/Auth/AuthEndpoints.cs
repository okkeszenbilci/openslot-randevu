using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Api;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Auth;

public static class AuthEndpoints
{
    private static IResult Error(int status, string message) => Results.Json(new { error = message }, statusCode: status);

    // ------------------------------------------------------------------ /api/auth
    public static void MapAuth(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Kimlik doğrulama");

        // YET-01, YET-02, YET-06
        auth.MapPost("/login", async (LoginDto dto, HttpContext http, OpenSlotDbContext db, PasswordService passwords,
            TokenService tokens, TimeProvider clock) =>
        {
            var email = Validation.NormalizeEmail(dto.Email);
            var now = clock.GetUtcNow().UtcDateTime;
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

            // KVK-05: her giriş denemesi denetim kaydına yazılır.
            if (user is null || !user.IsActive)
            {
                passwords.VerifyDummy(dto.Password ?? "");
                Audit.Login(db, http, email, user, 401);
                await db.SaveChangesAsync();
                return Error(401, "E-posta veya şifre hatalı.");
            }
            if (LoginPolicy.IsLockedOut(user, now))
            {
                Audit.Login(db, http, email, user, 423);
                await db.SaveChangesAsync();
                return LockedOut(user, now);
            }

            if (!passwords.Verify(user, dto.Password ?? ""))
            {
                var lockedNow = LoginPolicy.RegisterFailure(user, now);
                Audit.Login(db, http, email, user, lockedNow ? 423 : 401);
                await db.SaveChangesAsync();
                return lockedNow ? LockedOut(user, now) : Error(401, "E-posta veya şifre hatalı.");
            }

            LoginPolicy.RegisterSuccess(user, now);
            Audit.Login(db, http, email, user, 200);
            await db.SaveChangesAsync();
            var (token, expiresAt) = tokens.Create(user, dto.RememberMe);
            return Results.Ok(new { token, expiresAt, user = ToView(user) });
        }).RequireRateLimiting(RateLimits.Login);

        // Masaüstü uygulaması / açık panel: oturumu yeniler (günde bir giriş). Kimlik doğrulaması bilinçli olarak yok:
        // "beni hatırla" ile girilmişse süresi dolmuş token da kabul edilir, bu yüzden token burada elle doğrulanır.
        // Her yeni token yine ExpiryMinutes (60 dk) geçerlidir; şifreyle girişten MaxSessionHours sonra yenileme biter.
        auth.MapPost("/refresh", async (RefreshDto dto, OpenSlotDbContext db, TokenService tokens, JwtOptions jwt, TimeProvider clock) =>
        {
            var expired = Error(401, "Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.");
            if (string.IsNullOrWhiteSpace(dto.Token)) return expired;

            var parameters = jwt.ValidationParameters();
            parameters.ValidateLifetime = false; // süre aşağıda "beni hatırla"ya göre denetlenir
            var result = await new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().ValidateTokenAsync(dto.Token, parameters);
            if (!result.IsValid || result.SecurityToken is not Microsoft.IdentityModel.JsonWebTokens.JsonWebToken token) return expired;

            string? Claim(string type) => token.TryGetPayloadValue<object>(type, out var v) ? v?.ToString() : null;
            if (Claim(Claims.ApiKeyId) is not null || !int.TryParse(Claim(Claims.UserId), out var userId)) return expired;

            var now = clock.GetUtcNow().UtcDateTime;
            var remember = Claim(Claims.RememberMe) == "1";
            if (token.ValidTo <= now && !remember) return expired;
            if (!long.TryParse(Claim(Claims.AuthTime), out var authUnix)) return expired;
            var authTime = DateTimeOffset.FromUnixTimeSeconds(authUnix).UtcDateTime;
            if (now - authTime > TimeSpan.FromHours(jwt.MaxSessionHours)) return expired;

            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            if (user is null || !user.IsActive || LoginPolicy.IsLockedOut(user, now)
                || Claim(Claims.PasswordStamp) != TokenService.PasswordStamp(user))
                return expired;

            var (newToken, expiresAt) = tokens.Create(user, remember, authTime);
            return Results.Ok(new { token = newToken, expiresAt });
        }).RequireRateLimiting(RateLimits.Refresh);

        auth.MapGet("/me", async (HttpContext http, OpenSlotDbContext db) =>
        {
            var u = await db.Users.AsNoTracking().FirstAsync(x => x.Id == http.UserId());
            // Panel, kullanıcının işletmesini (slug) buradan öğrenir. Platform yöneticisinde null.
            var tenant = u.TenantId is null ? null
                : await db.Tenants.AsNoTracking().Where(t => t.Id == u.TenantId)
                    .Select(t => new { t.Id, t.Name, t.Slug }).FirstAsync();
            return Results.Ok(new { user = ToView(u), tenant });
        }).RequireRole(UserRole.PlatformAdmin, UserRole.Owner, UserRole.Staff);

        // Panel tanıtım turu bitirildi ya da atlandı: bir daha kendiliğinden açılmaz (menüden yeniden açılabilir).
        auth.MapPost("/onboarding", async (HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var u = await db.Users.FirstAsync(x => x.Id == http.UserId());
            u.OnboardedAt ??= clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin, UserRole.Owner, UserRole.Staff);

        // Telefonu olmayan kullanıcıdan (kayıt formunda telefon istenmeden önce açılmış hesaplar) girişte istenir.
        // Yalnızca platformun ulaşması için; sitede ve müşterilere giden e-postalarda görünmez.
        auth.MapPut("/me/phone", async (PhoneDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Validation.ValidateOwnerPhone(dto.Phone) is { } error) return Error(400, error);
            var u = await db.Users.FirstAsync(x => x.Id == http.UserId());
            u.Phone = dto.Phone!.Trim();
            await db.SaveChangesAsync();
            return Results.Ok(new { phone = u.Phone });
        }).RequireRole(UserRole.Owner, UserRole.Staff).RequireRateLimiting(RateLimits.PublicWrite);

        auth.MapPost("/change-password", async (ChangePasswordDto dto, HttpContext http, OpenSlotDbContext db, PasswordService passwords) =>
        {
            var u = await db.Users.FirstAsync(x => x.Id == http.UserId());
            if (!passwords.Verify(u, dto.CurrentPassword ?? ""))
                return Error(400, "Mevcut şifre hatalı.");
            if (Validation.ValidatePassword(dto.NewPassword) is { } error)
                return Error(400, error);
            u.PasswordHash = passwords.Hash(u, dto.NewPassword);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin, UserRole.Owner, UserRole.Staff).RequireRateLimiting(RateLimits.Login);
    }

    private static IResult LockedOut(User user, DateTime now)
    {
        var minutes = (int)Math.Ceiling((user.LockoutUntil!.Value - now).TotalMinutes);
        return Error(StatusCodes.Status423Locked,
            $"Çok fazla hatalı deneme. Hesap {minutes} dakika sonra tekrar kullanılabilir.");
    }

    // ------------------------------------------------------------------ /api/t/{slug}/users (PAN-07)
    public static void MapUsers(this RouteGroupBuilder t)
    {
        t.MapGet("/users", async (HttpContext http, OpenSlotDbContext db) =>
            await db.Users.AsNoTracking().Where(u => u.TenantId == http.TenantId())
                .OrderBy(u => u.Role).ThenBy(u => u.Name)
                .Select(u => new UserView(u.Id, u.Email, u.Name, u.Role, u.TenantId, u.IsActive, u.LastLoginAt, u.LockoutUntil, u.OnboardedAt, u.Phone))
                .ToListAsync())
            .WithTags("Kullanıcılar").RequireTenantRole(UserRole.Owner);

        t.MapPost("/users", async (CreateUserDto dto, HttpContext http, OpenSlotDbContext db, PasswordService passwords) =>
        {
            var error = Validation.ValidateEmail(dto.Email)
                        ?? Validation.ValidateTenantUser(dto.Name, dto.Role)
                        ?? Validation.ValidatePassword(dto.Password);
            if (error is not null)
                return Error(400, error);

            var email = Validation.NormalizeEmail(dto.Email);
            if (await db.Users.AnyAsync(u => u.Email == email))
                return Error(409, "Bu e-posta adresi zaten kayıtlı.");

            var user = new User { TenantId = http.TenantId(), Email = email, Name = dto.Name.Trim(), Role = dto.Role };
            user.PasswordHash = passwords.Hash(user, dto.Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return Results.Created($"users/{user.Id}", ToView(user));
        }).WithTags("Kullanıcılar").RequireTenantRole(UserRole.Owner);

        t.MapPut("/users/{id:int}", async (int id, UpdateUserDto dto, HttpContext http, OpenSlotDbContext db) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == http.TenantId());
            if (user is null)
                return Error(404, "Kullanıcı bulunamadı.");
            if (Validation.ValidateTenantUser(dto.Name, dto.Role) is { } error)
                return Error(400, error);
            // İşletme sahibi kendini pasife alıp ya da yetkisini düşürüp işletmeyi sahipsiz bırakamasın.
            if (id == http.UserId() && (!dto.IsActive || dto.Role != user.Role))
                return Error(400, "Kendi rolünüzü değiştiremez veya kendinizi pasife alamazsınız.");

            user.Name = dto.Name.Trim();
            user.Role = dto.Role;
            user.IsActive = dto.IsActive;
            await db.SaveChangesAsync();
            return Results.Ok(ToView(user));
        }).WithTags("Kullanıcılar").RequireTenantRole(UserRole.Owner);

        // İşletme sahibi personelin şifresini sıfırlar; kilit de kaldırılır.
        t.MapPost("/users/{id:int}/reset-password", async (int id, ResetPasswordDto dto, HttpContext http,
            OpenSlotDbContext db, PasswordService passwords) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == http.TenantId());
            if (user is null)
                return Error(404, "Kullanıcı bulunamadı.");
            if (Validation.ValidatePassword(dto.NewPassword) is { } error)
                return Error(400, error);
            user.PasswordHash = passwords.Hash(user, dto.NewPassword);
            user.FailedLoginCount = 0;
            user.LockoutUntil = null;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithTags("Kullanıcılar").RequireTenantRole(UserRole.Owner);
    }

    public static UserView ToView(User u) =>
        new(u.Id, u.Email, u.Name, u.Role, u.TenantId, u.IsActive, u.LastLoginAt, u.LockoutUntil, u.OnboardedAt, u.Phone);
}

public static class RateLimits
{
    public const string Login = "login";
    /// <summary>Oturum yenileme: girişten ayrı sayılır, aynı IP'deki birkaç pencere giriş sınırını tüketmesin.</summary>
    public const string Refresh = "refresh";
    public const string PublicRead = "public-read";
    public const string PublicWrite = "public-write";
    /// <summary>Kendi kendine kayıt ve doğrulama: e-posta gönderdiği için en sıkı sınır.</summary>
    public const string Signup = "signup";
    /// <summary>Deneme e-postası: kullanıcı başına; kayıt ve şifre sıfırlamanın IP sınırını tüketmez.</summary>
    public const string TestEmail = "test-email";
}
