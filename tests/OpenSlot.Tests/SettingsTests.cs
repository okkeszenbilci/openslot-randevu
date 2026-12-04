using OpenSlot.Api.Api;
using OpenSlot.Api.Engine;

namespace OpenSlot.Tests;

/// <summary>İşletme ayarları (İŞL-03), kaynak türü (KAY-01), fiyat (HİZ-04) ve işletme saati.</summary>
public class SettingsTests
{
    private static TenantSettingsDto Valid() =>
        new("Şehir Polikliniği", "Europe/Istanbul", "TRY", "#2563EB",
            "https://example.com/logo.png", "0212 555 00 00", "info@example.com", "İstanbul");

    [Fact]
    public void Gecerli_ayarlar_kabul_edilir()
    {
        Assert.Null(Validation.ValidateTenantSettings(Valid()));
        // İsteğe bağlı alanlar boş bırakılabilir.
        Assert.Null(Validation.ValidateTenantSettings(new("A", "UTC", "eur", "#ffffff")));
    }

    [Fact]
    public void Gecersiz_saat_dilimi_reddedilir()
    {
        Assert.NotNull(Validation.ValidateTenantSettings(Valid() with { TimeZone = "Mars/Olympus" }));
        Assert.NotNull(Validation.ValidateTenantSettings(Valid() with { TimeZone = "" }));
    }

    [Theory]
    [InlineData("TL")]
    [InlineData("TRYY")]
    [InlineData("12$")]
    public void Gecersiz_para_birimi_reddedilir(string currency) =>
        Assert.NotNull(Validation.ValidateTenantSettings(Valid() with { Currency = currency }));

    [Theory]
    [InlineData("blue")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData("#2563EB; background:url(x)")]
    public void Gecersiz_renk_reddedilir(string color) =>
        Assert.NotNull(Validation.ValidateTenantSettings(Valid() with { PrimaryColor = color }));

    [Theory]
    [InlineData("http://example.com/logo.png")]  // https değil
    [InlineData("javascript:alert(1)")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("/logo.png")]                    // göreli adres
    public void Https_olmayan_logo_reddedilir(string url) =>
        Assert.NotNull(Validation.ValidateTenantSettings(Valid() with { LogoUrl = url }));

    [Fact]
    public void Gecersiz_iletisim_bilgisi_reddedilir()
    {
        Assert.NotNull(Validation.ValidateTenantSettings(Valid() with { ContactEmail = "yanlis" }));
        Assert.NotNull(Validation.ValidateTenantSettings(Valid() with { ContactPhone = "abc" }));
        Assert.NotNull(Validation.ValidateTenantSettings(Valid() with { Name = " " }));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("0", true)]
    [InlineData("150.50", true)]
    [InlineData("-1", false)]
    [InlineData("10.555", false)]   // 3 ondalık basamak
    public void Fiyat_kurallari(string? price, bool valid)
    {
        decimal? p = price is null ? null : decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(valid, Validation.ValidatePrice(p) is null);
    }

    [Fact]
    public void Kaynak_turu_adi_zorunlu_ve_sinirli()
    {
        Assert.Null(Validation.ValidateResourceType("Doktor"));
        Assert.NotNull(Validation.ValidateResourceType(" "));
        Assert.NotNull(Validation.ValidateResourceType(new string('a', 101)));
    }

    [Fact]
    public void Ayni_tur_gereksinimde_iki_kez_olamaz()
    {
        var reqs = new List<RequirementDto> { new(1), new(1, 2) };
        Assert.NotNull(Validation.ValidateService("Muayene", 20, 30, reqs));
    }

    [Fact]
    public void Isletme_saati_kendi_diliminde_hesaplanir()
    {
        // 09:00 UTC = 12:00 İstanbul (UTC+3, yaz saati yok) = 04:00 New York (kışın UTC-5).
        var utc = new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateTime(2026, 12, 4, 12, 0, 0), TenantTime.LocalNow(utc, "Europe/Istanbul"));
        Assert.Equal(new DateTime(2026, 12, 4, 4, 0, 0), TenantTime.LocalNow(utc, "America/New_York"));
    }

    [Fact]
    public void Bilinmeyen_dilimde_sunucu_saatine_duser()
    {
        var utc = new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
        Assert.Equal(TimeZoneInfo.ConvertTime(utc, TimeZoneInfo.Local).DateTime, TenantTime.LocalNow(utc, "Yok/Boyle"));
    }
}
