using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Randevu sistemi paketleri: Ücretsiz sınırları, deneme bitişi, eski koşullar, Pro ödemesi ve bilgi e-postaları.</summary>
[Collection("api")]
public class PlanTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<int> IdAsync(TestTenant t) =>
        (await Body(await (await fx.AdminAsync()).GetAsync("/api/admin/tenants"))).EnumerateArray()
            .First(x => x.GetProperty("slug").GetString() == t.Slug).GetProperty("id").GetInt32();

    private async Task SetPlanAsync(int id, string plan, DateOnly? until = null) =>
        Assert.Equal(HttpStatusCode.OK, (await (await fx.AdminAsync()).PutAsJsonAsync($"/api/admin/tenants/{id}/plan", new { plan, until })).StatusCode);

    private static async Task AssertPlanRefusalAsync(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Equal("plan", (await Body(r)).GetProperty("code").GetString());
    }

    private async Task WaitLogAsync(string text)
    {
        for (var i = 0; i < 60 && !fx.ServerLog.Contains(text); i++) await Task.Delay(250);
        Assert.Contains(text, fx.ServerLog);
    }

    [Fact]
    public async Task Deneme_bitince_sinirlar_baslar_kayitlar_durur_Pro_acilinca_hepsi_geri_gelir()
    {
        var t = await fx.CreateTenantAsync("berber", "deneme", openSite: false);
        var id = await IdAsync(t);
        var plan = await t.GetAsync(t.Owner, "/plan");
        Assert.Equal("trial", plan.GetProperty("plan").GetString());
        Assert.True(plan.GetProperty("isPro").GetBoolean());

        var resources = (await t.GetAsync(t.Owner, "/resources")).EnumerateArray().ToList();
        Assert.All(resources, r => Assert.False(r.GetProperty("locked").GetBoolean()));
        var type = resources.GroupBy(r => r.GetProperty("resourceTypeId").GetInt32()).First(g => g.Count() > 1);
        var typeId = type.Key;
        var ids = type.Select(r => r.GetProperty("id").GetInt32()).ToList();

        // Deneme dün bitti.
        await SetPlanAsync(id, "trial", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2));
        plan = await t.GetAsync(t.Owner, "/plan");
        Assert.False(plan.GetProperty("isPro").GetBoolean());
        Assert.Equal(0, plan.GetProperty("daysLeft").GetInt32());
        Assert.True(plan.GetProperty("lockedResources").GetInt32() >= 1);

        // Müşterinin sitede gördüğü kişiler (ekip, en kalabalık tür).
        async Task<List<int>> WidgetIds() => (await Body(await fx.Anonymous().GetAsync(t.Path("/site")))).GetProperty("team").GetProperty("members")
            .EnumerateArray().Select(r => r.GetProperty("id").GetInt32()).Where(ids.Contains).ToList();
        foreach (var locked in type.Skip(1))
            Assert.DoesNotContain(locked.GetProperty("name").GetString()!, await fx.Anonymous().GetStringAsync(t.Path("/widget")));
        Assert.Equal([ids[0]], await WidgetIds());

        // Hangisinin açık kalacağını işletme seçer; kaynaklar silinmez, pasife de alınmaz.
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PostAsync(t.Path($"/resources/{ids[1]}/keep-open"), null)).StatusCode);
        Assert.Equal([ids[1]], await WidgetIds());
        var now = (await t.GetAsync(t.Owner, "/resources")).EnumerateArray().Where(r => ids.Contains(r.GetProperty("id").GetInt32())).ToList();
        Assert.All(now, r => Assert.True(r.GetProperty("isActive").GetBoolean()));
        Assert.Equal(ids.Count - 1, now.Count(r => r.GetProperty("locked").GetBoolean()));

        // Yeni randevu yalnızca açık kaynağa düşer; aynı saate ikincisi sığmaz.
        var service = (await t.GetAsync(t.Owner, "/services"))[0].GetProperty("id").GetInt32();
        var day = ApiFixture.Next(DayOfWeek.Wednesday);
        var slot = (await t.GetAsync(t.Owner, $"/services/{service}/availability?date={day:yyyy-MM-dd}"))[0].GetProperty("start").GetString();
        object Dto(string phone) => new { serviceId = service, start = slot, customerName = "Paket Test", customerPhone = phone };
        var first = await t.Owner.PostAsJsonAsync(t.Path("/bookings"), Dto("0555 900 00 01"));
        Assert.True(first.IsSuccessStatusCode, await first.Content.ReadAsStringAsync());
        Assert.False((await t.Owner.PostAsJsonAsync(t.Path("/bookings"), Dto("0555 900 00 02"))).IsSuccessStatusCode);

        // Sınırlar: ikinci aktif kaynak, raporlar, yeni seans paketi, SMS. Var olan kaynağın adı değiştirilebilir.
        await AssertPlanRefusalAsync(await t.Owner.PostAsJsonAsync(t.Path("/resources"), new { resourceTypeId = typeId, name = "Fazladan" }));
        await AssertPlanRefusalAsync(await t.Owner.GetAsync(t.Path("/reports/occupancy")));
        await AssertPlanRefusalAsync(await t.Owner.GetAsync(t.Path("/reports/export?kind=daily")));
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.GetAsync(t.Path("/reports/export?kind=bookings"))).StatusCode);
        var customer = (await t.GetAsync(t.Owner, "/customers?q=9000001")).GetProperty("items")[0].GetProperty("id").GetInt32();
        await AssertPlanRefusalAsync(await t.Owner.PostAsJsonAsync(t.Path($"/customers/{customer}/packages"), new { name = "5 seans", sessions = 5 }));
        await AssertPlanRefusalAsync(await t.Owner.PostAsJsonAsync(t.Path("/sms/test"), new { phone = "0555 900 00 01" }));
        object Edit(bool active) => new { resourceTypeId = typeId, name = "Yeni ad", capacity = 1, bufferMinutes = 0, isActive = active, sortOrder = 5 };
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path($"/resources/{ids[0]}"), Edit(true))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path($"/resources/{ids[0]}"), Edit(false))).StatusCode);
        await AssertPlanRefusalAsync(await t.Owner.PutAsJsonAsync(t.Path($"/resources/{ids[0]}"), Edit(true)));

        // Pro açılınca hepsi geri gelir; ödeme siteden bağımsız kaydedilir.
        await SetPlanAsync(id, "pro");
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path($"/resources/{ids[0]}"), Edit(true))).StatusCode);
        Assert.Equal(ids.Count, (await WidgetIds()).Count);
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.GetAsync(t.Path("/reports/occupancy"))).StatusCode);
        var admin = await fx.AdminAsync();
        var pay = await Body(await admin.GetAsync($"/api/admin/tenants/{id}/site-payments"));
        Assert.Equal("pro", pay.GetProperty("plan").GetString());
        Assert.Equal(399, pay.GetProperty("monthlyPrice").GetDecimal());
        Assert.Equal("unrecorded", pay.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync($"/api/admin/tenants/{id}/site-payments", new { amount = 478.80m, months = 1 })).StatusCode);
        Assert.NotEqual(JsonValueKind.Null, (await t.GetAsync(t.Owner, "/plan")).GetProperty("paidUntil").ValueKind);
    }

    [Fact]
    public async Task Paket_istegi_ve_yonetici_onayi()
    {
        var t = await fx.CreateTenantAsync("berber", "paket", openSite: false);
        var id = await IdAsync(t);
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "prosite" })).StatusCode);
        Assert.Equal("prosite", (await t.GetAsync(t.Owner, "/plan")).GetProperty("requested").GetString());

        await SetPlanAsync(id, "prosite");
        var plan = await t.GetAsync(t.Owner, "/plan");
        Assert.Equal("pro", plan.GetProperty("plan").GetString());
        Assert.Equal("professional", plan.GetProperty("site").GetString());
        Assert.Equal(JsonValueKind.Null, plan.GetProperty("requested").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "prosite" })).StatusCode);

        var admin = await fx.AdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/plan", new { plan = "2" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.PutAsJsonAsync($"/api/admin/tenants/{id}/plan", new { plan = "pro" })).StatusCode);

        // Kendi alan adı bağlıyken sitesiz pakete inilemez.
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync($"/api/admin/tenants/{id}/domains", new { host = $"{t.Slug}.com" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/plan", new { plan = "free" })).StatusCode);
    }

    [Fact]
    public async Task Bilgi_epostalari_bir_kez_gider()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var ending = await fx.CreateTenantAsync("berber", "bitiyor", openSite: false);
        await SetPlanAsync(await IdAsync(ending), "trial", today.AddDays(2));
        var ended = await fx.CreateTenantAsync("berber", "bitti", openSite: false);
        await SetPlanAsync(await IdAsync(ended), "trial", today.AddDays(-1));
        var legacy = await fx.CreateTenantAsync("berber", "eski", openSite: false);
        await SetPlanAsync(await IdAsync(legacy), "legacy", today.AddDays(20));

        await WaitLogAsync($"→ sahip@{ending.Slug}.test: OpenSlot: Pro denemeniz ");
        await WaitLogAsync($"→ sahip@{ended.Slug}.test: OpenSlot: Pro denemeniz bitti");
        await WaitLogAsync($"→ sahip@{legacy.Slug}.test: OpenSlot: Test {legacy.Slug} için bugünkü koşullar");
        await WaitLogAsync($"→ satis@openslot.test: OpenSlot: Test {legacy.Slug} için bugünkü koşullar");

        // Ücretsizde 31 randevu: hiçbir şey durmaz, bir kez haber verilir ve konsolda işaretlenir.
        var free = await fx.CreateTenantAsync("berber", "sinir", openSite: false);
        var freeId = await IdAsync(free);
        await SetPlanAsync(freeId, "free");
        var service = (await free.GetAsync(free.Owner, "/services"))[0].GetProperty("id").GetInt32();
        var day = ApiFixture.Next(DayOfWeek.Wednesday);
        var slot = (await free.GetAsync(free.Owner, $"/services/{service}/availability?date={day:yyyy-MM-dd}"))[0].GetProperty("start").GetString();
        var one = await free.Owner.PostAsJsonAsync(free.Path("/bookings"), new { serviceId = service, start = slot, customerName = "Sınır Test", customerPhone = "0555 900 00 03" });
        Assert.True(one.IsSuccessStatusCode, await one.Content.ReadAsStringAsync());
        await fx.CopyBookingAsync(freeId, 30);
        await WaitLogAsync($"→ sahip@{free.Slug}.test: OpenSlot: bu ay 30 randevuyu geçtiniz");
        var row = (await Body(await (await fx.AdminAsync()).GetAsync("/api/admin/tenants"))).EnumerateArray().First(x => x.GetProperty("id").GetInt32() == freeId);
        Assert.True(row.GetProperty("overFreeLimit").GetBoolean());
        Assert.Equal(31, (await free.GetAsync(free.Owner, "/plan")).GetProperty("bookingsThisMonth").GetInt32());
        var slots = await free.GetAsync(free.Owner, $"/services/{service}/availability?date={day.AddDays(1):yyyy-MM-dd}");
        Assert.True(slots.GetArrayLength() > 0);

        await Task.Delay(4500); // görev iki kez daha çalışır
        foreach (var line in new[] { $"→ sahip@{ending.Slug}.test: OpenSlot: Pro", $"→ sahip@{ended.Slug}.test: OpenSlot: Pro",
                     $"→ sahip@{legacy.Slug}.test: OpenSlot: Test", $"→ sahip@{free.Slug}.test: OpenSlot: bu ay" })
            Assert.Equal(2, fx.ServerLog.Split(line).Length);
    }
}
