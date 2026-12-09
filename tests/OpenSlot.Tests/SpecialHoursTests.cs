using OpenSlot.Api.Api;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Reports;

namespace OpenSlot.Tests;

/// <summary>ÇAL-05: belirli tarih için özel çalışma saatleri.</summary>
public class SpecialHoursTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateOnly Saturday = new(2026, 12, 12);
    private static readonly (DayOfWeek, TimeOnly, TimeOnly)[] Weekdays10To20 =
        [(DayOfWeek.Monday, new(10, 0), new(20, 0)), (DayOfWeek.Tuesday, new(10, 0), new(20, 0))];

    private static SpecialHourSlot S(int? rid, DateOnly d, int from, int to) => new(rid, d, new(from, 0), new(to, 0));

    [Fact]
    public void Ozel_saat_yoksa_haftalik_saatler()
    {
        var r = WorkingDay.Intervals(1, Weekdays10To20, Monday, []);
        Assert.Equal([(new TimeOnly(10, 0), new TimeOnly(20, 0))], r);
    }

    [Fact]
    public void Isletme_geneli_ozel_saat_normal_saatleri_daraltir()
    {
        var r = WorkingDay.Intervals(1, Weekdays10To20, Monday, [S(null, Monday, 9, 13)]);
        Assert.Equal([(new TimeOnly(10, 0), new TimeOnly(13, 0))], r);
    }

    [Fact]
    public void Isletme_geneli_ozel_saat_kapali_gunu_acmaz()
    {
        Assert.Empty(WorkingDay.Intervals(1, Weekdays10To20, Saturday, [S(null, Saturday, 9, 13)]));
    }

    [Fact]
    public void Kaynaga_ozel_saat_haftalik_saatlerin_yerine_gecer_ve_kapali_gunu_acabilir()
    {
        var r = WorkingDay.Intervals(1, Weekdays10To20, Saturday, [S(1, Saturday, 14, 18), S(1, Saturday, 9, 12), S(null, Saturday, 9, 10)]);
        Assert.Equal([(new TimeOnly(9, 0), new TimeOnly(12, 0)), (new TimeOnly(14, 0), new TimeOnly(18, 0))], r);
    }

    [Fact]
    public void Baska_kaynagin_veya_baska_gunun_ozel_saati_etkilemez()
    {
        var r = WorkingDay.Intervals(1, Weekdays10To20, Monday, [S(2, Monday, 9, 11), S(null, Monday.AddDays(1), 9, 11)]);
        Assert.Equal([(new TimeOnly(10, 0), new TimeOnly(20, 0))], r);
    }

    [Fact]
    public void Motor_ozel_gunde_daraltilmis_saatlere_gore_atar()
    {
        var res = new Resource
        {
            Id = 1, ResourceTypeId = 10, Name = "Usta", Capacity = 1,
            WorkingHours = { new WorkingHour { DayOfWeek = DayOfWeek.Monday, StartTime = new(10, 0), EndTime = new(20, 0) } }
        };
        var svc = new Service { Id = 1, DurationMinutes = 60, Requirements = [new ServiceRequirement { Id = 1, ResourceTypeId = 10, Quantity = 1 }] };
        var ctx = new BookingEngine.EngineContext
        {
            Resources = new Dictionary<int, Resource> { [1] = res },
            Usage = Array.Empty<(int, (DateTime, DateTime, int))>().ToLookup(x => x.Item1, x => x.Item2),
            SpecialHours = [S(null, Monday, 9, 13)]
        };
        var day = Monday.ToDateTime(TimeOnly.MinValue);
        Assert.NotNull(BookingEngine.TryAssign(svc, day.AddHours(12), day.AddHours(13), ctx));
        Assert.Null(BookingEngine.TryAssign(svc, day.AddHours(13), day.AddHours(14), ctx));
        // Ertesi Pazartesi normal saatler geçerli.
        Assert.NotNull(BookingEngine.TryAssign(svc, day.AddDays(7).AddHours(15), day.AddDays(7).AddHours(16), ctx));
    }

    [Fact]
    public void Rapor_musait_dakikasi_ozel_gunu_dikkate_alir()
    {
        var r = new ReportResource(1, "Usta", 10, "Usta", 1, true, Weekdays10To20.ToList());
        Assert.Equal(600, ReportCalculator.AvailableMinutes(r, Monday, []));
        Assert.Equal(180, ReportCalculator.AvailableMinutes(r, Monday, [], [S(null, Monday, 9, 13)]));
        Assert.Equal(240, ReportCalculator.AvailableMinutes(r, Saturday, [], [S(1, Saturday, 10, 14)]));
    }

    [Theory]
    [InlineData(null, "En az bir")]
    [InlineData("13:00-09:00", "bitişi")]
    [InlineData("09:00-12:00,11:00-14:00", "çakışıyor")]
    [InlineData("09:00-12:00,13:00-17:00", null)]
    public void Dogrulama(string? spec, string? expected)
    {
        var intervals = spec?.Split(',').Select(p => p.Split('-'))
            .Select(p => new TimeRangeDto(TimeOnly.Parse(p[0]), TimeOnly.Parse(p[1]))).ToList();
        var error = Validation.ValidateSpecialHours(intervals, null);
        if (expected is null) Assert.Null(error);
        else Assert.Contains(expected, error);
    }
}
