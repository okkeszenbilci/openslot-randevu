using System.Net.Mail;
using OpenSlot.Api.Notifications;

namespace OpenSlot.IntegrationTests;

/// <summary>
/// Giden e-postanın ham biçimi: spam filtreleri Message-ID'si olmayan ve metni base64 ile kodlanmış iletilere puan verir
/// (SpamAssassin MISSING_MID, MIME_BASE64_TEXT).
/// </summary>
public class EmailFormatTests
{
    private static string Raw(OutgoingMessage message, string from = "OpenSlot <bildirim@ornek.com>")
    {
        var dir = Directory.CreateTempSubdirectory("eposta-");
        try
        {
            using var mail = SmtpEmailChannel.BuildMessage(from, message);
            using var client = new SmtpClient { DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory, PickupDirectoryLocation = dir.FullName };
            client.Send(mail);
            return File.ReadAllText(Directory.GetFiles(dir.FullName).Single());
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void Eposta_gonderen_alan_adiyla_message_id_tasir()
    {
        var raw = Raw(new OutgoingMessage("musteri@ornek.net", "Konu", "Merhaba"));
        Assert.Matches(@"(?im)^Message-ID: <[0-9a-f]{32}@ornek\.com>\r?$", raw);
        Assert.NotEqual(
            System.Text.RegularExpressions.Regex.Match(raw, "Message-ID: (.*)").Value,
            System.Text.RegularExpressions.Regex.Match(Raw(new OutgoingMessage("musteri@ornek.net", "Konu", "Merhaba")), "Message-ID: (.*)").Value);
    }

    [Fact]
    public void Turkce_metin_base64_degil_okunur_kodlamayla_gider()
    {
        var raw = Raw(new OutgoingMessage("musteri@ornek.net", "Doğrulama", "Merhaba Şule, kaydınızı tamamlamak için bağlantıyı açın: https://ornek.com/panel/#/dogrula/abc"));
        Assert.DoesNotContain("Content-Transfer-Encoding: base64", raw);
        Assert.Contains("Content-Transfer-Encoding: quoted-printable", raw);
        Assert.Contains("charset=utf-8", raw);
        Assert.Contains("https://ornek.com/panel/#/dogrula/abc", raw.Replace("=\r\n", ""));
    }

    [Fact]
    public void Eposta_duz_metin_ve_html_olarak_birlikte_gider()
    {
        var raw = Raw(new OutgoingMessage("musteri@ornek.net", "Konu", "Merhaba Şule,\n\nhttps://ornek.com/panel/", new EmailBrand("Usta Berber", "#B45309")));
        Assert.Contains("multipart/alternative", raw);
        Assert.Contains("Content-Type: text/plain; charset=utf-8", raw);
        Assert.Contains("Content-Type: text/html; charset=utf-8", raw);
        Assert.DoesNotContain("base64", raw);
    }
}
