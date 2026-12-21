using OpenSlot.Api.Api;

namespace OpenSlot.Tests;

/// <summary>Destek eki: tür dosya imzasından anlaşılır, dosya adı temizlenir ve uzantı gerçek türe göre yazılır.</summary>
public class SupportAttachmentTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];
    private static readonly byte[] Pdf = "%PDF-1.7\n"u8.ToArray();

    [Fact]
    public void Tur_imzadan_anlasilir()
    {
        Assert.Equal("image/png", SupportAttachments.DetectContentType(Png));
        Assert.Equal("application/pdf", SupportAttachments.DetectContentType(Pdf));
        Assert.Equal("image/jpeg", SupportAttachments.DetectContentType([0xFF, 0xD8, 0xFF, 0xE0]));
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>")]
    [InlineData("<!doctype html><html><script>alert(1)</script>")]
    [InlineData("MZ\u0090\u0000")] // Windows çalıştırılabilir dosyası
    [InlineData("PK\u0003\u0004")] // zip / docx
    [InlineData("düz metin")]
    public void Kabul_edilmeyen_turler_reddedilir(string content) =>
        Assert.Null(SupportAttachments.DetectContentType(System.Text.Encoding.UTF8.GetBytes(content)));

    [Theory]
    [InlineData("fatura.pdf", "application/pdf", "fatura.pdf")]
    [InlineData("fatura.pdf.exe", "application/pdf", "fatura.pdf")]
    [InlineData("ekran.html", "image/png", "ekran.png")]
    [InlineData("C:\\Users\\ali\\Desktop\\ekran görüntüsü.PNG", "image/png", "ekran görüntüsü.png")]
    [InlineData("../../etc/passwd", "image/jpeg", "passwd.jpg")]
    [InlineData("\"kötü\"<ad>|?*.jpg", "image/jpeg", "kötüad.jpg")]
    [InlineData("Dr. Ahmet raporu.pdf", "application/pdf", "Dr. Ahmet raporu.pdf")]
    [InlineData("", "image/gif", "ek.gif")]
    [InlineData("...", "image/webp", "ek.webp")]
    [InlineData(null, "application/pdf", "ek.pdf")]
    public void Dosya_adi_temizlenir(string? raw, string type, string expected) =>
        Assert.Equal(expected, SupportAttachments.SafeName(raw, type));

    [Fact]
    public void Uzun_ad_kisaltilir_uzanti_korunur()
    {
        var name = SupportAttachments.SafeName(new string('a', 500) + ".pdf", "application/pdf");
        Assert.Equal(SupportAttachments.MaxNameLength, name.Length);
        Assert.EndsWith(".pdf", name);
    }
}
