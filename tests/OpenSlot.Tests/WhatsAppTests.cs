using System.Security.Cryptography;
using System.Text;
using OpenSlot.Api.Domain;
using OpenSlot.Api.WhatsApp;

namespace OpenSlot.Tests;

public class WhatsAppTests
{
    [Fact]
    public void Sablonlar_Meta_kurallarina_uyar()
    {
        Assert.Equal([NotificationKind.BookingCreated, NotificationKind.Reminder, NotificationKind.BookingRescheduled, NotificationKind.BookingCancelled],
            WhatsAppTemplates.All.Select(t => t.Kind));
        Assert.All(WhatsAppTemplates.All, t =>
        {
            Assert.Matches("^[a-z0-9_]+$", t.Name);
            for (var i = 1; i <= 5; i++) Assert.Contains($"{{{{{i}}}}}", t.Body);
            // Metin değişkenle başlayamaz ve bitemez.
            Assert.False(t.Body.StartsWith("{{") || t.Body.EndsWith("}}"));
        });
        Assert.Equal(4, WhatsAppTemplates.All.Select(t => t.Name).Distinct().Count());
        Assert.True(WhatsAppTemplates.Footer.Length <= 60);
        Assert.Null(WhatsAppTemplates.Find(NotificationKind.ReviewRequest));
        Assert.Null(WhatsAppTemplates.Find(NotificationKind.WaitlistSlotOpened));
    }

    [Fact]
    public void Degiskenler_temizlenir_ve_yeniden_doldurulmaz()
    {
        var v = WhatsAppTemplates.Parameters("Ayşe\n\t  {{5}}", new string('a', 300), new DateTime(2026, 12, 24, 14, 30, 0), " ");
        Assert.Equal("Ayşe {{5}}", v[0]);
        Assert.Equal(100, v[1].Length);
        Assert.Equal(["24 Aralık 2026 Perşembe", "14:30", "-"], v[2..]);
        var text = WhatsAppTemplates.Fill(WhatsAppTemplates.All[0], v);
        Assert.StartsWith("Merhaba Ayşe {{5}}, ", text);
        Assert.EndsWith(WhatsAppTemplates.Footer, text);
    }

    [Fact]
    public void Imza_dogrulanir()
    {
        var body = Encoding.UTF8.GetBytes("{\"a\":1}");
        var good = "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes("gizli"), body));
        Assert.True(WhatsAppWebhook.ValidSignature(body, good, "gizli"));
        Assert.True(WhatsAppWebhook.ValidSignature(body, good.ToLowerInvariant(), "gizli"));
        Assert.False(WhatsAppWebhook.ValidSignature(body, good, "baska"));
        Assert.False(WhatsAppWebhook.ValidSignature(Encoding.UTF8.GetBytes("{\"a\":2}"), good, "gizli"));
        foreach (var bad in new[] { null, "", "sha256=", "sha256=zz", good[7..] }) Assert.False(WhatsAppWebhook.ValidSignature(body, bad, "gizli"));
        Assert.False(WhatsAppWebhook.ValidSignature(body, "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Array.Empty<byte>(), body)), ""));
    }

    [Theory]
    [InlineData("DUR", true)]
    [InlineData(" dur. ", true)]
    [InlineData("Stop", true)]
    [InlineData("durum nedir", false)]
    [InlineData("dur bir dakika", false)]
    [InlineData(null, false)]
    public void Dur_yalniz_tek_sozcukken(string? text, bool expected) => Assert.Equal(expected, WhatsAppWebhook.IsOptOut(text));

    [Fact]
    public void Hata_kodlari_dogru_ayrilir()
    {
        Assert.True(WhatsAppClient.Error(131026, 400, null) is { Permanent: true, Account: false });
        Assert.True(WhatsAppClient.Error(190, 401, null) is { Permanent: true, Account: true });
        Assert.True(WhatsAppClient.Error(131016, 500, null) is { Permanent: false, Account: false });
        Assert.False(WhatsAppClient.Error(999999, 503, null).Permanent);
        Assert.Contains("ayrıntı", WhatsAppClient.Error(999999, 400, "ayrıntı").Message);
    }
}
