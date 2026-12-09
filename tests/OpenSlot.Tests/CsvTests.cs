using OpenSlot.Api.Reports;

namespace OpenSlot.Tests;

/// <summary>RAP-04: Excel uyumlu CSV.</summary>
public class CsvTests
{
    [Fact]
    public void Noktali_virgul_ayirici_ve_virgullu_ondalik()
    {
        var csv = new Csv().Row("Saha A", 2, 85.25, new DateTime(2026, 12, 7, 9, 30, 0), new DateOnly(2026, 12, 7), null).ToString();
        Assert.Equal("Saha A;2;85,25;2026-12-07 09:30;2026-12-07;\r\n", csv);
    }

    [Theory]
    [InlineData("Ali; Veli", "\"Ali; Veli\"")]
    [InlineData("12\" ekran", "\"12\"\" ekran\"")]
    [InlineData("iki\nsatır", "\"iki\nsatır\"")]
    public void Ozel_karakterler_tirnaklanir(string value, string expected) =>
        Assert.Equal(expected, Csv.Format(value));

    [Theory]
    [InlineData("=HYPERLINK(\"http://kotu\")")]
    [InlineData("+90 555")]
    [InlineData("-1+1")]
    [InlineData("@SUM(A1)")]
    public void Formul_gibi_baslayan_metin_etkisizlestirilir(string value) =>
        Assert.StartsWith("'", Csv.Format(value).TrimStart('"'));

    [Fact]
    public void Sayi_formul_sayilmaz_ve_oran_yuzdeye_cevrilir()
    {
        Assert.Equal("-3", Csv.Format(-3));
        Assert.Equal(85.3, Csv.Percent(0.853));
        Assert.Null(Csv.Percent(null));
    }

    [Fact]
    public void Dosya_utf8_bom_ile_baslar()
    {
        var bytes = new Csv().Row("Gül").ToBytes();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
    }
}
