using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace OpenSlot.IntegrationTests;

/// <summary>
/// Masaüstü uygulaması: günde bir giriş. Token 60 dakika geçerli kalır, açık panel onu /api/auth/refresh ile yeniler;
/// şifreyle girişten 16 saat sonra, şifre değişince ya da kullanıcı pasife alınınca yenileme reddedilir.
/// "Beni hatırla" ile girilen oturumun süresi dolmuş token'ı da (aynı gün içinde) yenilenebilir.
/// </summary>
[Collection(ApiCollection.Name)]
public class RefreshTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<string> LoginTokenAsync(string email, string password, bool rememberMe = false)
    {
        var res = await fx.Anonymous().PostAsJsonAsync("/api/auth/login", new { email, password, rememberMe });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (await Body(res)).GetProperty("token").GetString()!;
    }

    private static Dictionary<string, string> ClaimsOf(string token) =>
        new JsonWebTokenHandler().ReadJsonWebToken(token).Claims
            .Where(c => c.Type is not ("exp" or "nbf" or "iat" or "iss" or "aud"))
            .ToDictionary(c => c.Type, c => c.Value);

    /// <summary>Gerçek bir token'ın claim'lerini alıp istenen süre / değişiklikle yeniden imzalar.</summary>
    private static string Forge(string token, DateTime issued, DateTime expires, Action<Dictionary<string, string>>? change = null,
        string key = ApiFixture.JwtKey)
    {
        var claims = ClaimsOf(token);
        change?.Invoke(claims);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "OpenSlot",
            Audience = "OpenSlot",
            Claims = claims.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
            IssuedAt = issued,
            NotBefore = issued,
            Expires = expires,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256)
        });
    }

    private static string Unix(DateTime utc) => new DateTimeOffset(utc).ToUnixTimeSeconds().ToString();

    private Task<HttpResponseMessage> RefreshAsync(string token) =>
        fx.Anonymous().PostAsJsonAsync("/api/auth/refresh", new { token });

    private async Task<HttpStatusCode> MeStatusAsync(string token)
    {
        var client = fx.Anonymous();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return (await client.GetAsync("/api/auth/me")).StatusCode;
    }

    [Fact]
    public async Task Login_token_tasir_auth_time_ve_pwd()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        var claims = ClaimsOf(await LoginTokenAsync($"sahip@{t.Slug}.test", ApiFixture.OwnerPassword));
        var authTime = DateTimeOffset.FromUnixTimeSeconds(long.Parse(claims["auth_time"]));
        Assert.InRange(authTime, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal(16, claims["pwd"].Length);
        Assert.False(claims.ContainsKey("rm"));
    }

    [Fact]
    public async Task Login_beni_hatirla_rm_ekler()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        var claims = ClaimsOf(await LoginTokenAsync($"sahip@{t.Slug}.test", ApiFixture.OwnerPassword, rememberMe: true));
        Assert.Equal("1", claims["rm"]);
    }

    [Fact]
    public async Task Refresh_yeni_token_verir_auth_time_korunur()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        var token = await LoginTokenAsync($"sahip@{t.Slug}.test", ApiFixture.OwnerPassword, rememberMe: true);
        // Girişten 3 saat sonra yenileme: auth_time yeni token'a aynen taşınır.
        var now = DateTime.UtcNow;
        var older = Forge(token, now.AddMinutes(-50), now.AddMinutes(10), c => c["auth_time"] = Unix(now.AddHours(-3)));

        var res = await RefreshAsync(older);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await Body(res);
        var fresh = body.GetProperty("token").GetString()!;
        Assert.True(body.GetProperty("expiresAt").GetDateTime() > now.AddMinutes(55));
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync(fresh));
        var claims = ClaimsOf(fresh);
        Assert.Equal(Unix(now.AddHours(-3)), claims["auth_time"]);
        Assert.Equal("1", claims["rm"]);
    }

    [Fact]
    public async Task Refresh_suresi_dolmus_rm_yoksa_401()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        var token = await LoginTokenAsync($"sahip@{t.Slug}.test", ApiFixture.OwnerPassword);
        var now = DateTime.UtcNow;
        var expired = Forge(token, now.AddHours(-3), now.AddHours(-2), c => c["auth_time"] = Unix(now.AddHours(-3)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(expired)).StatusCode);
    }

    [Fact]
    public async Task Refresh_suresi_dolmus_rm_varsa_200()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        var token = await LoginTokenAsync($"sahip@{t.Slug}.test", ApiFixture.OwnerPassword, rememberMe: true);
        var now = DateTime.UtcNow;
        var expired = Forge(token, now.AddHours(-3), now.AddHours(-2), c => c["auth_time"] = Unix(now.AddHours(-3)));
        Assert.Equal(HttpStatusCode.Unauthorized, await MeStatusAsync(expired)); // süresi dolmuş token API'de geçmez
        var res = await RefreshAsync(expired);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await MeStatusAsync((await Body(res)).GetProperty("token").GetString()!));
    }

    [Fact]
    public async Task Refresh_16_saati_asinca_401()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        var token = await LoginTokenAsync($"sahip@{t.Slug}.test", ApiFixture.OwnerPassword, rememberMe: true);
        var now = DateTime.UtcNow;
        var old = Forge(token, now.AddMinutes(-10), now.AddMinutes(50), c => c["auth_time"] = Unix(now.AddHours(-16).AddMinutes(-1)));
        var res = await RefreshAsync(old);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Contains("tekrar giriş", (await Body(res)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Refresh_sifre_degisince_401()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        var token = await LoginTokenAsync($"sahip@{t.Slug}.test", ApiFixture.OwnerPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = ApiFixture.OwnerPassword, newPassword = "Degisen2026sifre" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(token)).StatusCode);
    }

    [Fact]
    public async Task Refresh_pasif_kullanici_401()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        var email = $"sahip@{t.Slug}.test";
        var token = await LoginTokenAsync(email, ApiFixture.OwnerPassword);
        await fx.ExecuteSqlAsync("UPDATE Users SET IsActive = 0 WHERE Email = @e", ("@e", email));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(token)).StatusCode);
    }

    [Fact]
    public async Task Refresh_personel_ve_yonetici_icin_calisir()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        Assert.Equal(HttpStatusCode.Created, (await t.Owner.PostAsJsonAsync(t.Path("/users"),
            new { email = $"personel@{t.Slug}.test", name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" })).StatusCode);
        foreach (var (email, password) in new[] { ($"personel@{t.Slug}.test", ApiFixture.OwnerPassword), (ApiFixture.AdminEmail, ApiFixture.AdminPassword) })
        {
            var res = await RefreshAsync(await LoginTokenAsync(email, password));
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            Assert.Equal(HttpStatusCode.OK, await MeStatusAsync((await Body(res)).GetProperty("token").GetString()!));
        }
    }

    [Fact]
    public async Task Refresh_baska_anahtarla_imzali_401()
    {
        var t = await fx.CreateTenantAsync("berber", "yenile");
        var token = await LoginTokenAsync($"sahip@{t.Slug}.test", ApiFixture.OwnerPassword, rememberMe: true);
        var now = DateTime.UtcNow;
        var forged = Forge(token, now, now.AddMinutes(60), key: "baska-bir-imza-anahtari-0123456789-abcdefghijklmnopqrs");
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(forged)).StatusCode);
    }

    [Fact]
    public async Task Refresh_bozuk_token_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync("bu-bir-token-degil")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync("")).StatusCode);
    }
}
