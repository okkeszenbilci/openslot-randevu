using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Destek talepleri: işletme panelden açar ve yazar; platform yöneticisi konsoldan yanıtlar ve kapatır.</summary>
[Collection(ApiCollection.Name)]
public class SupportTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Destek_talebi_isletme_ve_konsol_arasinda_yazisilir()
    {
        var t = await fx.CreateTenantAsync("berber", "destek");
        var admin = await fx.AdminAsync();
        var subject = $"Site açılmıyor {Guid.NewGuid():N}"[..30];

        // İletişim kutusu ayardan; talep yok.
        var page = await Body(await t.Owner.GetAsync(t.Path("/support")));
        Assert.Equal("destek@openslot.test", page.GetProperty("contact").GetProperty("email").GetString());
        Assert.Equal("905551112233", page.GetProperty("contact").GetProperty("whatsapp").GetString());
        Assert.Equal(0, page.GetProperty("tickets").GetArrayLength());

        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PostAsJsonAsync(t.Path("/support"), new { category = "uzay", subject, body = "x" })).StatusCode);
        var created = await t.Owner.PostAsJsonAsync(t.Path("/support"), new { category = "website", subject, body = "Merhaba, sitem açılmıyor." });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Body(created)).GetProperty("id").GetInt32();
        Assert.Contains($"→ destek@openslot.test: OpenSlot destek: {subject}", fx.ServerLog);

        // Konsolda Açık olarak görünür; sayaç en az 1.
        var open = (await Body(await admin.GetAsync("/api/admin/support?status=open"))).EnumerateArray().First(x => x.GetProperty("id").GetInt32() == id);
        Assert.Equal("open", open.GetProperty("status").GetString());
        Assert.Equal(t.Slug, open.GetProperty("tenantSlug").GetString());
        Assert.True((await Body(await admin.GetAsync("/api/admin/support/open-count"))).GetProperty("count").GetInt32() >= 1);

        // Başka işletme bu talebi göremez ve yazamaz.
        var other = await fx.CreateTenantAsync("berber", "destek-baska");
        Assert.Equal(HttpStatusCode.NotFound, (await other.Owner.GetAsync(other.Path($"/support/{id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Owner.PostAsJsonAsync(other.Path($"/support/{id}/messages"), new { body = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.Owner.GetAsync(t.Path($"/support/{id}"))).StatusCode);

        // Yönetici yanıtlar: Yanıtlandı, işletmede okunmamış 1, yanıt e-postası talebi açana gider.
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/admin/support/{id}/messages", new { body = "Sitenizi açtık, kontrol eder misiniz?" })).StatusCode);
        Assert.Contains($"→ sahip@{t.Slug}.test: Destek talebinize yanıt verdik: {subject}", fx.ServerLog);
        Assert.Equal(1, (await Body(await t.Owner.GetAsync(t.Path("/support/unread")))).GetProperty("count").GetInt32());
        var detail = await Body(await t.Owner.GetAsync(t.Path($"/support/{id}")));
        Assert.Equal("answered", detail.GetProperty("status").GetString());
        Assert.Equal(2, detail.GetProperty("messages").GetArrayLength());
        Assert.True(detail.GetProperty("messages")[1].GetProperty("fromPlatform").GetBoolean());
        Assert.Equal(0, (await Body(await t.Owner.GetAsync(t.Path("/support/unread")))).GetProperty("count").GetInt32());

        // Kapatılır; işletme yazınca yeniden Açık.
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/support/{id}/close", null)).StatusCode);
        Assert.Equal("closed", (await Body(await admin.GetAsync($"/api/admin/support/{id}"))).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PostAsJsonAsync(t.Path($"/support/{id}/messages"), new { body = "Hâlâ açılmıyor." })).StatusCode);
        var again = await Body(await admin.GetAsync($"/api/admin/support/{id}"));
        Assert.Equal("open", again.GetProperty("status").GetString());
        Assert.Equal(3, again.GetProperty("messages").GetArrayLength());
        Assert.Equal($"sahip@{t.Slug}.test", again.GetProperty("owner").GetProperty("email").GetString());
    }

    [Fact]
    public async Task Gunde_en_fazla_20_talep()
    {
        var t = await fx.CreateTenantAsync("berber", "destek-sinir");
        for (var i = 0; i < 20; i++)
            Assert.Equal(HttpStatusCode.Created, (await t.Owner.PostAsJsonAsync(t.Path("/support"), new { category = "general", subject = $"Soru {i}", body = "Soru" })).StatusCode);
        var res = await t.Owner.PostAsJsonAsync(t.Path("/support"), new { category = "general", subject = "Soru 21", body = "Soru" });
        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
        Assert.Contains("20", (await Body(res)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Isletme_silinince_talepleri_de_silinir()
    {
        var t = await fx.CreateTenantAsync("berber", "destek-sil");
        Assert.Equal(HttpStatusCode.Created, (await t.Owner.PostAsJsonAsync(t.Path("/support"), new { category = "general", subject = "Soru", body = "Soru" })).StatusCode);
        var admin = await fx.AdminAsync();
        var id = (await Body(await admin.GetAsync("/api/admin/tenants"))).EnumerateArray().First(x => x.GetProperty("slug").GetString() == t.Slug).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/tenants/{id}/suspend", new { reason = "test" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/tenants/{id}?confirm={t.Slug}")).StatusCode);
    }

    [Fact]
    public async Task Telefonu_olmayan_kullanici_girisinde_telefonunu_ekler()
    {
        // Yönetici konsolundan açılan işletmenin sahibinin telefonu yoktur (kayıt formundan gelmedi).
        var t = await fx.CreateTenantAsync("berber", "telefon");
        var me = await Body(await t.Owner.GetAsync("/api/auth/me"));
        Assert.Equal(JsonValueKind.Null, me.GetProperty("user").GetProperty("phone").ValueKind);

        var bad = await t.Owner.PutAsJsonAsync("/api/auth/me/phone", new { phone = "0555 12" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("telefon", (await Body(bad)).GetProperty("error").GetString());

        var ok = await t.Owner.PutAsJsonAsync("/api/auth/me/phone", new { phone = " 0555 987 65 43 " });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("0555 987 65 43", (await Body(ok)).GetProperty("phone").GetString());

        // Sonraki girişte telefon oturum bilgisinde gelir; panel bir daha sormaz.
        var login = await fx.Anonymous().PostAsJsonAsync("/api/auth/login", new { email = $"sahip@{t.Slug}.test", password = ApiFixture.OwnerPassword });
        Assert.Equal("0555 987 65 43", (await Body(login)).GetProperty("user").GetProperty("phone").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous().PutAsJsonAsync("/api/auth/me/phone", new { phone = "0555 987 65 43" })).StatusCode);
    }

    [Fact]
    public async Task Yonetici_isletme_acarken_sahibin_telefonunu_verebilir()
    {
        var admin = await fx.AdminAsync();
        var slug = $"tel-{Guid.NewGuid().ToString("N")[..8]}";
        var bad = await admin.PostAsJsonAsync("/api/tenants", new { name = "Telefonlu", slug, ownerEmail = $"sahip@{slug}.test", ownerName = "Sahip", ownerPassword = ApiFixture.OwnerPassword, ownerPhone = "12" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var ok = await admin.PostAsJsonAsync("/api/tenants", new { name = "Telefonlu", slug, ownerEmail = $"sahip@{slug}.test", ownerName = "Sahip", ownerPassword = ApiFixture.OwnerPassword, ownerPhone = "0555 111 22 33" });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var login = await fx.Anonymous().PostAsJsonAsync("/api/auth/login", new { email = $"sahip@{slug}.test", password = ApiFixture.OwnerPassword });
        Assert.Equal("0555 111 22 33", (await Body(login)).GetProperty("user").GetProperty("phone").GetString());
    }
}
