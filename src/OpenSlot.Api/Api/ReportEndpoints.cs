using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Plans;
using OpenSlot.Api.Reports;

namespace OpenSlot.Api.Api;

/// <summary>RAP-01..03, RAP-05: doluluk, iptal / gelmeme oranları, yoğunluk ısı haritası ve ciro.</summary>
public static class ReportEndpoints
{
    public const int MaxDays = 366;

    public static void MapReports(this RouteGroupBuilder t)
    {
        // RAP-01: kaynak, tür ve gün bazında doluluk.
        t.MapGet("/reports/occupancy", async (DateOnly? from, DateOnly? to, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Range(http, from, to) is not { } range) return RangeError();
            return Results.Ok(await OccupancyAsync(db, http.TenantId(), range.From, range.To));
        }).WithTags("Raporlar").RequireTenantRole(UserRole.Owner, UserRole.Staff).RequirePro("Raporlar");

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
            var cells = data.Resources.Select(r => (r, Occ: ReportCalculator.ForDay(r, day, data.Bookings, data.TimeOffs, data.Special))).ToList();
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

            // HİZ-07: onay bekleyen talepler (tarihten bağımsız, en eskisi önce): personelin karar vermesi gerekir.
            var pendingQuery = db.Bookings.AsNoTracking().Where(b => b.TenantId == tid && b.Status == BookingStatus.Pending && b.End > now);
            var pendingCount = await pendingQuery.CountAsync();
            var pending = await pendingQuery.OrderBy(b => b.Start).ThenBy(b => b.Id).Take(10)
                .Select(b => new TodayBooking(b.Id, b.Code, b.Start, b.End, b.Status.ToString(), b.CustomerName, b.CustomerPhone,
                    b.Service!.Name, b.Resources.Select(r => r.Resource!.Name).ToList()))
                .ToListAsync();

            // Saati geçmiş ama "Tamamlandı / Gelmedi" işaretlenmemiş: personele hatırlatma. Önceki günler de girer
            // (işaretlenmeyen randevu ertesi gün unutulmasın); en yeniler önce, son AwaitingDays gün.
            var awaitingFrom = dayStart.AddDays(-AwaitingDays);
            var awaitingQuery = db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tid && b.Status == BookingStatus.Confirmed && b.Start >= awaitingFrom && b.End <= now);
            var awaitingCount = await awaitingQuery.CountAsync();
            var awaiting = await awaitingQuery.OrderByDescending(b => b.Start).ThenByDescending(b => b.Id).Take(10)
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
                    AwaitingStatus = awaitingCount,
                    Completed = active.Count(b => Is(b, BookingStatus.Completed)),
                    NoShow = active.Count(b => Is(b, BookingStatus.NoShow)),
                    Cancelled = todays.Count(b => Is(b, BookingStatus.Cancelled)),
                    PendingApproval = pendingCount
                },
                PendingApproval = pending,
                Occupancy = types,
                InProgress = active.Where(b => Is(b, BookingStatus.Confirmed) && b.Start < now && b.End > now),
                AwaitingStatus = awaiting,
                AwaitingFrom = DateOnly.FromDateTime(awaitingFrom),
                Next = next,
                Cancellations = todays.Where(b => Is(b, BookingStatus.Cancelled))
            });
        }).WithTags("Raporlar").RequireTenantRole(UserRole.Owner, UserRole.Staff);

        // RAP-02 / RAP-03: durum sayıları, iptal ve gelmeme oranları (toplam + hizmet bazında), gün × saat yoğunluğu.
        t.MapGet("/reports/activity", async (DateOnly? from, DateOnly? to, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Range(http, from, to) is not { } range) return RangeError();
            return Results.Ok(await ActivityAsync(db, http.TenantId(), range.From, range.To));
        }).WithTags("Raporlar").RequireTenantRole(UserRole.Owner, UserRole.Staff).RequirePro("Raporlar");

        // RAP-05: ciro. Yalnızca işletme sahibi (personel doluluk ve oranları görür, parayı değil).
        t.MapGet("/reports/revenue", async (DateOnly? from, DateOnly? to, HttpContext http, OpenSlotDbContext db) =>
        {
            if (Range(http, from, to) is not { } range) return RangeError();
            return Results.Ok(await RevenueAsync(db, http.TenantId(), range.From, range.To));
        }).WithTags("Raporlar").RequireTenantRole(UserRole.Owner).RequirePro("Raporlar");

        // RAP-04: raporların ve rezervasyon listesinin CSV olarak dışa aktarılması (Excel ile açılır).
        t.MapGet("/reports/export", async (string kind, DateOnly? from, DateOnly? to, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            // Rezervasyon listesi işletmenin kendi verisidir: her pakette dışa aktarılır. Raporlar Pro'dadır.
            if (kind != "bookings" && !await PlanAccess.IsProAsync(db, clock, http.TenantId()))
                return PlanAccess.Refuse("Raporlar Pro paketinde kullanılabilir.");
            if (Range(http, from, to) is not { } range) return RangeError();
            var (start, end, _) = range;
            var tid = http.TenantId();
            var csv = new Csv();
            switch (kind)
            {
                case "resources":
                {
                    var r = await OccupancyAsync(db, tid, start, end);
                    csv.Row("Kaynak", "Tür", "Kapasite", "Aktif", "Çalışma (saat)", "Dolu (saat)", "Doluluk (%)");
                    foreach (var x in r.Resources)
                        csv.Row(x.Name, x.TypeName, x.Capacity, x.IsActive ? "Evet" : "Hayır",
                            Math.Round(x.AvailableMinutes / 60.0, 2), Math.Round(x.BookedMinutes / 60.0, 2), Csv.Percent(x.Rate));
                    break;
                }
                case "daily":
                {
                    var r = await OccupancyAsync(db, tid, start, end);
                    csv.Row(["Tarih", "Rezervasyon", .. r.Types.Select(x => $"{x.Name} doluluğu (%)")]);
                    foreach (var d in r.Daily)
                        csv.Row([d.Date, d.Bookings, .. r.Types.Select(x => (object?)Csv.Percent(d.Types.FirstOrDefault(y => y.TypeId == x.Id)?.Rate))]);
                    break;
                }
                case "services":
                {
                    var r = await ActivityAsync(db, tid, start, end);
                    csv.Row("Hizmet", "Rezervasyon", "Geldi", "Gelmedi", "İptal", "Onaylı", "İptal oranı (%)", "Gelmeme oranı (%)");
                    foreach (var c in r.Services.Append(r.Totals))
                        csv.Row(c.Name, c.Total, c.Completed, c.NoShow, c.Cancelled, c.Confirmed, Csv.Percent(c.CancelRate), Csv.Percent(c.NoShowRate));
                    break;
                }
                case "revenue":
                {
                    // Ciro yalnızca işletme sahibine (personel bu dışa aktarımı alamaz).
                    if (http.User.FindFirst(Claims.Role)?.Value == nameof(UserRole.Staff))
                        return Results.Json(new { error = "Bu işlem için yetkiniz yok." }, statusCode: StatusCodes.Status403Forbidden);
                    var r = await RevenueAsync(db, tid, start, end);
                    csv.Row("Hizmet", "Geldi", $"Ciro ({r.Currency})", "Gelmedi", $"Gelmeme kaybı ({r.Currency})",
                        $"Beklenen ({r.Currency})", "Paketten seans");
                    foreach (var x in r.Services)
                        csv.Row(x.Name, x.Completed, x.Realized, x.NoShow, x.NoShowLoss, x.Expected, x.PackageSessions);
                    var tt = r.Totals;
                    csv.Row($"Paket satışı ({tt.PackagesSold} adet)", null, tt.PackageSales, null, null, null, null);
                    csv.Row("Toplam", tt.CompletedPaid + tt.CompletedUnpriced, tt.Total, null, tt.NoShowLoss, tt.Expected, tt.PackageSessionsUsed);
                    break;
                }
                case "bookings":
                {
                    var s = start.ToDateTime(TimeOnly.MinValue);
                    var e = end.AddDays(1).ToDateTime(TimeOnly.MinValue);
                    var rows = await db.Bookings.AsNoTracking()
                        .Where(b => b.TenantId == tid && b.Start >= s && b.Start < e)
                        .OrderBy(b => b.Start).ThenBy(b => b.Id)
                        .Select(b => new { b.Code, b.Start, b.End, Service = b.Service!.Name, b.Status, b.CustomerName, b.CustomerPhone,
                            b.CustomerEmail, b.Note, b.CreatedAt, Resources = b.Resources.Select(r => r.Resource!.Name).ToList() })
                        .ToListAsync();
                    csv.Row("Kod", "Başlangıç", "Bitiş", "Hizmet", "Kaynaklar", "Durum", "Müşteri", "Telefon", "E-posta", "Not", "Oluşturulma (UTC)");
                    foreach (var b in rows)
                        csv.Row(b.Code, b.Start, b.End, b.Service, string.Join(", ", b.Resources), StatusName(b.Status),
                            b.CustomerName, b.CustomerPhone, b.CustomerEmail, b.Note, b.CreatedAt);
                    break;
                }
                default:
                    return Results.BadRequest(new { error = "Geçersiz rapor türü: resources, daily, services, revenue veya bookings olmalı." });
            }
            var file = $"openslot-{kind}-{start:yyyyMMdd}-{end:yyyyMMdd}.csv";
            return Results.File(csv.ToBytes(), "text/csv; charset=utf-8", file);
        }).WithTags("Raporlar").RequireTenantRole(UserRole.Owner, UserRole.Staff);
    }

    public static async Task<OccupancyReport> OccupancyAsync(OpenSlotDbContext db, int tid, DateOnly start, DateOnly end)
    {
        var data = await LoadAsync(db, tid, start, end);
        var byDay = data.Bookings.GroupBy(b => DateOnly.FromDateTime(b.Start)).ToDictionary(g => g.Key, g => g.ToList());
        var days = ReportCalculator.Days(start, end).ToList();

        // Her kaynak × gün bir kez hesaplanır; kaynak, tür ve gün toplamları buradan çıkar.
        var cells = data.Resources.ToDictionary(r => r.Id, r => days.Select(d =>
            ReportCalculator.ForDay(r, d, byDay.GetValueOrDefault(d) ?? [], data.TimeOffs, data.Special)).ToArray());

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

        return new OccupancyReport(start, end, resources, types, daily);
    }

    public static async Task<ActivityReport> ActivityAsync(OpenSlotDbContext db, int tid, DateOnly start, DateOnly end)
    {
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

        return new ActivityReport(start, end, total, perService, heat);
    }

    /// <summary>RAP-05: aralığın cirosu ve hemen önceki eşit uzunluktaki dönemle karşılaştırma.</summary>
    public static async Task<RevenueReport> RevenueAsync(OpenSlotDbContext db, int tid, DateOnly start, DateOnly end)
    {
        var length = end.DayNumber - start.DayNumber + 1;
        var prevStart = start.AddDays(-length);
        var tenant = await db.Tenants.AsNoTracking().Where(t => t.Id == tid).Select(t => new { t.TimeZone, t.Currency }).FirstAsync();
        var zone = Engine.TenantTime.Find(tenant.TimeZone) ?? TimeZoneInfo.Utc;

        var s = prevStart.ToDateTime(TimeOnly.MinValue);
        var e = end.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var bookings = (await db.Bookings.AsNoTracking()
                .Where(b => b.TenantId == tid && b.Start >= s && b.Start < e)
                .Select(b => new { b.Start, b.Status, b.ServiceId, b.Price, FromPackage = b.PackageId != null })
                .ToListAsync())
            .Select(b => new RevenueBooking(DateOnly.FromDateTime(b.Start), b.Status, b.ServiceId, b.Price, b.FromPackage))
            .ToList();

        // Paket satış zamanı UTC tutulur: bir gün geniş okunup işletmenin yerel takvimine göre süzülür.
        var packages = (await db.CustomerPackages.AsNoTracking()
                .Where(p => p.TenantId == tid && p.CreatedAt >= s.AddDays(-1) && p.CreatedAt < e.AddDays(1))
                .Select(p => new { p.CreatedAt, p.Price })
                .ToListAsync())
            .Select(p => new RevenuePackage(
                DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(p.CreatedAt, DateTimeKind.Utc), zone)), p.Price))
            .Where(p => p.Date >= prevStart && p.Date <= end)
            .ToList();

        bool Current(DateOnly d) => d >= start;
        var curBookings = bookings.Where(b => Current(b.Date)).ToList();
        var curPackages = packages.Where(p => Current(p.Date)).ToList();
        var totals = RevenueCalculator.Totals(curBookings, curPackages);
        var previous = RevenueCalculator.Totals(bookings.Where(b => !Current(b.Date)), packages.Where(p => !Current(p.Date))).Total;

        var names = await db.Services.AsNoTracking().Where(x => x.TenantId == tid).ToDictionaryAsync(x => x.Id, x => x.Name);
        return new RevenueReport(start, end, tenant.Currency, totals, previous, RevenueCalculator.Change(totals.Total, previous),
            RevenueCalculator.Daily(start, end, curBookings, curPackages), RevenueCalculator.ByService(curBookings, names));
    }

    /// <summary>Varsayılan: son 30 gün (bugün dahil). En fazla <see cref="MaxDays"/> gün.</summary>
    internal static (DateOnly From, DateOnly To, int Days)? Range(HttpContext http, DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(http.TenantNow());
        var end = to ?? (from?.AddDays(29) ?? today);
        var start = from ?? end.AddDays(-29);
        var days = end.DayNumber - start.DayNumber + 1;
        return days is < 1 or > MaxDays ? null : (start, end, days);
    }

    internal static IResult RangeError() =>
        Results.BadRequest(new { error = $"Geçersiz tarih aralığı: bitiş başlangıçtan önce olamaz, en fazla {MaxDays} gün." });

    public static string StatusName(BookingStatus s) => s switch
    {
        BookingStatus.Confirmed => "Onaylı",
        BookingStatus.Completed => "Tamamlandı",
        BookingStatus.NoShow => "Gelmedi",
        BookingStatus.Cancelled => "İptal",
        BookingStatus.Pending => "Onay bekliyor",
        _ => s.ToString()
    };

    private static StatusCounts Counts(IEnumerable<ReportBooking> bookings)
    {
        int total = 0, confirmed = 0, completed = 0, noShow = 0, cancelled = 0;
        foreach (var b in bookings)
        {
            total++;
            switch (b.Status)
            {
                case BookingStatus.Confirmed or BookingStatus.Pending: confirmed++; break; // henüz gerçekleşmemiş
                case BookingStatus.Completed: completed++; break;
                case BookingStatus.NoShow: noShow++; break;
                case BookingStatus.Cancelled: cancelled++; break;
            }
        }
        return new StatusCounts(0, "Toplam", total, confirmed, completed, noShow, cancelled,
            ReportCalculator.CancelRate(cancelled, total), ReportCalculator.NoShowRate(completed, noShow));
    }

    /// <summary>"Bugün" ekranı, durumu işaretlenmemiş randevuları bu kadar gün geriye dönük hatırlatır.</summary>
    private const int AwaitingDays = 30;

    private record TodayBooking(int Id, string Code, DateTime Start, DateTime End, string Status, string CustomerName,
        string CustomerPhone, string ServiceName, List<string> Resources);

    private record ReportData(List<ReportResource> Resources, List<ReportBooking> Bookings, List<ReportTimeOff> TimeOffs, List<Engine.SpecialHourSlot> Special);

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

        var special = await db.SpecialHours.AsNoTracking()
            .Where(x => x.TenantId == tid && x.Date >= from && x.Date <= to)
            .Select(x => new Engine.SpecialHourSlot(x.ResourceId, x.Date, x.StartTime, x.EndTime))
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

        return new ReportData(resources, bookings, timeOffs, special);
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
