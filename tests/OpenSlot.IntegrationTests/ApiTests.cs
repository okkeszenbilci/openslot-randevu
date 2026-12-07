using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Uç noktalar + gerçek SQL Server: oluştur, iptal, müsaitlik, eşzamanlılık, tenant ayrımı, raporlar.</summary>
[Collection(ApiCollection.Name)]
public class ApiTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    // ------------------------------------------------------------------ İŞL-05: şablonla kurulum

    [Theory]
    [InlineData("klinik")]
    [InlineData("halisaha")]
    [InlineData("berber")]
    [InlineData("spor-salonu")]
    public async Task Sablonla_acilan_isletme_hemen_rezervasyon_alir(string template)
    {
        var t = await fx.CreateTenantAsync(template, template);
        var widget = await t.GetAsync(fx.Anonymous(), "/widget");
        var services = widget.GetProperty("services").EnumerateArray().ToList();
        Assert.NotEmpty(services);

        // Her hizmetin önümüzdeki iki haftada boş günü ve o günde boş saati olmalı.
        var from = ApiFixture.Next(DayOfWeek.Monday);
        foreach (var s in services)
        {
            var id = s.GetProperty("id").GetInt32();
            var days = await t.GetAsync(fx.Anonymous(), $"/services/{id}/available-days?from={from:yyyy-MM-dd}&to={from.AddDays(13):yyyy-MM-dd}");
            var first = days.EnumerateArray().First();
            var date = DateOnly.Parse(first.ValueKind == JsonValueKind.String ? first.GetString()! : first.GetProperty("date").GetString()!);
            Assert.NotEmpty(await t.SlotsAsync(id, date));
        }
    }

    [Fact]
    public async Task Bilinmeyen_sablon_reddedilir()
    {
        var admin = await fx.AdminAsync();
        var res = await admin.PostAsJsonAsync("/api/tenants", new { name = "X", slug = $"x-{Guid.NewGuid():N}"[..20], template = "yok" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    // ------------------------------------------------------------------ Rezervasyon akışı

    [Fact]
    public async Task Rezervasyon_musaitligi_dusurur_iptal_geri_acar()
    {
        var t = await fx.CreateTenantAsync("klinik");
        var service = await t.ServiceIdAsync("Muayene");
        var date = ApiFixture.Next(DayOfWeek.Tuesday);
        var slot = (await t.SlotsAsync(service, date)).First();

        // 2 doktor + 2 oda: aynı saate iki rezervasyon sığar, üçüncüsü 409.
        var first = await t.BookPublicAsync(service, slot, phone: "0555 000 00 01");
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slot, phone: "0555 000 00 02")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await t.BookPublicAsync(service, slot, phone: "0555 000 00 03")).StatusCode);
        Assert.DoesNotContain(slot, await t.SlotsAsync(service, date));

        // İşletme iptal eder: saat yeniden boş görünür.
        var id = (await Body(first)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/bookings/{id}/cancel"), null)).StatusCode);
        Assert.Contains(slot, await t.SlotsAsync(service, date));
    }

    [Fact]
    public async Task Musteri_kod_ve_telefonla_goruntuler()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var date = ApiFixture.Next(DayOfWeek.Wednesday);
        var res = await t.BookPublicAsync(service, (await t.SlotsAsync(service, date)).First(), phone: "0532 123 45 67");
        var code = (await Body(res)).GetProperty("code").GetString();

        var client = fx.Anonymous();
        var ok = await client.PostAsJsonAsync(t.Path("/bookings/lookup"), new { code, customerPhone = "+90 (532) 123-45-67" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var wrong = await client.PostAsJsonAsync(t.Path("/bookings/lookup"), new { code, customerPhone = "0532 000 00 00" });
        Assert.Equal(HttpStatusCode.NotFound, wrong.StatusCode);
    }

    [Fact]
    public async Task Girissiz_rezervasyon_kvkk_onayi_ister()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Thursday))).First();
        var res = await t.BookPublicAsync(service, slot, consentVersion: null);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("consent_required", (await Body(res)).GetProperty("code").GetString());
    }

    // ------------------------------------------------------------------ Eşzamanlılık

    [Fact]
    public async Task Ayni_saate_es_zamanli_istekler_kapasiteyi_asmaz()
    {
        var t = await fx.CreateTenantAsync("halisaha");
        var service = await t.ServiceIdAsync("Maç (60 dk)");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Friday))).First();
        var consent = (await t.GetAsync(fx.Anonymous(), "/widget")).GetProperty("privacyNoticeVersion").GetInt32();

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i =>
            t.BookPublicAsync(service, slot, phone: $"0555 100 00 {i:00}", consentVersion: consent)));

        Assert.Equal(2, results.Count(r => r.StatusCode == HttpStatusCode.Created)); // 2 saha
        Assert.All(results, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
        Assert.Equal(0, (await t.GetAsync(t.Owner, "/diagnostics/conflicts")).GetProperty("conflictCount").GetInt32());
    }

    // ------------------------------------------------------------------ Güvenlik: tenant ayrımı ve roller

    [Fact]
    public async Task Isletme_sahibi_baska_isletmeye_erisemez()
    {
        var a = await fx.CreateTenantAsync("klinik", "a");
        var b = await fx.CreateTenantAsync("klinik", "b");
        var service = await b.ServiceIdAsync("Muayene");
        var booking = await b.BookPublicAsync(service, (await b.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Monday))).First());
        var bookingId = (await Body(booking)).GetProperty("id").GetInt32();

        // A'nın oturumuyla B'nin uç noktaları: 403.
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Owner.GetAsync(b.Path("/bookings"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Owner.GetAsync(b.Path("/customers"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Owner.GetAsync(b.Path("/reports/occupancy"))).StatusCode);
        // B'nin rezervasyon numarasıyla A'nın yolu: kayıt A'da yok → 404, B'deki rezervasyon etkilenmez.
        Assert.Equal(HttpStatusCode.NotFound, (await a.Owner.PostAsync(a.Path($"/bookings/{bookingId}/cancel"), null)).StatusCode);
        var list = await b.GetAsync(b.Owner, "/bookings?from=2000-01-01&to=2100-01-01");
        Assert.Equal("Confirmed", list.EnumerateArray().Single().GetProperty("status").GetString());
    }

    [Fact]
    public async Task Girissiz_ve_yetkisiz_istekler_reddedilir()
    {
        var t = await fx.CreateTenantAsync("berber");
        var anon = fx.Anonymous();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync(t.Path("/bookings"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/tenants")).StatusCode);

        // Personel: raporları ve müşterileri görür, ayarları değiştiremez, işletme açamaz.
        var email = $"personel@{t.Slug}.test";
        var created = await t.Owner.PostAsJsonAsync(t.Path("/users"), new { email, name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var staff = await fx.LoginAsync(email, ApiFixture.OwnerPassword);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(t.Path("/reports/activity"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(t.Path("/customers"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PutAsJsonAsync(t.Path("/settings"), new { name = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(t.Path("/notifications"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/tenants")).StatusCode);
    }

    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("'; DROP TABLE Bookings; --")]
    public async Task Sql_enjeksiyonu_veri_sizdirmaz(string attack)
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        await t.BookPublicAsync(service, (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Tuesday))).First());

        var q = Uri.EscapeDataString(attack);
        Assert.Empty((await t.GetAsync(t.Owner, $"/bookings?from=2000-01-01&to=2100-01-01&q={q}")).EnumerateArray());
        Assert.Equal(0, (await t.GetAsync(t.Owner, $"/customers?q={q}")).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await fx.Anonymous().GetAsync($"/api/t/{q}/widget")).StatusCode);
        // Tablo hâlâ yerinde.
        Assert.Single((await t.GetAsync(t.Owner, "/bookings?from=2000-01-01&to=2100-01-01")).EnumerateArray());
    }

    // ------------------------------------------------------------------ Müşteri kartı + bildirim giden kutusu

    [Fact]
    public async Task Farkli_bicimdeki_telefon_ayni_musteri_kartinda_toplanir_ve_bildirim_kuyruga_girer()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Sakal tıraşı");
        var date = ApiFixture.Next(DayOfWeek.Saturday);
        var slots = await t.SlotsAsync(service, date);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[0], phone: "0533 444 55 66")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[8], phone: "+90 533 444 5566")).StatusCode);

        var customers = await t.GetAsync(t.Owner, "/customers");
        Assert.Equal(1, customers.GetProperty("total").GetInt32());
        Assert.Equal(2, customers.GetProperty("items")[0].GetProperty("total").GetInt32());

        // E-posta kanalı kapalı, SMS (sahte) açık: her rezervasyon için 1 SMS onayı bekliyor.
        var items = (await t.GetAsync(t.Owner, "/notifications")).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.All(items, n =>
        {
            Assert.Equal("Sms", n.GetProperty("channel").GetString());
            Assert.Equal("BookingCreated", n.GetProperty("kind").GetString());
            Assert.Equal("Pending", n.GetProperty("status").GetString());
        });
    }

    // ------------------------------------------------------------------ RAP-01/02: raporlar

    [Fact]
    public async Task Doluluk_ve_iptal_raporu_rezervasyonlarla_tutarli()
    {
        var t = await fx.CreateTenantAsync("klinik");
        var service = await t.ServiceIdAsync("Muayene"); // 20 dk, 1 doktor + 1 oda
        var date = ApiFixture.Next(DayOfWeek.Thursday);
        var slots = await t.SlotsAsync(service, date);
        var ids = new List<int>();
        foreach (var (slot, i) in slots.Take(3).Select((s, i) => (s, i)))
            ids.Add((await Body(await t.BookPublicAsync(service, slot, phone: $"0555 200 00 0{i}"))).GetProperty("id").GetInt32());
        await t.Owner.PostAsync(t.Path($"/bookings/{ids[2]}/cancel"), null);

        var q = $"?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}";
        var occ = await t.GetAsync(t.Owner, $"/reports/occupancy{q}");
        var doctors = occ.GetProperty("types").EnumerateArray().Single(x => x.GetProperty("name").GetString() == "Doktor");
        Assert.Equal(2 * 420, doctors.GetProperty("availableMinutes").GetInt64()); // 2 doktor × 7 saat
        Assert.Equal(2 * 20, doctors.GetProperty("bookedMinutes").GetInt64());     // iptal sayılmaz

        var act = await t.GetAsync(t.Owner, $"/reports/activity{q}");
        var totals = act.GetProperty("totals");
        Assert.Equal(3, totals.GetProperty("total").GetInt32());
        Assert.Equal(1, totals.GetProperty("cancelled").GetInt32());
        Assert.Equal(1.0 / 3, totals.GetProperty("cancelRate").GetDouble(), 6);

        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.GetAsync(t.Path("/reports/occupancy?from=2026-12-10&to=2026-12-01"))).StatusCode);
    }
}
