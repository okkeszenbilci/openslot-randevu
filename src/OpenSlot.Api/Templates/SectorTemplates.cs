using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Templates;

/// <summary>Şablondaki bir kaynak: çalışma saatleriyle birlikte.</summary>
public record TemplateResource(string Name, string Type, IReadOnlyList<WorkingHour> Hours, int Capacity = 1, int BufferMinutes = 0,
    string? Description = null);

/// <summary>Şablondaki bir hizmet: gereksinimler kaynak türü adıyla verilir.</summary>
public record TemplateService(string Name, int DurationMinutes, int SlotStepMinutes, decimal? Price, string? Description,
    IReadOnlyList<(string Type, int Quantity)> Needs, int MinNoticeMinutes = 0, int? MaxAdvanceDays = null, int CancelNoticeMinutes = 0);

/// <summary>
/// İŞL-05: sektöre hazır başlangıç ayarları. Yeni işletme bir şablonla açılırsa kaynak türleri, kaynaklar
/// (çalışma saatleriyle), hizmetler ve ayarlar hazır gelir; işletme sahibi sonra panelden değiştirir.
/// Şablonlar kodda tanımlıdır: yeni sektör eklemek için listeye bir kayıt eklemek yeterli.
/// </summary>
public record SectorTemplate(string Key, string Name, string Icon, string Description, string PrimaryColor, int ReminderHours,
    bool AllowResourceChoice, IReadOnlyList<string> Types, IReadOnlyList<TemplateResource> Resources, IReadOnlyList<TemplateService> Services)
{
    /// <summary>Şablonu yeni (boş) işletmeye uygular. SaveChanges çağırmaz.</summary>
    public void ApplyTo(Tenant tenant)
    {
        tenant.PrimaryColor = PrimaryColor;
        tenant.ReminderHours = ReminderHours;
        tenant.AllowResourceChoice = AllowResourceChoice;

        var types = Types.ToDictionary(n => n, n => new ResourceType { Tenant = tenant, Name = n });
        tenant.ResourceTypes.AddRange(types.Values);

        var order = 0;
        foreach (var r in Resources)
        {
            tenant.Resources.Add(new Resource
            {
                Tenant = tenant, ResourceType = types[r.Type], Name = r.Name, Description = r.Description,
                Capacity = r.Capacity, BufferMinutes = r.BufferMinutes, SortOrder = ++order,
                WorkingHours = r.Hours.Select(h => new WorkingHour { DayOfWeek = h.DayOfWeek, StartTime = h.StartTime, EndTime = h.EndTime }).ToList()
            });
        }

        foreach (var s in Services)
        {
            var service = new Service
            {
                Tenant = tenant, Name = s.Name, DurationMinutes = s.DurationMinutes, SlotStepMinutes = s.SlotStepMinutes,
                Price = s.Price, Description = s.Description, MinNoticeMinutes = s.MinNoticeMinutes,
                MaxAdvanceDays = s.MaxAdvanceDays, CancelNoticeMinutes = s.CancelNoticeMinutes
            };
            foreach (var (type, quantity) in s.Needs)
                service.Requirements.Add(new ServiceRequirement { ResourceType = types[type], Quantity = quantity });
            tenant.Services.Add(service);
        }
    }
}

public static class SectorTemplates
{
    private static readonly DayOfWeek[] Weekdays =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
    private static readonly DayOfWeek[] EveryDay = Enum.GetValues<DayOfWeek>();
    private static readonly DayOfWeek[] TuesdayToSunday = EveryDay.Where(d => d != DayOfWeek.Monday).ToArray();

    private static List<WorkingHour> Hours(IEnumerable<DayOfWeek> days, params (int sh, int sm, int eh, int em)[] ranges) =>
        days.SelectMany(d => ranges.Select(r => new WorkingHour
        {
            DayOfWeek = d, StartTime = new TimeOnly(r.sh, r.sm), EndTime = new TimeOnly(r.eh, r.em)
        })).ToList();

    private static List<WorkingHour> Concat(params List<WorkingHour>[] parts) => parts.SelectMany(p => p).ToList();

    public static readonly IReadOnlyList<SectorTemplate> All =
    [
        new("klinik", "Klinik / poliklinik", "🏥",
            "Doktor + muayene odası birlikte ayrılır. Hafta içi, öğle arası olan çalışma saatleri; odalar arasında 10 dk temizlik.",
            "#0EA5E9", 24, true,
            ["Doktor", "Muayene Odası"],
            [
                new("Doktor 1", "Doktor", Hours(Weekdays, (9, 0, 12, 0), (13, 0, 17, 0)), Description: "Uzmanlık alanını yazın"),
                new("Doktor 2", "Doktor", Hours(Weekdays, (9, 0, 12, 0), (13, 0, 17, 0)), Description: "Uzmanlık alanını yazın"),
                new("Oda 1", "Muayene Odası", Hours(Weekdays, (8, 30, 17, 30)), BufferMinutes: 10),
                new("Oda 2", "Muayene Odası", Hours(Weekdays, (8, 30, 17, 30)), BufferMinutes: 10)
            ],
            [
                new("Muayene", 20, 20, 750m, "Genel muayene", [("Doktor", 1), ("Muayene Odası", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 30, CancelNoticeMinutes: 120),
                new("Kontrol", 15, 15, 450m, "Tahlil sonucu ve tedavi takibi", [("Doktor", 1), ("Muayene Odası", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 30, CancelNoticeMinutes: 120)
            ]),

        new("halisaha", "Halı saha", "⚽",
            "Saatlik saha kiralama, her gün 10:00–23:00. Krampon stoğu kapasiteli kaynak olarak tutulur (10 çift ile maç).",
            "#16A34A", 3, false,
            ["Saha", "Krampon"],
            [
                new("Saha 1", "Saha", Hours(EveryDay, (10, 0, 23, 0)), Description: "Açık saha, 7+7"),
                new("Saha 2", "Saha", Hours(EveryDay, (10, 0, 23, 0)), Description: "Kapalı saha, 7+7"),
                new("Krampon stoğu", "Krampon", Hours(EveryDay, (10, 0, 23, 0)), Capacity: 20, Description: "Çift sayısı = kapasite")
            ],
            [
                new("Maç (60 dk)", 60, 60, 1800m, "Top ve yelek dahil", [("Saha", 1)], CancelNoticeMinutes: 360),
                new("Maç (90 dk)", 90, 30, 2500m, "Top ve yelek dahil", [("Saha", 1)], CancelNoticeMinutes: 360),
                new("Maç + 10 çift krampon", 60, 60, 2100m, "Krampon numaraları sahada seçilir", [("Saha", 1), ("Krampon", 10)],
                    CancelNoticeMinutes: 360)
            ]),

        new("berber", "Berber / kuaför", "💈",
            "Müşteri ustasını seçebilir. Salı–Pazar 10:00–20:00, Pazartesi kapalı; işlemler arasında 5 dk hazırlık.",
            "#B45309", 2, true,
            ["Usta"],
            [
                new("Usta 1", "Usta", Hours(TuesdayToSunday, (10, 0, 20, 0)), BufferMinutes: 5),
                new("Usta 2", "Usta", Hours(TuesdayToSunday, (10, 0, 20, 0)), BufferMinutes: 5),
                new("Usta 3", "Usta", Concat(Hours(TuesdayToSunday.Where(d => d != DayOfWeek.Sunday), (12, 0, 20, 0)),
                    Hours([DayOfWeek.Sunday], (10, 0, 16, 0))), BufferMinutes: 5, Description: "Hafta içi öğleden sonra")
            ],
            [
                new("Saç kesimi", 30, 15, 400m, null, [("Usta", 1)], MaxAdvanceDays: 21, CancelNoticeMinutes: 60),
                new("Sakal tıraşı", 15, 15, 200m, null, [("Usta", 1)], MaxAdvanceDays: 21, CancelNoticeMinutes: 60),
                new("Saç + sakal", 45, 15, 550m, null, [("Usta", 1)], MaxAdvanceDays: 21, CancelNoticeMinutes: 60)
            ]),

        new("spor-salonu", "Spor salonu / stüdyo", "💪",
            "Grup dersi kapasiteli salonda (her üye 1 yer), kişisel antrenman eğitmenle birebir.",
            "#7C3AED", 12, true,
            ["Stüdyo", "Eğitmen"],
            [
                new("Grup stüdyosu", "Stüdyo", Hours(EveryDay, (7, 0, 22, 0)), Capacity: 15, Description: "15 kişilik"),
                new("Eğitmen 1", "Eğitmen", Hours(Weekdays, (8, 0, 12, 0), (16, 0, 21, 0))),
                new("Eğitmen 2", "Eğitmen", Concat(Hours(Weekdays, (12, 0, 21, 0)), Hours([DayOfWeek.Saturday], (10, 0, 16, 0))))
            ],
            [
                new("Grup dersi", 60, 60, 300m, "Yoga / pilates, tüm seviyeler", [("Stüdyo", 1)], CancelNoticeMinutes: 180),
                new("Kişisel antrenman", 60, 30, 900m, "Eğitmenle birebir", [("Eğitmen", 1)], MinNoticeMinutes: 120,
                    CancelNoticeMinutes: 720)
            ])
    ];

    public static SectorTemplate? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : All.FirstOrDefault(t => t.Key == key.Trim().ToLowerInvariant());
}
