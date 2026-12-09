using System.Net;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Integrations;

namespace OpenSlot.Tests;

/// <summary>ENT-01 API anahtarı biçimi ve ENT-02 webhook kuralları (adres doğrulama, SSRF koruması).</summary>
public class IntegrationFeatureTests
{
    [Fact]
    public void Anahtar_bicimi_ve_ozet()
    {
        var (key, prefix, hash) = ApiKeyFormat.Generate();
        Assert.Matches("^osk_[a-z2-9]{8}_[a-z2-9]{32}$", key);
        Assert.Equal(prefix, ApiKeyFormat.PrefixOf(key));
        Assert.Equal(64, hash.Length);
        Assert.True(ApiKeyFormat.Matches(key, hash));
        Assert.False(ApiKeyFormat.Matches(key[..^1] + (key[^1] == 'a' ? 'b' : 'a'), hash));
        Assert.NotEqual(key, ApiKeyFormat.Generate().Key); // her seferinde farklı
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("osk_abc")]
    [InlineData("Bearer osk_abcdefgh_abcdefghijabcdefghijabcdefghijab")]
    [InlineData("xyz_abcdefgh_abcdefghijabcdefghijabcdefghijab")]
    public void Bicimi_bozuk_anahtar_reddedilir(string? key) => Assert.Null(ApiKeyFormat.PrefixOf(key));

    [Theory]
    [InlineData("https://ornek.com/hook", false, true)]
    [InlineData("http://ornek.com/hook", false, false)]
    [InlineData("http://ornek.com/hook", true, true)]
    [InlineData("ftp://ornek.com/hook", true, false)]
    [InlineData("/goreli/adres", true, false)]
    [InlineData("https://kullanici:sifre@ornek.com/hook", false, false)]
    [InlineData("", false, false)]
    public void Webhook_adresi_dogrulanir(string url, bool allowHttp, bool ok) =>
        Assert.Equal(ok, WebhookRules.ValidateUrl(url, allowHttp) is null);

    [Fact]
    public void Webhook_olaylari_dogrulanir()
    {
        Assert.Null(WebhookRules.ValidateEvents([WebhookEvents.BookingCreated, WebhookEvents.BookingCancelled]));
        Assert.NotNull(WebhookRules.ValidateEvents([]));
        Assert.NotNull(WebhookRules.ValidateEvents(["booking.deleted"]));
        Assert.NotNull(WebhookRules.ValidateEvents([WebhookEvents.Ping])); // ping yalnızca panelden test için
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("10.1.2.3", true)]
    [InlineData("172.16.0.5", true)]
    [InlineData("172.31.255.255", true)]
    [InlineData("192.168.1.10", true)]
    [InlineData("169.254.169.254", true)] // bulut metadata servisi
    [InlineData("100.64.0.1", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("::1", true)]
    [InlineData("fd00::1", true)]
    [InlineData("fe80::1", true)]
    [InlineData("::ffff:10.0.0.1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("172.32.0.1", false)]
    [InlineData("2606:4700:4700::1111", false)]
    public void Ozel_ag_adresleri_engellenir(string ip, bool isPrivate) =>
        Assert.Equal(isPrivate, WebhookRules.IsPrivate(IPAddress.Parse(ip)));

    [Fact]
    public void Yetki_ve_olay_listeleri_bos_degil()
    {
        Assert.Contains(ApiScopes.BookingsWrite, ApiScopes.All.Keys);
        Assert.Equal(4, WebhookEvents.All.Count);
        Assert.Contains(WebhookEvents.BookingConfirmed, WebhookEvents.All.Keys); // HİZ-07
    }
}
