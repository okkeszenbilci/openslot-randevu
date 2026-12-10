using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Reports;

/// <summary>Ciro raporu için rezervasyon satırı: başlangıç günü, durum, rezervasyon anındaki fiyat, paketten mi.</summary>
public record RevenueBooking(DateOnly Date, BookingStatus Status, int ServiceId, decimal? Price, bool FromPackage);

/// <summary>Satılan paket: işletmenin yerel takvimindeki satış günü ve fiyatı.</summary>
public record RevenuePackage(DateOnly Date, decimal? Price);

public record RevenueTotals(
    decimal Total,            // gerçekleşen + paket satışı
    decimal Realized,         // "Geldi" işaretlenen (paket dışı) randevular
    decimal PackageSales,
    int PackagesSold,
    decimal Expected,         // henüz sonuçlanmamış (onaylı / onay bekleyen) randevular
    decimal NoShowLoss,       // "Gelmedi" randevuların fiyatı
    decimal CancelledValue,   // iptal edilen randevuların fiyatı (bilgi amaçlı)
    int CompletedPaid,        // fiyatı olan, paket dışı, gelinen randevu sayısı
    int CompletedUnpriced,    // fiyatı girilmemiş hizmetten gelinen randevu sayısı (ciroya katılamadı)
    int PackageSessionsUsed,  // paketten düşen ve gelinen seans
    decimal? AverageTicket);

public record RevenueDay(DateOnly Date, decimal Realized, decimal PackageSales, decimal Expected);

public record RevenueByService(int Id, string Name, int Completed, decimal Realized, int NoShow, decimal NoShowLoss, decimal Expected,
    int PackageSessions);

public record RevenueReport(DateOnly From, DateOnly To, string Currency, RevenueTotals Totals, decimal PreviousTotal, double? Change,
    IReadOnlyList<RevenueDay> Daily, IReadOnlyList<RevenueByService> Services);

/// <summary>
/// RAP-05: ciro. Kurallar:
/// - Gerçekleşen ciro = "Geldi" (Tamamlandı) işaretlenen randevuların rezervasyon anındaki fiyatı.
/// - Paketten kullanılan seans ciroya ayrıca girmez; paketin fiyatı satıldığı gün ciroya yazılır.
/// - Beklenen = henüz sonuçlanmamış (onaylı veya onay bekleyen) randevular; "Gelmedi" kaybı ve iptal değeri ayrı gösterilir.
/// - Fiyatı girilmemiş hizmetler ciroya katılmaz, sayıları ayrıca bildirilir.
/// </summary>
public static class RevenueCalculator
{
    public static RevenueTotals Totals(IEnumerable<RevenueBooking> bookings, IEnumerable<RevenuePackage> packages)
    {
        decimal realized = 0, expected = 0, noShow = 0, cancelled = 0;
        int paid = 0, unpriced = 0, sessions = 0;
        foreach (var b in bookings)
        {
            if (b.FromPackage)
            {
                if (b.Status == BookingStatus.Completed) sessions++;
                continue;
            }
            var price = b.Price ?? 0;
            switch (b.Status)
            {
                case BookingStatus.Completed:
                    if (b.Price is null) unpriced++;
                    else { paid++; realized += price; }
                    break;
                case BookingStatus.Confirmed or BookingStatus.Pending: expected += price; break;
                case BookingStatus.NoShow: noShow += price; break;
                case BookingStatus.Cancelled: cancelled += price; break;
            }
        }
        var sold = packages.ToList();
        var packageSales = sold.Sum(p => p.Price ?? 0);
        return new RevenueTotals(realized + packageSales, realized, packageSales, sold.Count, expected, noShow, cancelled,
            paid, unpriced, sessions, paid > 0 ? Math.Round(realized / paid, 2) : null);
    }

    public static IReadOnlyList<RevenueDay> Daily(DateOnly from, DateOnly to, IReadOnlyList<RevenueBooking> bookings,
        IReadOnlyList<RevenuePackage> packages)
    {
        var byDay = bookings.Where(b => !b.FromPackage).ToLookup(b => b.Date);
        var salesByDay = packages.ToLookup(p => p.Date);
        return ReportCalculator.Days(from, to).Select(d =>
        {
            var day = byDay[d];
            return new RevenueDay(d,
                day.Where(b => b.Status == BookingStatus.Completed).Sum(b => b.Price ?? 0),
                salesByDay[d].Sum(p => p.Price ?? 0),
                day.Where(b => b.Status is BookingStatus.Confirmed or BookingStatus.Pending).Sum(b => b.Price ?? 0));
        }).ToList();
    }

    public static IReadOnlyList<RevenueByService> ByService(IEnumerable<RevenueBooking> bookings, IReadOnlyDictionary<int, string> names) =>
        bookings.GroupBy(b => b.ServiceId).Select(g =>
        {
            var own = g.Where(b => !b.FromPackage).ToList();
            return new RevenueByService(g.Key, names.GetValueOrDefault(g.Key) ?? $"#{g.Key}",
                own.Count(b => b.Status == BookingStatus.Completed),
                own.Where(b => b.Status == BookingStatus.Completed).Sum(b => b.Price ?? 0),
                own.Count(b => b.Status == BookingStatus.NoShow),
                own.Where(b => b.Status == BookingStatus.NoShow).Sum(b => b.Price ?? 0),
                own.Where(b => b.Status is BookingStatus.Confirmed or BookingStatus.Pending).Sum(b => b.Price ?? 0),
                g.Count(b => b.FromPackage && b.Status == BookingStatus.Completed));
        })
        .Where(s => s.Completed + s.NoShow + s.PackageSessions > 0 || s.Expected > 0)
        .OrderByDescending(s => s.Realized).ThenByDescending(s => s.Expected).ThenBy(s => s.Name)
        .ToList();

    /// <summary>Önceki eşit uzunluktaki döneme göre değişim; önceki dönem 0 ise hesaplanmaz.</summary>
    public static double? Change(decimal current, decimal previous) =>
        previous == 0 ? null : (double)Math.Round((current - previous) / previous, 4);
}
