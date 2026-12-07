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

    // ------------------------------------------------------------------ REZ-07: saat değişikliği

    private static async Task<JsonElement> Lookup(TestTenant t, string code, string phone)
    {
        var res = await t.Fixture.Anonymous().PostAsJsonAsync(t.Path("/bookings/lookup"), new { code, customerPhone = phone });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return await Body(res);
    }

    [Fact]
    public async Task Saat_degisikligi_eski_saati_bosaltir_kodu_korur()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var date = ApiFixture.Next(DayOfWeek.Wednesday);
        var slots = await t.SlotsAsync(service, date);
        var (from, to) = (slots[0], slots[4]);
        var booked = await Body(await t.BookPublicAsync(service, from, phone: "0555 300 00 01"));
        var id = booked.GetProperty("id").GetInt32();
        var code = booked.GetProperty("code").GetString()!;

        var res = await t.Owner.PostAsJsonAsync(t.Path($"/bookings/{id}/reschedule"), new { start = to });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(code, (await Body(res)).GetProperty("code").GetString());

        var view = await Lookup(t, code, "0555 300 00 01");
        Assert.Equal(to, view.GetProperty("start").GetDateTime());
        Assert.Equal("Confirmed", view.GetProperty("status").GetString());

        // Aynı saate tekrar taşımak anlamsız: 400.
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PostAsJsonAsync(t.Path($"/bookings/{id}/reschedule"), new { start = to })).StatusCode);

        // Müşteriye "saat değişti" bildirimi kuyruğa girer.
        var kinds = (await t.GetAsync(t.Owner, "/notifications")).GetProperty("items").EnumerateArray()
            .Select(n => n.GetProperty("kind").GetString()).ToList();
        Assert.Contains("BookingRescheduled", kinds);
    }

    [Fact]
    public async Task Dolu_saate_tasima_409_ve_hicbir_sey_degismez()
    {
        var t = await fx.CreateTenantAsync("klinik");
        var service = await t.ServiceIdAsync("Muayene"); // 2 doktor + 2 oda
        var date = ApiFixture.Next(DayOfWeek.Monday);
        var slots = await t.SlotsAsync(service, date);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[0], phone: "0555 310 00 01")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[0], phone: "0555 310 00 02")).StatusCode);
        var other = await Body(await t.BookPublicAsync(service, slots[3], phone: "0555 310 00 03"));
        var id = other.GetProperty("id").GetInt32();

        var res = await t.Owner.PostAsJsonAsync(t.Path($"/bookings/{id}/reschedule"), new { start = slots[0] });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        var view = await Lookup(t, other.GetProperty("code").GetString()!, "0555 310 00 03");
        Assert.Equal(slots[3], view.GetProperty("start").GetDateTime());
        Assert.DoesNotContain(slots[0], await t.SlotsAsync(service, date)); // hâlâ dolu
    }

    [Fact]
    public async Task Musteri_kod_ve_telefonla_saatini_degistirir()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var date = ApiFixture.Next(DayOfWeek.Friday);
        var slots = await t.SlotsAsync(service, date);
        var code = (await Body(await t.BookPublicAsync(service, slots[0], phone: "0555 320 00 01"))).GetProperty("code").GetString()!;
        var view = await Lookup(t, code, "0555 320 00 01");
        var resourceId = view.GetProperty("resourceIds")[0].GetInt32();

        var client = fx.Anonymous();
        var wrong = await client.PostAsJsonAsync(t.Path("/bookings/customer-reschedule"),
            new { code, customerPhone = "0555 999 99 99", start = slots[2] });
        Assert.Equal(HttpStatusCode.NotFound, wrong.StatusCode);

        var ok = await client.PostAsJsonAsync(t.Path("/bookings/customer-reschedule"),
            new { code, customerPhone = "+90 555 320 00 01", start = slots[2], preferredResourceId = resourceId });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        view = await Lookup(t, code, "0555 320 00 01");
        Assert.Equal(slots[2], view.GetProperty("start").GetDateTime());
        Assert.Equal(resourceId, view.GetProperty("resourceIds")[0].GetInt32()); // aynı usta
    }

    // ------------------------------------------------------------------ REZ-10: telefon başına günlük sınır

    [Fact]
    public async Task Gunluk_sinir_widgeti_durdurur_personeli_durdurmaz()
    {
        var t = await fx.CreateTenantAsync("berber");
        var s = await t.GetAsync(t.Owner, "/settings");
        var put = await t.Owner.PutAsJsonAsync(t.Path("/settings"), new
        {
            name = s.GetProperty("name").GetString(), timeZone = s.GetProperty("timeZone").GetString(),
            currency = s.GetProperty("currency").GetString(), primaryColor = s.GetProperty("primaryColor").GetString(),
            allowResourceChoice = true, maxBookingsPerPhonePerDay = 1
        });
        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);
        Assert.Equal(1, (await t.GetAsync(t.Owner, "/settings")).GetProperty("maxBookingsPerPhonePerDay").GetInt32());

        var service = await t.ServiceIdAsync("Saç kesimi");
        var date = ApiFixture.Next(DayOfWeek.Thursday);
        var slots = await t.SlotsAsync(service, date);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[0], phone: "0555 400 00 01")).StatusCode);

        var second = await t.BookPublicAsync(service, slots[4], phone: "+90 555 400 00 01"); // aynı numara, farklı yazım
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal("daily_limit", (await Body(second)).GetProperty("code").GetString());

        // Başka gün ve başka numara serbest.
        var nextDay = (await t.SlotsAsync(service, date.AddDays(1))).First();
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, nextDay, phone: "0555 400 00 01")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[4], phone: "0555 400 00 02")).StatusCode);

        // Personel telefonda aldığı rezervasyonu sınıra takılmadan girebilir.
        var staff = await t.Owner.PostAsJsonAsync(t.Path("/bookings"), new
        {
            serviceId = service, start = slots[8], customerName = "Ayşe Kaya", customerPhone = "0555 400 00 01"
        });
        Assert.Equal(HttpStatusCode.Created, staff.StatusCode);
    }

    // ------------------------------------------------------------------ İŞL-04: askıya alma

    [Fact]
    public async Task Askidaki_isletme_rezervasyon_almaz_askidan_cikinca_alir()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday))).First();
        var admin = await fx.AdminAsync();
        var tenantId = (await t.GetAsync(t.Owner, "/settings")).GetProperty("id").GetInt32();

        // Yalnızca platform yöneticisi askıya alabilir.
        Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.PostAsJsonAsync($"/api/tenants/{tenantId}/suspend", new { reason = "x" })).StatusCode);
        Assert.True((await admin.PostAsJsonAsync($"/api/tenants/{tenantId}/suspend", new { reason = "Ödeme gecikti" })).IsSuccessStatusCode);

        Assert.True((await t.GetAsync(fx.Anonymous(), "/widget")).GetProperty("suspended").GetBoolean());
        var blocked = await t.BookPublicAsync(service, slot);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("tenant_suspended", (await Body(blocked)).GetProperty("code").GetString());
        Assert.Equal("Ödeme gecikti", (await t.GetAsync(t.Owner, "/settings")).GetProperty("suspensionReason").GetString());

        Assert.True((await admin.PostAsync($"/api/tenants/{tenantId}/resume", null)).IsSuccessStatusCode);
        Assert.False((await t.GetAsync(fx.Anonymous(), "/widget")).GetProperty("suspended").GetBoolean());
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slot)).StatusCode);
    }

    [Fact]
    public async Task Isletme_askiya_alinip_kisa_ad_onayiyla_tum_verisiyle_silinir()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday))).First();
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slot)).StatusCode); // rezervasyon, müşteri, rıza, bildirim
        await t.Owner.PostAsJsonAsync(t.Path("/time-offs/holidays"), new { year = DateTime.UtcNow.Year + 1, keys = new[] { "23-nisan" } });
        await t.Owner.PostAsJsonAsync(t.Path("/api-keys"), new { name = "silinecek", scopes = new[] { "bookings:read" } });
        var admin = await fx.AdminAsync();
        var tenantId = (await t.GetAsync(t.Owner, "/settings")).GetProperty("id").GetInt32();

        // Yalnızca platform yöneticisi; askıya alınmadan ve kısa ad yazılmadan silinmez.
        Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.DeleteAsync($"/api/tenants/{tenantId}?confirm={t.Slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/tenants/{tenantId}?confirm={t.Slug}")).StatusCode);
        Assert.True((await admin.PostAsJsonAsync($"/api/tenants/{tenantId}/suspend", new { reason = "deneme bitti" })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/tenants/{tenantId}?confirm=yanlis")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/tenants/{tenantId}?confirm={t.Slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fx.Anonymous().GetAsync(t.Path("/widget"))).StatusCode);
        var list = await Body(await admin.GetAsync("/api/tenants"));
        Assert.DoesNotContain(list.EnumerateArray(), x => x.GetProperty("slug").GetString() == t.Slug);
        // Sahibin hesabı da silindi: eski oturum geçersiz.
        Assert.Equal(HttpStatusCode.Unauthorized, (await t.Owner.GetAsync("/api/auth/me")).StatusCode);
    }

    // ------------------------------------------------------------------ ÇAL-04: resmi tatiller

    [Fact]
    public async Task Resmi_tatiller_eklenir_tekrar_eklenmez()
    {
        var t = await fx.CreateTenantAsync("klinik");
        var year = DateTime.UtcNow.Year + 1;
        var list = await t.GetAsync(t.Owner, $"/time-offs/holidays?year={year}");
        Assert.Contains(list.GetProperty("items").EnumerateArray(), h => h.GetProperty("key").GetString() == "23-nisan");

        var res = await t.Owner.PostAsJsonAsync(t.Path("/time-offs/holidays"), new { year, keys = new[] { "23-nisan", "19-mayis" } });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(2, (await Body(res)).GetProperty("added").GetInt32());

        var again = await Body(await t.Owner.PostAsJsonAsync(t.Path("/time-offs/holidays"), new { year, keys = new[] { "23-nisan", "29-ekim" } }));
        Assert.Equal(1, again.GetProperty("added").GetInt32());
        Assert.Equal(1, again.GetProperty("skipped").GetInt32());

        list = await t.GetAsync(t.Owner, $"/time-offs/holidays?year={year}");
        var added = list.GetProperty("items").EnumerateArray().Where(h => h.GetProperty("added").GetBoolean())
            .Select(h => h.GetProperty("key").GetString()).ToHashSet();
        Assert.Equal(["19-mayis", "23-nisan", "29-ekim"], added.Order());
    }

    // ------------------------------------------------------------------ Bugün (ana sayfa)

    [Fact]
    public async Task Bugun_ekrani_siradaki_randevulari_ve_dolulugu_dondurur()
    {
        var t = await fx.CreateTenantAsync("klinik");
        var service = await t.ServiceIdAsync("Muayene");
        var slots = await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Tuesday));
        var first = await Body(await t.BookPublicAsync(service, slots[1], phone: "0555 700 00 01", name: "İkinci Hasta"));
        await t.BookPublicAsync(service, slots[0], phone: "0555 700 00 02", name: "Birinci Hasta");
        var cancelled = (await Body(await t.BookPublicAsync(service, slots[2], phone: "0555 700 00 03"))).GetProperty("id").GetInt32();
        await t.Owner.PostAsync(t.Path($"/bookings/{cancelled}/cancel"), null);

        var today = await t.GetAsync(t.Owner, "/today");
        var next = today.GetProperty("next").EnumerateArray().ToList();
        Assert.Equal(2, next.Count); // iptal edilen sırada değil
        Assert.Equal("Birinci Hasta", next[0].GetProperty("customerName").GetString()); // saate göre sıralı
        Assert.Equal(first.GetProperty("code").GetString(), next[1].GetProperty("code").GetString());

        // İki kaynak türü için doluluk kutusu; bugünün sayıları ileri tarihli rezervasyonları içermez.
        var occupancy = today.GetProperty("occupancy").EnumerateArray().Select(o => o.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Doktor", "Muayene Odası"], occupancy.Order());
        Assert.Equal(0, today.GetProperty("counts").GetProperty("total").GetInt32());
    }
}
