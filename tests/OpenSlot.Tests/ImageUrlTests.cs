using OpenSlot.Api.Api;

namespace OpenSlot.Tests;

/// <summary>KAY-05: kaynak fotoğrafı adresi.</summary>
public class ImageUrlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://ornek.test/dr-ayse.jpg")]
    [InlineData("/api/images/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    public void Bos_veya_https_adres_kabul_edilir(string? url) => Assert.Null(Validation.ValidateImageUrl(url, "Fotoğraf"));

    [Theory]
    [InlineData("http://ornek.test/a.jpg")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("/yerel/a.jpg")]
    [InlineData("/api/images/../../etc/passwd")]
    [InlineData("/api/images/3f2504e0")]
    public void Https_olmayan_adres_reddedilir(string url) => Assert.NotNull(Validation.ValidateImageUrl(url, "Fotoğraf"));

    [Fact]
    public void Cok_uzun_adres_reddedilir() =>
        Assert.NotNull(Validation.ValidateImageUrl("https://ornek.test/" + new string('a', 500), "Fotoğraf"));

    [Theory]
    [InlineData("89504E470D0A1A0A0000", "image/png")]
    [InlineData("FFD8FFE000104A464946", "image/jpeg")]
    [InlineData("524946460000000057454250", "image/webp")]
    [InlineData("474946383961", "image/gif")]
    [InlineData("3C73766720", null)]
    [InlineData("", null)]
    public void Gorsel_turu_dosya_imzasindan_belirlenir(string hex, string? expected) =>
        Assert.Equal(expected, ImageEndpoints.DetectContentType(Convert.FromHexString(hex)));
}
