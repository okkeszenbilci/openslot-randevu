using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Reports;

namespace OpenSlot.Api.Api;

/// <summary>RAP-01..03: doluluk, iptal / gelmeme oranları ve yoğunluk ısı haritası.</summary>
public static class ReportEndpoints
{
    public const int MaxDays = 366;

    public static void MapReports(this RouteGroupBuilder t)
    {
        // RAP-01: kaynak, tür ve gün bazında doluluk.
        t.MapGet("/reports/occupancy", async (DateOnly? from, DateOnly? to, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Range(http, from, to) is not { } range) return RangeError();
            var (start, end, _) = range;
            var data = await LoadAsync(db, http.TenantId(), start, end);
            var byDay = data.Bookings.GroupBy(b => DateOnly.FromDateTime(b.Start)).ToDictionary(g => g.Key, g => g.ToList());
            var days = ReportCalculator.Days(start, end).ToList();

            // Her kaynak × gün bir kez hesaplanır; kaynak, tür ve gün toplamları buradan çıkar.
            var cells = data.Resources.ToDictionary(r => r.Id, r => days.Select(d =>
                ReportCalculator.ForDay(r, d, byDay.GetValueOrDefault(d) ?? [], data.TimeOffs)).ToArray());

            var resources = data.Resources.Select(r =>
            {
                var sum = cells[r.Id].Aggregate(Occupancy.Zero, (a, b) => a + b);
                return new OccupancyRow(r.Id, r.Name, r.TypeId, r.TypeName, r.Capacity, r.IsActive,
                    sum.AvailableMinutes, sum.BookedMinutes, sum.Rate);
            }).ToList();

            var types = data.Resources.GroupBy(r => (r.TypeId, r.TypeName)).Select(g =>
            {
                var sum = g.SelectMany(r => cells[r.Id]).Aggregate(Occupancy.Zero, (a, b) => a + b);
                return new OccupancyRow(g.Key.TypeId, g.Key.TypeName, g.Key.TypeId, g.Key.TypeName, g.Sum(r => r.Capacity), true,
                    sum.AvailableMinutes, sum.BookedMinutes, sum.Rate);
            }).ToList();

            var daily = days.Select((d, i) => new DailyOccupancy(d,
                byDay.GetValueOrDefault(d)?.Count(b => ReportCalculator.Occupies(b.Status)) ?? 0,
                data.Resources.GroupBy(r => r.TypeId).Select(g =>
                {
                    var sum = g.Select(r => cells[r.Id][i]).Aggregate(Occupancy.Zero, (a, b) => a + b);
                    return new TypeRate(g.Key, sum.Rate);
                }).ToList())).ToList();

            return Results.Ok(new OccupancyReport(start, end, resources, types, daily));
        }).WithTags("Raporlar").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // PAN: "Bugün" ana sayfası — günün rezervasyon sayısı, doluluk oranı, sıradaki 5 randevu, iptaller.
        // "Bugün" ve "şu an" işletmenin saat diliminde.
        t.MapGet("/today", async (HttpContext http, OpenSlotDbContext db) =>
        {
            var tid = http.TenantId();
            var now = http.TenantNow();
            var day = DateOnly.FromDateTime(now);
            var dayStart = day.ToDateTime(TimeOnly.MinValue);
            var dayEnd = dayStart.AddDays(1);

            var data = await LoadAsync(db, tid, day, day);
            var cells = data.Resources.Select(r => (r, Occ: ReportCalculator.ForDay(r, day, data.Bookings, data.TimeOffs))).ToList();
            var types = cells.GroupBy(c => (c.r.TypeId, c.r.TypeName)).Select(g =>
            {
                var sum = g.Select(c => c.Occ).Aggregate(Occupancy.Zero, (a, b) => a + b);
                return new { Id = g.Key.TypeId, Name = g.Key.TypeName, sum.AvailableMinutes, sum.BookedMinutes, sum.Rate, Resources = g.Count() };
            }).ToList();

            var todays = await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tid && b.Start >= dayStart && b.Start < dayEnd)
                .OrderBy(b => b.Start).ThenBy(b => b.Id)
                .Select(b => new TodayBooking(b.Id, b.Code, b.Start, b.End, b.Status.ToString(), b.CustomerName, b.CustomerPhone,
                    b.Service!.Name, b.Resources.Select(r => r.Resource!.Name).ToList()))
                .ToListAsync();

            // Sıradaki 5: henüz başlamamış onaylı rezervasyonlar (bugün azsa sonraki günlerden de).
            var next = await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tid && b.Status == BookingStatus.Confirmed && b.Start >= now)
                .OrderBy(b => b.Start).ThenBy(b => b.Id).Take(5)
                .Select(b => new TodayBooking(b.Id, b.Code, b.Start, b.End, b.Status.ToString(), b.CustomerName, b.CustomerPhone,
                    b.Service!.Name, b.Resources.Select(r => r.Resource!.Name).ToList()))
                .ToListAsync();

            bool Is(TodayBooking b, BookingStatus st) => b.Status == st.ToString();
            var active = todays.Where(b => !Is(b, BookingStatus.Cancelled)).ToList();
            return Results.Ok(new
            {
                Date = day,
                Now = now,
                Counts = new
                {
                    Total = active.Count,
                    Upcoming = active.Count(b => Is(b, BookingStatus.Confirmed) && b.Start >= now),
                    InProgress = active.Count(b => Is(b, BookingStatus.Confirmed) && b.Start < now && b.End > now),
                    // Saati geçmiş ama "Tamamlandı / Gelmedi" işaretlenmemiş: personele hatırlatma.
                    AwaitingStatus = active.Count(b => Is(b, BookingStatus.Confirmed) && b.End <= now),
                    Completed = active.Count(b => Is(b, BookingStatus.Completed)),
                    NoShow = active.Count(b => Is(b, BookingStatus.NoShow)),
                    Cancelled = todays.Count(b => Is(b, BookingStatus.Cancelled))
                },
                Occupancy = types,
                InProgress = active.Where(b => Is(b, BookingStatus.Confirmed) && b.Start < now && b.End > now),
                AwaitingStatus = active.Where(b => Is(b, BookingStatus.Confirmed) && b.End <= now),
                Next = next,
                Cancellations = todays.Where(b => Is(b, BookingStatus.Cancelled))
            });
        }).WithTags("Raporlar").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // RAP-02 / RAP-03: durum sayıları, iptal ve gelmeme oranları (toplam + hizmet bazında), gün × saat yoğunluğu.
        t.MapGet("/reports/activity", async (DateOnly? from, DateOnly? to, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Range(http, from, to) is not { } range) return RangeError();
            var (start, end, _) = range;
            var tid = http.TenantId();
            var data = await LoadAsync(db, tid, start, end);
            var services = await db.Services.AsNoTracking().Where(s => s.TenantId == tid)
                .Select(s => new { s.Id, s.Name }).ToDictionaryAsync(s => s.Id, s => s.Name);

            var total = Counts(data.Bookings);
            var perService = data.Bookings.GroupBy(b => b.ServiceId)
                .Select(g => Counts(g) with { Id = g.Key, Name = services.GetValueOrDefault(g.Key) ?? $"#{g.Key}" })
                .OrderByDescending(c => c.Total).ToList();

            // Isı haritası: o gün-saatte ortalama kaç rezervasyon sürüyor (aralıktaki o günlerin sayısına bölünür).
            var grid = ReportCalculator.Heatmap(data.Bookings);
            var weekdayCount = new int[7];
            foreach (var d in ReportCalculator.Days(start, end)) weekdayCount[((int)d.DayOfWeek + 6) % 7]++;
            var heat = Enumerable.Range(0, 7).Select(day => Enumerable.Range(0, 24)
                .Select(h => weekdayCount[day] == 0 ? 0 : Math.Round(grid[day, h] / weekdayCount[day], 2)).ToArray()).ToArray();

            return Results.Ok(new ActivityReport(start, end, total, perService, heat));
        }).WithTags("Raporlar").RequireTenantRole(UserRole.Owner, UserRole.Staff);
    }

    /// <summary>Varsayılan: son 30 gün (bugün dahil). En fazla <see cref="MaxDays"/> gün.</summary>
    private static (DateOnly From, DateOnly To, int Days)? Range(HttpContext http, DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(http.TenantNow());
        var end = to ?? (from?.AddDays(29) ?? today);
        var start = from ?? end.AddDays(-29);
        var days = end.DayNumber - start.DayNumber + 1;
        return days is < 1 or > MaxDays ? null : (start, end, days);
    }

    private static IResult RangeError() =>
        Results.BadRequest(new { error = $"Geçersiz tarih aralığı: bitiş başlangıçtan önce olamaz, en fazla {MaxDays} gün." });

    private static StatusCounts Counts(IEnumerable<ReportBooking> bookings)
    {
        int total = 0, confirmed = 0, completed = 0, noShow = 0, cancelled = 0;
        foreach (var b in bookings)
        {
            total++;
            switch (b.Status)
            {
                case BookingStatus.Confirmed: confirmed++; break;
                case BookingStatus.Completed: completed++; break;
                case BookingStatus.NoShow: noShow++; break;
                case BookingStatus.Cancelled: cancelled++; break;
            }
        }
        return new StatusCounts(0, "Toplam", total, confirmed, completed, noShow, cancelled,
            ReportCalculator.CancelRate(cancelled, total), ReportCalculator.NoShowRate(completed, noShow));
    }

    private record TodayBooking(int Id, string Code, DateTime Start, DateTime End, string Status, string CustomerName,
        string CustomerPhone, string ServiceName, List<string> Resources);

    private record ReportData(List<ReportResource> Resources, List<ReportBooking> Bookings, List<ReportTimeOff> TimeOffs);

    /// <summary>Aralıktaki rezervasyonlar (başlangıç gününe göre), kapalı dönemler ve kaynaklar.</summary>
    private static async Task<ReportData> LoadAsync(OpenSlotDbContext db, int tid, DateOnly from, DateOnly to)
    {
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var bookings = (await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tid && b.Start >= start && b.Start < end)
                .Select(b => new { b.Start, b.End, b.Status, b.ServiceId, R = b.Resources.Select(r => new { r.ResourceId, r.Quantity }).ToList() })
                .ToListAsync())
            .Select(b => new ReportBooking(b.Start, b.End, b.Status, b.ServiceId, b.R.Select(r => (r.ResourceId, r.Quantity)).ToList()))
            .ToList();

        var timeOffs = await db.TimeOffs.AsNoTracking()
            .Where(x => x.TenantId == tid && x.Start < end && x.End > start)
            .Select(x => new ReportTimeOff(x.ResourceId, x.Start, x.End))
            .ToListAsync();

        // Pasif kaynak yalnızca aralıkta rezervasyonu varsa rapora girer.
        var used = bookings.SelectMany(b => b.Resources.Select(r => r.ResourceId)).ToHashSet();
        var resources = (await db.Resources.AsNoTracking()
                .Where(r => r.TenantId == tid)
                .OrderBy(r => r.SortOrder).ThenBy(r => r.Id)
                .Select(r => new
                {
                    r.Id, r.Name, r.ResourceTypeId, Type = r.ResourceType!.Name, r.Capacity, r.IsActive,
                    Hours = r.WorkingHours.Select(h => new { h.DayOfWeek, h.StartTime, h.EndTime }).ToList()
                })
                .ToListAsync())
            .Where(r => r.IsActive || used.Contains(r.Id))
            .Select(r => new ReportResource(r.Id, r.Name, r.ResourceTypeId, r.Type, r.Capacity, r.IsActive,
                r.Hours.Select(h => (h.DayOfWeek, h.StartTime, h.EndTime)).ToList()))
            .ToList();

        return new ReportData(resources, bookings, timeOffs);
    }
}

public record OccupancyRow(int Id, string Name, int TypeId, string TypeName, int Capacity, bool IsActive,
    long AvailableMinutes, long BookedMinutes, double? Rate);
public record TypeRate(int TypeId, double? Rate);
public record DailyOccupancy(DateOnly Date, int Bookings, IReadOnlyList<TypeRate> Types);
public record OccupancyReport(DateOnly From, DateOnly To, IReadOnlyList<OccupancyRow> Resources, IReadOnlyList<OccupancyRow> Types,
    IReadOnlyList<DailyOccupancy> Daily);

public record StatusCounts(int Id, string Name, int Total, int Confirmed, int Completed, int NoShow, int Cancelled,
    double? CancelRate, double? NoShowRate);
public record ActivityReport(DateOnly From, DateOnly To, StatusCounts Totals, IReadOnlyList<StatusCounts> Services, double[][] Heatmap);
