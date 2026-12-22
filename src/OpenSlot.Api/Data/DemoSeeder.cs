using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Api;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Data;

/// <summary>
/// Aynı motorla kurulmuş 3 farklı işletme. Sunumdaki ana mesaj:
/// "Hastane, halı saha ve spor salonu — üçü de aynı kod, sadece farklı ayar."
/// Her işletme son 8 haftanın rezervasyon geçmişi ve önümüzdeki 3 haftanın rezervasyonlarıyla gelir.
/// </summary>
public static class DemoSeeder
{
    /// <summary>
    /// Tasarım vitrini: diğer sektörlerin her biri için şablonla açılmış (rezervasyonsuz) bir örnek işletme.
    /// Örnek sitedeki temalar sayfası (samples/ornek-site/temalar.html) bunları kullanır.
    /// </summary>
    public static readonly IReadOnlyList<(string Template, string Name, string Slug)> Showcase =
    [
        ("berber", "Usta Berber", "usta-berber"),
        ("guzellik", "Lâl Güzellik Merkezi", "lal-guzellik"),
        ("dis", "Gülüş Diş Kliniği", "gulus-dis"),
        ("veteriner", "Patiler Veteriner Kliniği", "patiler-veteriner"),
        ("danisman", "Denge Psikolojik Danışmanlık", "denge-danismanlik"),
        ("diyetisyen", "Yeşil Tabak Beslenme", "yesil-tabak"),
        ("fizyoterapi", "Hareket Fizyoterapi", "hareket-fizyo"),
        ("spa", "Ada Spa & Masaj", "ada-spa"),
        ("kort", "Set Tenis Kulübü", "set-tenis"),
        ("dovme", "Mürekkep Dövme Stüdyosu", "murekkep-dovme"),
        ("foto", "Kare Fotoğraf Stüdyosu", "kare-foto"),
        ("oto", "Hızlı Oto Servis", "hizli-oto"),
        ("egitim", "Bilgi Etüt Merkezi", "bilgi-etut"),
        ("ofis", "Merkez Ortak Ofis", "merkez-ofis"),
        ("kuafor", "Bukle Kuaför", "bukle-kuafor"),
        ("hukuk", "Meridyen Hukuk Bürosu", "meridyen-hukuk"),
        ("musavir", "Denk Mali Müşavirlik", "denk-musavirlik")
    ];

    private const int PastDays = 56;
    private const int FutureDays = 21;

    /// <param name="demoUserPassword">
    /// Verilirse her demo işletmeye bir sahip ve bir personel hesabı açılır:
    /// sahip@{slug}.test ve personel@{slug}.test (ör. sahip@sehir-poliklinigi.test). Ortam değişkeni: Demo__UserPassword.
    /// </param>
    /// <param name="utcNow">Rezervasyonların hangi güne göre üretileceği (test için); verilmezse şu an.</param>
    public static async Task SeedAsync(OpenSlotDbContext db, PasswordService passwords, string? demoUserPassword, DateTime? utcNow = null)
    {
        if (await db.Tenants.AnyAsync()) return;
        var nowUtc = utcNow ?? DateTime.UtcNow;

        var weekdays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        var everyDay = Enum.GetValues<DayOfWeek>();

        static List<WorkingHour> Hours(IEnumerable<DayOfWeek> days, params (int sh, int sm, int eh, int em)[] ranges) =>
            days.SelectMany(d => ranges.Select(r => new WorkingHour
            {
                DayOfWeek = d,
                StartTime = new TimeOnly(r.sh, r.sm),
                EndTime = new TimeOnly(r.eh, r.em)
            })).ToList();

        // ================================================================ Temel yapı
        // Sıra ve içerik sabit tutulur: hizmet Id'leri (1: Genel Muayene, 2: Maç, 3: Maç + Krampon, 4: Yoga)
        // README'deki örneklerde ve yük testinde kullanılır.

        // ---------------------------------------------------------------- 1) Hastane
        // Muayene = 1 Doktor + 1 Oda. Odalar her hastadan sonra 10 dk temizlenir (tampon).
        // Doktorların öğle arası var (iki ayrı çalışma aralığı).
        var hastane = new Tenant
        {
            Name = "Şehir Polikliniği", Slug = "sehir-poliklinigi", Theme = "klinik", PrimaryColor = "#0F766E",
            ContactPhone = "0212 555 00 00", ContactEmail = "randevu@sehirpoliklinigi.test", Address = "Örnek Mah. Sağlık Cad. No: 1, İstanbul",
            ReminderHours = 24, Plan = TenantPlan.Pro
        };
        var doktor = new ResourceType { Tenant = hastane, Name = "Doktor" };
        var oda = new ResourceType { Tenant = hastane, Name = "Muayene Odası" };
        var drAyse = new Resource { Tenant = hastane, ResourceType = doktor, Name = "Dr. Ayşe Yılmaz", Description = "Dahiliye uzmanı", SortOrder = 1, WorkingHours = Hours(weekdays, (9, 0, 12, 0), (13, 0, 17, 0)) };
        var drMehmet = new Resource { Tenant = hastane, ResourceType = doktor, Name = "Dr. Mehmet Demir", Description = "Aile hekimi", SortOrder = 2, WorkingHours = Hours(weekdays, (9, 0, 12, 0), (13, 0, 17, 0)) };
        var oda101 = new Resource { Tenant = hastane, ResourceType = oda, Name = "Oda 101", BufferMinutes = 10, SortOrder = 11, WorkingHours = Hours(weekdays, (8, 0, 18, 0)) };
        var oda102 = new Resource { Tenant = hastane, ResourceType = oda, Name = "Oda 102", BufferMinutes = 10, SortOrder = 12, WorkingHours = Hours(weekdays, (8, 0, 18, 0)) };
        db.AddRange(drAyse, drMehmet, oda101, oda102);
        var muayene = new Service
        {
            Tenant = hastane, Name = "Genel Muayene", Price = 750m, Description = "Dahiliye ve genel sağlık kontrolü", DurationMinutes = 20, SlotStepMinutes = 30, // 20 dk muayene + 10 dk oda temizliği
            MinNoticeMinutes = 60, MaxAdvanceDays = 30, CancelNoticeMinutes = 120,
            Requirements = { new ServiceRequirement { ResourceType = doktor, Quantity = 1 }, new ServiceRequirement { ResourceType = oda, Quantity = 1 } }
        };
        db.Add(muayene);

        // ---------------------------------------------------------------- 2) Halı saha
        // 2 saha. "Maç + Krampon" paketi = 1 saha + 10 çift krampon (stokta 30 çift).
        var halisaha = new Tenant
        {
            Name = "Yıldız Halı Saha", Slug = "yildiz-halisaha", Theme = "halisaha", PrimaryColor = "#15803D",
            ContactPhone = "0216 444 12 34", ContactEmail = "rezervasyon@yildizhalisaha.test", Address = "Yıldız Mah. Spor Sok. No: 7, Kadıköy / İstanbul",
            ReminderHours = 3, Plan = TenantPlan.Pro
        };
        var saha = new ResourceType { Tenant = halisaha, Name = "Saha" };
        var krampon = new ResourceType { Tenant = halisaha, Name = "Krampon (çift)" };
        var sahaA = new Resource { Tenant = halisaha, ResourceType = saha, Name = "Saha A", Description = "Açık saha, 7+7", SortOrder = 1, WorkingHours = Hours(everyDay, (10, 0, 23, 0)) };
        var sahaB = new Resource { Tenant = halisaha, ResourceType = saha, Name = "Saha B", Description = "Kapalı saha, 7+7", SortOrder = 2, WorkingHours = Hours(everyDay, (10, 0, 23, 0)) };
        var kramponStok = new Resource { Tenant = halisaha, ResourceType = krampon, Name = "Krampon Stoğu", Description = "36–45 numara", Capacity = 30, WorkingHours = Hours(everyDay, (10, 0, 23, 0)) };
        db.AddRange(sahaA, sahaB, kramponStok);
        var mac = new Service
        {
            Tenant = halisaha, Name = "Maç (60 dk)", Price = 1800m, Description = "Top ve yelek dahil", DurationMinutes = 60, SlotStepMinutes = 60,
            CancelNoticeMinutes = 360,
            Requirements = { new ServiceRequirement { ResourceType = saha } }
        };
        var macKrampon = new Service
        {
            Tenant = halisaha, Name = "Maç + 10 Çift Krampon", Price = 2100m, Description = "Krampon numaraları sahada seçilir", DurationMinutes = 60, SlotStepMinutes = 60,
            CancelNoticeMinutes = 360,
            Requirements = { new ServiceRequirement { ResourceType = saha }, new ServiceRequirement { ResourceType = krampon, Quantity = 10 } }
        };
        db.AddRange(mac, macKrampon);

        // ---------------------------------------------------------------- 3) Spor salonu
        // Grup dersi: salon kapasitesi 20 kişi, her üye 1 yer kaplar.
        var salon = new Tenant
        {
            Name = "FitLife Spor Salonu", Slug = "fitlife", Theme = "spor", PrimaryColor = "#84CC16",
            ContactPhone = "0232 333 45 67", ContactEmail = "merhaba@fitlife.test", Address = "Alsancak Mah. Kordon Cad. No: 21, İzmir",
            ReminderHours = 12, Plan = TenantPlan.Pro
        };
        var studyo = new ResourceType { Tenant = salon, Name = "Stüdyo" };
        var yogaStudyo = new Resource { Tenant = salon, ResourceType = studyo, Name = "Yoga Stüdyosu", Description = "20 kişilik, mat salonda", Capacity = 20, WorkingHours = Hours(everyDay, (7, 0, 22, 0)) };
        db.Add(yogaStudyo);
        var yoga = new Service
        {
            Tenant = salon, Name = "Yoga Dersi", Price = 300m, Description = "Tüm seviyeler, mat salonda", DurationMinutes = 60, SlotStepMinutes = 60,
            CancelNoticeMinutes = 180,
            Requirements = { new ServiceRequirement { ResourceType = studyo, Quantity = 1 } }
        };
        db.Add(yoga);

        await db.SaveChangesAsync();

        // ================================================================ Ek kaynak ve hizmetler

        // Poliklinik: üçüncü doktor (haftada 3 gün), üçüncü oda, iki hizmet daha.
        var drZeynep = new Resource
        {
            Tenant = hastane, ResourceType = doktor, Name = "Dr. Zeynep Kaya", Description = "İç hastalıkları uzmanı · Pzt, Çar, Cum", SortOrder = 3,
            WorkingHours = Hours([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], (10, 0, 12, 30), (13, 30, 16, 30))
        };
        var oda103 = new Resource { Tenant = hastane, ResourceType = oda, Name = "Oda 103", BufferMinutes = 10, SortOrder = 13, WorkingHours = Hours(weekdays, (8, 0, 18, 0)) };
        db.AddRange(drZeynep, oda103);
        var kontrol = new Service
        {
            Tenant = hastane, Name = "Kontrol Muayenesi", Price = 450m, Description = "Tahlil sonucu ve tedavi takibi", DurationMinutes = 15, SlotStepMinutes = 30,
            MinNoticeMinutes = 60, MaxAdvanceDays = 30, CancelNoticeMinutes = 120,
            Requirements = { new ServiceRequirement { ResourceType = doktor }, new ServiceRequirement { ResourceType = oda } }
        };
        var checkup = new Service
        {
            Tenant = hastane, Name = "Check-up Görüşmesi", Price = 1500m, Description = "Kapsamlı sağlık taraması öncesi değerlendirme", DurationMinutes = 40, SlotStepMinutes = 30,
            MinNoticeMinutes = 24 * 60, MaxAdvanceDays = 30, CancelNoticeMinutes = 24 * 60,
            Requirements = { new ServiceRequirement { ResourceType = doktor }, new ServiceRequirement { ResourceType = oda } }
        };
        db.AddRange(kontrol, checkup);

        // Halı saha: 90 dakikalık maç.
        var mac90 = new Service
        {
            Tenant = halisaha, Name = "Maç (90 dk)", Price = 2600m, Description = "Uzun maç, top ve yelek dahil", DurationMinutes = 90, SlotStepMinutes = 30,
            CancelNoticeMinutes = 360,
            Requirements = { new ServiceRequirement { ResourceType = saha } }
        };
        db.Add(mac90);

        // Spor salonu: pilates salonu ve eğitmenler (kişisel antrenmanda eğitmen seçilebilir).
        var pilatesTuru = new ResourceType { Tenant = salon, Name = "Pilates Salonu" };
        var egitmen = new ResourceType { Tenant = salon, Name = "Eğitmen" };
        var pilatesSalonu = new Resource { Tenant = salon, ResourceType = pilatesTuru, Name = "Pilates Stüdyosu", Description = "12 reformer", Capacity = 12, WorkingHours = Hours(everyDay, (7, 0, 22, 0)) };
        var elif = new Resource { Tenant = salon, ResourceType = egitmen, Name = "Elif Şahin", Description = "Fonksiyonel antrenman", SortOrder = 1, WorkingHours = Hours(weekdays, (8, 0, 13, 0), (16, 0, 21, 0)) };
        var burak = new Resource { Tenant = salon, ResourceType = egitmen, Name = "Burak Aydın", Description = "Kuvvet ve kondisyon", SortOrder = 2, WorkingHours = Hours([DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday], (10, 0, 21, 0)) };
        var selin = new Resource { Tenant = salon, ResourceType = egitmen, Name = "Selin Koç", Description = "Kilo yönetimi, başlangıç seviyesi", SortOrder = 3, WorkingHours = Hours([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Saturday, DayOfWeek.Sunday], (9, 0, 18, 0)) };
        db.AddRange(pilatesSalonu, elif, burak, selin);
        var pilates = new Service
        {
            Tenant = salon, Name = "Reformer Pilates", Price = 450m, Description = "Küçük grup, 12 kişi", DurationMinutes = 50, SlotStepMinutes = 60,
            CancelNoticeMinutes = 180,
            Requirements = { new ServiceRequirement { ResourceType = pilatesTuru } }
        };
        var pt = new Service
        {
            Tenant = salon, Name = "Kişisel Antrenman", Price = 900m, Description = "Birebir, eğitmen seçebilirsiniz", DurationMinutes = 60, SlotStepMinutes = 60,
            MinNoticeMinutes = 120, CancelNoticeMinutes = 12 * 60,
            Requirements = { new ServiceRequirement { ResourceType = egitmen } }
        };
        db.AddRange(pilates, pt);

        // ---------------------------------------------------------------- Kapalı dönemler (K11)
        var today = TenantLocalToday(nowUtc, hastane.TimeZone);
        var newYear = new DateTime(today.Month == 1 && today.Day == 1 ? today.Year : today.Year + 1, 1, 1);
        var timeOffs = new List<TimeOff>
        {
            new() { TenantId = hastane.Id, Resource = drMehmet, Start = NextWeekday(today.AddDays(7)), End = NextWeekday(today.AddDays(7)).AddDays(3), Reason = "Yıllık izin" },
            new() { TenantId = hastane.Id, Resource = drAyse, Start = NextWeekday(today.AddDays(-20)).AddHours(13), End = NextWeekday(today.AddDays(-20)).AddHours(17), Reason = "Kongre" },
            new() { TenantId = hastane.Id, Start = newYear.AddDays(-1).AddHours(13), End = newYear.AddDays(1), Reason = "Yılbaşı" },
            new() { TenantId = halisaha.Id, Resource = sahaB, Start = today.AddDays(5).AddHours(10), End = today.AddDays(5).AddHours(14), Reason = "Çim bakımı" },
            new() { TenantId = salon.Id, Resource = pilatesSalonu, Start = today.AddDays(-12).AddHours(7), End = today.AddDays(-12).AddHours(12), Reason = "Reformer bakımı" },
            new() { TenantId = salon.Id, Resource = burak, Start = today.AddDays(10), End = today.AddDays(13), Reason = "Eğitim semineri" },
        };
        db.AddRange(timeOffs);
        await db.SaveChangesAsync();

        // ================================================================ Rezervasyonlar
        SeedClinic(db, hastane, [drAyse, drMehmet, drZeynep, oda101, oda102, oda103], timeOffs, nowUtc, muayene, kontrol, checkup);
        SeedPitch(db, halisaha, [sahaA, sahaB, kramponStok], timeOffs, nowUtc, mac, macKrampon, mac90);
        SeedGym(db, salon, [yogaStudyo, pilatesSalonu, elif, burak, selin], timeOffs, nowUtc, yoga, pilates, pt);
        await db.SaveChangesAsync();

        // ================================================================ Tasarım vitrini (rezervasyonsuz)
        var showcase = Showcase.Select(x =>
        {
            var tenant = new Tenant { Name = x.Name, Slug = x.Slug, Plan = TenantPlan.Pro };
            (Templates.SectorTemplates.Find(x.Template) ?? throw new InvalidOperationException(x.Template)).ApplyTo(tenant);
            return tenant;
        }).ToList();
        db.Tenants.AddRange(showcase);
        await db.SaveChangesAsync();

        // ================================================================ Panel kullanıcıları
        if (string.IsNullOrEmpty(demoUserPassword)) return;
        if (Validation.ValidatePassword(demoUserPassword) is { } error)
            throw new InvalidOperationException($"Demo:UserPassword geçersiz: {error}");

        foreach (var tenant in new[] { hastane, halisaha, salon }.Concat(showcase))
        {
            foreach (var (prefix, name, role) in new[] { ("sahip", "İşletme Sahibi", UserRole.Owner), ("personel", "Personel", UserRole.Staff) })
            {
                var user = new User { TenantId = tenant.Id, Email = $"{prefix}@{tenant.Slug}.test", Name = $"{tenant.Name} {name}", Role = role, OnboardedAt = DateTime.UtcNow };
                user.PasswordHash = passwords.Hash(user, demoUserPassword);
                db.Users.Add(user);
            }
        }
        await db.SaveChangesAsync();
    }

    // ---------------------------------------------------------------- İşletme bazlı rezervasyon desenleri

    /// <summary>Poliklinik: hafta içi 09:00–16:30 arası yarım saatlik dilimler; sabahlar daha yoğun.</summary>
    private static void SeedClinic(OpenSlotDbContext db, Tenant t, List<Resource> res, List<TimeOff> offs, DateTime nowUtc,
        Service muayene, Service kontrol, Service checkup)
    {
        var g = new DemoBookingGenerator(t, res, offs.Where(o => o.TenantId == t.Id), nowUtc, seed: 101, customerCount: 220,
            ["İlk muayene", "Tahlil sonuçlarını getireceğim", "Kontrol için", "Reçete yenileme", "Sabah aç karnına geleceğim", "Rapor için"]);
        var doctors = res.Count(r => r.ResourceType!.Name == "Doktor");

        for (var day = g.Today.AddDays(-PastDays); day <= g.Today.AddDays(FutureDays); day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            for (var start = day.AddHours(9); start < day.AddHours(17); start = start.AddMinutes(30))
            {
                var peak = start.Hour is >= 9 and < 12 ? 0.8 : 0.6;
                for (var i = 0; i < doctors; i++)
                {
                    if (g.Next() >= g.Fill(day, peak)) continue;
                    var service = g.Weighted((muayene, 6.0), (kontrol, 3.0), (checkup, 1.0));
                    g.TryBook(service, start);
                }
            }
        }
        db.AddRange(g.Bookings);
        db.AddRange(g.Consents);
    }

    /// <summary>Halı saha: hafta içi akşamları neredeyse dolu, hafta sonu gün boyu; sabit takımlar tekrar tekrar gelir.</summary>
    private static void SeedPitch(OpenSlotDbContext db, Tenant t, List<Resource> res, List<TimeOff> offs, DateTime nowUtc,
        Service mac, Service macKrampon, Service mac90)
    {
        var g = new DemoBookingGenerator(t, res, offs.Where(o => o.TenantId == t.Id), nowUtc, seed: 202, customerCount: 70,
            ["Doğum günü maçı", "Şirket maçı", "Yelek rengi kırmızı olsun", "Hakem istiyoruz", "Fotoğraf çekimi olacak"]);
        var fields = res.Where(r => r.ResourceType!.Name == "Saha").ToList();

        for (var day = g.Today.AddDays(-PastDays); day <= g.Today.AddDays(FutureDays); day = day.AddDays(1))
        {
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            for (var hour = 10; hour <= 22; hour++)
            {
                var p = hour >= 19 ? 0.92 : hour >= 17 ? 0.7 : weekend ? 0.65 : 0.2;
                foreach (var field in fields)
                {
                    if (g.Next() >= g.Fill(day, p)) continue;
                    var service = hour <= 21 ? g.Weighted((mac, 6.5), (macKrampon, 2.0), (mac90, 1.5)) : g.Weighted((mac, 7.5), (macKrampon, 2.5));
                    g.TryBook(service, day.AddHours(hour), field);
                }
            }
        }
        db.AddRange(g.Bookings);
        db.AddRange(g.Consents);
    }

    /// <summary>Spor salonu: sabit saatli grup dersleri (yoga, pilates) ve eğitmenle birebir antrenman.</summary>
    private static void SeedGym(OpenSlotDbContext db, Tenant t, List<Resource> res, List<TimeOff> offs, DateTime nowUtc,
        Service yoga, Service pilates, Service pt)
    {
        var g = new DemoBookingGenerator(t, res, offs.Where(o => o.TenantId == t.Id), nowUtc, seed: 303, customerCount: 140,
            ["İlk dersim", "Bel fıtığım var", "Mat getireceğim", "Arkadaşımla geleceğim", "Diz sakatlığı sonrası"]);
        var trainers = res.Where(r => r.ResourceType!.Name == "Eğitmen").ToList();

        for (var day = g.Today.AddDays(-PastDays); day <= g.Today.AddDays(FutureDays); day = day.AddDays(1))
        {
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            int[] yogaHours = weekend ? [10, 12] : [8, 19, 20];
            int[] pilatesHours = weekend ? [11] : [9, 18, 21];

            foreach (var h in yogaHours)
                Fill(g, yoga, day.AddHours(h), capacity: 20, popularity: h >= 19 ? 0.9 : 0.6);
            foreach (var h in pilatesHours)
                Fill(g, pilates, day.AddHours(h), capacity: 12, popularity: h >= 18 ? 0.95 : 0.65);

            foreach (var trainer in trainers)
                for (var h = 8; h <= 20; h++)
                    if (g.Next() < g.Fill(day, 0.3)) g.TryBook(pt, day.AddHours(h), trainer);
        }
        db.AddRange(g.Bookings);
        db.AddRange(g.Consents);

        static void Fill(DemoBookingGenerator g, Service s, DateTime start, int capacity, double popularity)
        {
            var count = (int)Math.Round(capacity * g.Fill(start.Date, popularity) * (0.75 + g.Next() * 0.35));
            for (var i = 0; i < count; i++) g.TryBook(s, start);
        }
    }

    // ---------------------------------------------------------------- Vitrin işletmeleri

    private static readonly string[] ShowcaseNotes =
        ["İlk kez geliyorum", "Biraz geç kalabilirim", "Arkadaşımla geleceğim", "Önceki randevunun devamı", "Mümkünse aynı kişi olsun", "Fatura istiyorum"];

    private static readonly string[] ReviewComments =
        ["Çok memnun kaldım, teşekkürler.", "Zamanında başladı, hiç beklemedim.", "Güler yüzlü ve ilgili bir ekip.", "Fiyat / hizmet dengesi iyi.",
         "Online randevu çok pratik.", "Tekrar geleceğim.", "Biraz beklettiler ama sonuç güzel.", "Temiz ve düzenli bir yer."];

    /// <summary>
    /// Tasarım vitrinindeki işletmelere (şablonla açılmış, rezervasyonsuz) sektöre bakmadan genel bir desenle
    /// geçmiş ve ileri tarihli rezervasyon, müşteri ve değerlendirme üretir. Sonuçlanmış rezervasyonu olan işletme atlanır,
    /// yani her açılışta güvenle çağrılabilir. Var olan ileri tarihli rezervasyonlar kapasite hesabına katılır.
    /// </summary>
    public static async Task FillShowcaseAsync(OpenSlotDbContext db, DateTime? utcNow = null)
    {
        var nowUtc = utcNow ?? DateTime.UtcNow;
        var slugs = Showcase.Select(x => x.Slug).ToList();
        var tenants = await db.Tenants.Where(t => slugs.Contains(t.Slug)).OrderBy(t => t.Id).ToListAsync();

        foreach (var t in tenants)
        {
            if (await db.Bookings.AnyAsync(b => b.TenantId == t.Id && (b.Status == BookingStatus.Completed || b.Status == BookingStatus.NoShow)))
                continue;

            var resources = await db.Resources.Include(r => r.ResourceType).Include(r => r.WorkingHours)
                .Where(r => r.TenantId == t.Id).ToListAsync();
            var services = await db.Services.Include(s => s.Requirements).ThenInclude(q => q.ResourceType)
                .Where(s => s.TenantId == t.Id && s.IsActive && s.Requirements.Count > 0).ToListAsync();
            var offs = await db.TimeOffs.Where(o => o.TenantId == t.Id).ToListAsync();
            if (resources.Count == 0 || services.Count == 0) continue;

            var g = new DemoBookingGenerator(t, resources, offs, nowUtc, seed: 400 + slugs.IndexOf(t.Slug), customerCount: 110, ShowcaseNotes);

            var existing = await db.Bookings.Include(b => b.Resources)
                .Where(b => b.TenantId == t.Id && b.Status != BookingStatus.Cancelled).ToListAsync();
            foreach (var b in existing)
                foreach (var br in b.Resources)
                    if (resources.FirstOrDefault(r => r.Id == br.ResourceId) is { } r) g.Occupy(r, b.Start, b.End, br.Quantity);

            // Hizmetler ilk gereksinimlerinin türüne göre gruplanır; o türdeki her kaynak kendi gününü doldurur.
            var byType = services.GroupBy(s => s.Requirements.OrderBy(q => q.Id).First().ResourceTypeId)
                .ToDictionary(x => x.Key, x => x.ToList());

            for (var day = g.Today.AddDays(-PastDays); day <= g.Today.AddDays(FutureDays); day = day.AddDays(1))
            {
                foreach (var r in resources.Where(r => r.IsActive && byType.ContainsKey(r.ResourceTypeId)))
                {
                    foreach (var wh in r.WorkingHours.Where(w => w.DayOfWeek == day.DayOfWeek).OrderBy(w => w.StartTime))
                    {
                        var cursor = day + wh.StartTime.ToTimeSpan();
                        var close = day + wh.EndTime.ToTimeSpan();
                        while (cursor < close)
                        {
                            var service = g.Pick(byType[r.ResourceTypeId]);
                            var peak = cursor.Hour is >= 17 and < 21 ? 0.78 : cursor.Hour is >= 12 and < 14 ? 0.45 : 0.6;
                            if (g.Next() < g.Fill(day, peak))
                            {
                                var tries = r.Capacity > 1 ? Math.Max(1, (int)Math.Round(r.Capacity * g.Fill(day, 0.7) * (0.5 + g.Next() * 0.5))) : 1;
                                var booked = false;
                                for (var i = 0; i < tries; i++) booked |= g.TryBook(service, cursor, r);
                                if (booked)
                                {
                                    var next = cursor.AddMinutes(service.DurationMinutes + r.BufferMinutes);
                                    cursor = next.AddMinutes((15 - next.Minute % 15) % 15);
                                    continue;
                                }
                            }
                            cursor = cursor.AddMinutes(30);
                        }
                    }
                }
            }

            // Son altı haftada gerçekleşen randevuların bir kısmına değerlendirme.
            var reviews = g.Bookings
                .Where(b => b.Status == BookingStatus.Completed && b.Start >= g.Today.AddDays(-42) && g.Next() < 0.06)
                .Select(b => new Review
                {
                    TenantId = t.Id, Booking = b,
                    Rating = g.Weighted((5, 6.0), (4, 3.0), (3, 0.8), (2, 0.25), (1, 0.1)),
                    Comment = g.Next() < 0.6 ? g.Pick(ReviewComments) : null,
                    CreatedAt = Min(b.End.AddHours(g.Next(2, 48)), nowUtc)
                }).ToList();

            db.AddRange(g.Bookings);
            db.AddRange(g.Consents);
            db.AddRange(reviews);
            await db.SaveChangesAsync();
        }
    }

    // ---------------------------------------------------------------- tarih yardımcıları

    private static DateTime TenantLocalToday(DateTime utcNow, string tz) =>
        Engine.TenantTime.LocalNow(new DateTimeOffset(utcNow, TimeSpan.Zero), tz).Date;

    private static DateTime Min(DateTime a, DateTime b) => DateTime.SpecifyKind(a < b ? a : b, DateTimeKind.Utc);

    private static DateTime NextWeekday(DateTime d)
    {
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(1);
        return d;
    }
}
