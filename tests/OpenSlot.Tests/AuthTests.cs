using Microsoft.IdentityModel.JsonWebTokens;
using OpenSlot.Api.Api;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Domain;

namespace OpenSlot.Tests;

/// <summary>Kimlik doğrulama ve yetkilendirme kuralları (YET-01..06).</summary>
public class AuthTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);

    private sealed class FixedClock(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc);
    }

    private static readonly JwtOptions Jwt = new() { Key = "test-key-test-key-test-key-test-key-0123", ExpiryMinutes = 60 };

    // ---------------------------------------------------------------- Rol ve işletme erişimi (YET-03, YET-04)

    [Fact]
    public void Isletme_sahibi_kendi_isletmesine_erisir()
    {
        Assert.True(Access.CanAccessTenant(UserRole.Owner, 1, 1, [UserRole.Owner]));
    }

    [Fact]
    public void Baska_isletmenin_verisine_erisilemez()
    {
        Assert.False(Access.CanAccessTenant(UserRole.Owner, 1, 2, [UserRole.Owner, UserRole.Staff]));
    }

    [Fact]
    public void Personel_yalnizca_izin_verilen_islere_erisir()
    {
        Assert.True(Access.CanAccessTenant(UserRole.Staff, 1, 1, [UserRole.Owner, UserRole.Staff]));
        Assert.False(Access.CanAccessTenant(UserRole.Staff, 1, 1, [UserRole.Owner]));
    }

    [Fact]
    public void Platform_yoneticisi_her_isletmeye_erisir()
    {
        Assert.True(Access.CanAccessTenant(UserRole.PlatformAdmin, null, 7, [UserRole.Owner]));
    }

    // ---------------------------------------------------------------- Geçici kilitleme (YET-06)

    [Fact]
    public void Besinci_hatali_denemede_hesap_kilitlenir()
    {
        var u = new User();
        for (var i = 0; i < LoginPolicy.MaxFailedAttempts - 1; i++)
            Assert.False(LoginPolicy.RegisterFailure(u, Now));
        Assert.False(LoginPolicy.IsLockedOut(u, Now));

        Assert.True(LoginPolicy.RegisterFailure(u, Now));
        Assert.True(LoginPolicy.IsLockedOut(u, Now.AddMinutes(14)));
        Assert.False(LoginPolicy.IsLockedOut(u, Now.AddMinutes(15)));
    }

    [Fact]
    public void Kilit_suresi_dolunca_sayac_sifirdan_baslar()
    {
        var u = new User();
        for (var i = 0; i < LoginPolicy.MaxFailedAttempts; i++) LoginPolicy.RegisterFailure(u, Now);

        var later = Now.AddMinutes(16);
        Assert.False(LoginPolicy.RegisterFailure(u, later)); // tek hatayla yeniden kilitlenmez
        Assert.Equal(1, u.FailedLoginCount);
    }

    [Fact]
    public void Basarili_giris_sayaci_sifirlar()
    {
        var u = new User();
        LoginPolicy.RegisterFailure(u, Now);
        LoginPolicy.RegisterFailure(u, Now);
        LoginPolicy.RegisterSuccess(u, Now);
        Assert.Equal(0, u.FailedLoginCount);
        Assert.Null(u.LockoutUntil);
        Assert.Equal(Now, u.LastLoginAt);
    }

    // ---------------------------------------------------------------- Şifre (YET-01)

    [Fact]
    public void Sifre_hashlenir_ve_dogrulanir()
    {
        var pw = new PasswordService();
        var u = new User { Email = "a@b.test" };
        u.PasswordHash = pw.Hash(u, "Gizli2026");

        Assert.DoesNotContain("Gizli2026", u.PasswordHash);
        Assert.True(pw.Verify(u, "Gizli2026"));
        Assert.False(pw.Verify(u, "gizli2026"));
    }

    [Theory]
    [InlineData("kisa1", false)]          // 8 karakterden kısa
    [InlineData("sadeceharf", false)]     // rakam yok
    [InlineData("12345678", false)]       // harf yok
    [InlineData("Guvenli2026", true)]
    public void Sifre_kurali(string password, bool valid)
    {
        Assert.Equal(valid, Validation.ValidatePassword(password) is null);
    }

    // ---------------------------------------------------------------- JWT (YET-02)

    [Fact]
    public async Task Token_kullaniciyi_rolu_ve_isletmesiyle_tasir()
    {
        var user = new User { Id = 42, Email = "sahip@x.test", Role = UserRole.Owner, TenantId = 3 };
        var (token, expires) = new TokenService(Jwt, new FixedClock(DateTime.UtcNow)).Create(user);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, Jwt.ValidationParameters());

        Assert.True(result.IsValid);
        Assert.Equal("42", result.Claims[Claims.UserId]);
        Assert.Equal("Owner", result.Claims[Claims.Role]);
        Assert.Equal("3", result.Claims[Claims.TenantId]);
        Assert.InRange(expires - DateTime.UtcNow, TimeSpan.FromMinutes(59), TimeSpan.FromMinutes(61));
    }

    [Fact]
    public async Task Suresi_dolmus_token_reddedilir()
    {
        var user = new User { Id = 1, Email = "a@b.test", Role = UserRole.Staff, TenantId = 1 };
        var (token, _) = new TokenService(Jwt, new FixedClock(DateTime.UtcNow.AddHours(-2))).Create(user);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, Jwt.ValidationParameters());
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Baska_anahtarla_imzalanmis_token_reddedilir()
    {
        var other = new JwtOptions { Key = "another-key-another-key-another-key-999" };
        var (token, _) = new TokenService(other, TimeProvider.System).Create(new User { Id = 1, Email = "a@b.test", Role = UserRole.PlatformAdmin });

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, Jwt.ValidationParameters());
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Kisa_veya_eksik_anahtarla_uygulama_baslamaz()
    {
        Assert.Throws<InvalidOperationException>(() => new JwtOptions { Key = "" }.SigningKey());
        Assert.Throws<InvalidOperationException>(() => new JwtOptions { Key = "kisa-anahtar" }.SigningKey());
    }

    // ---------------------------------------------------------------- Girdi doğrulama

    [Theory]
    [InlineData("sehir-poliklinigi", true)]
    [InlineData("Sehir Poliklinigi", false)]
    [InlineData("-bas-tire", false)]
    [InlineData("a", false)]
    public void Isletme_kisa_adi_kurali(string slug, bool valid)
    {
        Assert.Equal(valid, Validation.ValidateSlug(slug) is null);
    }

    [Fact]
    public void Isletme_icinden_platform_yoneticisi_rolu_verilemez()
    {
        Assert.NotNull(Validation.ValidateTenantUser("Ali", UserRole.PlatformAdmin));
        Assert.Null(Validation.ValidateTenantUser("Ali", UserRole.Staff));
    }

    [Theory]
    [InlineData(" Sahip@Ornek.TEST ", "sahip@ornek.test")]
    public void Eposta_kucuk_harfe_cevrilir(string input, string expected)
    {
        Assert.Equal(expected, Validation.NormalizeEmail(input));
        Assert.Null(Validation.ValidateEmail(input));
    }
}
