namespace OpenSlot.Api.Engine;

/// <summary>Bir resmi tatil: [Start, End) işletmenin yerel saatiyle. Arife günleri 13:00'ten itibaren (yarım gün).</summary>
public record PublicHoliday(string Key, string Name, DateTime Start, DateTime End, bool HalfDay);

/// <summary>
/// ÇAL-04: Türkiye resmi tatilleri (2429 sayılı Kanun). Sabit tarihli tatiller her yıl için hesaplanır; dini bayramlar
/// ay takvimine göre her yıl değiştiği için Diyanet takviminden tabloya işlenir. Tabloda olmayan yıl için yalnızca
/// sabit tatiller döner (<see cref="HasReligiousHolidays"/> = false); panel bunu kullanıcıya söyler.
/// </summary>
public static class PublicHolidays
{
    private static readonly (int Month, int Day, string Key, string Name)[] Fixed =
    [
        (1, 1, "yilbasi", "Yılbaşı"),
        (4, 23, "23-nisan", "Ulusal Egemenlik ve Çocuk Bayramı"),
        (5, 1, "1-mayis", "Emek ve Dayanışma Günü"),
        (5, 19, "19-mayis", "Atatürk'ü Anma, Gençlik ve Spor Bayramı"),
        (7, 15, "15-temmuz", "Demokrasi ve Milli Birlik Günü"),
        (8, 30, "30-agustos", "Zafer Bayramı"),
        (10, 29, "29-ekim", "Cumhuriyet Bayramı")
    ];

    /// <summary>Dini bayramlar: (arife günü, bayram gün sayısı). Kaynak: Diyanet İşleri Başkanlığı dini günler takvimi.</summary>
    private static readonly Dictionary<int, (DateOnly RamazanArife, DateOnly KurbanArife)> Religious = new()
    {
        [2026] = (new DateOnly(2026, 3, 19), new DateOnly(2026, 5, 26)),
        [2027] = (new DateOnly(2027, 3, 8), new DateOnly(2027, 5, 15))
    };

    public static bool HasReligiousHolidays(int year) => Religious.ContainsKey(year);

    public static IReadOnlyList<PublicHoliday> ForYear(int year)
    {
        var list = new List<PublicHoliday>();
        foreach (var (month, day, key, name) in Fixed)
        {
            var d = new DateOnly(year, month, day).ToDateTime(TimeOnly.MinValue);
            list.Add(new PublicHoliday(key, name, d, d.AddDays(1), false));
        }
        // 29 Ekim arifesi (28 Ekim) yarım gün.
        list.Add(HalfDay("28-ekim-arife", "Cumhuriyet Bayramı arifesi", new DateOnly(year, 10, 28)));

        if (Religious.TryGetValue(year, out var r))
        {
            list.Add(HalfDay("ramazan-arife", "Ramazan Bayramı arifesi", r.RamazanArife));
            list.Add(Days("ramazan", "Ramazan Bayramı (3 gün)", r.RamazanArife.AddDays(1), 3));
            list.Add(HalfDay("kurban-arife", "Kurban Bayramı arifesi", r.KurbanArife));
            list.Add(Days("kurban", "Kurban Bayramı (4 gün)", r.KurbanArife.AddDays(1), 4));
        }
        return list.OrderBy(h => h.Start).ToList();
    }

    private static PublicHoliday HalfDay(string key, string name, DateOnly day) =>
        new(key, name, day.ToDateTime(new TimeOnly(13, 0)), day.AddDays(1).ToDateTime(TimeOnly.MinValue), true);

    private static PublicHoliday Days(string key, string name, DateOnly first, int count) =>
        new(key, name, first.ToDateTime(TimeOnly.MinValue), first.AddDays(count).ToDateTime(TimeOnly.MinValue), false);
}
