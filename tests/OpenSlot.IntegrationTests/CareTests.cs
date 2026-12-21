using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Tekrarlayan randevu (REZ-12), seans paketi (PKT-01), iCal akışı (TAK-01), değerlendirme (DEĞ-01).</summary>
[Collection(ApiCollection.Name)]
public class CareTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<int> CustomerIdAsync(TestTenant t, string phone) =>
        (await t.GetAsync(t.Owner, $"/customers?q={phone}")).GetProperty("items")[0].GetProperty("id").GetInt32();

    [Fact]
    public async Task Haftalik_seri_dolu_haftayi_atlar_ve_kalanini_toplu_iptal_eder()
    {
        var t = await fx.CreateTenantAsync("klinik", "seri");
        var service = await t.ServiceIdAsync("Muayene");
        var first = ApiFixture.Next(DayOfWeek.Tuesday);
        var start = (await t.SlotsAsync(service, first)).First();

        // Üçüncü hafta aynı saatte iki doktor da dolu: seri o haftayı atlamalı.
        var blocked = start.AddDays(14);
        foreach (var phone in new[] { "0555 300 00 01", "0555 300 00 02" })
            Assert.Equal(HttpStatusCode.Created, (await t.Owner.PostAsJsonAsync(t.Path("/bookings"),
                new { serviceId = service, start = blocked, customerName = "Dolu", customerPhone = phone })).StatusCode);

        var res = await t.Owner.PostAsJsonAsync(t.Path("/bookings/series"), new
        {
            serviceId = service, start, customerName = "Seri Hasta", customerPhone = "0555 300 00 09", intervalDays = 7, count = 4
        });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var body = await Body(res);
        var created = body.GetProperty("created").EnumerateArray().Select(c => c.GetProperty("start").GetDateTime()).ToList();
        Assert.Equal([start, start.AddDays(7), start.AddDays(21)], created);
        var skipped = body.GetProperty("skipped").EnumerateArray().Single();
        Assert.Equal(blocked, skipped.GetProperty("start").GetDateTime());

        // Geçersiz istek hiç tekrar denemez.
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PostAsJsonAsync(t.Path("/bookings/series"), new
        {
            serviceId = service, start, customerName = "X", customerPhone = "0555 300 00 10", intervalDays = 7, count = 1
        })).StatusCode);

        var seriesId = body.GetProperty("seriesId").GetString();
        var cancel = await Body(await t.Owner.PostAsync(t.Path($"/bookings/series/{seriesId}/cancel"), null));
        Assert.Equal(3, cancel.GetProperty("cancelled").GetInt32());
        var left = (await t.GetAsync(t.Owner, $"/bookings?from={first:yyyy-MM-dd}&to={first.AddDays(30):yyyy-MM-dd}&q=Seri"))
            .EnumerateArray().Select(b => b.GetProperty("status").GetString()).Distinct();
        Assert.Equal(["Cancelled"], left);
    }

    [Fact]
    public async Task Seans_paketi_her_rezervasyonda_hak_duser_iptalde_geri_verir()
    {
        var t = await fx.CreateTenantAsync("klinik", "paket");
        var service = await t.ServiceIdAsync("Muayene");
        var day = ApiFixture.Next(DayOfWeek.Wednesday);
        var slots = await t.SlotsAsync(service, day);
        const string phone = "0555 400 00 01";

        // Müşteri kartı ilk rezervasyonla oluşur (paket yokken hak düşmez).
        var firstRes = await t.BookPublicAsync(service, slots[0], phone: phone);
        Assert.Equal(HttpStatusCode.Created, firstRes.StatusCode);
        var customer = await CustomerIdAsync(t, "5554000001");

        var pkg = await t.Owner.PostAsJsonAsync(t.Path($"/customers/{customer}/packages"), new { name = "2 seans", sessions = 2, serviceId = service });
        Assert.Equal(HttpStatusCode.Created, pkg.StatusCode);
        var packageId = (await Body(pkg)).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[2], phone: phone)).StatusCode);
        var b3 = await t.BookPublicAsync(service, slots[4], phone: phone);
        var b4 = await t.BookPublicAsync(service, slots[6], phone: phone);
        Assert.Equal(HttpStatusCode.Created, b4.StatusCode); // hak bitince rezervasyon yine alınır, paketsiz

        var packages = await t.GetAsync(t.Owner, $"/customers/{customer}/packages");
        Assert.Equal(2, packages[0].GetProperty("used").GetInt32());
        Assert.Equal(0, packages[0].GetProperty("left").GetInt32());
        Assert.Equal(0, (await t.GetAsync(t.Owner, $"/customers?q=5554000001")).GetProperty("items")[0].GetProperty("packageLeft").GetInt32());

        // İptal edilen seans pakete geri döner.
        var id3 = (await Body(b3)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/bookings/{id3}/cancel"), null)).StatusCode);
        Assert.Equal(1, (await t.GetAsync(t.Owner, $"/customers/{customer}/packages"))[0].GetProperty("left").GetInt32());

        // Kullanılmış paket silinmez; geçersiz seans sayısı reddedilir.
        Assert.Equal(HttpStatusCode.Conflict, (await t.Owner.DeleteAsync(t.Path($"/customers/{customer}/packages/{packageId}"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PostAsJsonAsync(t.Path($"/customers/{customer}/packages"),
            new { name = "Hatalı", sessions = 0 })).StatusCode);
    }

    [Fact]
    public async Task Kaynak_takvimi_ical_olarak_abone_olunur_ve_kapatilabilir()
    {
        var t = await fx.CreateTenantAsync("klinik", "ical");
        var service = await t.ServiceIdAsync("Muayene");
        var day = ApiFixture.Next(DayOfWeek.Thursday);
        var doctor = (await t.GetAsync(t.Owner, "/resources")).EnumerateArray().First(r => r.GetProperty("type").GetString() == "Doktor");
        var doctorId = doctor.GetProperty("id").GetInt32();
        var booked = await Body(await t.Owner.PostAsJsonAsync(t.Path("/bookings"), new
        {
            serviceId = service, start = (await t.SlotsAsync(service, day)).First(), customerName = "Takvim; Hasta, Bey",
            customerPhone = "0555 500 00 01", preferredResourceIds = new[] { doctorId }
        }));

        Assert.False((await t.GetAsync(t.Owner, $"/resources/{doctorId}/calendar-feed")).GetProperty("enabled").GetBoolean());
        var feed = await Body(await t.Owner.PostAsync(t.Path($"/resources/{doctorId}/calendar-feed"), null));
        var url = new Uri(feed.GetProperty("url").GetString()!);
        Assert.StartsWith("webcal://", feed.GetProperty("webcal").GetString());

        var anon = fx.Anonymous();
        var res = await anon.GetAsync(url.PathAndQuery);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/calendar", res.Content.Headers.ContentType?.MediaType);
        var ics = await res.Content.ReadAsStringAsync();
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", ics);
        Assert.Contains($"UID:openslot-booking-{booked.GetProperty("id").GetInt32()}", ics);
        Assert.Contains("Takvim\\; Hasta\\, Bey", ics); // RFC 5545 kaçışı
        Assert.All(ics.Split("\r\n"), line => Assert.True(System.Text.Encoding.UTF8.GetByteCount(line) <= 75, line));

        // Kapatılınca eski adres çalışmaz.
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path($"/resources/{doctorId}/calendar-feed"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync(url.PathAndQuery)).StatusCode);
    }

    [Fact]
    public async Task Gecmis_randevu_bir_kez_degerlendirilir_ve_ortalamaya_yansir()
    {
        var t = await fx.CreateTenantAsync("klinik", "degerlendirme");
        var service = await t.ServiceIdAsync("Muayene");
        var day = ApiFixture.Next(DayOfWeek.Monday);
        var booking = await Body(await t.BookPublicAsync(service, (await t.SlotsAsync(service, day)).First(), phone: "0555 600 00 01"));
        var id = booking.GetProperty("id").GetInt32();

        var link = (await Body(await t.Owner.PostAsync(t.Path($"/bookings/{id}/review-link"), null))).GetProperty("url").GetString()!;
        Assert.Matches(@"/d#[A-Za-z0-9]{12}$", link);   // SMS'e sığan kısa bağlantı
        var token = link[(link.IndexOf('#') + 1)..];
        var anon = fx.Anonymous();
        // Kısa adres değerlendirme sayfasını açar.
        Assert.Contains("review.js", await (await anon.GetAsync("/d")).Content.ReadAsStringAsync());

        // Randevu bitmeden değerlendirilemez.
        Assert.True((await Body(await anon.GetAsync($"/api/reviews/{token}"))).GetProperty("notYet").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await anon.PostAsJsonAsync($"/api/reviews/{token}", new { rating = 5 })).StatusCode);

        // Randevuyu iki hafta geriye taşı (değerlendirme penceresi: bitişten sonraki 30 gün).
        await fx.ExecuteSqlAsync("UPDATE Bookings SET Start = DATEADD(DAY, -14, Start), [End] = DATEADD(DAY, -14, [End]) WHERE Id = @id", ("@id", id));
        var info = await Body(await anon.GetAsync($"/api/reviews/{token}"));
        Assert.True(info.GetProperty("open").GetBoolean());
        Assert.Equal("Ayşe", info.GetProperty("firstName").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsJsonAsync($"/api/reviews/{token}", new { rating = 6 })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await anon.PostAsJsonAsync($"/api/reviews/{token}", new { rating = 4, comment = "Güzeldi" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await anon.PostAsJsonAsync($"/api/reviews/{token}", new { rating = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/api/reviews/{new string('a', 43)}")).StatusCode);

        var summary = await t.GetAsync(t.Owner, "/reviews");
        Assert.Equal(1, summary.GetProperty("count").GetInt32());
        Assert.Equal(4, summary.GetProperty("average").GetDouble());
        Assert.Equal("Güzeldi", summary.GetProperty("items")[0].GetProperty("comment").GetString());
        var listed = await t.GetAsync(t.Owner, $"/bookings?q=Ayşe&from={day.AddDays(-30):yyyy-MM-dd}&to={day:yyyy-MM-dd}");
        Assert.Equal(4, listed.EnumerateArray().Single(b => b.GetProperty("id").GetInt32() == id).GetProperty("reviewRating").GetInt32());
    }
}
