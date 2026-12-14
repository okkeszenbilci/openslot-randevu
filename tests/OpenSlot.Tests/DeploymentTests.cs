using System.Net;
using Microsoft.Extensions.Configuration;
using OpenSlot.Api.Hosting;

namespace OpenSlot.Tests;

/// <summary>Canlı ortam: katı üretim denetimi ve ters vekil ağ ayarı.</summary>
public class DeploymentTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();

    private static readonly (string, string?)[] Good =
    [
        ("Production:Strict", "true"),
        ("Jwt:Key", "Zk3q9V0p1xN7mR2tY8wB4cL6hJ5sD0aF-uE1iO9pQ"),
        ("Demo:Seed", "false"),
        ("Demo:EnableNaiveEndpoint", "false"),
        ("Webhooks:AllowHttp", "false"),
        ("Webhooks:AllowPrivateNetworks", "false"),
        ("Signup:LogLinks", "false"),
        ("Signup:PublicBaseUrl", "https://randevu.ornek.com"),
        ("Bootstrap:AdminPassword", "Uzun-ve-Guclu-Sifre-42")
    ];

    private static IConfiguration GoodWith(string key, string? value) =>
        Config(Good.Where(g => g.Item1 != key).Append((key, value)).ToArray());

    [Fact]
    public void Katı_mod_kapalıyken_hiçbir_şey_denetlenmez()
    {
        Assert.Empty(Deployment.ProductionProblems(Config(("Demo:Seed", "true"), ("Jwt:Key", "kısa"))));
    }

    [Fact]
    public void Doğru_yapılandırma_sorunsuz_geçer()
    {
        Assert.Empty(Deployment.ProductionProblems(Config(Good)));
        Deployment.EnsureProductionReady(Config(Good)); // atmaz
    }

    [Theory]
    [InlineData("Jwt:Key", "dev-only-openslot-jwt-signing-key-CHANGE-ME-in-production", "Jwt__Key")]
    [InlineData("Jwt:Key", "kısa-anahtar", "Jwt__Key")]
    [InlineData("Demo:Seed", "true", "Demo__Seed")]
    [InlineData("Demo:EnableNaiveEndpoint", "true", "Demo__EnableNaiveEndpoint")]
    [InlineData("Webhooks:AllowHttp", "true", "Webhooks__AllowHttp")]
    [InlineData("Webhooks:AllowPrivateNetworks", "true", "Webhooks__AllowHttp")]
    [InlineData("CalendarSync:AllowHttp", "true", "CalendarSync__AllowHttp")]
    [InlineData("CalendarSync:AllowPrivateNetworks", "true", "CalendarSync__AllowHttp")]
    [InlineData("Signup:LogLinks", "true", "Signup__LogLinks")]
    [InlineData("Signup:PublicBaseUrl", "http://randevu.ornek.com", "Signup__PublicBaseUrl")]
    [InlineData("Signup:PublicBaseUrl", null, "Signup__PublicBaseUrl")]
    [InlineData("Bootstrap:AdminPassword", "Admin2026dev", "Bootstrap__AdminPassword")]
    [InlineData("Bootstrap:AdminPassword", "kisa", "Bootstrap__AdminPassword")]
    [InlineData("Sites:StaticDns:berberali.com", "198.51.100.7", "Sites__StaticDns")]
    public void Demo_veya_zayıf_değer_açılışı_engeller(string key, string? value, string expectedSetting)
    {
        var problems = Deployment.ProductionProblems(GoodWith(key, value));
        Assert.Single(problems);
        Assert.Contains(expectedSetting, problems[0]);
        var ex = Assert.Throws<InvalidOperationException>(() => Deployment.EnsureProductionReady(GoodWith(key, value)));
        Assert.Contains(expectedSetting, ex.Message);
    }

    [Fact]
    public void Yönetici_şifresi_verilmemişse_sorun_sayılmaz()
    {
        // Yönetici zaten varsa şifre ortamda tutulmak zorunda değil.
        Assert.Empty(Deployment.ProductionProblems(GoodWith("Bootstrap:AdminPassword", null)));
    }

    [Fact]
    public void Güvenilen_ağlar_virgülle_ayrılmış_CIDR_listesinden_okunur()
    {
        var networks = Deployment.ParseNetworks(" 172.30.0.0/24, 10.0.0.0/8 ,fd00::/8");
        Assert.Equal(3, networks.Count);
        Assert.True(networks[0].Contains(IPAddress.Parse("172.30.0.4")));
        Assert.False(networks[0].Contains(IPAddress.Parse("172.30.1.4")));
        Assert.True(networks[1].Contains(IPAddress.Parse("10.200.3.1")));
        Assert.Empty(Deployment.ParseNetworks(null));
        Assert.Empty(Deployment.ParseNetworks(""));
    }

    [Theory]
    [InlineData("172.30.0.0")]
    [InlineData("172.30.0.0/33")]
    [InlineData("vekil/24")]
    public void Hatalı_ağ_açık_hata_verir(string value)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Deployment.ParseNetworks(value));
        Assert.Contains("ReverseProxy:KnownNetworks", ex.Message);
    }

    [Fact]
    public void Güvenilen_vekil_adresleri_okunur_hatalı_adres_reddedilir()
    {
        Assert.Equal([IPAddress.Parse("10.0.0.5"), IPAddress.Parse("::1")], Deployment.ParseAddresses("10.0.0.5, ::1"));
        Assert.Throws<InvalidOperationException>(() => Deployment.ParseAddresses("caddy"));
    }
}
