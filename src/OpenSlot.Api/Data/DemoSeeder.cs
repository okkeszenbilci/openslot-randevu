using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Api;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Data;

/// <summary>
/// Aynı motorla kurulmuş 3 farklı işletme. Sunumdaki ana mesaj:
/// "Hastane, halı saha ve spor salonu — üçü de aynı kod, sadece farklı ayar."
/// </summary>
public static class DemoSeeder
{
    /// <param name="demoUserPassword">
    /// Verilirse her demo işletmeye bir sahip ve bir personel hesabı açılır:
    /// sahip@{slug}.test ve personel@{slug}.test (ör. sahip@sehir-poliklinigi.test). Ortam değişkeni: Demo__UserPassword.
    /// </param>
    public static async Task SeedAsync(OpenSlotDbContext db, PasswordService passwords, string? demoUserPassword)
    {
        if (await db.Tenants.AnyAsync()) return;

        var weekdays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        var everyDay = Enum.GetValues<DayOfWeek>();

        static List<WorkingHour> Hours(IEnumerable<DayOfWeek> days, params (int sh, int sm, int eh, int em)[] ranges) =>
            days.SelectMany(d => ranges.Select(r => new WorkingHour
            {
                DayOfWeek = d,
                StartTime = new TimeOnly(r.sh, r.sm),
                EndTime = new TimeOnly(r.eh, r.em)
            })).ToList();

        // ---------------------------------------------------------------- 1) Hastane
        // Muayene = 1 Doktor + 1 Oda. Odalar her hastadan sonra 10 dk temizlenir (tampon).
        // Doktorların öğle arası var (iki ayrı çalışma aralığı).
        var hastane = new Tenant { Name = "Şehir Polikliniği", Slug = "sehir-poliklinigi", PrimaryColor = "#0F766E", ContactPhone = "0212 555 00 00", Address = "Örnek Mah. Sağlık Cad. No: 1, İstanbul" };
        var doktor = new ResourceType { Tenant = hastane, Name = "Doktor" };
        var oda = new ResourceType { Tenant = hastane, Name = "Muayene Odası" };
        db.AddRange(
            new Resource { Tenant = hastane, ResourceType = doktor, Name = "Dr. Ayşe Yılmaz", Description = "Dahiliye uzmanı", WorkingHours = Hours(weekdays, (9, 0, 12, 0), (13, 0, 17, 0)) },
            new Resource { Tenant = hastane, ResourceType = doktor, Name = "Dr. Mehmet Demir", Description = "Aile hekimi", WorkingHours = Hours(weekdays, (9, 0, 12, 0), (13, 0, 17, 0)) },
            new Resource { Tenant = hastane, ResourceType = oda, Name = "Oda 101", BufferMinutes = 10, WorkingHours = Hours(weekdays, (8, 0, 18, 0)) },
            new Resource { Tenant = hastane, ResourceType = oda, Name = "Oda 102", BufferMinutes = 10, WorkingHours = Hours(weekdays, (8, 0, 18, 0)) });
        db.Add(new Service
        {
            Tenant = hastane, Name = "Genel Muayene", Price = 750m, Description = "Dahiliye ve genel sağlık kontrolü", DurationMinutes = 20, SlotStepMinutes = 30, // 20 dk muayene + 10 dk oda temizliği
            Requirements = { new ServiceRequirement { ResourceType = doktor, Quantity = 1 }, new ServiceRequirement { ResourceType = oda, Quantity = 1 } }
        });

        // ---------------------------------------------------------------- 2) Halı saha
        // 2 saha. "Maç + Krampon" paketi = 1 saha + 10 çift krampon (stokta 30 çift).
        var halisaha = new Tenant { Name = "Yıldız Halı Saha", Slug = "yildiz-halisaha", PrimaryColor = "#15803D" };
        var saha = new ResourceType { Tenant = halisaha, Name = "Saha" };
        var krampon = new ResourceType { Tenant = halisaha, Name = "Krampon (çift)" };
        db.AddRange(
            new Resource { Tenant = halisaha, ResourceType = saha, Name = "Saha A", WorkingHours = Hours(everyDay, (10, 0, 23, 0)) },
            new Resource { Tenant = halisaha, ResourceType = saha, Name = "Saha B", WorkingHours = Hours(everyDay, (10, 0, 23, 0)) },
            new Resource { Tenant = halisaha, ResourceType = krampon, Name = "Krampon Stoğu", Capacity = 30, WorkingHours = Hours(everyDay, (10, 0, 23, 0)) });
        db.AddRange(
            new Service
            {
                Tenant = halisaha, Name = "Maç (60 dk)", Price = 1800m, DurationMinutes = 60, SlotStepMinutes = 60,
                Requirements = { new ServiceRequirement { ResourceType = saha } }
            },
            new Service
            {
                Tenant = halisaha, Name = "Maç + 10 Çift Krampon", Price = 2100m, DurationMinutes = 60, SlotStepMinutes = 60,
                Requirements = { new ServiceRequirement { ResourceType = saha }, new ServiceRequirement { ResourceType = krampon, Quantity = 10 } }
            });

        // ---------------------------------------------------------------- 3) Spor salonu
        // Grup dersi: salon kapasitesi 20 kişi, her üye 1 yer kaplar.
        var salon = new Tenant { Name = "FitLife Spor Salonu", Slug = "fitlife", PrimaryColor = "#7C3AED" };
        var studyo = new ResourceType { Tenant = salon, Name = "Stüdyo" };
        db.AddRange(
            new Resource { Tenant = salon, ResourceType = studyo, Name = "Yoga Stüdyosu", Capacity = 20, WorkingHours = Hours(everyDay, (7, 0, 22, 0)) });
        db.Add(new Service
        {
            Tenant = salon, Name = "Yoga Dersi", Price = 300m, Description = "Tüm seviyeler, mat salonda", DurationMinutes = 60, SlotStepMinutes = 60,
            Requirements = { new ServiceRequirement { ResourceType = studyo, Quantity = 1 } }
        });

        await db.SaveChangesAsync();

        if (string.IsNullOrEmpty(demoUserPassword)) return;
        if (Validation.ValidatePassword(demoUserPassword) is { } error)
            throw new InvalidOperationException($"Demo:UserPassword geçersiz: {error}");

        foreach (var tenant in new[] { hastane, halisaha, salon })
        {
            foreach (var (prefix, name, role) in new[] { ("sahip", "İşletme Sahibi", UserRole.Owner), ("personel", "Personel", UserRole.Staff) })
            {
                var user = new User { TenantId = tenant.Id, Email = $"{prefix}@{tenant.Slug}.test", Name = $"{tenant.Name} {name}", Role = role };
                user.PasswordHash = passwords.Hash(user, demoUserPassword);
                db.Users.Add(user);
            }
        }
        await db.SaveChangesAsync();
    }
}
