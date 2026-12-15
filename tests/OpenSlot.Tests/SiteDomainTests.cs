using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Api;
using OpenSlot.Api.Sites;

namespace OpenSlot.Tests;

/// <summary>İşletme sitelerinin alan adları: biçim, iç ağ denetimi ve DNS doğrulama kuralı.</summary>
public class SiteDomainTests
{
    [Theory]
    [InlineData("berberali.com", "berberali.com")]
    [InlineData("  WWW.BerberAli.COM.  ", "www.berberali.com")]
    [InlineData("https://www.berberali.com/hizmetler?x=1", "www.berberali.com")]
    [InlineData("berberali.com:443", "berberali.com")]
    [InlineData("çiçekçi.com.tr", "xn--ieki-zoabc.com.tr")]
    [InlineData("klinik-12.com", "klinik-12.com")]
    public void Gecerli_alan_adi_sadelestirilir(string input, string expected)
    {
        Assert.True(DomainNames.TryNormalize(input, out var host, out var error), error);
        Assert.Equal(expected, host);
    }

    [Theory]
    [InlineData("")]
    [InlineData("berberali")]
    [InlineData("192.168.1.10")]
    [InlineData("[2001:db8::1]")]
    [InlineData("-berber.com")]
    [InlineData("berber_ali.com")]
    [InlineData("berber..com")]
    [InlineData("kullanici@berber.com")]
    [InlineData("berber.local")]
    [InlineData("localhost")]
    [InlineData("berber.com:abc")]
    public void Gecersiz_alan_adi_reddedilir(string input)
    {
        Assert.False(DomainNames.TryNormalize(input, out _, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Yerel_ad_yalnizca_sistemin_kendi_ayarinda_kabul_edilir()
    {
        Assert.False(DomainNames.TryNormalize("usta.openslot.localhost", out _, out _));
        Assert.True(DomainNames.TryNormalize("usta.openslot.localhost:8088", allowLocal: true, out var host, out _));
        Assert.Equal("usta.openslot.localhost", host);
        var dev = new SiteOptions { BaseDomain = "openslot.localhost", PublicScheme = "http", PublicPort = 8088 };
        Assert.Equal("http://onizleme.openslot.localhost:8088", dev.PreviewOrigin);
        var prod = new SiteOptions { BaseDomain = "openslot.app" };
        Assert.Equal("https://onizleme.openslot.app", prod.PreviewOrigin);
        Assert.Equal("http://a.openslot.localhost", new SiteOptions { PublicScheme = "http", PublicPort = 80 }.SiteUrl("a.openslot.localhost"));
    }

    [Fact]
    public void Punycode_okunur_gosterilir() => Assert.Equal("çiçekçi.com.tr", DomainNames.Display("xn--ieki-zoabc.com.tr"));

    [Theory]
    [InlineData("openslot.com.tr", true)]
    [InlineData("berber.openslot.com.tr", true)]
    [InlineData("xopenslot.com.tr", false)]
    [InlineData("openslot.com", false)]
    public void Kok_alan_adi_altindaki_adresler_ayirt_edilir(string host, bool under) =>
        Assert.Equal(under, DomainNames.IsUnder(host, "openslot.com.tr"));

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("10.1.2.3", true)]
    [InlineData("172.30.0.5", true)]
    [InlineData("192.168.0.20", true)]
    [InlineData("fd00::5", true)]
    [InlineData("::ffff:172.30.0.5", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("85.105.1.2", false)]
    [InlineData("2a01:4f8::1", false)]
    public void Ic_uc_yalnizca_yerel_ve_ozel_agdan_erisilir(string ip, bool expected) =>
        Assert.Equal(expected, SiteEndpoints.IsInternal(IPAddress.Parse(ip)));

    [Fact]
    public void Ic_uc_adressiz_istegi_reddeder() => Assert.False(SiteEndpoints.IsInternal(null));

    private sealed class FakeResolver(Func<string, IReadOnlyList<IPAddress>> answer) : IDomainResolver
    {
        public Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken ct) => Task.FromResult(answer(host));
    }

    private sealed class Monitor(SiteOptions value) : IOptionsMonitor<SiteOptions>
    {
        public SiteOptions CurrentValue => value;
        public SiteOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<SiteOptions, string?> listener) => null;
    }

    private static DomainVerifier Verifier(string[] server, params string[] found) =>
        new(new FakeResolver(_ => found.Select(IPAddress.Parse).ToList()), new Monitor(new SiteOptions { ServerAddresses = server }));

    [Fact]
    public async Task Tum_kayitlar_sunucuyu_gosteriyorsa_dogrulanir()
    {
        var r = await Verifier(["198.51.100.7", "2001:db8::7"], "198.51.100.7", "2001:db8::7").CheckAsync("a.com", default);
        Assert.True(r.Ok);
        Assert.Null(r.Error);
    }

    [Fact]
    public async Task Virgulle_yazilan_sunucu_adresleri_ayri_okunur()
    {
        var r = await Verifier(["198.51.100.7, 2001:db8::7"], "2001:db8::7").CheckAsync("a.com", default);
        Assert.True(r.Ok);
    }

    [Fact]
    public async Task Baska_sunucuyu_gosteren_kayit_varsa_dogrulanmaz()
    {
        var r = await Verifier(["198.51.100.7"], "198.51.100.7", "203.0.113.10").CheckAsync("a.com", default);
        Assert.False(r.Ok);
        Assert.Contains("203.0.113.10", r.Error);
        Assert.Contains("silinmeli", r.Error);
    }

    [Fact]
    public async Task Tamamen_baska_sunucuyu_gosteren_alan_adi_dogrulanmaz()
    {
        var r = await Verifier(["198.51.100.7"], "203.0.113.10").CheckAsync("a.com", default);
        Assert.False(r.Ok);
        Assert.Contains("başka bir sunucuyu", r.Error);
    }

    [Fact]
    public async Task Kaydi_olmayan_alan_adi_dogrulanmaz()
    {
        var r = await Verifier(["198.51.100.7"]).CheckAsync("a.com", default);
        Assert.False(r.Ok);
        Assert.Contains("bulunamadı", r.Error);
    }

    [Fact]
    public async Task Sunucu_adresi_ayarlanmamissa_dogrulama_yapilmaz()
    {
        var r = await Verifier([], "198.51.100.7").CheckAsync("a.com", default);
        Assert.False(r.Ok);
        Assert.Contains("ServerAddresses", r.Error);
    }
}

public class PricingOptionsTests
{
    [Fact]
    public void Bos_fiyat_ayari_hata_vermez_fiyatsiz_okunur()
    {
        // docker-compose.prod.yml, .env'de boş bırakılan fiyatı boş metin olarak geçirir.
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Pricing:SiteBasicMonthly"] = "",
                ["Pricing:SiteProfessionalMonthly"] = "499.90",
                ["Pricing:ContactEmail"] = ""
            }).Build();
        var o = new OpenSlot.Api.Sites.PricingOptions();
        ConfigurationBinder.Bind(config.GetSection("Pricing"), o);
        Assert.Null(o.SiteBasicMonthly);
        Assert.Equal(499.90m, o.SiteProfessionalMonthly);
    }
}
