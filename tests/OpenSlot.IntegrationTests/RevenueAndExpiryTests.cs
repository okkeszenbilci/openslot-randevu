using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Ciro raporu (RAP-05) ve saati geçen onay taleplerinin otomatik kapanması (HİZ-08).</summary>
[Collection(ApiCollection.Name)]
public class RevenueAndExpiryTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    private static DateTime IstanbulNow => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, ApiFixture.Istanbul).DateTime;

    /// <summary>Rezervasyonu doğrudan geçmişe taşır (API geçmişe rezervasyon almaz).</summary>
    private Task MoveAsync(int bookingId, DateTime start, int minutes = 30) => fx.ExecuteSqlAsync(
        "UPDATE Bookings SET Start = @s, [End] = @e WHERE Id = @id", ("@s", start), ("@e", start.AddMinutes(minutes)), ("@id", bookingId));

    [Fact]
    public async Task Ciro_rezervasyon_anındaki_fiyatla_hesaplanır_paket_satış_gününde_sayılır_ve_yalnızca_sahip_görür()
    {
        var t = await fx.CreateTenantAsync("berber", "ciro");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var price = (await t.GetAsync(t.Owner, "/services")).EnumerateArray()
            .First(s => s.GetProperty("id").GetInt32() == service).GetProperty("price").GetDecimal();
        Assert.True(price > 0);
        var day = ApiFixture.Next(DayOfWeek.Saturday);

        // Her seferinde günün ilk boş saati (saat adımı hizmet süresinden kısa olabilir; ardışık saatler çakışır).
        async Task<int> Book(string phone)
        {
            var start = (await t.SlotsAsync(service, day)).First();
            var res = await t.Owner.PostAsJsonAsync(t.Path("/bookings"),
                new { serviceId = service, start, customerName = "Ciro Müşterisi", customerPhone = phone });
            Assert.True(res.StatusCode == HttpStatusCode.Created, await res.Content.ReadAsStringAsync());
            return (await Body(res)).GetProperty("id").GetInt32();
        }

        var completed1 = await Book("0555 810 00 01");
        var noShow = await Book("0555 810 00 02");
        var completed2 = await Book("0555 810 00 03");
        var unmarked = await Book("0555 810 00 04");
        var cancelled = await Book("0555 810 00 05");

        // Bugün satılan 1.000'lik paket; bu müşterinin sonraki randevusu paketten düşer (ciroya ayrıca girmez).
        var customer = (await t.GetAsync(t.Owner, "/customers?q=8100001")).GetProperty("items")[0].GetProperty("id").GetInt32();
        var pkg = await t.Owner.PostAsJsonAsync(t.Path($"/customers/{customer}/packages"),
            new { name = "5 kesim", sessions = 5, serviceId = service, price = 1000m });
        Assert.Equal(HttpStatusCode.Created, pkg.StatusCode);
        Assert.Equal(1000m, (await Body(pkg)).GetProperty("price").GetDecimal());
        var fromPackage = await Book("0555 810 00 01");

        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/bookings/{cancelled}/cancel"), null)).StatusCode);

        // Hepsi dün: sonuçlar işaretlenebilsin.
        var yesterday = DateOnly.FromDateTime(IstanbulNow).AddDays(-1);
        var ids = new[] { completed1, noShow, completed2, unmarked, cancelled, fromPackage };
        for (var i = 0; i < ids.Length; i++) await MoveAsync(ids[i], yesterday.ToDateTime(new TimeOnly(9 + i, 0)));
        foreach (var (id, status) in new[] { (completed1, "Completed"), (noShow, "NoShow"), (completed2, "Completed"), (fromPackage, "Completed") })
            Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PatchAsJsonAsync(t.Path($"/bookings/{id}/status"), new { status })).StatusCode);

        // Fiyat sonradan değişse de geçmiş ciro değişmez.
        await fx.ExecuteSqlAsync("UPDATE Services SET Price = 99999 WHERE Id = @id", ("@id", service));

        var r = await t.GetAsync(t.Owner, $"/reports/revenue?from={yesterday:yyyy-MM-dd}&to={yesterday.AddDays(1):yyyy-MM-dd}");
        var tt = r.GetProperty("totals");
        Assert.Equal("TRY", r.GetProperty("currency").GetString());
        Assert.Equal(2 * price, tt.GetProperty("realized").GetDecimal());
        Assert.Equal(1000m, tt.GetProperty("packageSales").GetDecimal());
        Assert.Equal(1, tt.GetProperty("packagesSold").GetInt32());
        Assert.Equal(2 * price + 1000m, tt.GetProperty("total").GetDecimal());
        Assert.Equal(price, tt.GetProperty("noShowLoss").GetDecimal());
        Assert.Equal(price, tt.GetProperty("expected").GetDecimal());
        Assert.Equal(price, tt.GetProperty("cancelledValue").GetDecimal());
        Assert.Equal(2, tt.GetProperty("completedPaid").GetInt32());
        Assert.Equal(1, tt.GetProperty("packageSessionsUsed").GetInt32());
        Assert.Equal(price, tt.GetProperty("averageTicket").GetDecimal());
        // Önceki eşit dönemde ciro yok: değişim hesaplanmaz.
        Assert.Equal(0m, r.GetProperty("previousTotal").GetDecimal());
        Assert.Equal(JsonValueKind.Null, r.GetProperty("change").ValueKind);

        var daily = r.GetProperty("daily").EnumerateArray().ToList();
        Assert.Equal(2, daily.Count);
        Assert.Equal(2 * price, daily[0].GetProperty("realized").GetDecimal());
        Assert.Equal(1000m, daily[1].GetProperty("packageSales").GetDecimal());
        var row = r.GetProperty("services").EnumerateArray().Single();
        Assert.Equal(2, row.GetProperty("completed").GetInt32());
        Assert.Equal(1, row.GetProperty("packageSessions").GetInt32());

        var csv = await t.Owner.GetAsync(t.Path($"/reports/export?kind=revenue&from={yesterday:yyyy-MM-dd}&to={yesterday.AddDays(1):yyyy-MM-dd}"));
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Contains("Paket satışı (1 adet)", await csv.Content.ReadAsStringAsync());

        // Personel ciroyu göremez (ne rapor ne dışa aktarım); doluluk raporunu görür.
        await t.Owner.PostAsJsonAsync(t.Path("/users"), new { email = $"personel@{t.Slug}.test", name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" });
        var staff = await fx.LoginAsync($"personel@{t.Slug}.test", ApiFixture.OwnerPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(t.Path("/reports/revenue"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(t.Path("/reports/export?kind=revenue"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(t.Path("/reports/occupancy"))).StatusCode);
    }

    [Fact]
    public async Task Negatif_paket_fiyatı_reddedilir()
    {
        var t = await fx.CreateTenantAsync("berber", "ciro");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday))).First();
        await t.Owner.PostAsJsonAsync(t.Path("/bookings"), new { serviceId = service, start = slot, customerName = "X", customerPhone = "0555 811 00 01" });
        var customer = (await t.GetAsync(t.Owner, "/customers?q=8110001")).GetProperty("items")[0].GetProperty("id").GetInt32();
        var res = await t.Owner.PostAsJsonAsync(t.Path($"/customers/{customer}/packages"), new { name = "Paket", sessions = 3, price = -5m });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Saati_gelen_onay_talebi_otomatik_kapanır_müşteriye_bildirilir_ileri_tarihli_talep_bekler()
    {
        var t = await fx.CreateTenantAsync("berber", "sure");
        var service = await t.ServiceIdAsync("Saç kesimi");
        await fx.ExecuteSqlAsync("UPDATE Services SET RequiresApproval = 1 WHERE Id = @id", ("@id", service));
        var day = ApiFixture.Next(DayOfWeek.Saturday);
        var slots = await t.SlotsAsync(service, day);

        var overdue = await Body(await t.BookPublicAsync(service, slots[0], phone: "0555 820 00 01"));
        var future = await Body(await t.BookPublicAsync(service, slots[1], phone: "0555 820 00 02"));
        Assert.Equal("Pending", overdue.GetProperty("status").GetString());
        var overdueId = overdue.GetProperty("id").GetInt32();
        var futureId = future.GetProperty("id").GetInt32();

        // İlk talebin saati 10 dakika önce başladı.
        var start = IstanbulNow.AddMinutes(-10);
        start = start.AddTicks(-(start.Ticks % TimeSpan.TicksPerMinute));
        await MoveAsync(overdueId, start);

        JsonElement booking = default;
        for (var i = 0; i < 40; i++)
        {
            booking = (await t.GetAsync(t.Owner, $"/bookings?date={DateOnly.FromDateTime(start):yyyy-MM-dd}")).EnumerateArray()
                .Single(b => b.GetProperty("id").GetInt32() == overdueId);
            if (booking.GetProperty("status").GetString() != "Pending") break;
            await Task.Delay(250);
        }
        Assert.Equal("Cancelled", booking.GetProperty("status").GetString());
        Assert.Contains("onaylanmadığı için", booking.GetProperty("cancelReason").GetString());

        var futureNow = (await t.GetAsync(t.Owner, $"/bookings?date={day:yyyy-MM-dd}")).EnumerateArray()
            .Single(b => b.GetProperty("id").GetInt32() == futureId);
        Assert.Equal("Pending", futureNow.GetProperty("status").GetString());

        // Müşteri cevapsız kalmaz: saat geçmiş olsa da iptal bildirimi kuyruğa girer.
        var kinds = (await t.GetAsync(t.Owner, "/notifications")).GetProperty("items").EnumerateArray()
            .Select(n => (n.GetProperty("bookingId").GetInt32(), n.GetProperty("kind").GetString())).ToList();
        Assert.Contains((overdueId, "BookingCancelled"), kinds);
        // "Bugün" ekranında yalnızca ileri tarihli talep onay bekler.
        Assert.Equal(1, (await t.GetAsync(t.Owner, "/today")).GetProperty("counts").GetProperty("pendingApproval").GetInt32());
    }

    [Fact]
    public async Task Bugun_ekrani_onceki_gunlerin_isaretlenmemis_randevularini_da_hatirlatir()
    {
        var t = await fx.CreateTenantAsync("berber", "hatirlat");
        var service = await t.ServiceIdAsync("Saç kesimi");
        var day = ApiFixture.Next(DayOfWeek.Saturday);
        var ids = new List<int>();
        for (var i = 0; i < 13; i++)
        {
            var start = (await t.SlotsAsync(service, day)).First();
            var res = await t.Owner.PostAsJsonAsync(t.Path("/bookings"),
                new { serviceId = service, start, customerName = "Geçmiş Müşteri", customerPhone = $"0555 820 00 {i:00}" });
            Assert.True(res.StatusCode == HttpStatusCode.Created, await res.Content.ReadAsStringAsync());
            ids.Add((await Body(res)).GetProperty("id").GetInt32());
            // Gün dolmasın: her randevu hemen kendi geçmiş gününe taşınır (ilk 11'i 1–11 gün önce).
            var daysAgo = i switch { 11 => 45, 12 => -3, _ => i + 1 };
            await MoveAsync(ids[i], DateOnly.FromDateTime(IstanbulNow).AddDays(-daysAgo).ToDateTime(new TimeOnly(10, 0)));
        }

        async Task<(int Count, List<int> Ids)> Awaiting()
        {
            var today = await t.GetAsync(t.Owner, "/today");
            Assert.Equal(0, today.GetProperty("counts").GetProperty("total").GetInt32()); // bugünün sayısına karışmaz
            return (today.GetProperty("counts").GetProperty("awaitingStatus").GetInt32(),
                today.GetProperty("awaitingStatus").EnumerateArray().Select(b => b.GetProperty("id").GetInt32()).ToList());
        }

        // 45 gün önceki ve ileri tarihli olan girmez; en yeniler önce, en çok 10 tanesi listelenir.
        var (count, list) = await Awaiting();
        Assert.Equal(11, count);
        Assert.Equal(ids.Take(10), list);

        // İşaretlenen listeden çıkar, sıradaki eski randevu yerine gelir.
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PatchAsJsonAsync(t.Path($"/bookings/{ids[0]}/status"), new { status = "Completed" })).StatusCode);
        (count, list) = await Awaiting();
        Assert.Equal(10, count);
        Assert.Equal(ids.Skip(1).Take(10), list);
    }
}
