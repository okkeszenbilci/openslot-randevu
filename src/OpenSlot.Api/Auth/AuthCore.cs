using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Auth;

/// <summary>appsettings "Jwt" bölümü. Key mutlaka ortam değişkeninden (Jwt__Key) gelmeli.</summary>
public class JwtOptions
{
    public string Issuer { get; set; } = "OpenSlot";
    public string Audience { get; set; } = "OpenSlot";
    public string Key { get; set; } = "";
    /// <summary>YET-02: token süresi sınırlı.</summary>
    public int ExpiryMinutes { get; set; } = 60;
    /// <summary>Günde bir giriş: şifreyle girişten bu kadar saat sonra token artık yenilenmez.</summary>
    public int MaxSessionHours { get; set; } = 16;

    public SymmetricSecurityKey SigningKey()
    {
        if (Encoding.UTF8.GetByteCount(Key) < 32)
            throw new InvalidOperationException(
                "Jwt:Key ayarlı değil veya 32 bayttan kısa. Ortam değişkeni olarak verin: Jwt__Key=<en az 32 karakterlik rastgele değer>");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key));
    }

    public TokenValidationParameters ValidationParameters() => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = Audience,
        IssuerSigningKey = SigningKey(),
        ValidateIssuerSigningKey = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = Claims.Email,
        RoleClaimType = Claims.Role
    };
}

/// <summary>Token içindeki claim adları (kısa, eşlemesiz).</summary>
public static class Claims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Role = "role";
    public const string TenantId = "tenant_id";
    /// <summary>ENT-01: istek bir API anahtarıyla geldiyse anahtarın kimliği ve yetkileri.</summary>
    public const string ApiKeyId = "api_key_id";
    public const string Scope = "scope";
    /// <summary>Şifreyle girişin anı (Unix saniye). Yenilemede değişmeden taşınır.</summary>
    public const string AuthTime = "auth_time";
    /// <summary>Şifre hash'inden türetilmiş kısa özet: şifre değişince eski oturum yenilenemez.</summary>
    public const string PasswordStamp = "pwd";
    /// <summary>"Beni hatırla" ile girildi ("1"): süresi dolmuş token aynı gün içinde yenilenebilir.</summary>
    public const string RememberMe = "rm";
}

public class TokenService(JwtOptions options, TimeProvider clock)
{
    private readonly SigningCredentials _credentials = new(options.SigningKey(), SecurityAlgorithms.HmacSha256);

    /// <param name="authTime">Şifreyle girişin anı; null ise şimdi (yeni giriş). Yenilemede eski değer verilir.</param>
    public (string Token, DateTime ExpiresAt) Create(User user, bool rememberMe = false, DateTime? authTime = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(options.ExpiryMinutes);
        var claims = new List<Claim>
        {
            new(Claims.UserId, user.Id.ToString()),
            new(Claims.Email, user.Email),
            new(Claims.Role, user.Role.ToString()),
            new(Claims.AuthTime, new DateTimeOffset(authTime ?? now, TimeSpan.Zero).ToUnixTimeSeconds().ToString()),
            new(Claims.PasswordStamp, PasswordStamp(user))
        };
        if (rememberMe)
            claims.Add(new Claim(Claims.RememberMe, "1"));
        if (user.TenantId is { } tid)
            claims.Add(new Claim(Claims.TenantId, tid.ToString()));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = _credentials
        });
        return (token, expires);
    }

    public static string PasswordStamp(User user) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user.PasswordHash)))[..16];
}

/// <summary>YET-01: şifreler PBKDF2 ile (ASP.NET Core Identity PasswordHasher) hash'lenir.</summary>
public class PasswordService
{
    private readonly PasswordHasher<User> _hasher = new();
    // Var olmayan e-postayla girişte de aynı sürede yanıt vermek için kullanılan sahte hash.
    private readonly string _dummyHash;

    public PasswordService() => _dummyHash = _hasher.HashPassword(new User(), Guid.NewGuid().ToString());

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(User user, string password) =>
        _hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;

    /// <summary>Kullanıcı bulunamadığında çağrılır; "bu e-posta kayıtlı mı?" süre farkından anlaşılmasın.</summary>
    public void VerifyDummy(string password) => _hasher.VerifyHashedPassword(new User(), _dummyHash, password);
}

/// <summary>YET-06: başarısız giriş denemelerinde geçici kilitleme.</summary>
public static class LoginPolicy
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public static bool IsLockedOut(User u, DateTime utcNow) => u.LockoutUntil is { } until && until > utcNow;

    /// <summary>Başarısız denemeyi kaydeder. Bu deneme kilidi başlattıysa true döner.</summary>
    public static bool RegisterFailure(User u, DateTime utcNow)
    {
        // Önceki kilidin süresi dolmuşsa sayaç sıfırdan başlar.
        if (u.LockoutUntil is { } until && until <= utcNow)
        {
            u.LockoutUntil = null;
            u.FailedLoginCount = 0;
        }
        u.FailedLoginCount++;
        if (u.FailedLoginCount < MaxFailedAttempts) return false;
        u.LockoutUntil = utcNow + LockoutDuration;
        return true;
    }

    public static void RegisterSuccess(User u, DateTime utcNow)
    {
        u.FailedLoginCount = 0;
        u.LockoutUntil = null;
        u.LastLoginAt = utcNow;
    }
}

/// <summary>Rol ve işletme bazlı erişim kuralı (YET-03, YET-04). Saf fonksiyon: birim testi yazılabilir.</summary>
public static class Access
{
    /// <summary>
    /// Kullanıcı bu işletmede bu işi yapabilir mi? Platform yöneticisi her işletmeye erişir;
    /// diğerleri yalnızca kendi işletmesine ve yalnızca izin verilen rollerle.
    /// </summary>
    public static bool CanAccessTenant(UserRole role, int? userTenantId, int tenantId, IReadOnlyCollection<UserRole> allowed) =>
        role == UserRole.PlatformAdmin || (userTenantId == tenantId && allowed.Contains(role));
}
