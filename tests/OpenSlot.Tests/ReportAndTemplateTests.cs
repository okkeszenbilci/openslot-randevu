using OpenSlot.Api.Api;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Reports;
using OpenSlot.Api.Templates;

namespace OpenSlot.Tests;

/// <summary>Hafta 7: doluluk / oran / ısı haritası hesapları (RAP-01..03) ve sektör şablonları (İŞL-05).</summary>
public class ReportAndTemplateTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static DateTime At(int day, int h, int m = 0) => Monday.AddDays(day).ToDateTime(new TimeOnly(h, m));

    private static ReportResource Doctor(int id = 1, int capacity = 1) => new(id, "Dr", 1, "Doktor", capacity, true,
    [
        (DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(12, 0)),
        (DayOfWeek.Monday, new TimeOnly(13, 0), new TimeOnly(17, 0))
    ]);

    private static ReportBooking Booking(DateTime start, int minutes, BookingStatus status = BookingStatus.Completed, int resourceId = 1, int qty = 1) =>
        new(start, start.AddMinutes(minutes), status, 1, [(resourceId, qty)]);

    // ------------------------------------------------------------------ RAP-01 doluluk

    [Fact]
    public void Calisma_suresi_ogle_arasini_saymaz()
    {
        Assert.Equal(7 * 60, ReportCalculator.AvailableMinutes(Doctor(), Monday, []));
        Assert.Equal(0, ReportCalculator.AvailableMinutes(Doctor(), Monday.AddDays(1), [])); // Salı çalışmıyor
    }

    [Fact]
    public void Kapali_donem_calisma_suresinden_dusulur()
    {
        // 10:00–14:00 izin: sabahtan 2 saat, öğleden sonradan 1 saat düşer (öğle arası zaten kapalı).
        var off = new ReportTimeOff(1, At(0, 10), At(0, 14));
        Assert.Equal(4 * 60, ReportCalculator.AvailableMinutes(Doctor(), Monday, [off]));
    }

    [Fact]
    public void Isletme_geneli_ve_cakisan_kapali_donemler_bir_kez_dusulur()
    {
        var offs = new[] { new ReportTimeOff(null, At(0, 9), At(0, 11)), new ReportTimeOff(1, At(0, 10), At(0, 12)), new ReportTimeOff(2, At(0, 13), At(0, 17)) };
        Assert.Equal(4 * 60, ReportCalculator.AvailableMinutes(Doctor(), Monday, offs)); // başka kaynağın izni sayılmaz
    }

    [Fact]
    public void Doluluk_iptalleri_saymaz_gelmeyenleri_sayar()
    {
        var bookings = new[]
        {
            Booking(At(0, 9), 60),
            Booking(At(0, 10), 60, BookingStatus.NoShow),
            Booking(At(0, 11), 60, BookingStatus.Cancelled),
            Booking(At(0, 13), 30, resourceId: 2) // başka kaynak
        };
        var occ = ReportCalculator.ForDay(Doctor(), Monday, bookings, []);
        Assert.Equal(420, occ.AvailableMinutes);
        Assert.Equal(120, occ.BookedMinutes);
        Assert.Equal(120.0 / 420, occ.Rate!.Value, 6);
    }

    [Fact]
    public void Kapasiteli_kaynakta_doluluk_kisi_saat_uzerinden()
    {
        // 20 kişilik salon, 7 saat açık; 1 saatlik derse 5 kişi = 300 / 8400.
        var salon = Doctor(capacity: 20);
        var bookings = Enumerable.Range(0, 5).Select(_ => Booking(At(0, 9), 60)).ToList();
        var occ = ReportCalculator.ForDay(salon, Monday, bookings, []);
        Assert.Equal(20 * 420, occ.AvailableMinutes);
        Assert.Equal(300, occ.BookedMinutes);
    }

    [Fact]
    public void Acik_sure_yoksa_oran_bos()
    {
        Assert.Null(ReportCalculator.ForDay(Doctor(), Monday.AddDays(1), [], []).Rate);
    }

    // ------------------------------------------------------------------ RAP-02 oranlar

    [Fact]
    public void Iptal_ve_gelmeme_oranlari()
    {
        Assert.Equal(0.25, ReportCalculator.CancelRate(5, 20));
        Assert.Null(ReportCalculator.CancelRate(0, 0));
        Assert.Equal(0.1, ReportCalculator.NoShowRate(9, 1));
        Assert.Null(ReportCalculator.NoShowRate(0, 0)); // henüz sonuçlanan yok
    }

    // ------------------------------------------------------------------ RAP-03 ısı haritası

    [Fact]
    public void Isi_haritasi_saatlere_bolunur()
    {
        // Pazartesi 09:30–11:00: 09'a yarım, 10'a tam. Salı 14:00–14:30 iptal: sayılmaz.
        var grid = ReportCalculator.Heatmap([Booking(At(0, 9, 30), 90), Booking(At(1, 14), 30, BookingStatus.Cancelled)]);
        Assert.Equal(0.5, grid[0, 9]);
        Assert.Equal(1.0, grid[0, 10]);
        Assert.Equal(0, grid[0, 11]);
        Assert.Equal(0, grid[1, 14]);
    }

    [Fact]
    public void Isi_haritasinda_pazar_son_satirdir()
    {
        var grid = ReportCalculator.Heatmap([Booking(At(6, 18), 60)]); // 13 Aralık Pazar
        Assert.Equal(1.0, grid[6, 18]);
    }

    // ------------------------------------------------------------------ İŞL-05 şablonlar

    [Fact]
    public void En_az_uc_sektor_sablonu_var_ve_anahtarlar_benzersiz()
    {
        Assert.True(SectorTemplates.All.Count >= 3);
        Assert.Equal(SectorTemplates.All.Count, SectorTemplates.All.Select(t => t.Key).Distinct().Count());
        Assert.NotNull(SectorTemplates.Find("KLINIK "));
        Assert.Null(SectorTemplates.Find("yok"));
    }

    public static IEnumerable<object[]> Keys() => SectorTemplates.All.Select(t => new object[] { t.Key });

    [Theory]
    [MemberData(nameof(Keys))]
    public void Sablon_panel_dogrulamasindan_gecer(string key)
    {
        var t = SectorTemplates.Find(key)!;
        Assert.Null(Validation.ValidateSlug(t.Key));
        Assert.Matches("^#[0-9A-Fa-f]{6}$", t.PrimaryColor);
        Assert.Null(Validation.ValidateReminderHours(t.ReminderHours));
        Assert.All(t.Types, n => Assert.Null(Validation.ValidateResourceType(n)));
        Assert.All(t.Resources, r =>
        {
            Assert.Contains(r.Type, t.Types);
            Assert.Null(Validation.ValidateResource(r.Name, r.Capacity, r.BufferMinutes,
                r.Hours.Select(x => new WorkingHourDto(x.DayOfWeek, x.StartTime, x.EndTime)).ToList()));
        });
        Assert.All(t.Services, s =>
        {
            var reqs = s.Needs.Select(n => new RequirementDto(t.Types.ToList().IndexOf(n.Type) + 1, n.Quantity)).ToList();
            Assert.Null(Validation.ValidateService(s.Name, s.DurationMinutes, s.SlotStepMinutes, reqs,
                s.MinNoticeMinutes, s.MaxAdvanceDays, s.CancelNoticeMinutes));
            // Her gereksinim karşılanabilir: o türden yeterli kapasiteli bir kaynak var.
            Assert.All(s.Needs, n => Assert.Contains(t.Resources, r => r.Type == n.Type && r.Capacity >= n.Quantity));
        });
    }

    [Fact]
    public void Sablon_isletmeye_uygulanir()
    {
        var tenant = new Tenant { Name = "Test", Slug = "test" };
        SectorTemplates.Find("halisaha")!.ApplyTo(tenant);

        Assert.Equal(2, tenant.ResourceTypes.Count);
        Assert.Equal(3, tenant.Resources.Count);
        Assert.Equal(3, tenant.ReminderHours);
        Assert.All(tenant.Resources, r => Assert.NotEmpty(r.WorkingHours));
        var withBoots = tenant.Services.Single(s => s.Name.Contains("krampon"));
        Assert.Contains(withBoots.Requirements, r => r.ResourceType!.Name == "Krampon" && r.Quantity == 10);
        // Sıra numaraları listedeki sırayla.
        Assert.Equal([1, 2, 3], tenant.Resources.Select(r => r.SortOrder));
    }
}
