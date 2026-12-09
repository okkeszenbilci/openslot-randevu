namespace OpenSlot.Api.Engine;

/// <summary>ÇAL-05: belirli bir tarihteki özel çalışma aralığı. ResourceId null ise işletmenin tüm kaynakları.</summary>
public record SpecialHourSlot(int? ResourceId, DateOnly Date, TimeOnly Start, TimeOnly End);

/// <summary>
/// Bir kaynağın belirli bir gündeki çalışma aralıkları (saf fonksiyon). Kural:
/// <list type="number">
/// <item>Kaynağa özel özel saat varsa o günün haftalık saatlerinin <b>yerine geçer</b> (normalde kapalı bir gün açılabilir).</item>
/// <item>Yoksa ve işletme geneli özel saat varsa, kaynağın haftalık saatleri bu aralıklarla <b>daraltılır</b>
///   (ör. arife 09:00–13:00: 10:00–20:00 çalışan usta 10:00–13:00 çalışır; o gün çalışmayan kaynak kapalı kalır).</item>
/// <item>Hiçbiri yoksa haftalık saatler.</item>
/// </list>
/// Tamamen kapalı gün için özel saat değil kapalı dönem (TimeOff) kullanılır.
/// </summary>
public static class WorkingDay
{
    public static IReadOnlyList<(TimeOnly Start, TimeOnly End)> Intervals(int resourceId,
        IEnumerable<(DayOfWeek Day, TimeOnly Start, TimeOnly End)> weekly, DateOnly date, IEnumerable<SpecialHourSlot> special)
    {
        var todays = special.Where(s => s.Date == date).ToList();
        var own = todays.Where(s => s.ResourceId == resourceId).Select(s => (s.Start, s.End)).OrderBy(x => x.Start).ToList();
        if (own.Count > 0) return own;

        var normal = weekly.Where(w => w.Day == date.DayOfWeek).Select(w => (w.Start, w.End)).OrderBy(x => x.Start).ToList();
        var tenantWide = todays.Where(s => s.ResourceId is null).ToList();
        if (tenantWide.Count == 0) return normal;

        var result = new List<(TimeOnly Start, TimeOnly End)>();
        foreach (var n in normal)
        foreach (var t in tenantWide)
        {
            var s = n.Start > t.Start ? n.Start : t.Start;
            var e = n.End < t.End ? n.End : t.End;
            if (s < e) result.Add((s, e));
        }
        return result.OrderBy(x => x.Start).ToList();
    }
}
