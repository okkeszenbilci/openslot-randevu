using System.Text.Json;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Sites;

namespace OpenSlot.Tests;

/// <summary>Kayıtta istenen alan adı: kayıt edilebilir ad, whois ve RDAP yanıtlarının yorumu.</summary>
public class DomainRegistryTests
{
    [Theory]
    [InlineData("isletmem.com", "isletmem.com")]
    [InlineData("www.Isletmem.COM", "isletmem.com")]
    [InlineData("https://isletmem.com/", "isletmem.com")]
    [InlineData("www.isletmem.com.tr", "isletmem.com.tr")]
    [InlineData("randevu.isletmem.com.tr", "isletmem.com.tr")]
    [InlineData("isletmem.tr", "isletmem.tr")]
    [InlineData("shop.isletmem.net", "isletmem.net")]
    public void Kayit_edilebilir_ad(string input, string expected)
    {
        Assert.True(DomainRegistry.TryRegistrable(input, "siteler.test", out var domain, out var error), error);
        Assert.Equal(expected, domain);
    }

    [Fact]
    public void Turkce_karakterli_ad_punycode_olur()
    {
        Assert.True(DomainRegistry.TryRegistrable("www.Çiçekçi.com", "siteler.test", out var domain, out _));
        Assert.Equal(new System.Globalization.IdnMapping().GetAscii("çiçekçi.com"), domain);
    }

    [Theory]
    [InlineData("")]
    [InlineData("isletmem")]
    [InlineData("x.siteler.test")]
    [InlineData("siteler.test")]
    [InlineData("com.tr")]
    [InlineData("192.168.1.1")]
    public void Gecersiz_ya_da_platform_adi_reddedilir(string input)
    {
        Assert.False(DomainRegistry.TryRegistrable(input, "siteler.test", out _, out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void Whois_yorumu()
    {
        Assert.Equal(DomainRegistration.Available, DomainRegistry.ParseWhois("No match found for x.com.tr"));
        Assert.Equal(DomainRegistration.Registered, DomainRegistry.ParseWhois("** Domain Name: google.com.tr\nDomain Status: Active"));
        Assert.Equal(DomainRegistration.Unknown, DomainRegistry.ParseWhois("Query limit exceeded"));
        Assert.Equal(DomainRegistration.Unknown, DomainRegistry.ParseWhois(""));
    }

    [Fact]
    public void Rdap_yorumu()
    {
        Assert.Equal(DomainRegistration.Registered, DomainRegistry.FromRdapStatus(200));
        Assert.Equal(DomainRegistration.Available, DomainRegistry.FromRdapStatus(404));
        Assert.Equal(DomainRegistration.Unknown, DomainRegistry.FromRdapStatus(500));
        Assert.Equal(DomainRegistration.Unknown, DomainRegistry.FromRdapStatus(429));
    }

    [Fact]
    public void Rdap_onyukleme_tld_bulur()
    {
        using var doc = JsonDocument.Parse("""{"services":[[["com","net"],["https://rdap.verisign.com/com/v1/"]]]}""");
        Assert.Equal("https://rdap.verisign.com/com/v1/", DomainRegistry.RdapBase(doc, "isletmem.com"));
        Assert.Equal("https://rdap.verisign.com/com/v1/", DomainRegistry.RdapBase(doc, "isletmem.net"));
        Assert.Null(DomainRegistry.RdapBase(doc, "isletmem.xyz"));
    }
}
