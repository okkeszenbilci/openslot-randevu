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
    bool AllowResourceChoice, IReadOnlyList<string> Types, IReadOnlyList<TemplateResource> Resources, IReadOnlyList<TemplateService> Services,
    string Theme = WidgetThemes.Default)
{
    /// <summary>Şablonu yeni (boş) işletmeye uygular. SaveChanges çağırmaz.</summary>
    public void ApplyTo(Tenant tenant)
    {
        tenant.PrimaryColor = PrimaryColor;
        tenant.Theme = Theme;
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
    private static readonly DayOfWeek[] MondayToSaturday = EveryDay.Where(d => d != DayOfWeek.Sunday).ToArray();
    private static readonly DayOfWeek[] Saturday = [DayOfWeek.Saturday];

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
            "#0E7490", 24, true,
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
            ], Theme: "klinik"),

        new("halisaha", "Halı saha", "⚽",
            "Saatlik saha kiralama, her gün 10:00–23:00. Krampon stoğu kapasiteli kaynak olarak tutulur (10 çift ile maç).",
            "#15803D", 3, false,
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
            ], Theme: "halisaha"),

        new("berber", "Berber / erkek kuaförü", "💈",
            "Müşteri ustasını seçebilir. Salı–Pazar 10:00–20:00, Pazartesi kapalı; işlemler arasında 5 dk hazırlık.",
            "#9F1239", 2, true,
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
            ], Theme: "berber"),

        new("kuafor", "Kadın kuaförü", "💇‍♀️",
            "Müşteri kuaförünü seçebilir. Kesim ve fönden boya, ombre ve gelin saçına kadar süreler hazır; Pazartesi–Cumartesi 09:00–19:00.",
            "#9A4A34", 24, true,
            ["Kuaför"],
            [
                new("Kuaför 1", "Kuaför", Hours(MondayToSaturday, (9, 0, 19, 0)), BufferMinutes: 10),
                new("Kuaför 2", "Kuaför", Hours(MondayToSaturday, (9, 0, 19, 0)), BufferMinutes: 10, Description: "Renklendirme"),
                new("Kuaför 3", "Kuaför", Hours(MondayToSaturday, (11, 0, 19, 0)), BufferMinutes: 10, Description: "Topuz ve gelin saçı")
            ],
            [
                new("Kesim ve fön", 60, 30, 900m, "Yıkama dahil", [("Kuaför", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 180),
                new("Fön", 30, 15, 400m, "Yıkama dahil", [("Kuaför", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 60),
                new("Dip boya", 90, 30, 1800m, "Fön dahil", [("Kuaför", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 360),
                new("Ombre / röfle", 180, 30, 4500m, "Saç uzunluğuna göre değişebilir", [("Kuaför", 1)], MinNoticeMinutes: 1440,
                    MaxAdvanceDays: 45, CancelNoticeMinutes: 1440),
                new("Saç bakımı", 45, 15, 1200m, "Saç tipine göre bakım ve fön", [("Kuaför", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 180),
                new("Gelin saçı", 120, 30, 5000m, "Prova ayrıca planlanır", [("Kuaför", 1)], MinNoticeMinutes: 2880, MaxAdvanceDays: 180,
                    CancelNoticeMinutes: 2880)
            ], Theme: "kuafor"),

        new("spor-salonu", "Spor salonu / stüdyo", "💪",
            "Grup dersi kapasiteli salonda (her üye 1 yer), kişisel antrenman eğitmenle birebir.",
            "#84CC16", 12, true,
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
            ], Theme: "spor"),
        new("dis", "Diş kliniği", "🦷",
            "Hekim + ünit (diş koltuğu) birlikte ayrılır. Ünitler her hastadan sonra 15 dk sterilize edilir; Cumartesi yarım gün.",
            "#0F766E", 24, true,
            ["Diş Hekimi", "Ünit"],
            [
                new("Dt. Hekim 1", "Diş Hekimi", Concat(Hours(Weekdays, (9, 0, 13, 0), (14, 0, 19, 0)), Hours(Saturday, (9, 0, 14, 0)))),
                new("Dt. Hekim 2", "Diş Hekimi", Hours(Weekdays, (10, 0, 13, 0), (14, 0, 19, 0)), Description: "Ortodonti"),
                new("Ünit 1", "Ünit", Concat(Hours(Weekdays, (9, 0, 19, 0)), Hours(Saturday, (9, 0, 14, 0))), BufferMinutes: 15),
                new("Ünit 2", "Ünit", Concat(Hours(Weekdays, (9, 0, 19, 0)), Hours(Saturday, (9, 0, 14, 0))), BufferMinutes: 15)
            ],
            [
                new("Muayene ve kontrol", 20, 20, 600m, "Ağız içi muayene, gerekirse röntgen", [("Diş Hekimi", 1), ("Ünit", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 45, CancelNoticeMinutes: 240),
                new("Diş taşı temizliği", 40, 20, 1500m, null, [("Diş Hekimi", 1), ("Ünit", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 45, CancelNoticeMinutes: 240),
                new("Dolgu", 45, 15, 2000m, "Diş başına", [("Diş Hekimi", 1), ("Ünit", 1)],
                    MinNoticeMinutes: 120, MaxAdvanceDays: 45, CancelNoticeMinutes: 240),
                new("Kanal tedavisi seansı", 60, 30, 3500m, null, [("Diş Hekimi", 1), ("Ünit", 1)],
                    MinNoticeMinutes: 120, MaxAdvanceDays: 45, CancelNoticeMinutes: 240)
            ], Theme: "dis"),

        new("veteriner", "Veteriner kliniği", "🐾",
            "Muayene ve aşı hekimle, pet kuaför bakım masasında. Hafta içi 09:00–19:00, Cumartesi 10:00–16:00.",
            "#C2410C", 24, true,
            ["Veteriner Hekim", "Bakım Masası"],
            [
                new("Vet. Hekim 1", "Veteriner Hekim", Concat(Hours(Weekdays, (9, 0, 19, 0)), Hours(Saturday, (10, 0, 16, 0))), BufferMinutes: 5),
                new("Vet. Hekim 2", "Veteriner Hekim", Hours(Weekdays, (11, 0, 19, 0)), BufferMinutes: 5, Description: "Egzotik hayvanlar"),
                new("Pet kuaför masası", "Bakım Masası", Hours(TuesdayToSunday, (10, 0, 18, 0)), BufferMinutes: 15)
            ],
            [
                new("Muayene", 20, 20, 900m, "Kedi, köpek ve küçük hayvanlar", [("Veteriner Hekim", 1)],
                    MinNoticeMinutes: 30, MaxAdvanceDays: 30, CancelNoticeMinutes: 120),
                new("Aşı", 15, 15, 650m, "Karne ile gelin", [("Veteriner Hekim", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 120),
                new("Kontrol", 15, 15, 400m, null, [("Veteriner Hekim", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 120),
                new("Pet kuaför (tıraş + banyo)", 90, 30, 1200m, "Tırnak kesimi dahil", [("Bakım Masası", 1)],
                    MaxAdvanceDays: 30, CancelNoticeMinutes: 240)
            ], Theme: "veteriner"),

        new("danisman", "Psikolog / danışmanlık", "🧠",
            "Yüz yüze görüşme danışman + oda, online görüşme yalnızca danışman. Randevular en az 1 gün önceden alınır.",
            "#4D7C5A", 24, true,
            ["Danışman", "Görüşme Odası"],
            [
                new("Psk. Danışman 1", "Danışman", Hours(Weekdays, (10, 0, 13, 0), (14, 0, 20, 0)), BufferMinutes: 10),
                new("Psk. Danışman 2", "Danışman", Concat(Hours(Weekdays, (12, 0, 20, 0)), Hours(Saturday, (10, 0, 15, 0))), BufferMinutes: 10,
                    Description: "Çocuk ve ergen"),
                new("Oda 1", "Görüşme Odası", Concat(Hours(Weekdays, (9, 0, 21, 0)), Hours(Saturday, (9, 0, 16, 0)))),
                new("Oda 2", "Görüşme Odası", Concat(Hours(Weekdays, (9, 0, 21, 0)), Hours(Saturday, (9, 0, 16, 0))))
            ],
            [
                new("Bireysel görüşme", 50, 60, 2000m, "Yüz yüze, 50 dk", [("Danışman", 1), ("Görüşme Odası", 1)],
                    MinNoticeMinutes: 1440, MaxAdvanceDays: 30, CancelNoticeMinutes: 1440),
                new("Çift / aile görüşmesi", 75, 30, 2800m, null, [("Danışman", 1), ("Görüşme Odası", 1)],
                    MinNoticeMinutes: 1440, MaxAdvanceDays: 30, CancelNoticeMinutes: 1440),
                new("Online görüşme", 50, 60, 1800m, "Görüntülü, bağlantı e-postayla gelir", [("Danışman", 1)],
                    MinNoticeMinutes: 1440, MaxAdvanceDays: 30, CancelNoticeMinutes: 1440)
            ], Theme: "danisman"),

        // Avukat ve mali müşavirlerde fiyat bilerek boş: ücretin tanıtımda duyurulması meslek kurallarıyla sınırlıdır.
        new("hukuk", "Avukat / hukuk bürosu", "⚖️",
            "Yüz yüze görüşme avukat + görüşme odası, online görüşme yalnızca avukatla. Hafta içi; en az 1 gün önceden, fiyat gösterilmez.",
            "#1E3A5F", 24, true,
            ["Avukat", "Görüşme Odası"],
            [
                new("Av. Avukat 1", "Avukat", Hours(Weekdays, (10, 0, 12, 30), (13, 30, 18, 0)), BufferMinutes: 10),
                new("Av. Avukat 2", "Avukat", Hours(Weekdays, (13, 30, 18, 0)), BufferMinutes: 10, Description: "Öğleden sonra"),
                new("Görüşme odası", "Görüşme Odası", Hours(Weekdays, (9, 0, 18, 30)))
            ],
            [
                new("Ön görüşme", 30, 30, null, "Konunun dinlenmesi ve izlenecek yol", [("Avukat", 1), ("Görüşme Odası", 1)],
                    MinNoticeMinutes: 1440, MaxAdvanceDays: 30, CancelNoticeMinutes: 1440),
                new("Hukuki danışma", 60, 30, null, "Yüz yüze; ilgili belgelerle birlikte", [("Avukat", 1), ("Görüşme Odası", 1)],
                    MinNoticeMinutes: 1440, MaxAdvanceDays: 30, CancelNoticeMinutes: 1440),
                new("Dosya görüşmesi", 30, 30, null, "Devam eden dosyası olan müvekkiller için", [("Avukat", 1), ("Görüşme Odası", 1)],
                    MinNoticeMinutes: 1440, MaxAdvanceDays: 30, CancelNoticeMinutes: 1440),
                new("Online görüşme", 45, 15, null, "Görüntülü, bağlantı e-postayla gelir", [("Avukat", 1)],
                    MinNoticeMinutes: 1440, MaxAdvanceDays: 30, CancelNoticeMinutes: 1440)
            ], Theme: "hukuk"),

        new("musavir", "Mali müşavir / muhasebe", "🧾",
            "Yüz yüze görüşme müşavir + görüşme odası, online görüşme yalnızca müşavirle. Hafta içi 09:00–18:00, fiyat gösterilmez.",
            "#1F6650", 24, true,
            ["Mali Müşavir", "Görüşme Odası"],
            [
                new("Mali Müşavir 1", "Mali Müşavir", Hours(Weekdays, (9, 0, 12, 0), (13, 0, 18, 0)), BufferMinutes: 5),
                new("Mali Müşavir 2", "Mali Müşavir", Hours(Weekdays, (9, 0, 12, 0), (13, 0, 18, 0)), BufferMinutes: 5,
                    Description: "Şirket kuruluşu"),
                new("Görüşme odası", "Görüşme Odası", Hours(Weekdays, (9, 0, 18, 0)))
            ],
            [
                new("Tanışma görüşmesi", 30, 30, null, "İşletmenizin ihtiyaçları ve çalışma şekli", [("Mali Müşavir", 1), ("Görüşme Odası", 1)],
                    MinNoticeMinutes: 180, MaxAdvanceDays: 30, CancelNoticeMinutes: 360),
                new("Şirket kuruluşu görüşmesi", 60, 30, null, "Şirket türü, belgeler ve süreç", [("Mali Müşavir", 1), ("Görüşme Odası", 1)],
                    MinNoticeMinutes: 180, MaxAdvanceDays: 30, CancelNoticeMinutes: 720),
                new("Vergi ve beyanname görüşmesi", 45, 15, null, null, [("Mali Müşavir", 1), ("Görüşme Odası", 1)],
                    MinNoticeMinutes: 180, MaxAdvanceDays: 30, CancelNoticeMinutes: 360),
                new("Online görüşme", 30, 30, null, "Görüntülü, bağlantı e-postayla gelir", [("Mali Müşavir", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 30, CancelNoticeMinutes: 360)
            ], Theme: "musavir"),

        new("diyetisyen", "Diyetisyen / beslenme", "🥗",
            "İlk görüşmede vücut analizi ve beslenme planı, sonra kısa kontroller; online görüşme yalnızca diyetisyenle. Cumartesi yarım gün.",
            "#4D7C0F", 24, true,
            ["Diyetisyen", "Görüşme Odası"],
            [
                new("Dyt. Diyetisyen 1", "Diyetisyen", Concat(Hours(Weekdays, (9, 0, 13, 0), (14, 0, 19, 0)), Hours(Saturday, (10, 0, 14, 0))),
                    BufferMinutes: 5),
                new("Dyt. Diyetisyen 2", "Diyetisyen", Hours(Weekdays, (11, 0, 13, 0), (14, 0, 20, 0)), BufferMinutes: 5,
                    Description: "Sporcu ve çocuk beslenmesi"),
                new("Görüşme odası", "Görüşme Odası", Concat(Hours(Weekdays, (9, 0, 20, 0)), Hours(Saturday, (10, 0, 14, 0))),
                    Description: "Vücut analiz cihazı")
            ],
            [
                new("İlk görüşme ve vücut analizi", 60, 30, 1500m, "Beslenme alışkanlıkları, analiz ve kişisel plan",
                    [("Diyetisyen", 1), ("Görüşme Odası", 1)], MinNoticeMinutes: 120, MaxAdvanceDays: 30, CancelNoticeMinutes: 720),
                new("Kontrol görüşmesi", 30, 30, 750m, "Tartı, ölçüm ve plan güncelleme", [("Diyetisyen", 1), ("Görüşme Odası", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 30, CancelNoticeMinutes: 360),
                new("Online görüşme", 40, 20, 900m, "Görüntülü, bağlantı e-postayla gelir", [("Diyetisyen", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 30, CancelNoticeMinutes: 360)
            ], Theme: "diyetisyen"),

        new("fizyoterapi", "Fizyoterapi / rehabilitasyon", "🦴",
            "Seanslar fizyoterapist + tedavi odasıyla; odalar her seanstan sonra 10 dk hazırlanır. Cumartesi yarım gün.",
            "#0369A1", 24, true,
            ["Fizyoterapist", "Tedavi Odası"],
            [
                new("Fzt. Terapist 1", "Fizyoterapist", Concat(Hours(Weekdays, (8, 30, 12, 30), (13, 30, 18, 30)), Hours(Saturday, (9, 0, 14, 0)))),
                new("Fzt. Terapist 2", "Fizyoterapist", Hours(Weekdays, (10, 0, 13, 0), (14, 0, 20, 0)), Description: "Sporcu rehabilitasyonu"),
                new("Tedavi odası 1", "Tedavi Odası", Concat(Hours(Weekdays, (8, 30, 20, 0)), Hours(Saturday, (9, 0, 14, 0))), BufferMinutes: 10),
                new("Tedavi odası 2", "Tedavi Odası", Concat(Hours(Weekdays, (8, 30, 20, 0)), Hours(Saturday, (9, 0, 14, 0))), BufferMinutes: 10,
                    Description: "Elektroterapi ve ultrason cihazı")
            ],
            [
                new("İlk değerlendirme", 45, 15, 1200m, "Ağrı ve hareket analizi, tedavi planı", [("Fizyoterapist", 1), ("Tedavi Odası", 1)],
                    MinNoticeMinutes: 120, MaxAdvanceDays: 30, CancelNoticeMinutes: 720),
                new("Fizik tedavi seansı", 60, 30, 1500m, "Egzersiz, manuel terapi ve cihaz uygulaması", [("Fizyoterapist", 1), ("Tedavi Odası", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 45, CancelNoticeMinutes: 720),
                new("Manuel terapi", 45, 15, 1300m, null, [("Fizyoterapist", 1), ("Tedavi Odası", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 45, CancelNoticeMinutes: 720),
                new("Online egzersiz takibi", 30, 30, 600m, "Görüntülü, ev programı kontrolü", [("Fizyoterapist", 1)],
                    MinNoticeMinutes: 60, MaxAdvanceDays: 30, CancelNoticeMinutes: 360)
            ], Theme: "fizyoterapi"),

        new("guzellik", "Güzellik merkezi", "💅",
            "El-ayak bakımı uzmanla; cilt bakımı ve lazer uzman + kabin birlikte. Pazartesi–Cumartesi 10:00–20:00.",
            "#BE185D", 24, true,
            ["Uzman", "Kabin"],
            [
                new("Uzman 1", "Uzman", Hours(MondayToSaturday, (10, 0, 20, 0)), BufferMinutes: 10),
                new("Uzman 2", "Uzman", Hours(MondayToSaturday, (10, 0, 20, 0)), BufferMinutes: 10),
                new("Uzman 3", "Uzman", Hours(MondayToSaturday, (13, 0, 20, 0)), BufferMinutes: 10, Description: "Öğleden sonra"),
                new("Kabin 1", "Kabin", Hours(MondayToSaturday, (10, 0, 20, 0)), BufferMinutes: 10),
                new("Kabin 2", "Kabin", Hours(MondayToSaturday, (10, 0, 20, 0)), BufferMinutes: 10, Description: "Lazer cihazlı")
            ],
            [
                new("Manikür", 45, 15, 450m, null, [("Uzman", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 180),
                new("Pedikür", 60, 15, 550m, null, [("Uzman", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 180),
                new("Kaş & kirpik", 30, 15, 350m, "Şekillendirme ve lifting", [("Uzman", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 180),
                new("Cilt bakımı", 60, 30, 1200m, "Klasik bakım + maske", [("Uzman", 1), ("Kabin", 1)],
                    MaxAdvanceDays: 30, CancelNoticeMinutes: 360),
                new("Lazer epilasyon (bölgesel)", 30, 15, 900m, null, [("Uzman", 1), ("Kabin", 1)],
                    MaxAdvanceDays: 30, CancelNoticeMinutes: 360)
            ], Theme: "guzellik"),

        new("spa", "Spa & masaj", "💆",
            "Masaj terapist + oda ile; hamam kapasiteli (aynı anda 4 kişi). Her gün 10:00–22:00, odalar arasında 15 dk hazırlık.",
            "#5F6F32", 24, true,
            ["Terapist", "Masaj Odası", "Hamam"],
            [
                new("Terapist 1", "Terapist", Hours(EveryDay, (10, 0, 18, 0))),
                new("Terapist 2", "Terapist", Hours(EveryDay, (14, 0, 22, 0))),
                new("Terapist 3", "Terapist", Hours(TuesdayToSunday, (12, 0, 22, 0)), Description: "Bali ve Thai masajı"),
                new("Oda 1", "Masaj Odası", Hours(EveryDay, (10, 0, 22, 0)), BufferMinutes: 15),
                new("Oda 2 (çift)", "Masaj Odası", Hours(EveryDay, (10, 0, 22, 0)), BufferMinutes: 15),
                new("Hamam", "Hamam", Hours(EveryDay, (10, 0, 22, 0)), Capacity: 4, Description: "Aynı anda 4 kişi")
            ],
            [
                new("Klasik masaj", 60, 30, 1500m, null, [("Terapist", 1), ("Masaj Odası", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 360),
                new("Aromaterapi masajı", 60, 30, 1700m, "Bitkisel yağlarla", [("Terapist", 1), ("Masaj Odası", 1)],
                    MaxAdvanceDays: 30, CancelNoticeMinutes: 360),
                new("Sıcak taş masajı", 75, 30, 1900m, null, [("Terapist", 1), ("Masaj Odası", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 360),
                new("Hamam + köpük", 45, 15, 900m, "Kese ve köpük dahil", [("Hamam", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 180)
            ], Theme: "spa"),

        new("kort", "Tenis / padel kortu", "🎾",
            "Kort saatlik kiralanır; özel ders kort + antrenör birlikte. Her gün 08:00–23:00.",
            "#1D4ED8", 6, true,
            ["Tenis Kortu", "Padel Kortu", "Antrenör"],
            [
                new("Tenis kortu 1", "Tenis Kortu", Hours(EveryDay, (8, 0, 23, 0)), Description: "Sert zemin, ışıklı"),
                new("Tenis kortu 2", "Tenis Kortu", Hours(EveryDay, (8, 0, 23, 0)), Description: "Toprak zemin"),
                new("Padel kortu", "Padel Kortu", Hours(EveryDay, (8, 0, 23, 0)), Description: "Kapalı"),
                new("Antrenör 1", "Antrenör", Concat(Hours(Weekdays, (9, 0, 12, 0), (16, 0, 22, 0)), Hours(Saturday, (9, 0, 17, 0))))
            ],
            [
                new("Tenis kortu (60 dk)", 60, 60, 800m, "Raket kiralama sahada", [("Tenis Kortu", 1)], MaxAdvanceDays: 14, CancelNoticeMinutes: 360),
                new("Padel kortu (90 dk)", 90, 30, 1600m, "4 kişilik", [("Padel Kortu", 1)], MaxAdvanceDays: 14, CancelNoticeMinutes: 360),
                new("Özel tenis dersi", 60, 60, 1500m, "Kort dahil", [("Tenis Kortu", 1), ("Antrenör", 1)],
                    MinNoticeMinutes: 180, MaxAdvanceDays: 14, CancelNoticeMinutes: 720)
            ], Theme: "kort"),

        new("dovme", "Dövme / piercing stüdyosu", "🖋️",
            "Sanatçı seçilebilir; seanslar arasında 30 dk sterilizasyon. Büyük seanslar en az 2 gün önceden.",
            "#B91C1C", 24, true,
            ["Dövme Sanatçısı", "Piercing Uzmanı"],
            [
                new("Sanatçı 1", "Dövme Sanatçısı", Hours(TuesdayToSunday, (12, 0, 21, 0)), BufferMinutes: 30, Description: "Fine line, minimal"),
                new("Sanatçı 2", "Dövme Sanatçısı", Hours(TuesdayToSunday, (12, 0, 21, 0)), BufferMinutes: 30, Description: "Old school, renkli"),
                new("Piercing uzmanı", "Piercing Uzmanı", Hours([DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday], (13, 0, 20, 0)),
                    BufferMinutes: 15)
            ],
            [
                new("Tasarım görüşmesi", 30, 30, null, "Ücretsiz; fikrinizi ve referanslarınızı getirin", [("Dövme Sanatçısı", 1)],
                    MaxAdvanceDays: 30, CancelNoticeMinutes: 120),
                new("Küçük dövme (≤ 5 cm)", 90, 30, 2500m, null, [("Dövme Sanatçısı", 1)], MinNoticeMinutes: 1440, MaxAdvanceDays: 60,
                    CancelNoticeMinutes: 1440),
                new("Büyük dövme seansı", 180, 60, 6000m, "Kapora ile kesinleşir", [("Dövme Sanatçısı", 1)], MinNoticeMinutes: 2880,
                    MaxAdvanceDays: 90, CancelNoticeMinutes: 2880),
                new("Piercing", 30, 15, 900m, "Takı fiyata dahil", [("Piercing Uzmanı", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 120)
            ], Theme: "dovme"),

        new("foto", "Fotoğraf stüdyosu", "📷",
            "Çekimlerde stüdyo + fotoğrafçı birlikte; fotoğrafçısız stüdyo kiralaması da var. Pazartesi–Cumartesi.",
            "#F59E0B", 24, true,
            ["Stüdyo", "Fotoğrafçı"],
            [
                new("Stüdyo A", "Stüdyo", Hours(MondayToSaturday, (9, 0, 21, 0)), BufferMinutes: 15, Description: "Beyaz fon, 40 m²"),
                new("Stüdyo B", "Stüdyo", Hours(MondayToSaturday, (9, 0, 21, 0)), BufferMinutes: 15, Description: "Renkli fon, gün ışığı"),
                new("Fotoğrafçı 1", "Fotoğrafçı", Hours(MondayToSaturday, (10, 0, 19, 0))),
                new("Fotoğrafçı 2", "Fotoğrafçı", Hours(Weekdays, (12, 0, 20, 0)), Description: "Ürün ve katalog")
            ],
            [
                new("Vesikalık / biyometrik", 15, 15, 350m, "Baskı dahil, 10 dk'da teslim", [("Stüdyo", 1), ("Fotoğrafçı", 1)],
                    MaxAdvanceDays: 30, CancelNoticeMinutes: 60),
                new("Portre çekimi", 60, 30, 2500m, "10 rötuşlu kare", [("Stüdyo", 1), ("Fotoğrafçı", 1)], MaxAdvanceDays: 30,
                    CancelNoticeMinutes: 720),
                new("Ürün çekimi", 120, 60, 4500m, "20 ürüne kadar", [("Stüdyo", 1), ("Fotoğrafçı", 1)], MinNoticeMinutes: 1440,
                    MaxAdvanceDays: 45, CancelNoticeMinutes: 1440),
                new("Stüdyo kiralama (2 saat)", 120, 60, 1800m, "Işık ekipmanı dahil, fotoğrafçısız", [("Stüdyo", 1)],
                    MaxAdvanceDays: 45, CancelNoticeMinutes: 1440)
            ], Theme: "foto"),

        new("oto", "Oto servis / yıkama", "🚗",
            "Yıkama hatta, bakım usta + lift birlikte. Pazartesi–Cumartesi; Pazar kapalı.",
            "#CA8A04", 3, false,
            ["Yıkama Hattı", "Usta", "Lift"],
            [
                new("Yıkama hattı 1", "Yıkama Hattı", Hours(MondayToSaturday, (8, 0, 20, 0)), BufferMinutes: 5),
                new("Yıkama hattı 2", "Yıkama Hattı", Hours(MondayToSaturday, (8, 0, 20, 0)), BufferMinutes: 5),
                new("Usta 1", "Usta", Hours(MondayToSaturday, (9, 0, 18, 0))),
                new("Usta 2", "Usta", Hours(Weekdays, (9, 0, 18, 0))),
                new("Lift 1", "Lift", Hours(MondayToSaturday, (9, 0, 18, 0))),
                new("Lift 2", "Lift", Hours(MondayToSaturday, (9, 0, 18, 0)))
            ],
            [
                new("İç-dış yıkama", 45, 15, 600m, null, [("Yıkama Hattı", 1)], CancelNoticeMinutes: 60),
                new("Detaylı temizlik", 150, 30, 2500m, "Koltuk yıkama ve cila dahil", [("Yıkama Hattı", 1)], CancelNoticeMinutes: 240),
                new("Periyodik bakım", 90, 30, 3500m, "Yağ + filtreler, parça hariç", [("Usta", 1), ("Lift", 1)],
                    MinNoticeMinutes: 120, CancelNoticeMinutes: 240),
                new("Lastik değişimi", 30, 15, 800m, "4 lastik, balans dahil", [("Usta", 1), ("Lift", 1)], CancelNoticeMinutes: 60)
            ], Theme: "oto"),

        new("egitim", "Eğitim / özel ders", "📚",
            "Birebir ve online ders öğretmenle; etüt dersliği kapasiteli (8 öğrenci). Hafta içi akşam ve Cumartesi.",
            "#2563EB", 12, true,
            ["Öğretmen", "Derslik"],
            [
                new("Öğretmen 1", "Öğretmen", Concat(Hours(Weekdays, (15, 0, 21, 0)), Hours(Saturday, (10, 0, 18, 0))), Description: "Matematik"),
                new("Öğretmen 2", "Öğretmen", Concat(Hours(Weekdays, (16, 0, 21, 0)), Hours(Saturday, (10, 0, 16, 0))), Description: "İngilizce"),
                new("Etüt dersliği", "Derslik", Concat(Hours(Weekdays, (15, 0, 21, 0)), Hours(Saturday, (10, 0, 18, 0))), Capacity: 8,
                    Description: "8 öğrenci")
            ],
            [
                new("Birebir ders", 60, 60, 1000m, null, [("Öğretmen", 1)], MinNoticeMinutes: 180, MaxAdvanceDays: 21, CancelNoticeMinutes: 720),
                new("Online ders", 45, 15, 800m, "Bağlantı e-postayla gelir", [("Öğretmen", 1)], MinNoticeMinutes: 60, MaxAdvanceDays: 21,
                    CancelNoticeMinutes: 360),
                new("Grup etüdü", 90, 90, 350m, "Sınava hazırlık, kişi başı", [("Derslik", 1)], MaxAdvanceDays: 21, CancelNoticeMinutes: 360)
            ], Theme: "egitim"),

        new("ofis", "Ortak çalışma / toplantı odası", "🏢",
            "Toplantı odaları saatlik, ortak alan masası günlük (20 masa). Hafta içi 08:00–20:00.",
            "#4F46E5", 2, true,
            ["Toplantı Odası", "Masa"],
            [
                new("Küçük oda (4 kişi)", "Toplantı Odası", Hours(Weekdays, (8, 0, 20, 0)), BufferMinutes: 10, Description: "Ekran + kamera"),
                new("Büyük oda (12 kişi)", "Toplantı Odası", Hours(Weekdays, (8, 0, 20, 0)), BufferMinutes: 10, Description: "Projeksiyon"),
                new("Ortak alan", "Masa", Hours(Weekdays, (8, 0, 20, 0)), Capacity: 20, Description: "20 masa")
            ],
            [
                new("Toplantı odası (1 saat)", 60, 30, 400m, "Çay-kahve dahil", [("Toplantı Odası", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 120),
                new("Toplantı odası (yarım gün)", 240, 60, 1300m, "4 saat", [("Toplantı Odası", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 720),
                new("Günlük masa", 600, 600, 350m, "08:00–18:00, internet ve mutfak", [("Masa", 1)], MaxAdvanceDays: 30, CancelNoticeMinutes: 720)
            ], Theme: "ofis")
    ];

    public static SectorTemplate? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : All.FirstOrDefault(t => t.Key == key.Trim().ToLowerInvariant());
}
