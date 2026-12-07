using OpenSlot.Api.Api;
using OpenSlot.Api.Engine;

namespace OpenSlot.Tests;

/// <summary>Hafta 8 küçük işler: resmi tatiller (ÇAL-04) ve günlük rezervasyon sınırı doğrulaması (REZ-10).</summary>
public class SmallFeatureTests
{
    [Fact]
    public void Sabit_tatiller_her_yil_gelir()
    {
        var list = PublicHolidays.ForYear(2031); // dini bayram tablosunda olmayan yıl
        Assert.False(PublicHolidays.HasReligiousHolidays(2031));
        Assert.Equal(8, list.Count); // 7 sabit tatil + 28 Ekim arifesi
        var cumhuriyet = list.Single(h => h.Key == "29-ekim");
        Assert.Equal(new DateTime(2031, 10, 29), cumhuriyet.Start);
        Assert.Equal(new DateTime(2031, 10, 30), cumhuriyet.End);
        Assert.False(cumhuriyet.HalfDay);
    }

    [Fact]
    public void Arife_yarim_gun_1300_ten_baslar()
    {
        var arife = PublicHolidays.ForYear(2026).Single(h => h.Key == "28-ekim-arife");
        Assert.True(arife.HalfDay);
        Assert.Equal(new DateTime(2026, 10, 28, 13, 0, 0), arife.Start);
        Assert.Equal(new DateTime(2026, 10, 29), arife.End);
    }

    [Theory]
    [InlineData(2026, "2026-03-20", "2026-03-23", "2026-05-27", "2026-05-31")]
    [InlineData(2027, "2027-03-09", "2027-03-12", "2027-05-16", "2027-05-20")]
    public void Dini_bayramlar_tablodaki_tarihlerle(int year, string rStart, string rEnd, string kStart, string kEnd)
    {
        Assert.True(PublicHolidays.HasReligiousHolidays(year));
        var list = PublicHolidays.ForYear(year);
        var ramazan = list.Single(h => h.Key == "ramazan");
        var kurban = list.Single(h => h.Key == "kurban");
        Assert.Equal(DateTime.Parse(rStart), ramazan.Start);
        Assert.Equal(DateTime.Parse(rEnd), ramazan.End); // 3 gün
        Assert.Equal(DateTime.Parse(kStart), kurban.Start);
        Assert.Equal(DateTime.Parse(kEnd), kurban.End); // 4 gün
        // Arifeler bayramın bir gün öncesi, öğleden sonra.
        Assert.Equal(ramazan.Start.AddHours(-11), list.Single(h => h.Key == "ramazan-arife").Start);
        Assert.Equal(kurban.Start.AddHours(-11), list.Single(h => h.Key == "kurban-arife").Start);
    }

    [Fact]
    public void Tatiller_sirali_ve_anahtarlar_benzersiz()
    {
        var list = PublicHolidays.ForYear(2026);
        Assert.Equal(12, list.Count);
        Assert.Equal(list.OrderBy(h => h.Start), list);
        Assert.Equal(list.Count, list.Select(h => h.Key).Distinct().Count());
        Assert.All(list, h => Assert.True(h.End > h.Start));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(50, true)]
    [InlineData(-1, false)]
    [InlineData(51, false)]
    public void Gunluk_sinir_0_50_arasinda(int max, bool ok)
    {
        Assert.Equal(ok, Validation.ValidateDailyLimit(max) is null);
    }
}
