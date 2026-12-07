using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Data;

namespace OpenSlot.Api.Auth;

/// <summary>ENT-01: API anahtarının verebileceği yetkiler. Her uç nokta hangi yetkiyle açılacağını kendisi bildirir.</summary>
public static class ApiScopes
{
    public const string BookingsRead = "bookings:read";
    public const string BookingsWrite = "bookings:write";
    public const string CustomersRead = "customers:read";
    public const string CatalogRead = "catalog:read";

    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        [BookingsRead] = "Rezervasyonları listeleme",
        [BookingsWrite] = "Rezervasyon oluşturma, iptal, saat değiştirme, durum işaretleme",
        [CustomersRead] = "Müşteri kartlarını görme (kişisel veri)",
        [CatalogRead] = "Kaynak, kaynak türü ve kapalı dönemleri görme"
    };
}

/// <summary>
/// Anahtar biçimi: <c>osk_</c> + 8 karakterlik ön ek + <c>_</c> + 32 karakterlik gizli kısım (toplam ~190 bit rastgele).
/// Ön ek listede gösterilir ve aramada kullanılır; doğrulama tam anahtarın SHA-256 özetiyle yapılır. Anahtar yüksek
/// entropili rastgele değer olduğu için (şifre değil) yavaş hash gerekmez.
/// </summary>
public static class ApiKeyFormat
{
    public const string HeaderName = "X-Api-Key";
    private const string Alphabet = "abcdefghijkmnpqrstuvwxyz23456789"; // karışan karakterler (l, o, 0, 1) yok

    public static (string Key, string Prefix, string Hash) Generate()
    {
        var prefix = "osk_" + RandomString(8);
        var key = $"{prefix}_{RandomString(32)}";
        return (key, prefix, Hash(key));
    }

    /// <summary>Anahtardan ön eki çıkarır; biçim uymuyorsa null.</summary>
    public static string? PrefixOf(string? key)
    {
        if (key is null || key.Length != 4 + 8 + 1 + 32 || !key.StartsWith("osk_", StringComparison.Ordinal) || key[12] != '_')
            return null;
        return key[..12];
    }

    public static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();

    public static bool Matches(string key, string storedHash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(key)), Encoding.ASCII.GetBytes(storedHash));

    private static string RandomString(int length) =>
        string.Create(length, 0, (span, _) =>
        {
            for (var i = 0; i < span.Length; i++) span[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        });
}

/// <summary>
/// X-Api-Key başlığını doğrular. Başarılıysa kullanıcı yerine "anahtar" kimliği oluşur: işletme ve yetkiler claim
/// olarak eklenir. Hangi uç noktaya girebileceğine <see cref="AccessCheck"/> karar verir.
/// </summary>
public class ApiKeyAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, OpenSlotDbContext db, TimeProvider clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiKey";
    public const string InvalidKeyItem = "ApiKeyInvalid";
    private const string InvalidMessage = "API anahtarı geçersiz veya iptal edilmiş.";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyFormat.HeaderName, out var values)) return AuthenticateResult.NoResult();
        var key = values.ToString().Trim();
        var prefix = ApiKeyFormat.PrefixOf(key);
        var row = prefix is null ? null : await db.ApiKeys.AsNoTracking()
            .Where(k => k.Prefix == prefix && k.RevokedAt == null)
            .Select(k => new { k.Id, k.TenantId, k.KeyHash, k.Scopes, k.LastUsedAt })
            .FirstOrDefaultAsync(Context.RequestAborted);
        if (row is null || !ApiKeyFormat.Matches(key, row.KeyHash))
        {
            Context.Items[InvalidKeyItem] = true;
            return AuthenticateResult.Fail(InvalidMessage);
        }

        // Son kullanım zamanı: her istekte yazmamak için dakikada en fazla bir kez.
        var now = clock.GetUtcNow().UtcDateTime;
        if (row.LastUsedAt is null || row.LastUsedAt < now.AddMinutes(-1))
            await db.ApiKeys.Where(k => k.Id == row.Id).ExecuteUpdateAsync(s => s.SetProperty(k => k.LastUsedAt, now));

        var claims = new List<Claim>
        {
            new(Claims.ApiKeyId, row.Id.ToString()),
            new(Claims.TenantId, row.TenantId.ToString())
        };
        claims.AddRange(row.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => new Claim(Claims.Scope, s)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        await Response.WriteAsJsonAsync(new { error = InvalidMessage });
    }
}

/// <summary>Uç noktanın API anahtarıyla hangi yetkiyle kullanılabileceği. Bu işaret yoksa API anahtarı reddedilir.</summary>
public sealed record ApiScopeMetadata(string Scope);
