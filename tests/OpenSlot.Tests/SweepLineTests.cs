using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;

namespace OpenSlot.Tests;

/// <summary>
/// Kapasiteli kaynaklarda sweep line (zaman çizgisi tarama): aralıktaki en yüksek eşzamanlı kullanım.
/// Eski temkinli hesap aralığa değen her rezervasyonu topluyor ve gereksiz reddediyordu.
/// </summary>
public class SweepLineTests
{
    private static readonly DateTime Monday = new(2026, 12, 7);
    private static DateTime At(int h, int m = 0) => Monday.AddHours(h).AddMinutes(m);

    private static Resource Salon(int capacity = 20, int buffer = 0) => new()
    {
        Id = 1, ResourceTypeId = 10, Name = "Salon", Capacity = capacity, BufferMinutes = buffer,
        WorkingHours = { new WorkingHour { DayOfWeek = DayOfWeek.Monday, StartTime = new(7, 0), EndTime = new(22, 0) } }
    };

    private static Service Svc(int duration, int qty = 1) => new()
    {
        Id = 1, DurationMinutes = duration,
        Requirements = [new ServiceRequirement { Id = 1, ResourceTypeId = 10, Quantity = qty }]
    };

    private static BookingEngine.EngineContext Ctx(Resource r, params (DateTime s, DateTime e, int q)[] usage) => new()
    {
        Resources = new() { [r.Id] = r },
        Usage = usage.ToLookup(_ => r.Id, u => (u.s, u.e, u.q))
    };

    [Fact]
    public void Ardisik_ama_kesismeyen_rezervasyonlar_toplanmaz()
    {
        // 09–10'da 15 kişi, 10–11'de 15 kişi. 09:30–10:30 penceresinde aynı anda en çok 15 kişi var.
        var ctx = Ctx(Salon(20), (At(9), At(10), 15), (At(10), At(11), 15));
        Assert.Equal(15, BookingEngine.UsedCapacity(ctx, Salon(20), At(9, 30), At(10, 30)));
        // 5 kişilik grup sığar (eski hesap 30 + 5 > 20 diye reddederdi), 6 kişilik sığmaz.
        Assert.NotNull(BookingEngine.TryAssign(Svc(60, 5), At(9, 30), At(10, 30), ctx));
        Assert.Null(BookingEngine.TryAssign(Svc(60, 6), At(9, 30), At(10, 30), ctx));
    }

    [Fact]
    public void Kesisen_rezervasyonlar_toplanir()
    {
        var ctx = Ctx(Salon(20), (At(9), At(11), 10), (At(10), At(12), 8));
        Assert.Equal(18, BookingEngine.UsedCapacity(ctx, Salon(20), At(10, 30), At(11, 30))); // 10:30–11:00 ikisi birden
        Assert.Equal(10, BookingEngine.UsedCapacity(ctx, Salon(20), At(9), At(10)));
    }

    [Fact]
    public void Biten_ve_baslayan_ayni_anda_cakismaz()
    {
        // K1: [başlangıç, bitiş) — 10:00'da biten ile 10:00'da başlayan aynı anda sayılmaz.
        var events = new[] { (At(9), At(10), 12), (At(10), At(11), 12) };
        Assert.Equal(12, BookingEngine.PeakUsage(events, At(9), At(11)));
    }

    [Fact]
    public void Tampon_sure_kullanimi_uzatir()
    {
        // 10 dk tampon: 09–10 rezervasyonu 10:10'a kadar sayılır; 10:00'da başlayanla çakışır.
        var r = Salon(capacity: 2, buffer: 10);
        var ctx = Ctx(r, (At(9), At(10), 1), (At(10, 5), At(11), 1));
        Assert.Equal(2, BookingEngine.UsedCapacity(ctx, r, At(10), At(10, 30)));
        Assert.Null(BookingEngine.TryAssign(Svc(30), At(10), At(10, 30), ctx));
        // 10:15'te ilki (10:10'da) bitmiş olur.
        Assert.Equal(1, BookingEngine.UsedCapacity(ctx, r, At(10, 15), At(10, 30)));
    }

    [Fact]
    public void Pencere_disindaki_rezervasyon_sayilmaz()
    {
        var events = new[] { (At(8), At(9), 5), (At(12), At(13), 7) };
        Assert.Equal(0, BookingEngine.PeakUsage(events, At(9), At(12)));
    }

    [Fact]
    public void Tepe_noktasi_ortada_olabilir()
    {
        // Pencere 09–12; 09–10: 3, 09:30–11: 4, 10:30–12: 5 → 10:30–11:00 arası 4 + 5 = 9.
        var events = new[] { (At(9), At(10), 3), (At(9, 30), At(11), 4), (At(10, 30), At(12), 5) };
        Assert.Equal(9, BookingEngine.PeakUsage(events, At(9), At(12)));
    }

    [Fact]
    public void Tekli_kaynakta_sonuc_degismez()
    {
        // Kapasite 1: aralığa değen herhangi bir rezervasyon kaynağı doldurur.
        var r = Salon(capacity: 1);
        var ctx = Ctx(r, (At(9, 45), At(10, 15), 1));
        Assert.Null(BookingEngine.TryAssign(Svc(60), At(9), At(10), ctx));
        Assert.NotNull(BookingEngine.TryAssign(Svc(60), At(10, 15), At(11, 15), ctx));
    }

    [Fact]
    public void Rastgele_senaryoda_dakika_dakika_sayimla_ayni_sonuc()
    {
        // Doğrulama: sweep line sonucu, pencereyi dakika dakika tarayan basit sayımla aynı olmalı.
        var rnd = new Random(42);
        for (var trial = 0; trial < 200; trial++)
        {
            var events = Enumerable.Range(0, rnd.Next(1, 12)).Select(_ =>
            {
                var s = At(8).AddMinutes(rnd.Next(0, 600));
                return (s, s.AddMinutes(rnd.Next(5, 180)), rnd.Next(1, 6));
            }).ToList();
            var from = At(8).AddMinutes(rnd.Next(0, 500));
            var to = from.AddMinutes(rnd.Next(5, 240));

            var brute = 0;
            for (var t = from; t < to; t = t.AddMinutes(1))
                brute = Math.Max(brute, events.Where(e => e.s <= t && t < e.Item2).Sum(e => e.Item3));
            Assert.Equal(brute, BookingEngine.PeakUsage(events, from, to));
        }
    }
}
