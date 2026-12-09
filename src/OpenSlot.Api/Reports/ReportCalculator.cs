using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Reports;

public record ReportResource(int Id, string Name, int TypeId, string TypeName, int Capacity, bool IsActive,
    IReadOnlyList<(DayOfWeek Day, TimeOnly Start, TimeOnly End)> Hours);

public record ReportBooking(DateTime Start, DateTime End, BookingStatus Status, int ServiceId,
    IReadOnlyList<(int ResourceId, int Quantity)> Resources);

public record ReportTimeOff(int? ResourceId, DateTime Start, DateTime End);

/// <summary>Bir zaman aralığında: açık (çalışma) süre ve dolu süre, dakika × birim.</summary>
public record Occupancy(long AvailableMinutes, long BookedMinutes)
{
    /// <summary>Dolu / açık (0–1). Açık süre yoksa null. Çalışma saati sonradan daraltıldıysa 1'i aşabilir.</summary>
    public double? Rate => AvailableMinutes > 0 ? (double)BookedMinutes / AvailableMinutes : null;
    public static Occupancy operator +(Occupancy a, Occupancy b) =>
        new(a.AvailableMinutes + b.AvailableMinutes, a.BookedMinutes + b.BookedMinutes);
    public static readonly Occupancy Zero = new(0, 0);
}

/// <summary>
/// Raporların hesaplanması (saf fonksiyonlar; veritabanından bağımsız test edilir). Tüm zamanlar işletmenin yerel saati.
/// RAP-01 doluluk: dolu süre / çalışma süresi. Çalışma süresi = haftalık çalışma aralıkları − kapalı dönemler.
/// Kapasiteli kaynakta ikisi de birim ile çarpılır: 20 kişilik salonda 1 saatlik derse 5 kişi = %25.
/// İptal edilen rezervasyon doluluğa girmez; "gelmedi" girer (saat müşteriye ayrılmıştı).
/// </summary>
public static class ReportCalculator
{
    public static bool Occupies(BookingStatus s) => s != BookingStatus.Cancelled;

    /// <summary>Kaynağın bir gündeki açık dakikası (kapalı dönemler düşülür).</summary>
    public static long AvailableMinutes(ReportResource r, DateOnly day, IReadOnlyList<ReportTimeOff> timeOffs,
        IReadOnlyList<Engine.SpecialHourSlot>? special = null)
    {
        var dayStart = day.ToDateTime(TimeOnly.MinValue);
        var offs = timeOffs
            .Where(t => (t.ResourceId is null || t.ResourceId == r.Id) && t.Start < dayStart.AddDays(1) && t.End > dayStart)
            .ToList();
        long total = 0;
        foreach (var h in Engine.WorkingDay.Intervals(r.Id, r.Hours, day, special ?? [])) // ÇAL-05: özel günler dahil
        {
            var from = day.ToDateTime(h.Start);
            var to = day.ToDateTime(h.End);
            total += (long)(to - from).TotalMinutes - CoveredMinutes(from, to, offs.Select(o => (o.Start, o.End)));
        }
        return total;
    }

    /// <summary>[from, to) aralığının, verilen (çakışabilen) aralıklarca kapsanan dakikası.</summary>
    public static long CoveredMinutes(DateTime from, DateTime to, IEnumerable<(DateTime Start, DateTime End)> ranges)
    {
        long covered = 0;
        var cursor = from;
        foreach (var (s, e) in ranges.Select(x => (S: Max(x.Start, from), E: Min(x.End, to))).Where(x => x.S < x.E).OrderBy(x => x.S))
        {
            var start = Max(s, cursor);
            if (e > start)
            {
                covered += (long)(e - start).TotalMinutes;
                cursor = e;
            }
        }
        return covered;
    }

    /// <summary>Kaynağın bir gündeki doluluğu (dakika × birim).</summary>
    public static Occupancy ForDay(ReportResource r, DateOnly day, IReadOnlyList<ReportBooking> bookings, IReadOnlyList<ReportTimeOff> timeOffs,
        IReadOnlyList<Engine.SpecialHourSlot>? special = null)
    {
        var dayStart = day.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        long booked = 0;
        foreach (var b in bookings)
        {
            if (!Occupies(b.Status) || b.Start >= dayEnd || b.End <= dayStart) continue;
            foreach (var (rid, qty) in b.Resources)
                if (rid == r.Id)
                    booked += (long)(Min(b.End, dayEnd) - Max(b.Start, dayStart)).TotalMinutes * qty;
        }
        return new Occupancy(AvailableMinutes(r, day, timeOffs, special) * r.Capacity, booked);
    }

    public static IEnumerable<DateOnly> Days(DateOnly from, DateOnly to)
    {
        for (var d = from; d <= to; d = d.AddDays(1)) yield return d;
    }

    /// <summary>RAP-02: gelmeme oranı yalnızca sonucu belli olanlar (geldi + gelmedi) üzerinden.</summary>
    public static double? NoShowRate(int completed, int noShow) =>
        completed + noShow > 0 ? (double)noShow / (completed + noShow) : null;

    public static double? CancelRate(int cancelled, int total) => total > 0 ? (double)cancelled / total : null;

    /// <summary>
    /// RAP-03: gün (Pzt=0 … Paz=6) × saat (0–23) yoğunluğu: o saat diliminde süren (iptal edilmemiş) rezervasyon
    /// dakikalarının toplamı / 60 = ortalama "aynı anda kaç rezervasyon" × gün sayısı.
    /// </summary>
    public static double[,] Heatmap(IEnumerable<ReportBooking> bookings)
    {
        var grid = new double[7, 24];
        foreach (var b in bookings.Where(b => Occupies(b.Status)))
        {
            var t = b.Start;
            while (t < b.End)
            {
                var hourEnd = new DateTime(t.Year, t.Month, t.Day, t.Hour, 0, 0).AddHours(1);
                var segEnd = Min(hourEnd, b.End);
                grid[((int)t.DayOfWeek + 6) % 7, t.Hour] += (segEnd - t).TotalMinutes / 60.0;
                t = segEnd;
            }
        }
        return grid;
    }

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
