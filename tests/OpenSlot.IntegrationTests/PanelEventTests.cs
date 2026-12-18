using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace OpenSlot.IntegrationTests;

/// <summary>
/// Masaüstü bildirimleri: müşterinin kendi işlemleri (widget rezervasyonu, onay talebi, iptal, saat değişikliği)
/// panelin okuduğu olay listesine düşer; panelden yapılan işlemler düşmez. Olaylar 7 gün sonra silinir.
/// </summary>
[Collection(ApiCollection.Name)]
public class PanelEventTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<long> LastIdAsync(TestTenant t, HttpClient? client = null)
    {
        var res = await (client ?? t.Owner).GetAsync(t.Path("/events"));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (await Body(res)).GetProperty("lastId").GetInt64();
    }

    private static async Task<List<JsonElement>> ItemsAfterAsync(TestTenant t, long after)
    {
        var res = await t.Owner.GetAsync(t.Path($"/events?after={after}"));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (await Body(res)).GetProperty("items").EnumerateArray().ToList();
    }

    private static string Kind(JsonElement e) => e.GetProperty("kind").GetString()!;

    private async Task<int> CountAsync(string sql, params (string Name, object Value)[] args)
    {
        await using var conn = new SqlConnection(fx.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task Widget_rezervasyonu_olay_uretir()
    {
        var t = await fx.CreateTenantAsync("berber", "olay");
        var after = await LastIdAsync(t);
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday))).First();
        var booking = await Body(await t.BookPublicAsync(service, slot, name: "Olay Müşterisi"));

        var items = await ItemsAfterAsync(t, after);
        var e = Assert.Single(items);
        Assert.Equal("BookingCreated", Kind(e));
        Assert.Equal(booking.GetProperty("id").GetInt32(), e.GetProperty("bookingId").GetInt32());
        Assert.Equal("Olay Müşterisi", e.GetProperty("customerName").GetString());
        Assert.Equal("Saç kesimi", e.GetProperty("serviceName").GetString());
        Assert.Equal(slot, e.GetProperty("start").GetDateTime());
        // lastId en son olayı gösterir: aynı noktadan sorunca boş.
        var last = (await Body(await t.Owner.GetAsync(t.Path($"/events?after={after}")))).GetProperty("lastId").GetInt64();
        Assert.Equal(e.GetProperty("id").GetInt64(), last);
        Assert.Empty(await ItemsAfterAsync(t, last));
    }

    [Fact]
    public async Task Onay_gereken_hizmet_pending_olayi_uretir_onay_olay_uretmez()
    {
        var t = await fx.CreateTenantAsync("berber", "olay");
        var service = await t.ServiceIdAsync("Saç kesimi");
        await fx.ExecuteSqlAsync("UPDATE Services SET RequiresApproval = 1 WHERE Id = @id", ("@id", service));
        var after = await LastIdAsync(t);
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday))).First();
        var id = (await Body(await t.BookPublicAsync(service, slot))).GetProperty("id").GetInt32();

        var e = Assert.Single(await ItemsAfterAsync(t, after));
        Assert.Equal("BookingPending", Kind(e));
        Assert.Equal("Pending", e.GetProperty("status").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/bookings/{id}/approve"), null)).StatusCode);
        Assert.Single(await ItemsAfterAsync(t, after));
    }

    [Fact]
    public async Task Panelden_rezervasyon_ve_iptal_olay_uretmez()
    {
        var t = await fx.CreateTenantAsync("berber", "olay");
        var after = await LastIdAsync(t);
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday))).First();
        var res = await t.Owner.PostAsJsonAsync(t.Path("/bookings"), new
        {
            serviceId = service, start = slot, customerName = "Telefonla Gelen", customerPhone = "0555 410 00 01"
        });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var id = (await Body(res)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/bookings/{id}/cancel"), null)).StatusCode);
        Assert.Empty(await ItemsAfterAsync(t, after));
    }

    [Fact]
    public async Task Musteri_iptali_ve_saat_degisikligi_olay_uretir()
    {
        var t = await fx.CreateTenantAsync("berber", "olay");
        var after = await LastIdAsync(t);
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slots = await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Friday));
        const string phone = "0555 420 00 01";
        var code = (await Body(await t.BookPublicAsync(service, slots[0], phone: phone))).GetProperty("code").GetString()!;
        var client = fx.Anonymous();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(t.Path("/bookings/customer-reschedule"),
            new { code, customerPhone = phone, start = slots[2] })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(t.Path("/bookings/customer-cancel"),
            new { code, customerPhone = phone })).StatusCode);

        var items = await ItemsAfterAsync(t, after);
        Assert.Equal(["BookingCreated", "BookingRescheduled", "BookingCancelled"], items.Select(Kind).ToArray());
        Assert.Equal(slots[2], items[1].GetProperty("start").GetDateTime());
        Assert.True(items.Select(i => i.GetProperty("id").GetInt64()).SequenceEqual(items.Select(i => i.GetProperty("id").GetInt64()).Order()));
    }

    [Fact]
    public async Task Baska_isletmenin_olaylari_gorunmez()
    {
        var a = await fx.CreateTenantAsync("berber", "olay");
        var b = await fx.CreateTenantAsync("berber", "olay");
        var afterA = await LastIdAsync(a);
        var service = await b.ServiceIdAsync("Saç kesimi");
        var slot = (await b.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday))).First();
        Assert.Equal(HttpStatusCode.Created, (await b.BookPublicAsync(service, slot)).StatusCode);
        Assert.Empty(await ItemsAfterAsync(a, afterA));
        // Başka işletmenin sahibi bu işletmenin olaylarını okuyamaz.
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Owner.GetAsync(b.Path("/events"))).StatusCode);
    }

    [Fact]
    public async Task Personel_200_platform_yoneticisi_403()
    {
        var t = await fx.CreateTenantAsync("berber", "olay");
        Assert.Equal(HttpStatusCode.Created, (await t.Owner.PostAsJsonAsync(t.Path("/users"),
            new { email = $"personel@{t.Slug}.test", name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" })).StatusCode);
        var staff = await fx.LoginAsync($"personel@{t.Slug}.test", ApiFixture.OwnerPassword);
        await LastIdAsync(t, staff);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await fx.AdminAsync()).GetAsync(t.Path("/events"))).StatusCode);
    }

    [Fact]
    public async Task Silinen_rezervasyonun_olayi_atlanir()
    {
        var t = await fx.CreateTenantAsync("berber", "olay");
        var after = await LastIdAsync(t);
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday))).First();
        var id = (await Body(await t.BookPublicAsync(service, slot))).GetProperty("id").GetInt32();
        await fx.ExecuteSqlAsync("""
            DELETE FROM NotificationLogs WHERE BookingId = @id;
            DELETE FROM Consents WHERE BookingId = @id;
            DELETE FROM BookingResources WHERE BookingId = @id;
            DELETE FROM Bookings WHERE Id = @id;
            """, ("@id", id));
        Assert.Empty(await ItemsAfterAsync(t, after));
    }

    [Fact]
    public async Task Yedi_gunluk_olaylar_silinir()
    {
        var t = await fx.CreateTenantAsync("berber", "olay");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slots = await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday));
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[0], phone: "0555 430 00 01")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[1], phone: "0555 430 00 02")).StatusCode);
        var tenantId = await CountAsync("SELECT Id FROM Tenants WHERE Slug = @s", ("@s", t.Slug));
        var oldest = await CountAsync("SELECT CAST(MIN(Id) AS int) FROM PanelEvents WHERE TenantId = @t", ("@t", tenantId));
        await fx.ExecuteSqlAsync("UPDATE PanelEvents SET CreatedAt = DATEADD(DAY, -8, SYSUTCDATETIME()) WHERE Id = @id", ("@id", oldest));

        for (var i = 0; i < 40 && await CountAsync("SELECT COUNT(*) FROM PanelEvents WHERE TenantId = @t", ("@t", tenantId)) > 1; i++)
            await Task.Delay(250);
        Assert.Equal(1, await CountAsync("SELECT COUNT(*) FROM PanelEvents WHERE TenantId = @t", ("@t", tenantId)));
    }
}
