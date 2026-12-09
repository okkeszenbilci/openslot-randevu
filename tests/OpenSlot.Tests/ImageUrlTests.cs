using OpenSlot.Api.Api;

namespace OpenSlot.Tests;

/// <summary>KAY-05: kaynak fotoğrafı adresi.</summary>
public class ImageUrlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://ornek.test/dr-ayse.jpg")]
    public void Bos_veya_https_adres_kabul_edilir(string? url) => Assert.Null(Validation.ValidateImageUrl(url, "Fotoğraf"));

    [Theory]
    [InlineData("http://ornek.test/a.jpg")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("/yerel/a.jpg")]
    public void Https_olmayan_adres_reddedilir(string url) => Assert.NotNull(Validation.ValidateImageUrl(url, "Fotoğraf"));

    [Fact]
    public void Cok_uzun_adres_reddedilir() =>
        Assert.NotNull(Validation.ValidateImageUrl("https://ornek.test/" + new string('a', 500), "Fotoğraf"));
}
