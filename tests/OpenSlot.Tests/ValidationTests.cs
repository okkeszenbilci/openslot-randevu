using OpenSlot.Api.Api;

namespace OpenSlot.Tests;

/// <summary>Kaynak ve hizmet oluşturma/düzenleme uç noktalarının ortak doğrulama kuralları.</summary>
public class ValidationTests
{
    private static WorkingHourDto Wh(DayOfWeek d, int from, int to) => new(d, new(from, 0), new(to, 0));

    [Fact]
    public void Gecerli_kaynak_kabul_edilir()
    {
        var hours = new List<WorkingHourDto> { Wh(DayOfWeek.Monday, 9, 12), Wh(DayOfWeek.Monday, 13, 17) };
        Assert.Null(Validation.ValidateResource("Oda 101", 1, 10, hours));
    }

    [Theory]
    [InlineData("", 1, 0)]      // ad boş
    [InlineData("   ", 1, 0)]   // ad sadece boşluk
    [InlineData("Oda", 0, 0)]   // kapasite < 1
    [InlineData("Oda", 1, -5)]  // negatif tampon
    public void Gecersiz_kaynak_reddedilir(string name, int capacity, int buffer)
    {
        Assert.NotNull(Validation.ValidateResource(name, capacity, buffer, null));
    }

    [Fact]
    public void Bitisi_baslangictan_once_olan_calisma_saati_reddedilir()
    {
        var hours = new List<WorkingHourDto> { Wh(DayOfWeek.Monday, 17, 9) };
        Assert.NotNull(Validation.ValidateWorkingHours(hours));
    }

    [Fact]
    public void Ayni_gun_cakisan_calisma_araliklari_reddedilir()
    {
        var hours = new List<WorkingHourDto> { Wh(DayOfWeek.Monday, 9, 13), Wh(DayOfWeek.Monday, 12, 17) };
        Assert.Equal("Pazartesi günü için çalışma aralıkları çakışıyor.", Validation.ValidateWorkingHours(hours));
    }

    [Fact]
    public void Farkli_gunlerdeki_ayni_saatler_cakisma_sayilmaz()
    {
        var hours = new List<WorkingHourDto> { Wh(DayOfWeek.Monday, 9, 17), Wh(DayOfWeek.Tuesday, 9, 17) };
        Assert.Null(Validation.ValidateWorkingHours(hours));
    }

    [Fact]
    public void Ucuca_eklenen_araliklar_kabul_edilir()
    {
        // 09–12 ve 12–17: bitiş anı dahil değil, çakışma yok (K1 ile aynı tanım).
        var hours = new List<WorkingHourDto> { Wh(DayOfWeek.Monday, 9, 12), Wh(DayOfWeek.Monday, 12, 17) };
        Assert.Null(Validation.ValidateWorkingHours(hours));
    }

    [Fact]
    public void Gecerli_hizmet_kabul_edilir()
    {
        var reqs = new List<RequirementDto> { new(1, 1), new(2, 1) };
        Assert.Null(Validation.ValidateService("Muayene", 20, 20, reqs));
    }

    [Fact]
    public void Gereksinimsiz_hizmet_reddedilir()
    {
        Assert.NotNull(Validation.ValidateService("Muayene", 20, 20, new List<RequirementDto>()));
    }

    [Fact]
    public void Sifir_miktarli_gereksinim_reddedilir()
    {
        Assert.NotNull(Validation.ValidateService("Maç", 60, 60, new List<RequirementDto> { new(1, 0) }));
    }

    [Theory]
    [InlineData(0, 15)]
    [InlineData(30, 0)]
    public void Sure_veya_adim_pozitif_olmali(int duration, int step)
    {
        Assert.NotNull(Validation.ValidateService("Ders", duration, step, new List<RequirementDto> { new(1, 1) }));
    }
}
