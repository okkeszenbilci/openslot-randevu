using OpenSlot.Api.Api;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Signup;
using OpenSlot.Api.Sites;

namespace OpenSlot.Tests;

/// <summary>İşletmenin kendi kendine kaydı: doğrulama kodu, bağlantı ve form doğrulaması.</summary>
public class SignupTests
{
    private static SignupDto Valid() => new("Yıldız Berber", "yildiz-berber", "berber", "Ali Yıldız", "ali@ornek.test", "Gizli2026x", true, Phone: "0555 123 45 67");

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
    public void Musteri_baglantisi_kisa_kod_12_harf_rakam_ve_eski_uzun_kod_da_gecerli()
    {
        var a = SignupTokens.NewShortToken();
        Assert.Matches("^[A-Za-z0-9]{12}$", a);
        Assert.NotEqual(a, SignupTokens.NewShortToken());
        Assert.True(SignupTokens.LooksValidLink(a));
        Assert.True(SignupTokens.LooksValidLink(SignupTokens.NewToken()));   // daha önce gönderilmiş bağlantılar
        Assert.False(SignupTokens.LooksValid(a));                            // hesap doğrulama / şifre kodu yerine geçmez
        Assert.False(SignupTokens.LooksValidLink("abc-def_ghij"));
        Assert.False(SignupTokens.LooksValidLink("abcdefghijk"));
        Assert.False(SignupTokens.LooksValidLink(null));
    }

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
        { Valid() with { Phone = null }, "telefon" },
        { Valid() with { Phone = "12345" }, "telefon" },
        { Valid() with { Phone = "abc 555 123 45 67" }, "telefon" },
        { Valid() with { Domain = "isletmem.com" }, "Pro + Site" },
        { Valid() with { SitePlan = "pro", Domain = "isletmem.com" }, "Pro + Site" },
        { Valid() with { SitePlan = "basic" }, "Bilinmeyen paket" },
        { Valid() with { SitePlan = "prosite", Domain = "olmaz" }, "biçiminde" },
    };

    [Fact]
    public void ProSite_alan_adiyla_ya_da_alan_adsiz_gecerlidir()
    {
        Assert.Null(SignupEndpoints.Validate(Valid() with { SitePlan = "prosite", Domain = "www.isletmem.com.tr" }));
        Assert.Null(SignupEndpoints.Validate(Valid() with { SitePlan = "prosite", Domain = " " }));
        Assert.Null(SignupEndpoints.Validate(Valid() with { Phone = "+90 (555) 123-45-67" }));
    }

    [Fact]
    public void Satis_epostasinda_alan_adi_satiri()
    {
        Assert.Equal("isletmem.com (henüz alınmamış, satın alınması gerekiyor)", SitePlanRequests.DomainLine("isletmem.com", DomainRegistration.Available));
        Assert.Equal("isletmem.com (kayıtlı)", SitePlanRequests.DomainLine("isletmem.com", DomainRegistration.Registered));
        Assert.Equal("isletmem.com (otomatik kontrol edilemedi)", SitePlanRequests.DomainLine("isletmem.com", DomainRegistration.Unknown));
        Assert.Equal("belirtilmedi", SitePlanRequests.DomainLine(null, null));
    }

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
        var (_, body) = PlatformEmails.Default(PlatformEmailKind.SignupVerify);
        var text = PlatformEmails.Fill(body, new Dictionary<string, string>
        {
            ["{ad}"] = "Ali", ["{isletme}"] = "Yıldız Berber", ["{baglanti}"] = "https://x/panel/#/dogrula/KOD", ["{sure}"] = "24"
        });
        Assert.Contains("https://x/panel/#/dogrula/KOD", text);
        Assert.Contains("24 saat", text);
        Assert.Contains("Yıldız Berber", text);
    }
}
