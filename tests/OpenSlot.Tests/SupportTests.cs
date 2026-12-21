using OpenSlot.Api.Api;
using OpenSlot.Api.Domain;

namespace OpenSlot.Tests;

/// <summary>Destek talepleri: form doğrulaması ve mesaj sonrası durum geçişi.</summary>
public class SupportTests
{
    [Fact]
    public void Gecerli_yeni_talep() => Assert.Null(SupportRules.Validate("website", "Site açılmıyor", "Merhaba, sitem açılmıyor.", isNew: true));

    [Theory]
    [InlineData(null, "Başlık", "Mesaj", "Konu")]
    [InlineData("uzay", "Başlık", "Mesaj", "Konu")]
    [InlineData("general", " ", "Mesaj", "Başlık")]
    [InlineData("general", "Başlık", " ", "Mesaj")]
    public void Eksik_ya_da_hatali_yeni_talep(string? category, string? subject, string? body, string expected)
    {
        var error = SupportRules.Validate(category, subject, body, isNew: true);
        Assert.NotNull(error);
        Assert.Contains(expected, error);
    }

    [Fact]
    public void Uzunluk_sinirlari()
    {
        Assert.Contains("150", SupportRules.Validate("general", new string('a', 151), "Mesaj", isNew: true));
        Assert.Contains("4000", SupportRules.Validate("general", "Başlık", new string('a', 4001), isNew: true));
        Assert.Null(SupportRules.Validate("general", new string('a', 150), new string('a', 4000), isNew: true));
    }

    [Fact]
    public void Yanit_yalnizca_mesaj_ister()
    {
        Assert.Null(SupportRules.Validate(null, null, "Teşekkürler", isNew: false));
        Assert.NotNull(SupportRules.Validate(null, null, "", isNew: false));
    }

    [Theory]
    [InlineData(SupportStatus.Open, false, SupportStatus.Open)]
    [InlineData(SupportStatus.Answered, false, SupportStatus.Open)]
    [InlineData(SupportStatus.Closed, false, SupportStatus.Open)]
    [InlineData(SupportStatus.Open, true, SupportStatus.Answered)]
    [InlineData(SupportStatus.Closed, true, SupportStatus.Answered)]
    public void Mesajdan_sonra_durum(SupportStatus current, bool fromPlatform, SupportStatus expected) =>
        Assert.Equal(expected, SupportRules.AfterMessage(current, fromPlatform));
}
