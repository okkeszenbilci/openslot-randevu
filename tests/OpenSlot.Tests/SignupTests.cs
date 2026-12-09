using OpenSlot.Api.Api;
using OpenSlot.Api.Signup;

namespace OpenSlot.Tests;

/// <summary>İşletmenin kendi kendine kaydı: doğrulama kodu, bağlantı ve form doğrulaması.</summary>
public class SignupTests
{
    private static SignupDto Valid() => new("Yıldız Berber", "yildiz-berber", "berber", "Ali Yıldız", "ali@ornek.test", "Gizli2026x", true);

    [Fact]
    public void Kod_43_karakter_base64url_ve_her_seferinde_farkli()
    {
        var a = SignupTokens.NewToken();
        var b = SignupTokens.NewToken();
        Assert.Equal(43, a.Length);
        Assert.True(SignupTokens.LooksValid(a));
        Assert.NotEqual(a, b);
        Assert.DoesNotContain('+', a);
        Assert.DoesNotContain('/', a);
        Assert.DoesNotContain('=', a);
    }

    [Fact]
    public void Ozet_sha256_hex_ve_kararli()
    {
        var token = SignupTokens.NewToken();
        var hash = SignupTokens.Hash(token);
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, SignupTokens.Hash(token));
        Assert.NotEqual(hash, SignupTokens.Hash(SignupTokens.NewToken()));
        Assert.Matches("^[0-9a-f]{64}$", hash);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kisa")]
    [InlineData("' OR 1=1 --aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 44 karakter
    public void Bicimsiz_kod_reddedilir(string? token) => Assert.False(SignupTokens.LooksValid(token));

    [Fact]
    public void Kod_adresin_diyez_kisminda_tasinir()
    {
        var link = SignupTokens.VerifyLink("https://randevu.ornek.com/", "abc");
        Assert.Equal("https://randevu.ornek.com/panel/#/dogrula/abc", link);
    }

    [Fact]
    public void Gecerli_form_kabul_edilir() => Assert.Null(SignupEndpoints.Validate(Valid()));

    [Fact]
    public void Sablonsuz_kayit_gecerlidir() => Assert.Null(SignupEndpoints.Validate(Valid() with { Template = null }));

    public static TheoryData<SignupDto, string> Hatalar => new()
    {
        { Valid() with { BusinessName = " " }, "İşletme adı" },
        { Valid() with { Slug = "Büyük Harf" }, "" },
        { Valid() with { Template = "uzay-istasyonu" }, "şablon" },
        { Valid() with { OwnerName = null }, "Ad zorunlu" },
        { Valid() with { Email = "eposta-degil" }, "e-posta" },
        { Valid() with { Password = "kisa1" }, "8 karakter" },
        { Valid() with { Password = "sadeceharf" }, "rakam" },
        { Valid() with { AcceptTerms = false }, "onaylayın" },
    };

    [Theory]
    [MemberData(nameof(Hatalar))]
    public void Hatali_form_aciklamayla_reddedilir(SignupDto dto, string expected)
    {
        var error = SignupEndpoints.Validate(dto);
        Assert.NotNull(error);
        Assert.Contains(expected, error);
    }

    [Fact]
    public void Dogrulama_epostasi_baglanti_ve_sureyi_icerir()
    {
        var m = SignupMessages.Verify("ali@ornek.test", "Ali", "Yıldız Berber", "https://x/panel/#/dogrula/KOD", 24);
        Assert.Equal("ali@ornek.test", m.Recipient);
        Assert.Contains("https://x/panel/#/dogrula/KOD", m.Body);
        Assert.Contains("24 saat", m.Body);
        Assert.Contains("Yıldız Berber", m.Body);
    }
}
