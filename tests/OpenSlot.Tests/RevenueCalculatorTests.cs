using OpenSlot.Api.Domain;
using OpenSlot.Api.Reports;

namespace OpenSlot.Tests;

/// <summary>RAP-05: ciro kuralları.</summary>
public class RevenueCalculatorTests
{
    private static readonly DateOnly D1 = new(2026, 12, 1), D2 = new(2026, 12, 2);

    private static RevenueBooking B(BookingStatus status, decimal? price, bool package = false, DateOnly? date = null, int service = 1) =>
        new(date ?? D1, status, service, price, package);

    [Fact]
    public void Gerçekleşen_beklenen_kayıp_ve_iptal_ayrı_toplanır()
    {
        var t = RevenueCalculator.Totals([
            B(BookingStatus.Completed, 500), B(BookingStatus.Completed, 300),
            B(BookingStatus.Confirmed, 200), B(BookingStatus.Pending, 100),
            B(BookingStatus.NoShow, 400), B(BookingStatus.Cancelled, 250)
        ], []);
        Assert.Equal(800, t.Realized);
        Assert.Equal(300, t.Expected);
        Assert.Equal(400, t.NoShowLoss);
        Assert.Equal(250, t.CancelledValue);
        Assert.Equal(800, t.Total);
        Assert.Equal(2, t.CompletedPaid);
        Assert.Equal(400, t.AverageTicket);
    }

    [Fact]
    public void Paket_seansı_ciroya_girmez_paket_satışı_girer()
    {
        var t = RevenueCalculator.Totals([
            B(BookingStatus.Completed, 500, package: true), B(BookingStatus.NoShow, 500, package: true),
            B(BookingStatus.Confirmed, 500, package: true), B(BookingStatus.Completed, 500)
        ], [new RevenuePackage(D1, 3000), new RevenuePackage(D1, null)]);
        Assert.Equal(500, t.Realized);
        Assert.Equal(3000, t.PackageSales);
        Assert.Equal(2, t.PackagesSold);
        Assert.Equal(3500, t.Total);
        Assert.Equal(1, t.PackageSessionsUsed);
        Assert.Equal(0, t.NoShowLoss);
        Assert.Equal(0, t.Expected);
    }

    [Fact]
    public void Fiyatsız_hizmet_ciroya_katılmaz_ayrıca_sayılır_ortalama_bozulmaz()
    {
        var t = RevenueCalculator.Totals([B(BookingStatus.Completed, null), B(BookingStatus.Completed, 600)], []);
        Assert.Equal(600, t.Realized);
        Assert.Equal(1, t.CompletedUnpriced);
        Assert.Equal(1, t.CompletedPaid);
        Assert.Equal(600, t.AverageTicket);
        Assert.Null(RevenueCalculator.Totals([B(BookingStatus.Completed, null)], []).AverageTicket);
    }

    [Fact]
    public void Günlük_seri_aralıktaki_her_günü_içerir()
    {
        var bookings = new[] { B(BookingStatus.Completed, 100, date: D2), B(BookingStatus.Confirmed, 50, date: D2), B(BookingStatus.Completed, 70, package: true, date: D2) };
        var days = RevenueCalculator.Daily(D1, D2, bookings, [new RevenuePackage(D1, 900)]);
        Assert.Equal([D1, D2], days.Select(d => d.Date));
        Assert.Equal((0m, 900m, 0m), (days[0].Realized, days[0].PackageSales, days[0].Expected));
        Assert.Equal((100m, 0m, 50m), (days[1].Realized, days[1].PackageSales, days[1].Expected));
    }

    [Fact]
    public void Hizmet_kırılımı_ciroya_göre_sıralanır_ve_boş_hizmetleri_atlar()
    {
        var rows = RevenueCalculator.ByService([
            B(BookingStatus.Completed, 100, service: 1), B(BookingStatus.Completed, 900, service: 2),
            B(BookingStatus.NoShow, 900, service: 2), B(BookingStatus.Cancelled, 50, service: 3),
            B(BookingStatus.Completed, 100, package: true, service: 1)
        ], new Dictionary<int, string> { [1] = "Kesim", [2] = "Boya", [3] = "Fön" });
        Assert.Equal(["Boya", "Kesim"], rows.Select(r => r.Name));
        Assert.Equal(1, rows[0].NoShow);
        Assert.Equal(900, rows[0].NoShowLoss);
        Assert.Equal(1, rows[1].PackageSessions);
    }

    [Theory]
    [InlineData(1500, 1000, 0.5)]
    [InlineData(500, 1000, -0.5)]
    [InlineData(100, 0, null)]
    public void Önceki_döneme_göre_değişim(double current, double previous, double? expected)
    {
        Assert.Equal(expected, RevenueCalculator.Change((decimal)current, (decimal)previous));
    }
}
