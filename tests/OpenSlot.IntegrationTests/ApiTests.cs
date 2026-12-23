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

    // ------------------------------------------------------------------ Sektöre özel widget tasarımı

    [Fact]
    public async Task Sablon_tasarimi_getirir_isletme_tasarimini_degistirebilir()
    {
        var anon = fx.Anonymous();
        var themes = await Body(await anon.GetAsync("/api/widget-themes"));
        Assert.Contains(themes.EnumerateArray(), x => x.GetProperty("key").GetString() == "guzellik");

        var t = await fx.CreateTenantAsync("veteriner");
        Assert.Equal("veteriner", (await Body(await anon.GetAsync(t.Path("/widget")))).GetProperty("theme").GetString());

        var s = await t.GetAsync(t.Owner, "/settings");
        Assert.Equal("veteriner", s.GetProperty("theme").GetString());
        object Settings(string? theme) => new
        {
            name = s.GetProperty("name").GetString(), timeZone = s.GetProperty("timeZone").GetString(),
            currency = s.GetProperty("currency").GetString(), primaryColor = "#BE185D", allowResourceChoice = true, theme
        };

        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path("/settings"), Settings("yok-boyle"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/settings"), Settings("GUZELLIK"))).StatusCode);
        var widget = await Body(await anon.GetAsync(t.Path("/widget")));
        Assert.Equal("guzellik", widget.GetProperty("theme").GetString());
        Assert.Equal("#BE185D", widget.GetProperty("primaryColor").GetString());

        // Tasarım gönderilmeyen kayıtlar (ör. KVKK sekmesi) mevcut tasarımı korur.
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/settings"), Settings(null))).StatusCode);
        Assert.Equal("guzellik", (await t.GetAsync(t.Owner, "/settings")).GetProperty("theme").GetString());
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

    // ------------------------------------------------------------------ BİL-04: bildirim şablonları

    [Fact]
    public async Task Isletmenin_sablonu_bildirimde_kullanilir_ve_varsayilana_donulur()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slots = await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday));

        var list = await t.GetAsync(t.Owner, "/notification-templates");
        Assert.Equal(16, list.GetProperty("items").GetArrayLength()); // 8 tür × 2 kanal: WhatsApp metinleri sabittir, listelenmez
        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("channel").GetString() == "WhatsApp");
        Assert.Contains(list.GetProperty("placeholders").EnumerateArray(), p => p.GetProperty("key").GetString() == "{kod}");

        // Yazım hatalı değişken reddedilir; personel düzenleyemez.
        var bad = await t.Owner.PutAsJsonAsync(t.Path("/notification-templates/BookingCreated/Sms"), new { body = "Merhaba {isim}" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("{isim}", (await Body(bad)).GetProperty("error").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await t.Owner.PutAsJsonAsync(t.Path("/notification-templates/Yok/Sms"), new { body = "x" })).StatusCode);

        const string custom = "Selam {ad}! {tarih} {baslangic} randevun hazır. Kodun: {kod}";
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/notification-templates/BookingCreated/Sms"), new { body = custom })).StatusCode);
        var preview = await Body(await t.Owner.PostAsJsonAsync(t.Path("/notification-templates/preview"),
            new { kind = "BookingCreated", channel = "Sms", body = custom }));
        Assert.StartsWith("Selam Ayşe Yılmaz!", preview.GetProperty("body").GetString());

        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[0], name: "Deniz Ak")).StatusCode);
        var sms = (await t.GetAsync(t.Owner, "/notifications")).GetProperty("items").EnumerateArray()
            .First(n => n.GetProperty("kind").GetString() == "BookingCreated" && n.GetProperty("channel").GetString() == "Sms");
        Assert.StartsWith("Selam Deniz Ak!", sms.GetProperty("body").GetString());

        // Varsayılana dön: sonraki bildirim varsayılan metinle gider.
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path("/notification-templates/BookingCreated/Sms"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[1], name: "Ece Su", phone: "0555 222 33 44")).StatusCode);
        var second = (await t.GetAsync(t.Owner, "/notifications")).GetProperty("items").EnumerateArray()
            .First(n => n.GetProperty("recipient").GetString()!.Contains("222"));
        Assert.Contains("rezervasyonunuz alındı", second.GetProperty("body").GetString());
    }

    // ------------------------------------------------------------------ KAY-05: kaynak fotoğrafı

    [Fact]
    public async Task Kaynak_fotografi_https_olmali_ve_widgetta_gorunur()
    {
        var t = await fx.CreateTenantAsync("berber");
        var resources = await t.GetAsync(t.Owner, "/resources");
        var r = resources.EnumerateArray().First(x => x.GetProperty("type").GetString() == "Usta");
        var id = r.GetProperty("id").GetInt32();
        object Body(string? photo) => new
        {
            resourceTypeId = r.GetProperty("resourceTypeId").GetInt32(), name = r.GetProperty("name").GetString(),
            capacity = 1, bufferMinutes = 0, isActive = true, photoUrl = photo
        };

        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path($"/resources/{id}"), Body("http://site.test/a.jpg"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path($"/resources/{id}"), Body("javascript:alert(1)"))).StatusCode);
        Assert.True((await t.Owner.PutAsJsonAsync(t.Path($"/resources/{id}"), Body("https://site.test/usta.jpg"))).IsSuccessStatusCode);

        var widget = await t.GetAsync(fx.Anonymous(), "/widget");
        var photos = widget.GetProperty("services").EnumerateArray()
            .Where(s => s.GetProperty("resourceChoice").ValueKind == JsonValueKind.Object)
            .SelectMany(s => s.GetProperty("resourceChoice").GetProperty("resources").EnumerateArray())
            .Where(x => x.GetProperty("id").GetInt32() == id)
            .Select(x => x.GetProperty("photoUrl").GetString());
        Assert.Contains("https://site.test/usta.jpg", photos);
    }

    // ------------------------------------------------------------------ MÜŞ-03/04: not ve engelleme

    [Fact]
    public async Task Engelli_musteri_widgettan_rezervasyon_yapamaz_personel_yapabilir()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slots = await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday));
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[0], phone: "0532 999 88 77")).StatusCode);
        var customerId = (await t.GetAsync(t.Owner, "/customers?q=9998877")).GetProperty("items")[0].GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path($"/customers/{customerId}/note"), new { note = "Sabahları arayın" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsJsonAsync(t.Path($"/customers/{customerId}/block"), new { reason = "3 kez gelmedi" })).StatusCode);
        var card = await t.GetAsync(t.Owner, $"/customers/{customerId}");
        Assert.Equal("Sabahları arayın", card.GetProperty("note").GetString());
        Assert.Equal("3 kez gelmedi", card.GetProperty("blockReason").GetString());
        Assert.True(card.GetProperty("summary").GetProperty("blocked").GetBoolean());
        Assert.Single((await t.GetAsync(t.Owner, "/customers?blocked=true")).GetProperty("items").EnumerateArray());

        // Telefon farklı biçimde yazılsa da engel uygulanır; gerekçe müşteriye sızmaz.
        var blocked = await t.BookPublicAsync(service, slots[1], phone: "+90 532 999 8877");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        var body = await Body(blocked);
        Assert.Equal("customer_blocked", body.GetProperty("code").GetString());
        Assert.DoesNotContain("gelmedi", body.ToString());

        // Personel panelden ekleyebilir.
        var staffBooking = await t.Owner.PostAsJsonAsync(t.Path("/bookings"), new { serviceId = service, start = slots[1], customerName = "Engelli Müşteri", customerPhone = "05329998877" });
        Assert.Equal(HttpStatusCode.Created, staffBooking.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/customers/{customerId}/unblock"), null)).StatusCode);
        // Engel kalkınca yeniden alabilir (aynı gün günlük sınıra takılmasın diye bir hafta sonrası).
        var later = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday).AddDays(7))).First();
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, later, phone: "0532 999 88 77")).StatusCode);
    }

    // ------------------------------------------------------------------ RAP-04: CSV dışa aktarım

    [Fact]
    public async Task Raporlar_ve_rezervasyonlar_csv_olarak_indirilir()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var day = ApiFixture.Next(DayOfWeek.Saturday);
        var slot = (await t.SlotsAsync(service, day)).First();
        var booked = await t.BookPublicAsync(service, slot, name: "=HYPERLINK(\"http://kotu.test\")");
        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);
        var q = $"from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}";

        var res = await t.Owner.GetAsync(t.Path($"/reports/export?kind=bookings&{q}"));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/csv", res.Content.Headers.ContentType?.MediaType);
        Assert.EndsWith(".csv", res.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var text = System.Text.Encoding.UTF8.GetString(await res.Content.ReadAsByteArrayAsync());
        Assert.StartsWith("\uFEFFKod;Başlangıç;", text);
        Assert.Contains("Saç kesimi", text);
        Assert.Contains("'=HYPERLINK", text); // formül olarak çalışmaz
        Assert.Contains("Onaylı", text);

        foreach (var kind in new[] { "resources", "daily", "services" })
        {
            var r = await t.Owner.GetAsync(t.Path($"/reports/export?kind={kind}&{q}"));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Contains(';', await r.Content.ReadAsStringAsync());
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.GetAsync(t.Path($"/reports/export?kind=yok&{q}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous().GetAsync(t.Path($"/reports/export?kind=bookings&{q}"))).StatusCode);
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

    // ------------------------------------------------------------------ HİZ-07: onay gerektiren hizmet

    [Fact]
    public async Task Onay_gerektiren_hizmette_talep_bekler_kapasiteyi_tutar_onaylanir_veya_reddedilir()
    {
        var t = await fx.CreateTenantAsync("halisaha");
        var krampon = (await t.GetAsync(t.Owner, "/resource-types")).EnumerateArray().First(x => x.GetProperty("name").GetString() == "Krampon").GetProperty("id").GetInt32();
        // Tüm krampon stoğunu (20 çift) kullanan, onay gerektiren hizmet: tek rezervasyon saati tamamen doldurur.
        var created = await Body(await t.Owner.PostAsJsonAsync(t.Path("/services"), new
        {
            name = "Turnuva ekipmanı", durationMinutes = 60, slotStepMinutes = 60, requiresApproval = true,
            requirements = new[] { new { resourceTypeId = krampon, quantity = 20 } }
        }));
        var service = created.GetProperty("id").GetInt32();
        Assert.True((await t.GetAsync(fx.Anonymous(), "/widget")).GetProperty("services").EnumerateArray()
            .First(s => s.GetProperty("id").GetInt32() == service).GetProperty("requiresApproval").GetBoolean());

        var day = ApiFixture.Next(DayOfWeek.Saturday);
        var slots = await t.SlotsAsync(service, day);
        var res = await t.BookPublicAsync(service, slots[0], phone: "0555 701 00 01");
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var booking = await Body(res);
        Assert.Equal("Pending", booking.GetProperty("status").GetString());
        var id = booking.GetProperty("id").GetInt32();
        var code = booking.GetProperty("code").GetString()!;

        // Saat tutulur; müşteri durumu görür ve iptal edebilir; "Tamamlandı" işaretlenemez.
        Assert.DoesNotContain(slots[0], await t.SlotsAsync(service, day));
        var view = await Body(await fx.Anonymous().PostAsJsonAsync(t.Path("/bookings/lookup"), new { code, customerPhone = "0555 701 00 01" }));
        Assert.Equal("Pending", view.GetProperty("status").GetString());
        Assert.True(view.GetProperty("canCancel").GetBoolean());
        var today = await t.GetAsync(t.Owner, "/today");
        Assert.Equal(1, today.GetProperty("counts").GetProperty("pendingApproval").GetInt32());

        // Onay: bekleyen → onaylı; ikinci karar 409.
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/bookings/{id}/approve"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await t.Owner.PostAsync(t.Path($"/bookings/{id}/approve"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await t.Owner.PostAsync(t.Path("/bookings/999999/approve"), null)).StatusCode);

        // Ret: gerekçe kaydedilir, saat boşalır.
        var second = await Body(await t.BookPublicAsync(service, slots[1], phone: "0555 701 00 02"));
        var secondId = second.GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsJsonAsync(t.Path($"/bookings/{secondId}/reject"), new { reason = "Stok sayımı var" })).StatusCode);
        var list = (await t.GetAsync(t.Owner, $"/bookings?date={day:yyyy-MM-dd}")).EnumerateArray().ToList();
        Assert.Equal("Confirmed", list.Single(b => b.GetProperty("id").GetInt32() == id).GetProperty("status").GetString());
        var rejected = list.Single(b => b.GetProperty("id").GetInt32() == secondId);
        Assert.Equal("Cancelled", rejected.GetProperty("status").GetString());
        Assert.Equal("Stok sayımı var", rejected.GetProperty("cancelReason").GetString());
        Assert.Contains(slots[1], await t.SlotsAsync(service, day));

        // Bildirimler: talep alındı → onay; ret → iptal.
        var kinds = (await t.GetAsync(t.Owner, "/notifications")).GetProperty("items").EnumerateArray()
            .Select(n => (n.GetProperty("bookingId").GetInt32(), n.GetProperty("kind").GetString())).ToList();
        Assert.Contains((id, "BookingPending"), kinds);
        Assert.Contains((id, "BookingCreated"), kinds);
        Assert.Contains((secondId, "BookingCancelled"), kinds);

        // Panelden (personel) eklenen rezervasyon doğrudan onaylıdır.
        var staff = await Body(await t.Owner.PostAsJsonAsync(t.Path("/bookings"), new { serviceId = service, start = slots[2], customerName = "Telefonla", customerPhone = "05557010003" }));
        Assert.Equal("Confirmed", staff.GetProperty("status").GetString());
    }

    // ------------------------------------------------------------------ Kendi kendine kayıt (e-posta doğrulamalı)

    /// <summary>Test ortamında SMTP yok; doğrulama bağlantısı sunucu loguna yazılır (Signup:LogLinks).</summary>
    private async Task<string> SignupTokenAsync(string email)
    {
        for (var i = 0; i < 40; i++)
        {
            var m = System.Text.RegularExpressions.Regex.Matches(fx.ServerLog,
                @"→ " + System.Text.RegularExpressions.Regex.Escape(email) + @":[\s\S]*?/panel/#/dogrula/([A-Za-z0-9_-]{43})");
            if (m.Count > 0) return m[^1].Groups[1].Value;
            await Task.Delay(100);
        }
        throw new Xunit.Sdk.XunitException("Doğrulama bağlantısı logda bulunamadı.");
    }

    [Fact]
    public async Task Kayit_telefon_ve_alan_adi_isletmeye_tasinir()
    {
        var anon = fx.Anonymous();
        var slug = $"alan-{Guid.NewGuid().ToString("N")[..8]}";
        var email = $"sahip@{slug}.test";
        const string password = "Kayit2026ok";

        // Alan adı kontrolü: www ve büyük harf temizlenir; platformun kendi alan adı kabul edilmez.
        var free = await Body(await anon.GetAsync("/api/signup/domain?value=www.Bos-Alan.test"));
        Assert.True(free.GetProperty("ok").GetBoolean());
        Assert.Equal("bos-alan.test", free.GetProperty("domain").GetString());
        Assert.Equal("available", free.GetProperty("status").GetString());
        var taken = await Body(await anon.GetAsync("/api/signup/domain?value=alinmis-alan.test"));
        Assert.Equal("registered", taken.GetProperty("status").GetString());
        var own = await Body(await anon.GetAsync("/api/signup/domain?value=x.siteler.test"));
        Assert.False(own.GetProperty("ok").GetBoolean());
        Assert.False(string.IsNullOrEmpty(own.GetProperty("error").GetString()));

        // Telefon zorunlu; alan adı yalnızca Pro + Site pakette.
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Alan Berber", slug, ownerName = "Alan Sahibi", email, password, acceptTerms = true, sitePlan = "prosite"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Alan Berber", slug, ownerName = "Alan Sahibi", email, password, acceptTerms = true, phone = "0555 123 45 67",
            sitePlan = "pro", domain = "bos-alan.test"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Alan Berber", slug, ownerName = "Alan Sahibi", email, password, acceptTerms = true, phone = "0555 123 45 67",
            sitePlan = "prosite", domain = "x.siteler.test"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Alan Berber", slug, ownerName = "Alan Sahibi", email, password, acceptTerms = true, phone = "0555 123 45 67",
            sitePlan = "prosite", domain = "https://www.bos-alan.test/"
        })).StatusCode);

        // Konsoldaki kayıt istekleri: telefon ve alan adı durumuyla.
        var admin = await fx.AdminAsync();
        var pending = (await Body(await admin.GetAsync("/api/admin/signups"))).EnumerateArray().First(x => x.GetProperty("slug").GetString() == slug);
        Assert.Equal("0555 123 45 67", pending.GetProperty("phone").GetString());
        Assert.Equal("bos-alan.test", pending.GetProperty("domain").GetString());
        Assert.Equal("available", pending.GetProperty("domainStatus").GetString());

        Assert.Equal(HttpStatusCode.Created, (await anon.PostAsJsonAsync("/api/signup/verify", new { token = await SignupTokenAsync(email) })).StatusCode);

        // İşletmeye ve sahibine taşınır; satış e-postasında telefon ve alan adı durumu yer alır.
        var row = (await Body(await admin.GetAsync("/api/admin/tenants"))).EnumerateArray().First(x => x.GetProperty("slug").GetString() == slug);
        Assert.Equal("0555 123 45 67", row.GetProperty("owner").GetProperty("phone").GetString());
        var detail = await Body(await admin.GetAsync($"/api/admin/tenants/{row.GetProperty("id").GetInt32()}"));
        Assert.Equal("bos-alan.test", detail.GetProperty("requestedDomain").GetString());
        Assert.Equal("available", detail.GetProperty("requestedDomainStatus").GetString());
        Assert.Equal("0555 123 45 67", detail.GetProperty("users")[0].GetProperty("phone").GetString());
        Assert.Contains("Telefon: 0555 123 45 67", fx.ServerLog);
        Assert.Contains("Alan adı: bos-alan.test (henüz alınmamış, satın alınması gerekiyor)", fx.ServerLog);
        // Telefon işletmenin herkese açık bilgilerinde görünmez.
        Assert.DoesNotContain("0555 123 45 67", await (await anon.GetAsync($"/api/t/{slug}/widget")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Isletme_kendi_kaydolur_eposta_dogrulaninca_isletme_ve_sahibi_olusur()
    {
        var anon = fx.Anonymous();
        var slug = $"kayit-{Guid.NewGuid().ToString("N")[..8]}";
        var email = $"sahip@{slug}.test";
        const string password = "Kayit2026ok";

        var config = await Body(await anon.GetAsync("/api/signup/config"));
        Assert.True(config.GetProperty("enabled").GetBoolean());
        Assert.Equal(399, config.GetProperty("prices").GetProperty("pro").GetDecimal());
        Assert.Equal(649, config.GetProperty("prices").GetProperty("proSite").GetDecimal());
        Assert.True((await Body(await anon.GetAsync($"/api/signup/slug?value={slug}"))).GetProperty("available").GetBoolean());

        // Kayıtta paket seçilir: Ücretsiz (none), Pro (pro) ya da Pro + Site (prosite).
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Kayıt Berber", slug, template = "berber", ownerName = "Kayıt Sahibi", email, password, acceptTerms = true, phone = "0555 123 45 67", sitePlan = "altin"
        })).StatusCode);
        var res = await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Kayıt Berber", slug, template = "berber", ownerName = "Kayıt Sahibi", email, password, acceptTerms = true, phone = "0555 123 45 67", sitePlan = "pro"
        });
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);

        // Doğrulanmadan önce: hesap yok, işletme yok, kısa ad ayrılmış.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync("/api/auth/login", new { email, password })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/api/t/{slug}/widget")).StatusCode);
        Assert.False((await Body(await anon.GetAsync($"/api/signup/slug?value={slug}"))).GetProperty("available").GetBoolean());
        var other = await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Başka", slug, ownerName = "Başka", email = $"baska@{slug}.test", password, acceptTerms = true, phone = "0555 123 45 67"
        });
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);

        // Aynı adrese hemen yeniden istek: bekleme süresi.
        var again = await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Kayıt Berber", slug, ownerName = "Kayıt Sahibi", email, password, acceptTerms = true, phone = "0555 123 45 67"
        });
        Assert.Equal(HttpStatusCode.TooManyRequests, again.StatusCode);

        var token = await SignupTokenAsync(email);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anon.PostAsJsonAsync("/api/signup/verify", new { token = token[..^1] + (token[^1] == 'A' ? 'B' : 'A') })).StatusCode);

        var verified = await anon.PostAsJsonAsync("/api/signup/verify", new { token });
        Assert.Equal(HttpStatusCode.Created, verified.StatusCode);
        Assert.Equal(slug, (await Body(verified)).GetProperty("slug").GetString());

        // Bağlantı tek kullanımlık.
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsJsonAsync("/api/signup/verify", new { token })).StatusCode);

        // İşletme sahibi giriş yapar; şablon içeriği hazır, widget açık; doğrulama denetim kaydında.
        var owner = await fx.LoginAsync(email, password);
        var services = await Body(await owner.GetAsync($"/api/t/{slug}/services"));
        Assert.True(services.GetArrayLength() > 0);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"/api/t/{slug}/widget")).StatusCode);
        // Web sitesi ücretli pakettir: kayıtla açılmaz, yönetici açar. Kayıtta seçilen paket talep olarak bekler,
        // satış e-postasına bildirilir ve konsolda görünür.
        var site = await Body(await owner.GetAsync($"/api/t/{slug}/site/addresses"));
        Assert.Equal("none", site.GetProperty("plan").GetString());
        Assert.Equal("pro", site.GetProperty("requested").GetString());
        Assert.Contains($"→ satis@openslot.test: OpenSlot: Kayıt Berber Pro paket istiyor", fx.ServerLog);
        var adminList = await Body(await (await fx.AdminAsync()).GetAsync("/api/admin/tenants"));
        var row = adminList.EnumerateArray().First(x => x.GetProperty("slug").GetString() == slug);
        Assert.Equal("none", row.GetProperty("sitePlan").GetString());
        Assert.Equal("pro", row.GetProperty("siteRequest").GetString());
        // Her kayıt kartsız 14 günlük Pro denemesiyle başlar.
        Assert.Equal("trial", row.GetProperty("plan").GetString());
        Assert.True(row.GetProperty("isPro").GetBoolean());
        Assert.Equal(14, (await Body(await owner.GetAsync($"/api/t/{slug}/plan"))).GetProperty("daysLeft").GetInt32());
        // Kayıtta onaylanan yasal metin sürümü işletmeyle saklanır.
        var detail = await Body(await (await fx.AdminAsync()).GetAsync($"/api/admin/tenants/{row.GetProperty("id").GetInt32()}"));
        Assert.Equal(OpenSlot.Api.Legal.LegalPages.Version, detail.GetProperty("termsVersion").GetString());
        var me = await Body(await owner.GetAsync("/api/auth/me"));
        Assert.Equal("Owner", me.GetProperty("user").GetProperty("role").GetString());
        var audit = await Body(await owner.GetAsync($"/api/t/{slug}/audit"));
        Assert.Contains(audit.GetProperty("items").EnumerateArray(),
            x => x.GetProperty("label").GetString() == "İşletme kaydı e-postayla doğrulandı");

        // Kayıtlı e-postayla yeni kayıt: yanıt aynı (adres sorgulanamaz) ama yeni işletme açılmaz.
        var slug2 = $"{slug}-iki";
        var dup = await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "İkinci", slug = slug2, ownerName = "Kayıt Sahibi", email, password, acceptTerms = true, phone = "0555 123 45 67"
        });
        Assert.Equal(HttpStatusCode.Accepted, dup.StatusCode);
        Assert.True((await Body(await anon.GetAsync($"/api/signup/slug?value={slug2}"))).GetProperty("available").GetBoolean());
    }

    [Fact]
    public async Task Suresi_dolan_kayit_baglantisi_gecersizdir_ve_kisa_adi_serbest_birakir()
    {
        var anon = fx.Anonymous();
        var slug = $"sure-{Guid.NewGuid().ToString("N")[..8]}";
        var email = $"sahip@{slug}.test";
        var res = await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Süre", slug, ownerName = "Süre Sahibi", email, password = "Kayit2026ok", acceptTerms = true, phone = "0555 123 45 67"
        });
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        var token = await SignupTokenAsync(email);

        await fx.ExecuteSqlAsync("UPDATE SignupRequests SET ExpiresAt = DATEADD(MINUTE, -1, SYSUTCDATETIME()) WHERE Email = @e", ("@e", email));

        var verify = await anon.PostAsJsonAsync("/api/signup/verify", new { token });
        Assert.Equal(HttpStatusCode.BadRequest, verify.StatusCode);
        Assert.Equal("invalid_token", (await Body(verify)).GetProperty("code").GetString());
        Assert.True((await Body(await anon.GetAsync($"/api/signup/slug?value={slug}"))).GetProperty("available").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync("/api/auth/login", new { email, password = "Kayit2026ok" })).StatusCode);
    }

    [Fact]
    public async Task Platform_yoneticisi_bekleyen_kaydi_eposta_dogrulamasi_olmadan_onaylar()
    {
        var anon = fx.Anonymous();
        var admin = await fx.AdminAsync();
        var slug = $"onay-{Guid.NewGuid().ToString("N")[..8]}";
        var email = $"sahip@{slug}.test";
        const string password = "Onay2026sifre";
        var res = await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Onay Kuaför", slug, template = "berber", ownerName = "Onay Sahibi", email, password, acceptTerms = true, phone = "0555 123 45 67"
        });
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        Assert.False((await Body(res)).GetProperty("mailFailed").GetBoolean());
        var token = await SignupTokenAsync(email);

        var pending = (await Body(await admin.GetAsync("/api/admin/signups"))).EnumerateArray()
            .Single(x => x.GetProperty("slug").GetString() == slug);
        var id = pending.GetProperty("id").GetInt32();

        // İşletme sahibi (başka işletmenin) onaylayamaz.
        var other = await fx.CreateTenantAsync("berber", "onaysiz");
        Assert.Equal(HttpStatusCode.Forbidden, (await other.Owner.PostAsync($"/api/admin/signups/{id}/approve", null)).StatusCode);

        var approved = await admin.PostAsync($"/api/admin/signups/{id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var body = await Body(approved);
        Assert.Equal(slug, body.GetProperty("slug").GetString());
        Assert.True(body.GetProperty("notified").GetBoolean()); // test ortamında bildirim loga yazılır
        var tenantId = body.GetProperty("tenantId").GetInt32();

        // Başvuran kendi şifresiyle girer, sahip rolündedir ve şablon içeriği hazırdır.
        var owner = await fx.LoginAsync(email, password);
        Assert.Equal("Owner", (await Body(await owner.GetAsync("/api/auth/me"))).GetProperty("user").GetProperty("role").GetString());
        Assert.True((await Body(await owner.GetAsync($"/api/t/{slug}/services"))).GetArrayLength() > 0);

        // İstek bitti: listeden düştü, e-postadaki bağlantı ve ikinci onay çalışmaz.
        Assert.DoesNotContain((await Body(await admin.GetAsync("/api/admin/signups"))).EnumerateArray(),
            x => x.GetProperty("slug").GetString() == slug);
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsJsonAsync("/api/signup/verify", new { token })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/admin/signups/{id}/approve", null)).StatusCode);

        // Onay yeni işletmenin denetim kaydındadır.
        var audit = await Body(await admin.GetAsync($"/api/admin/audit?tenantId={tenantId}"));
        Assert.Contains(audit.GetProperty("items").EnumerateArray(),
            a => a.GetProperty("label").GetString() == "Platform yöneticisi kaydı e-posta doğrulaması olmadan onayladı");
    }

    [Fact]
    public async Task Kisa_adi_bu_arada_alinan_kayit_onaylanamaz_ve_istek_silinir()
    {
        var anon = fx.Anonymous();
        var admin = await fx.AdminAsync();
        var slug = $"cakis-{Guid.NewGuid().ToString("N")[..8]}";
        var email = $"sahip@{slug}.test";
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Çakışma", slug, ownerName = "Çakışma Sahibi", email, password = "Cakis2026ok", acceptTerms = true, phone = "0555 123 45 67"
        })).StatusCode);
        var id = (await Body(await admin.GetAsync("/api/admin/signups"))).EnumerateArray()
            .Single(x => x.GetProperty("slug").GetString() == slug).GetProperty("id").GetInt32();

        // Süresi dolmuş istek onaylanmaz.
        await fx.ExecuteSqlAsync("UPDATE SignupRequests SET ExpiresAt = DATEADD(MINUTE, -1, SYSUTCDATETIME()) WHERE Id = @id", ("@id", id));
        var expired = await admin.PostAsync($"/api/admin/signups/{id}/approve", null);
        Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
        Assert.Equal("expired", (await Body(expired)).GetProperty("code").GetString());

        // Kısa ad, onaydan önce başka bir işletmeye verilmişse: çakışma ve istek silinir.
        var slug2 = $"{slug}-b";
        var email2 = $"sahip@{slug2}.test";
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Çakışma 2", slug = slug2, ownerName = "Çakışma Sahibi", email = email2, password = "Cakis2026ok", acceptTerms = true, phone = "0555 123 45 67"
        })).StatusCode);
        var id2 = (await Body(await admin.GetAsync("/api/admin/signups"))).EnumerateArray()
            .Single(x => x.GetProperty("slug").GetString() == slug2).GetProperty("id").GetInt32();
        var taken = await fx.CreateTenantAsync("berber", "cakisma");
        await fx.ExecuteSqlAsync("UPDATE SignupRequests SET Slug = @s WHERE Id = @id", ("@s", taken.Slug), ("@id", id2));
        var conflict = await admin.PostAsync($"/api/admin/signups/{id2}/approve", null);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("slug_taken", (await Body(conflict)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/admin/signups/{id2}/approve", null)).StatusCode);
    }

    // ------------------------------------------------------------------ Şifremi unuttum

    private async Task<string> ResetTokenAsync(string email)
    {
        for (var i = 0; i < 40; i++)
        {
            var m = System.Text.RegularExpressions.Regex.Matches(fx.ServerLog,
                @"→ " + System.Text.RegularExpressions.Regex.Escape(email) + @":[\s\S]*?/panel/#/sifre-yenile/([A-Za-z0-9_-]{43})");
            if (m.Count > 0) return m[^1].Groups[1].Value;
            await Task.Delay(100);
        }
        throw new Xunit.Sdk.XunitException("Şifre sıfırlama bağlantısı logda bulunamadı.");
    }

    [Fact]
    public async Task Sifremi_unuttum_baglantisiyla_yeni_sifre_belirlenir_baglanti_tek_kullanimliktir()
    {
        var anon = fx.Anonymous();
        var slug = $"sifre-{Guid.NewGuid().ToString("N")[..8]}";
        var email = $"sahip@{slug}.test";
        const string oldPassword = "Eski2026sifre", newPassword = "Yeni2026sifre";
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Şifre Deneme", slug, ownerName = "Şifre Sahibi", email, password = oldPassword, acceptTerms = true, phone = "0555 123 45 67"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await anon.PostAsJsonAsync("/api/signup/verify", new { token = await SignupTokenAsync(email) })).StatusCode);
        Assert.True((await Body(await anon.GetAsync("/api/signup/config"))).GetProperty("passwordReset").GetBoolean());

        // Kayıtlı olmayan adres: yanıt aynı, e-posta gitmez.
        var unknown = $"yok@{slug}.test";
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync("/api/auth/forgot-password", new { email = unknown })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync("/api/auth/forgot-password", new { email = email.ToUpperInvariant() })).StatusCode);
        var token = await ResetTokenAsync(email);
        Assert.DoesNotContain($"→ {unknown}:", fx.ServerLog);

        // Kurala uymayan şifre bağlantıyı harcamaz; yanlış kod reddedilir.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anon.PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword = "kisa" })).StatusCode);
        var wrong = await anon.PostAsJsonAsync("/api/auth/reset-password", new { token = token[..^1] + (token[^1] == 'A' ? 'B' : 'A'), newPassword });
        Assert.Equal("invalid_token", (await Body(wrong)).GetProperty("code").GetString());

        var ok = await anon.PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(email, (await Body(ok)).GetProperty("email").GetString());

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync("/api/auth/login", new { email, password = oldPassword })).StatusCode);
        await fx.LoginAsync(email, newPassword);

        // Tek kullanımlık.
        var reuse = await anon.PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword = "Baska2026sifre" });
        Assert.Equal(HttpStatusCode.BadRequest, reuse.StatusCode);
        Assert.Equal("invalid_token", (await Body(reuse)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Suresi_dolan_sifre_sifirlama_baglantisi_gecersizdir()
    {
        var anon = fx.Anonymous();
        var slug = $"sifsure-{Guid.NewGuid().ToString("N")[..8]}";
        var email = $"sahip@{slug}.test";
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync("/api/signup", new
        {
            businessName = "Süre", slug, ownerName = "Süre Sahibi", email, password = "Eski2026sifre", acceptTerms = true, phone = "0555 123 45 67"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await anon.PostAsJsonAsync("/api/signup/verify", new { token = await SignupTokenAsync(email) })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await anon.PostAsJsonAsync("/api/auth/forgot-password", new { email })).StatusCode);
        var token = await ResetTokenAsync(email);

        await fx.ExecuteSqlAsync(
            "UPDATE PasswordResetTokens SET ExpiresAt = DATEADD(MINUTE, -1, SYSUTCDATETIME()) WHERE UserId = (SELECT Id FROM Users WHERE Email = @e)", ("@e", email));

        var res = await anon.PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword = "Yeni2026sifre" });
        Assert.Equal("invalid_token", (await Body(res)).GetProperty("code").GetString());
        await fx.LoginAsync(email, "Eski2026sifre");
    }

    // ------------------------------------------------------------------ Platform konsolu

    [Fact]
    public async Task Platform_konsolu_yalnizca_yoneticiye_acik_isletmeleri_ve_kullanicilari_yonetir()
    {
        var t = await fx.CreateTenantAsync("berber", "konsol");
        var admin = await fx.AdminAsync();

        // İşletme sahibi konsol uçlarına erişemez.
        foreach (var path in new[] { "/api/admin/overview", "/api/admin/tenants", "/api/admin/users", "/api/admin/signups", "/api/admin/audit" })
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.GetAsync(path)).StatusCode);

        var overview = await Body(await admin.GetAsync("/api/admin/overview"));
        Assert.True(overview.GetProperty("tenants").GetProperty("total").GetInt32() >= 1);
        Assert.Equal(30, overview.GetProperty("bookings").GetProperty("daily").GetArrayLength());

        var row = (await Body(await admin.GetAsync("/api/admin/tenants"))).EnumerateArray().Single(x => x.GetProperty("slug").GetString() == t.Slug);
        var tenantId = row.GetProperty("id").GetInt32();
        Assert.Equal("berber", row.GetProperty("theme").GetString());
        Assert.Equal($"sahip@{t.Slug}.test", row.GetProperty("owner").GetProperty("email").GetString());
        Assert.True(row.GetProperty("serviceCount").GetInt32() > 0);

        var detail = await Body(await admin.GetAsync($"/api/admin/tenants/{tenantId}"));
        var owner = detail.GetProperty("users").EnumerateArray().Single();
        var ownerId = owner.GetProperty("id").GetInt32();
        Assert.Equal("Owner", owner.GetProperty("role").GetString());

        // Arama işletme adına da bakar.
        var found = await Body(await admin.GetAsync($"/api/admin/users?q={t.Slug}"));
        Assert.Contains(found.GetProperty("items").EnumerateArray(), u => u.GetProperty("id").GetInt32() == ownerId);

        // Kilitli hesabı açma.
        var email = $"sahip@{t.Slug}.test";
        await fx.ExecuteSqlAsync("UPDATE Users SET LockoutUntil = DATEADD(MINUTE, 15, SYSUTCDATETIME()), FailedLoginCount = 5 WHERE Email = @e", ("@e", email));
        var locked = await Body(await admin.GetAsync("/api/admin/users?status=locked"));
        Assert.Contains(locked.GetProperty("items").EnumerateArray(), u => u.GetProperty("id").GetInt32() == ownerId);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/users/{ownerId}/unlock", null)).StatusCode);
        await fx.LoginAsync(email, ApiFixture.OwnerPassword);

        // Pasifleştirilen kullanıcı giriş yapamaz; yönetici kendini pasifleştiremez.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/admin/users/{ownerId}/active", new { isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await fx.Anonymous().PostAsJsonAsync("/api/auth/login", new { email, password = ApiFixture.OwnerPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"/api/admin/users/{ownerId}/send-reset", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/admin/users/{ownerId}/active", new { isActive = true })).StatusCode);
        var me = await Body(await admin.GetAsync("/api/auth/me"));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync($"/api/admin/users/{me.GetProperty("user").GetProperty("id").GetInt32()}/active", new { isActive = false })).StatusCode);

        // Yöneticinin gönderdiği sıfırlama bağlantısı çalışır.
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/users/{ownerId}/send-reset", null)).StatusCode);
        var token = await ResetTokenAsync(email);
        Assert.Equal(HttpStatusCode.OK,
            (await fx.Anonymous().PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword = "Konsol2026yeni" })).StatusCode);
        await fx.LoginAsync(email, "Konsol2026yeni");

        // Yönetici işlemleri işletmenin denetim kaydında görünür.
        var audit = await Body(await admin.GetAsync($"/api/admin/audit?tenantId={tenantId}"));
        var labels = audit.GetProperty("items").EnumerateArray().Select(a => a.GetProperty("label").GetString()).ToList();
        Assert.Contains("Platform yöneticisi hesap kilidini açtı", labels);
        Assert.Contains("Platform yöneticisi şifre sıfırlama bağlantısı gönderdi", labels);
    }

    // ------------------------------------------------------------------ KVK-04 / KVK-05

    [Fact]
    public async Task Saklama_suresi_dolan_musteri_anonimlestirilir_yenisi_korunur()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slots = await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday));
        var old = (await Body(await t.BookPublicAsync(service, slots[0], phone: "0555 901 00 01", name: "Eski Müşteri"))).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[1], phone: "0555 901 00 02", name: "Yeni Müşteri")).StatusCode);
        // API geçmişe rezervasyon almaz: "eski müşteri"nin rezervasyonu ve kartı 14 ay geriye alınır.
        await fx.ExecuteSqlAsync("""
            UPDATE Bookings SET Start = DATEADD(month, -14, Start), [End] = DATEADD(month, -14, [End]), CreatedAt = DATEADD(month, -14, CreatedAt) WHERE Id = @id;
            UPDATE Customers SET CreatedAt = DATEADD(month, -14, CreatedAt) WHERE Id = (SELECT CustomerId FROM Bookings WHERE Id = @id);
            """, ("@id", old));

        Assert.Equal(HttpStatusCode.Conflict, (await t.Owner.PostAsync(t.Path("/privacy/retention/run"), null)).StatusCode); // süre seçilmemiş
        var settings = await t.GetAsync(t.Owner, "/settings");
        object Settings(int months) => new
        {
            name = settings.GetProperty("name").GetString(), timeZone = settings.GetProperty("timeZone").GetString(),
            currency = settings.GetProperty("currency").GetString(), primaryColor = settings.GetProperty("primaryColor").GetString(),
            dataRetentionMonths = months
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path("/settings"), Settings(3))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/settings"), Settings(12))).StatusCode);

        var preview = await t.GetAsync(t.Owner, "/privacy/retention");
        Assert.Equal(1, preview.GetProperty("customers").GetInt32());
        var run = await Body(await t.Owner.PostAsync(t.Path("/privacy/retention/run"), null));
        Assert.Equal(1, run.GetProperty("customers").GetInt32());

        var names = (await t.GetAsync(t.Owner, "/customers")).GetProperty("items").EnumerateArray().Select(c => c.GetProperty("name").GetString()).ToList();
        Assert.Contains("Yeni Müşteri", names);
        Assert.DoesNotContain("Eski Müşteri", names);
        Assert.Contains(CustomerEndpointsAnonymousName, names);
        Assert.Equal(0, (await t.GetAsync(t.Owner, "/privacy/retention")).GetProperty("customers").GetInt32());

        // KVK-05: elle çalıştırma ve ayar değişikliği denetim kaydında.
        var labels = (await t.GetAsync(t.Owner, "/audit")).GetProperty("items").EnumerateArray().Select(a => a.GetProperty("label").GetString()).ToList();
        Assert.Contains("Saklama süresi elle uygulandı", labels);
        Assert.Contains("İşletme ayarları değiştirildi", labels);
    }

    private const string CustomerEndpointsAnonymousName = "Anonim müşteri";

    [Fact]
    public async Task Denetim_kaydi_degisiklikleri_girisleri_ve_yetkisiz_denemeleri_tutar()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday))).First();
        var id = (await Body(await t.BookPublicAsync(service, slot))).GetProperty("id").GetInt32(); // widget: denetim dışı
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/bookings/{id}/cancel"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.GetAsync(t.Path($"/reports/export?kind=bookings&from={DateTime.Today:yyyy-MM-dd}&to={DateTime.Today.AddDays(10):yyyy-MM-dd}"))).StatusCode);

        // Personel: denetim kaydını göremez; ayar değiştirme denemesi "yetkisiz" olarak kaydedilir.
        await t.Owner.PostAsJsonAsync(t.Path("/users"), new { email = $"personel@{t.Slug}.test", name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" });
        var staff = await fx.LoginAsync($"personel@{t.Slug}.test", ApiFixture.OwnerPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(t.Path("/audit"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PutAsJsonAsync(t.Path("/settings"), new { name = "x" })).StatusCode);
        // Hatalı şifre: işletmenin kaydına düşer.
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous().PostAsJsonAsync("/api/auth/login", new { email = $"personel@{t.Slug}.test", password = "yanlis-sifre" })).StatusCode);

        var items = (await t.GetAsync(t.Owner, "/audit")).GetProperty("items").EnumerateArray().ToList();
        var cancel = items.Single(a => a.GetProperty("label").GetString() == "Rezervasyon iptal edildi");
        Assert.Equal(id.ToString(), cancel.GetProperty("entityId").GetString());
        Assert.StartsWith("sahip@", cancel.GetProperty("actor").GetString());
        Assert.Contains(items, a => a.GetProperty("label").GetString() == "Rapor / liste dışa aktarıldı (CSV)" && a.GetProperty("path").GetString()!.Contains("kind=bookings"));
        Assert.Contains(items, a => a.GetProperty("label").GetString() == "Yetkisiz deneme: İşletme ayarları değiştirildi"
                                    && a.GetProperty("actor").GetString() == $"personel@{t.Slug}.test");
        Assert.Contains(items, a => a.GetProperty("label").GetString() == "Hatalı giriş denemesi");
        Assert.Contains(items, a => a.GetProperty("label").GetString() == "Giriş yapıldı");
        Assert.DoesNotContain(items, a => a.GetProperty("label").GetString() == "Rezervasyon eklendi"); // müşteri işlemi
    }

    // ------------------------------------------------------------------ REZ-11: bekleme listesi

    [Fact]
    public async Task Dolu_gune_bekleme_listesi_iptalde_haber_verilir_rezervasyonla_kapanir()
    {
        var t = await fx.CreateTenantAsync("halisaha");
        var krampon = (await t.GetAsync(t.Owner, "/resource-types")).EnumerateArray().First(x => x.GetProperty("name").GetString() == "Krampon").GetProperty("id").GetInt32();
        var service = (await Body(await t.Owner.PostAsJsonAsync(t.Path("/services"), new
        {
            name = "Turnuva", durationMinutes = 60, slotStepMinutes = 60, requirements = new[] { new { resourceTypeId = krampon, quantity = 20 } }
        }))).GetProperty("id").GetInt32();
        var day = ApiFixture.Next(DayOfWeek.Saturday);
        // O gün tek saatlik (özel gün) ve o saat dolu.
        await t.Owner.PutAsJsonAsync(t.Path("/special-hours"), new { date = day, intervals = new[] { new { start = "10:00:00", end = "11:00:00" } } });
        var slot = Assert.Single(await t.SlotsAsync(service, day));
        var booking = await Body(await t.BookPublicAsync(service, slot, phone: "0555 801 00 01"));
        var anon = fx.Anonymous();
        var full = await t.GetAsync(anon, $"/services/{service}/full-days?from={day:yyyy-MM-dd}&to={day.AddDays(1):yyyy-MM-dd}");
        Assert.Equal([day.ToString("yyyy-MM-dd")], full.EnumerateArray().Select(d => d.GetString()));
        Assert.True((await t.GetAsync(anon, "/widget")).GetProperty("waitlist").GetBoolean());

        object Join(DateOnly date, int? consent) => new
        {
            serviceId = service, date, customerName = "Bekleyen Kişi", customerPhone = "0555 801 00 02", consentVersion = consent
        };
        var version = (await t.GetAsync(anon, "/widget")).GetProperty("privacyNoticeVersion").GetInt32();
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsJsonAsync(t.Path("/waitlist"), Join(day, null))).StatusCode);
        var other = await anon.PostAsJsonAsync(t.Path("/waitlist"), Join(day.AddDays(1), version)); // ertesi gün boş
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);
        Assert.Equal("has_slots", (await Body(other)).GetProperty("code").GetString());
        var joined = await anon.PostAsJsonAsync(t.Path("/waitlist"), Join(day, version));
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        Assert.Equal(1, (await Body(joined)).GetProperty("waiting").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await anon.PostAsJsonAsync(t.Path("/waitlist"), Join(day, version))).StatusCode); // tekrar: tek kayıt
        var list = (await t.GetAsync(t.Owner, "/waitlist")).EnumerateArray().ToList();
        Assert.Equal("Waiting", Assert.Single(list).GetProperty("status").GetString());

        // İptal yer açar: o saat sıradaki (tek) bekleyene süreli olarak ayrılır ve ona onay bağlantısı gider (REZ-13).
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/bookings/{booking.GetProperty("id").GetInt32()}/cancel"), null)).StatusCode);
        list = (await t.GetAsync(t.Owner, "/waitlist")).EnumerateArray().ToList();
        var offered = Assert.Single(list);
        Assert.Equal("Offered", offered.GetProperty("status").GetString());
        Assert.Equal(slot, offered.GetProperty("holdStart").GetDateTime());
        var messages = (await t.GetAsync(t.Owner, "/notifications")).GetProperty("items").EnumerateArray()
            .Where(n => n.GetProperty("kind").GetString() == "WaitlistHoldOffered").ToList();
        var sms = Assert.Single(messages);
        Assert.Contains("ayrıldı", sms.GetProperty("body").GetString());
        Assert.Equal(JsonValueKind.Null, sms.GetProperty("bookingCode").ValueKind);
        var token = HoldToken(sms.GetProperty("body").GetString()!);

        // Ayrılan saat başkasına dolu görünür.
        Assert.Empty(await t.SlotsAsync(service, day));
        Assert.Equal(HttpStatusCode.Conflict, (await t.BookPublicAsync(service, slot, phone: "0555 801 00 03")).StatusCode);

        // Bekleyen kişi bağlantıdan onaylayınca rezervasyon oluşur ve kaydı kapanır.
        var info = await Body(await anon.GetAsync($"/api/waitlist-holds/{token}"));
        Assert.Equal("active", info.GetProperty("status").GetString());
        Assert.Equal(slot, info.GetProperty("start").GetDateTime());
        var claim = await anon.PostAsync($"/api/waitlist-holds/{token}", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        Assert.False(string.IsNullOrEmpty((await Body(claim)).GetProperty("code").GetString()));
        var again = await anon.PostAsync($"/api/waitlist-holds/{token}", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("already_booked", (await Body(again)).GetProperty("code").GetString());
        Assert.Empty((await t.GetAsync(t.Owner, "/waitlist")).EnumerateArray());
        var closed = (await t.GetAsync(t.Owner, "/waitlist?includeClosed=true")).EnumerateArray().ToList();
        Assert.Equal("Booked", Assert.Single(closed).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path($"/waitlist/{closed[0].GetProperty("id").GetInt32()}"))).StatusCode);
    }

    /// <summary>REZ-13: mesajdaki kısa onay bağlantısının anahtarı (…/b#ANAHTAR).</summary>
    public static string HoldToken(string body) =>
        System.Text.RegularExpressions.Regex.Match(body, @"/b#([A-Za-z0-9]{12})\b").Groups[1].Value is { Length: 12 } k
            ? k : throw new Xunit.Sdk.XunitException($"Onay bağlantısı bulunamadı: {body}");

    // ------------------------------------------------------------------ ÇAL-05: özel çalışma saatleri

    [Fact]
    public async Task Ozel_gun_saatleri_musaitligi_daraltir_ve_kapali_gunu_acar()
    {
        var t = await fx.CreateTenantAsync("berber");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var saturday = ApiFixture.Next(DayOfWeek.Saturday);
        var before = await t.SlotsAsync(service, saturday);
        var late = before.Last();
        Assert.True(late.Hour >= 13);
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, late)).StatusCode);

        // Arife: tüm işletme 09:00–13:00. Saatin dışında kalan rezervasyon iptal edilmez, uyarı döner.
        var put = await t.Owner.PutAsJsonAsync(t.Path("/special-hours"), new
        {
            resourceId = (int?)null, date = saturday, note = "Arife", intervals = new[] { new { start = "09:00:00", end = "13:00:00" } }
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Single((await Body(put)).GetProperty("conflictingBookingIds").EnumerateArray());
        var after = await t.SlotsAsync(service, saturday);
        Assert.NotEmpty(after);
        Assert.All(after, s => Assert.True(s.TimeOfDay <= TimeSpan.FromHours(12.5)));

        // Aynı gün yeniden kaydedilince eski aralıkların yerine geçer; liste gruplu döner.
        await t.Owner.PutAsJsonAsync(t.Path("/special-hours"), new
        {
            resourceId = (int?)null, date = saturday, intervals = new[] { new { start = "10:00:00", end = "12:00:00" }, new { start = "14:00:00", end = "16:00:00" } }
        });
        var list = await t.GetAsync(t.Owner, $"/special-hours?from={saturday:yyyy-MM-dd}&to={saturday:yyyy-MM-dd}");
        Assert.Equal(2, Assert.Single(list.EnumerateArray()).GetProperty("intervals").GetArrayLength());

        // Berber Pazartesi kapalı; kaynağa özel saat günü açar.
        var monday = saturday.AddDays(2);
        Assert.Empty(await t.SlotsAsync(service, monday));
        var resourceId = (await t.GetAsync(t.Owner, "/resources")).EnumerateArray().First().GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path("/special-hours"), new
        {
            resourceId, date = monday, intervals = new[] { new { start = "11:00:00", end = "15:00:00" } }
        })).StatusCode);
        Assert.NotEmpty(await t.SlotsAsync(service, monday));

        // Doğrulama, yetki ve silme
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path("/special-hours"), new
        {
            resourceId = (int?)null, date = saturday, intervals = Array.Empty<object>()
        })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path($"/special-hours?date={saturday:yyyy-MM-dd}"))).StatusCode);
        Assert.InRange((await t.SlotsAsync(service, saturday)).Count, before.Count - 1, before.Count); // normale döndü (dolu slot hariç)
        Assert.Equal(HttpStatusCode.NotFound, (await t.Owner.DeleteAsync(t.Path($"/special-hours?date={saturday:yyyy-MM-dd}"))).StatusCode);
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
