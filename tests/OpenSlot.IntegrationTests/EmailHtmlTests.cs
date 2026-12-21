using OpenSlot.Api.Notifications;

namespace OpenSlot.IntegrationTests;

/// <summary>Düz metin bildirimlerin HTML e-postaya dönüştürülmesi (işletmenin kendi yazdığı metinler dahil).</summary>
public class EmailHtmlTests
{
    private static readonly EmailBrand Berber = new("Usta Berber", "#B45309");

    [Fact]
    public void Etiketli_satirlar_ayrinti_tablosu_olur()
    {
        var html = EmailHtml.Render(Berber, "Rezervasyonunuz alındı",
            "Merhaba Ali,\n\nRezervasyonunuz alındı.\n\nHizmet: Saç kesimi\nTarih: 8 Aralık 2026 Salı\nSaat: 14:30 – 15:00\n\nUsta Berber");
        Assert.Contains("<table", html);
        Assert.Contains(">Hizmet<", html);
        Assert.Contains(">Saç kesimi<", html);
        Assert.Contains(">14:30 – 15:00<", html);
        Assert.Contains("Usta Berber", html);
    }

    [Fact]
    public void Tek_basina_baglanti_dugme_olur_ve_duz_hali_de_yazilir()
    {
        var link = "https://openslot.example/panel/#/dogrula/abc_DEF-123";
        var html = EmailHtml.Render(EmailBrand.OpenSlot, "Doğrulama", $"Merhaba,\n\nAçın:\n\n{link}\n\nTeşekkürler.");
        Assert.Contains($"href=\"{link}\"", html);
        Assert.Contains("Kaydı tamamla", html);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(html, System.Text.RegularExpressions.Regex.Escape($"href=\"{link}\"")).Count);
    }

    [Theory]
    [InlineData("https://x.test/panel/#/sifre-yenile/t", "Şifreyi yenile")]
    [InlineData("https://x.test/degerlendir.html#t", "Değerlendir")]
    [InlineData("https://x.test/d#t", "Değerlendir")]
    [InlineData("https://x.test/b#t", "Randevuyu onayla")]
    [InlineData("https://x.test/bekleme.html#t", "Randevuyu onayla")]
    [InlineData("https://x.test/panel/", "Panele giriş yap")]
    [InlineData("https://baska.test/bir-sayfa", "Bağlantıyı aç")]
    public void Dugme_yazisi_baglantinin_turune_gore(string link, string label) =>
        Assert.Contains(label, EmailHtml.Render(EmailBrand.OpenSlot, "K", $"Metin\n\n{link}"));

    [Fact]
    public void Isletmenin_yazdigi_metin_html_olarak_calismaz()
    {
        var html = EmailHtml.Render(new EmailBrand("A&B <Kuaför>", "#2563EB"), "<b>Konu</b>",
            "<script>alert(1)</script> \"tırnak\"\n\nNot: <img src=x onerror=alert(1)>");
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<img src=x", html);
        Assert.DoesNotContain("<b>Konu</b>", html);
        Assert.Contains("A&amp;B &lt;Kuaför&gt;", html);
    }

    [Fact]
    public void Satir_icindeki_baglanti_tiklanir_olur() =>
        Assert.Contains("href=\"https://x.test/a?b=1&amp;c=2\"", EmailHtml.Render(EmailBrand.OpenSlot, "K", "Bakın: https://x.test/a?b=1&c=2 lütfen."));

    [Theory]
    [InlineData("#FDE047", "#262433")] // açık sarı: koyu yazı
    [InlineData("#1E3A8A", "#ffffff")] // koyu lacivert: beyaz yazı
    public void Dugme_yazisi_renge_gore_okunur(string color, string text) =>
        Assert.Matches($"Panele giriş yap", System.Text.RegularExpressions.Regex.Match(
            EmailHtml.Render(new EmailBrand("X", color), "K", "Metin\n\nhttps://x.test/panel/"), $"color:{text}[^>]*>Panele giriş yap").Value);

    [Theory]
    [InlineData("kırmızı")]
    [InlineData("#12345")]
    [InlineData("red;background:url(x)")]
    public void Gecersiz_renk_varsayilana_doner(string color)
    {
        var html = EmailHtml.Render(new EmailBrand("X", color), "K", "Metin\n\nhttps://x.test/panel/");
        Assert.DoesNotContain(color, html);
        Assert.Contains(EmailBrand.OpenSlot.Color, html);
    }
}
