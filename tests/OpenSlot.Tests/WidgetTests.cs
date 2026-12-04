using OpenSlot.Api.Api;
using OpenSlot.Api.Engine;

namespace OpenSlot.Tests;

/// <summary>Rezervasyon kodu (REZ-09), müşteri bilgisi doğrulaması ve aydınlatma metni (KVK-01).</summary>
public class WidgetTests
{
    [Fact]
    public void Kod_8_karakter_ve_karistirilan_harf_icermez()
    {
        for (var i = 0; i < 1000; i++)
        {
            var code = BookingCode.New();
            Assert.Equal(BookingCode.Length, code.Length);
            Assert.All(code, c => Assert.Contains(c, BookingCode.Alphabet));
            Assert.DoesNotContain('0', code);
            Assert.DoesNotContain('O', code);
            Assert.DoesNotContain('1', code);
            Assert.DoesNotContain('I', code);
        }
    }

    [Fact]
    public void Kodlar_tekrar_etmez()
    {
        var codes = Enumerable.Range(0, 10_000).Select(_ => BookingCode.New()).ToHashSet();
        Assert.Equal(10_000, codes.Count);
    }

    [Theory]
    [InlineData("ab3k-7mpq", "AB3K7MPQ")]
    [InlineData(" AB3K 7MPQ ", "AB3K7MPQ")]
    [InlineData(null, "")]
    public void Kod_bicimden_bagimsiz_karsilastirilir(string? input, string expected) =>
        Assert.Equal(expected, BookingCode.Normalize(input));

    [Fact]
    public void Gecerli_musteri_bilgisi_kabul_edilir()
    {
        Assert.Null(Validation.ValidateCustomer("Ayşe Kaya", "0555 111 22 33", null));
        Assert.Null(Validation.ValidateCustomer("Ayşe Kaya", "+90 (555) 111-22-33", "Not"));
    }

    [Theory]
    [InlineData("", "05551112233", null)]
    [InlineData("Ayşe", "", null)]
    [InlineData("Ayşe", "abc", null)]          // rakam yok
    [InlineData("Ayşe", "123456", null)]       // 7 haneden kısa
    [InlineData("Ayşe", "<script>1234567", null)]
    public void Gecersiz_musteri_bilgisi_reddedilir(string name, string phone, string? note) =>
        Assert.NotNull(Validation.ValidateCustomer(name, phone, note));

    [Fact]
    public void Uzun_ad_ve_not_reddedilir()
    {
        Assert.NotNull(Validation.ValidateCustomer(new string('a', 201), "05551112233", null));
        Assert.NotNull(Validation.ValidateCustomer("Ayşe", "05551112233", new string('a', 1001)));
    }

    [Fact]
    public void Aydinlatma_metni_sinirli()
    {
        Assert.Null(Validation.ValidatePrivacyNotice(null));
        Assert.Null(Validation.ValidatePrivacyNotice(new string('a', 8000)));
        Assert.NotNull(Validation.ValidatePrivacyNotice(new string('a', 8001)));
    }
}
