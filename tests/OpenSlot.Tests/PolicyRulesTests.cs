using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;

namespace OpenSlot.Tests;

/// <summary>K9 (önceden rezervasyon), K10 (iptal politikası) ve K11 (kapalı dönem) kuralları.</summary>
public class PolicyRulesTests
{
    // 2026-12-07 bir Pazartesi. "Şimdi" testlerde sabit: Pazartesi 10:00.
    private static readonly DateTime Monday = new(2026, 12, 7);
    private static readonly DateTime Now = Monday.AddHours(10);
    private static DateTime At(int h, int m = 0) => Monday.AddHours(h).AddMinutes(m);

    private static Resource Res(int id, int typeId = 1) => new()
    {
        Id = id,
        ResourceTypeId = typeId,
        Name = $"R{id}",
        Capacity = 1,
        WorkingHours = { new WorkingHour { DayOfWeek = DayOfWeek.Monday, StartTime = new(9, 0), EndTime = new(17, 0) } }
    };

    private static Service Svc(int minNotice = 0, int? maxDays = null, int cancelNotice = 0) => new()
    {
        Id = 1,
        DurationMinutes = 60,
        MinNoticeMinutes = minNotice,
        MaxAdvanceDays = maxDays,
        CancelNoticeMinutes = cancelNotice,
        Requirements = { new ServiceRequirement { Id = 1, ResourceTypeId = 1, Quantity = 1 } }
    };

    private static BookingEngine.EngineContext Ctx(IEnumerable<Resource> resources,
        params (int? resourceId, DateTime start, DateTime end)[] timeOffs) => new()
    {
        Resources = resources.ToDictionary(r => r.Id),
        Usage = Array.Empty<(int, DateTime, DateTime, int)>().ToLookup(u => u.Item1, u => (u.Item2, u.Item3, u.Item4)),
        TimeOffs = timeOffs.ToList()
    };

    // ---------------------------------------------------------------- K8 + K9

    [Fact]
    public void Gecmis_saat_reddedilir()
    {
        Assert.Equal(BookingError.InPast, BookingEngine.CheckTiming(Svc(), At(9), Now).Error);
    }

    [Fact]
    public void Sinir_yoksa_hemen_sonraki_saat_alinabilir()
    {
        Assert.Equal(BookingError.None, BookingEngine.CheckTiming(Svc(), At(10, 5), Now).Error);
    }

    [Fact]
    public void Minimum_onceden_rezervasyon_suresi_uygulanir()
    {
        var svc = Svc(minNotice: 120); // en az 2 saat önce
        Assert.Equal(BookingError.TooSoon, BookingEngine.CheckTiming(svc, At(11, 59), Now).Error);
        Assert.Equal(BookingError.None, BookingEngine.CheckTiming(svc, At(12), Now).Error); // tam 2 saat: kabul
    }

    [Fact]
    public void Maksimum_ileri_tarih_gunun_sonuna_kadar_gecerlidir()
    {
        var svc = Svc(maxDays: 30);
        Assert.Equal(BookingError.None, BookingEngine.CheckTiming(svc, Monday.AddDays(30).AddHours(23), Now).Error);
        Assert.Equal(BookingError.TooFar, BookingEngine.CheckTiming(svc, Monday.AddDays(31).AddHours(9), Now).Error);
    }

    // ---------------------------------------------------------------- K10

    [Fact]
    public void Iptal_suresi_dolmadan_musteri_iptal_edebilir()
    {
        var svc = Svc(cancelNotice: 24 * 60);
        Assert.True(BookingEngine.CanCustomerCancel(svc, Now.AddHours(24), Now));   // tam 24 saat kala: olur
        Assert.False(BookingEngine.CanCustomerCancel(svc, Now.AddHours(23), Now));  // 23 saat kala: olmaz
    }

    [Fact]
    public void Baslamis_rezervasyon_musteri_tarafindan_iptal_edilemez()
    {
        Assert.False(BookingEngine.CanCustomerCancel(Svc(), Now, Now));
        Assert.False(BookingEngine.CanCustomerCancel(Svc(), Now.AddMinutes(-30), Now));
    }

    [Theory]
    [InlineData("0555 111 22 33", "5551112233", true)]
    [InlineData("5551112233", "+90 (555) 111-22-33", true)]
    [InlineData("05551112233", "5551112234", false)]
    [InlineData("5551112233", "", false)]
    [InlineData("", "", false)]
    public void Iptal_icin_telefon_bicimden_bagimsiz_eslesir(string stored, string given, bool expected)
    {
        Assert.Equal(expected, BookingEngine.PhonesMatch(stored, given));
    }

    // ---------------------------------------------------------------- K11

    [Fact]
    public void Kapali_donemdeki_kaynak_atlanir_digeri_atanir()
    {
        var ctx = Ctx(new[] { Res(1), Res(2) }, (1, At(9), At(13))); // R1 öğlene kadar izinli
        var result = BookingEngine.TryAssign(Svc(), At(11), At(12), ctx);
        Assert.Equal(2, Assert.Single(result!).ResourceId);
    }

    [Fact]
    public void Isletme_geneli_tatilde_hicbir_kaynak_atanmaz()
    {
        var ctx = Ctx(new[] { Res(1), Res(2) }, (null, Monday, Monday.AddDays(1)));
        Assert.Null(BookingEngine.TryAssign(Svc(), At(11), At(12), ctx));
    }

    [Fact]
    public void Kapali_doneme_kismen_tasan_rezervasyon_reddedilir()
    {
        var ctx = Ctx(new[] { Res(1) }, (1, At(14), At(17)));
        Assert.Null(BookingEngine.TryAssign(Svc(), At(13, 30), At(14, 30), ctx));
    }

    [Fact]
    public void Kapali_donem_bitisine_bitisik_rezervasyon_alinir()
    {
        // K1: bitiş anı dahil değil. 09–12 izin, 12–13 rezervasyonu çakışmaz.
        var ctx = Ctx(new[] { Res(1) }, (1, At(9), At(12)));
        Assert.NotNull(BookingEngine.TryAssign(Svc(), At(12), At(13), ctx));
    }

    [Fact]
    public void Baska_kaynagin_kapali_donemi_etkilemez()
    {
        var ctx = Ctx(new[] { Res(1) }, (99, At(9), At(17)));
        Assert.NotNull(BookingEngine.TryAssign(Svc(), At(11), At(12), ctx));
    }
}

/// <summary>REZ-08: Tamamlandı / Gelmedi durum geçişleri.</summary>
public class StatusChangeTests
{
    private static readonly DateTime Start = new(2026, 12, 7, 10, 0, 0);

    [Theory]
    [InlineData(BookingStatus.Confirmed, BookingStatus.Completed)]
    [InlineData(BookingStatus.Confirmed, BookingStatus.NoShow)]
    [InlineData(BookingStatus.Completed, BookingStatus.NoShow)]   // yanlış işaretleme düzeltilebilir
    [InlineData(BookingStatus.NoShow, BookingStatus.Completed)]
    public void Baslamis_rezervasyon_isaretlenebilir(BookingStatus from, BookingStatus to)
    {
        Assert.Null(BookingEngine.CheckStatusChange(from, to, Start, Start.AddMinutes(1)));
    }

    [Fact]
    public void Saati_gelmemis_rezervasyon_isaretlenemez()
    {
        Assert.NotNull(BookingEngine.CheckStatusChange(BookingStatus.Confirmed, BookingStatus.Completed, Start, Start.AddMinutes(-1)));
    }

    [Fact]
    public void Iptal_edilmis_rezervasyon_degistirilemez()
    {
        Assert.NotNull(BookingEngine.CheckStatusChange(BookingStatus.Cancelled, BookingStatus.Completed, Start, Start.AddHours(1)));
    }

    [Fact]
    public void Onay_bekleyen_talep_once_onaylanmali()
    {
        Assert.Contains("onaylanmalı", BookingEngine.CheckStatusChange(BookingStatus.Pending, BookingStatus.Completed, Start, Start.AddHours(1)));
        Assert.True(BookingEngine.IsActiveStatus(BookingStatus.Pending));
        Assert.False(BookingEngine.IsActiveStatus(BookingStatus.Cancelled));
    }

    [Theory]
    [InlineData(BookingStatus.Pending)]    // onay bekleyene geri dönülmez
    [InlineData(BookingStatus.Confirmed)]  // geri alma kapasiteyi aşabilir
    [InlineData(BookingStatus.Cancelled)]  // iptal ayrı uç noktadan
    public void Yalnizca_tamamlandi_veya_gelmedi_hedeflenebilir(BookingStatus target)
    {
        Assert.NotNull(BookingEngine.CheckStatusChange(BookingStatus.NoShow, target, Start, Start.AddHours(1)));
    }
}
