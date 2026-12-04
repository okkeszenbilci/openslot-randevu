using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;

namespace OpenSlot.Tests;

/// <summary>
/// Motorun kural fonksiyonu (TryAssign) veritabanına gitmediği için doğrudan test edilebilir.
/// </summary>
public class BookingRulesTests
{
    // 2026-12-07 bir Pazartesi
    private static readonly DateTime Monday = new(2026, 12, 7);

    private static Resource Res(int id, int typeId, int capacity = 1, int buffer = 0, int from = 9, int to = 17) => new()
    {
        Id = id,
        ResourceTypeId = typeId,
        Name = $"R{id}",
        Capacity = capacity,
        BufferMinutes = buffer,
        WorkingHours = { new WorkingHour { DayOfWeek = DayOfWeek.Monday, StartTime = new(from, 0), EndTime = new(to, 0) } }
    };

    private static Service Svc(int duration, params (int typeId, int qty)[] reqs) => new()
    {
        Id = 1,
        DurationMinutes = duration,
        Requirements = reqs.Select((r, i) => new ServiceRequirement { Id = i + 1, ResourceTypeId = r.typeId, Quantity = r.qty }).ToList()
    };

    private static BookingEngine.EngineContext Ctx(IEnumerable<Resource> resources,
        params (int resourceId, DateTime start, DateTime end, int qty)[] usage) => new()
    {
        Resources = resources.ToDictionary(r => r.Id),
        Usage = usage.ToLookup(u => u.resourceId, u => (u.start, u.end, u.qty))
    };

    private static DateTime At(int h, int m = 0) => Monday.AddHours(h).AddMinutes(m);

    [Fact]
    public void Bos_kaynak_atanir()
    {
        var ctx = Ctx(new[] { Res(1, typeId: 10) });
        var result = BookingEngine.TryAssign(Svc(60, (10, 1)), At(10), At(11), ctx);
        Assert.NotNull(result);
        Assert.Equal(1, result![0].ResourceId);
    }

    [Fact]
    public void Dolu_kaynak_varsa_ikinci_kaynak_secilir()
    {
        var ctx = Ctx(new[] { Res(1, 10), Res(2, 10) }, (1, At(10), At(11), 1));
        var result = BookingEngine.TryAssign(Svc(60, (10, 1)), At(10), At(11), ctx);
        Assert.Equal(2, result![0].ResourceId);
    }

    [Fact]
    public void Tum_kaynaklar_doluysa_null()
    {
        var ctx = Ctx(new[] { Res(1, 10) }, (1, At(10, 30), At(11, 30), 1));
        Assert.Null(BookingEngine.TryAssign(Svc(60, (10, 1)), At(10), At(11), ctx));
    }

    [Fact]
    public void Arka_arkaya_rezervasyon_cakisma_sayilmaz()
    {
        // 10:00-11:00 dolu, 11:00-12:00 istenebilir (bitiş anı = başlangıç anı)
        var ctx = Ctx(new[] { Res(1, 10) }, (1, At(10), At(11), 1));
        Assert.NotNull(BookingEngine.TryAssign(Svc(60, (10, 1)), At(11), At(12), ctx));
    }

    [Fact]
    public void Tampon_sure_sonraki_rezervasyonu_engeller()
    {
        // 15 dk temizlik tamponu: 10:00-11:00 sonrası kaynak 11:15'e kadar kullanılamaz
        var ctx = Ctx(new[] { Res(1, 10, buffer: 15) }, (1, At(10), At(11), 1));
        Assert.Null(BookingEngine.TryAssign(Svc(30, (10, 1)), At(11), At(11, 30), ctx));
        Assert.NotNull(BookingEngine.TryAssign(Svc(30, (10, 1)), At(11, 15), At(11, 45), ctx));
    }

    [Fact]
    public void Calisma_saatleri_disinda_reddedilir()
    {
        var ctx = Ctx(new[] { Res(1, 10, from: 9, to: 17) });
        Assert.Null(BookingEngine.TryAssign(Svc(60, (10, 1)), At(16, 30), At(17, 30), ctx)); // taşıyor
        Assert.Null(BookingEngine.TryAssign(Svc(60, (10, 1)), At(8), At(9), ctx));
        Assert.Null(BookingEngine.TryAssign(Svc(60, (10, 1)), Monday.AddDays(1).AddHours(10), Monday.AddDays(1).AddHours(11), ctx)); // Salı tanımsız
    }

    [Fact]
    public void Kapasite_grup_dersinde_doldurulur()
    {
        // 20 kişilik salonda 19 kişi var → 1 kişi daha alınır, 21. kişi alınmaz
        var ctx19 = Ctx(new[] { Res(1, 10, capacity: 20, to: 22) }, (1, At(18), At(19), 19));
        Assert.NotNull(BookingEngine.TryAssign(Svc(60, (10, 1)), At(18), At(19), ctx19));

        var ctx20 = Ctx(new[] { Res(1, 10, capacity: 20, to: 22) }, (1, At(18), At(19), 20));
        Assert.Null(BookingEngine.TryAssign(Svc(60, (10, 1)), At(18), At(19), ctx20));
    }

    [Fact]
    public void Coklu_kaynak_hepsi_bos_olmali()
    {
        // Muayene = Doktor (tür 10) + Oda (tür 20). Doktor boş ama oda dolu → alınamaz.
        var ctx = Ctx(new[] { Res(1, 10), Res(2, 20) }, (2, At(10), At(10, 20), 1));
        var service = Svc(20, (10, 1), (20, 1));
        Assert.Null(BookingEngine.TryAssign(service, At(10), At(10, 20), ctx));
        Assert.NotNull(BookingEngine.TryAssign(service, At(10, 20), At(10, 40), ctx));
    }

    [Fact]
    public void Ekipman_miktari_kontrol_edilir()
    {
        // 30 çift kramponun 25'i kullanımda, paket 10 çift istiyor → alınamaz
        var ctx = Ctx(new[] { Res(1, 10, to: 22), Res(2, 20, capacity: 30, to: 22) }, (2, At(20), At(21), 25));
        Assert.Null(BookingEngine.TryAssign(Svc(60, (10, 1), (20, 10)), At(20), At(21), ctx));
    }
}
