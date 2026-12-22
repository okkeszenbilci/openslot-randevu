using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>
/// İşletme sitelerinin alan adları: yönetici ekler ve doğrular, site şablonu alan adından işletmeyi bulur,
/// ters vekil yalnızca onaylı alan adlarına sertifika alır. DNS, fixture'daki sabit kayıtlarla taklit edilir.
/// </summary>
[Collection(ApiCollection.Name)]
public class DomainTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<int> TenantIdAsync(HttpClient admin, string slug) =>
        (await Body(await admin.GetAsync("/api/admin/tenants"))).EnumerateArray()
            .First(x => x.GetProperty("slug").GetString() == slug).GetProperty("id").GetInt32();

    /// <summary>Alan adı ekler; kendi alan adı Profesyonel pakette olduğu için önce paket yükseltilir (yönetici değilse reddedilir).</summary>
    private static async Task<HttpResponseMessage> AddAsync(HttpClient c, int tenantId, string host)
    {
        await c.PutAsJsonAsync($"/api/admin/tenants/{tenantId}/site-plan", new { plan = "Professional" });
        return await c.PostAsJsonAsync($"/api/admin/tenants/{tenantId}/domains", new { host });
    }

    [Fact]
    public async Task Yonetici_site_odemesini_kaydeder_donem_uzar_silinince_geri_hesaplanir()
    {
        var t = await fx.CreateTenantAsync("berber", "odeme", openSite: false);
        var admin = await fx.AdminAsync();
        var id = await TenantIdAsync(admin, t.Slug);
        var path = $"/api/admin/tenants/{id}/site-payments";

        // Site kapalıyken ödeme kaydedilmez; owner bu uçlara erişemez.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(path, new { amount = 149, months = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "Basic" })).StatusCode);

        var empty = await Body(await admin.GetAsync(path));
        Assert.Equal("unrecorded", empty.GetProperty("status").GetString());
        Assert.Equal(149, empty.GetProperty("monthlyPrice").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(path, new { amount = 149, months = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(path, new { amount = -1, months = 1 })).StatusCode);

        // İlk ödeme bugünden başlar; ikincisi önceki dönemin bitişinden devam eder.
        var first = await Body(await admin.PostAsJsonAsync(path, new { amount = 447, months = 3, note = "havale" }));
        var from1 = DateOnly.Parse(first.GetProperty("payment").GetProperty("validFrom").GetString()!);
        var until1 = DateOnly.Parse(first.GetProperty("paidUntil").GetString()!);
        Assert.Equal(from1.AddMonths(3).AddDays(-1), until1);
        Assert.Equal("paid", first.GetProperty("status").GetString());
        var second = await Body(await admin.PostAsJsonAsync(path, new { amount = 149, months = 1 }));
        Assert.Equal(until1.AddDays(1), DateOnly.Parse(second.GetProperty("payment").GetProperty("validFrom").GetString()!));

        // Liste ve sahibin "Web sitem" sekmesi bitişi görür.
        var row = (await Body(await admin.GetAsync("/api/admin/tenants"))).EnumerateArray().First(x => x.GetProperty("id").GetInt32() == id);
        Assert.Equal("paid", row.GetProperty("sitePayment").GetString());
        Assert.Equal(second.GetProperty("paidUntil").GetString(), (await Body(await t.Owner.GetAsync(t.Path("/site/addresses")))).GetProperty("paidUntil").GetString());

        // Yanlış kayıt silinir; bitiş kalan kayıtlardan yeniden hesaplanır.
        var secondId = second.GetProperty("payment").GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/site-payments/{secondId}")).StatusCode);
        Assert.Equal(until1.ToString("yyyy-MM-dd"), (await Body(await admin.GetAsync(path))).GetProperty("paidUntil").GetString());
        Assert.True((await Body(await admin.GetAsync("/api/admin/overview"))).TryGetProperty("sitePayments", out _));
    }

    [Fact]
    public async Task Yasal_sayfalar_acilir_eksik_satici_bilgisi_isaretlenir()
    {
        var anon = fx.Anonymous();
        foreach (var page in new[] { "kullanim-kosullari", "gizlilik", "mesafeli-satis" })
        {
            var res = await anon.GetAsync($"/yasal/{page}");
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            var html = await res.Content.ReadAsStringAsync();
            Assert.Contains("Hizmet sağlayıcı", html);
            Assert.Contains("girilmedi]", html);
            Assert.Contains("default-src 'self'", res.Headers.GetValues("Content-Security-Policy").First());
        }
        var overview = await Body(await (await fx.AdminAsync()).GetAsync("/api/admin/overview"));
        Assert.Contains("unvan", overview.GetProperty("legalMissing").EnumerateArray().Select(x => x.GetString()));
    }

    [Fact]
    public async Task Isletme_sahibi_site_paketi_ister_yonetici_acinca_talep_kapanir()
    {
        var t = await fx.CreateTenantAsync("berber", "talep", openSite: false);
        var admin = await fx.AdminAsync();
        var id = await TenantIdAsync(admin, t.Slug);
        // Temel ve Profesyonel yalnızca eski koşullardaki işletmeye satılır.
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "basic" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/plan", new { plan = "legacy" })).StatusCode);
        async Task<JsonElement> Mine() => await Body(await t.Owner.GetAsync(t.Path("/site/addresses")));

        Assert.Equal(JsonValueKind.Null, (await Mine()).GetProperty("requested").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "altin" })).StatusCode);

        // İster: talep görünür, konsolda sayılır.
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "professional" })).StatusCode);
        Assert.Equal("professional", (await Mine()).GetProperty("requested").GetString());
        Assert.Equal("professional", (await Body(await admin.GetAsync($"/api/admin/tenants/{id}/domains"))).GetProperty("requested").GetString());
        Assert.True((await Body(await admin.GetAsync("/api/admin/overview"))).GetProperty("pendingSiteRequests").GetInt32() >= 1);

        // Geri alır, yeniden ister.
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "none" })).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await Mine()).GetProperty("requested").ValueKind);
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "basic" })).StatusCode);

        // Yönetici paketi açınca talep kapanır; aynı paketi yeniden istemek anlamsızdır.
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "Basic" })).StatusCode);
        var after = await Mine();
        Assert.Equal("basic", after.GetProperty("plan").GetString());
        Assert.Equal(JsonValueKind.Null, after.GetProperty("requested").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "basic" })).StatusCode);
    }

    [Fact]
    public async Task Yeni_isletmenin_sitesi_kapali_baslar_ve_yonetici_acar()
    {
        var t = await fx.CreateTenantAsync("berber", "kapali", openSite: false);
        var admin = await fx.AdminAsync();
        var anon = fx.Anonymous();
        var id = await TenantIdAsync(admin, t.Slug);
        var host = $"{t.Slug}.siteler.test";

        // Kapalı: site açılmaz, sertifika alınmaz; sahip adres yerine paketleri görür.
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/api/sites/resolve?host={host}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/internal/domains/check?domain={host}")).StatusCode);
        var mine = await Body(await t.Owner.GetAsync(t.Path("/site/addresses")));
        Assert.Equal("none", mine.GetProperty("plan").GetString());
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("url").ValueKind);
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("subdomain").ValueKind);
        Assert.Equal(JsonValueKind.Object, mine.GetProperty("prices").ValueKind);
        var adminView = await Body(await admin.GetAsync($"/api/admin/tenants/{id}/domains"));
        Assert.Equal("none", adminView.GetProperty("plan").GetString());
        Assert.Equal(JsonValueKind.Null, adminView.GetProperty("setup").GetProperty("siteUrl").ValueKind);
        // Kendi alan adı da eklenemez.
        Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.PostAsJsonAsync(t.Path("/site/domains"), new { host = "kapali-site.test" })).StatusCode);

        // Yönetici Temel'e geçirince açılır; tekrar kapatınca kapanır. Sayısal değer kabul edilmez.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "0" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "Basic" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"/api/sites/resolve?host={host}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"/internal/domains/check?domain={host}")).StatusCode);
        Assert.Equal("basic", (await Body(await t.Owner.GetAsync(t.Path("/site/addresses")))).GetProperty("plan").GetString());

        // Kendi alan adı varken kapatılamaz (site ücretli adreste açık kalmasın diye önce silinir).
        Assert.Equal(HttpStatusCode.Created, (await AddAsync(admin, id, "kapali-site.test")).StatusCode);
        var conflict = await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "None" });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var domainId = (await Body(await admin.GetAsync($"/api/admin/tenants/{id}/domains"))).GetProperty("domains")[0].GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/domains/{domainId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "None" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/api/sites/resolve?host={host}")).StatusCode);
    }

    [Fact]
    public async Task Dogru_sunucuyu_gosteren_alan_adi_dogrulanir_ve_site_bulunur()
    {
        var t = await fx.CreateTenantAsync("berber", "alan");
        var admin = await fx.AdminAsync();
        var anon = fx.Anonymous();
        var id = await TenantIdAsync(admin, t.Slug);

        // Yalnızca platform yöneticisi.
        Assert.Equal(HttpStatusCode.Forbidden, (await AddAsync(t.Owner, id, "dogru-sunucu.test")).StatusCode);

        var www = await AddAsync(admin, id, "https://WWW.Dogru-Sunucu.test/");
        Assert.Equal(HttpStatusCode.Created, www.StatusCode);
        var row = await Body(www);
        Assert.Equal("www.dogru-sunucu.test", row.GetProperty("host").GetString());
        Assert.Equal("active", row.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("lastError").ValueKind);
        Assert.Equal(HttpStatusCode.Created, (await AddAsync(admin, id, "dogru-sunucu.test")).StatusCode);

        // Aynı alan adı ikinci kez ya da başka işletmeye eklenemez.
        var dup = await AddAsync(admin, id, "dogru-sunucu.test");
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Equal("duplicate", (await Body(dup)).GetProperty("code").GetString());
        var other = await fx.CreateTenantAsync("berber", "alan");
        var taken = await AddAsync(admin, await TenantIdAsync(admin, other.Slug), "www.dogru-sunucu.test");
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("taken", (await Body(taken)).GetProperty("code").GetString());

        // Site şablonu alan adından işletmeyi bulur; kanonik adres www'siz kendi alan adıdır.
        var site = await Body(await anon.GetAsync("/api/sites/resolve?host=www.dogru-sunucu.test:443"));
        Assert.Equal(t.Slug, site.GetProperty("slug").GetString());
        Assert.Equal("custom", site.GetProperty("kind").GetString());
        Assert.Equal("dogru-sunucu.test", site.GetProperty("canonicalHost").GetString());
        Assert.False(site.GetProperty("suspended").GetBoolean());

        var sub = await Body(await anon.GetAsync($"/api/sites/resolve?host={t.Slug}.siteler.test"));
        Assert.Equal("subdomain", sub.GetProperty("kind").GetString());
        Assert.Equal("dogru-sunucu.test", sub.GetProperty("canonicalHost").GetString());

        // Alt alan adı yalnızca tek seviyeli; kök alan adı ve bilinmeyen adresler bir işletmeye ait değil.
        foreach (var h in new[] { "siteler.test", $"x.{t.Slug}.siteler.test", "yok-boyle-isletme.siteler.test", "kayitsiz.test" })
            Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/api/sites/resolve?host={h}")).StatusCode);

        // Ters vekilin sertifika öncesi sorusu (testte istek 127.0.0.1'den gelir: iç ağ).
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/internal/domains/check?domain=www.dogru-sunucu.test")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"/internal/domains/check?domain={t.Slug}.siteler.test")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync("/internal/domains/check?domain=kayitsiz.test")).StatusCode);

        // Liste ve DNS talimatı.
        var list = await Body(await admin.GetAsync($"/api/admin/tenants/{id}/domains"));
        Assert.Equal(2, list.GetProperty("domains").GetArrayLength());
        Assert.Equal("198.51.100.7", list.GetProperty("setup").GetProperty("addresses")[0].GetString());
        Assert.Equal($"{t.Slug}.siteler.test", list.GetProperty("setup").GetProperty("subdomain").GetString());

        var audit = await Body(await admin.GetAsync($"/api/admin/audit?tenantId={id}"));
        Assert.Contains(audit.GetProperty("items").EnumerateArray(),
            a => a.GetProperty("label").GetString() == "Platform yöneticisi alan adı ekledi");
    }

    [Fact]
    public async Task Baska_sunucuyu_gosteren_alan_adi_beklemede_kalir_ve_site_acilmaz()
    {
        var t = await fx.CreateTenantAsync("berber", "alan");
        var admin = await fx.AdminAsync();
        var anon = fx.Anonymous();
        var id = await TenantIdAsync(admin, t.Slug);

        var res = await AddAsync(admin, id, "baska-sunucu.test");
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var row = await Body(res);
        Assert.Equal("pending", row.GetProperty("status").GetString());
        Assert.Contains("203.0.113.10", row.GetProperty("lastError").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync("/api/sites/resolve?host=baska-sunucu.test")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync("/internal/domains/check?domain=baska-sunucu.test")).StatusCode);

        // Kayıtlardan biri hâlâ eski sunucuyu gösteriyorsa da doğrulanmaz.
        var mixed = await Body(await AddAsync(admin, id, "karisik-sunucu.test"));
        Assert.Equal("pending", mixed.GetProperty("status").GetString());
        Assert.Contains("silinmeli", mixed.GetProperty("lastError").GetString());
        var again = await Body(await admin.PostAsync($"/api/admin/domains/{mixed.GetProperty("id").GetInt32()}/verify", null));
        Assert.Equal("pending", again.GetProperty("status").GetString());

        // Geçersiz ve ayrılmış adresler.
        var invalid = await AddAsync(admin, id, "berberali");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("invalid", (await Body(invalid)).GetProperty("code").GetString());
        var reserved = await AddAsync(admin, id, $"{t.Slug}.siteler.test");
        Assert.Equal(HttpStatusCode.BadRequest, reserved.StatusCode);
        Assert.Equal("reserved", (await Body(reserved)).GetProperty("code").GetString());

        // Silinen alan adı listeden düşer.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/domains/{row.GetProperty("id").GetInt32()}")).StatusCode);
        var list = await Body(await admin.GetAsync($"/api/admin/tenants/{id}/domains"));
        Assert.Equal(["karisik-sunucu.test"], list.GetProperty("domains").EnumerateArray().Select(d => d.GetProperty("host").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/admin/domains/{row.GetProperty("id").GetInt32()}")).StatusCode);
    }

    [Fact]
    public async Task DNS_duzeltilince_denetle_alan_adini_yayina_alir()
    {
        var t = await fx.CreateTenantAsync("berber", "alan");
        var admin = await fx.AdminAsync();
        var id = await TenantIdAsync(admin, t.Slug);

        var row = await Body(await AddAsync(admin, id, "sonradan-duzelen.test"));
        Assert.Equal("pending", row.GetProperty("status").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await fx.Anonymous().GetAsync("/internal/domains/check?domain=sonradan-duzelen.test")).StatusCode);

        // Müşterinin DNS'i düzeltmesi taklit edilir: kayıt, sabit DNS'te sunucuyu gösteren bir ada taşınır.
        await fx.ExecuteSqlAsync("UPDATE TenantDomains SET Host = 'duzelmis.test' WHERE Id = @id", ("@id", row.GetProperty("id").GetInt32()));
        var res = await admin.PostAsync($"/api/admin/domains/{row.GetProperty("id").GetInt32()}/verify", null);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var ok = await Body(res);
        Assert.Equal("active", ok.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, ok.GetProperty("lastError").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, ok.GetProperty("verifiedAt").ValueKind);
        Assert.Equal(HttpStatusCode.OK, (await fx.Anonymous().GetAsync("/internal/domains/check?domain=duzelmis.test")).StatusCode);

        var audit = await Body(await admin.GetAsync($"/api/admin/audit?tenantId={id}"));
        Assert.Contains(audit.GetProperty("items").EnumerateArray(),
            a => a.GetProperty("label").GetString() == "Platform yöneticisi alan adının DNS kaydını denetledi");
    }

    [Fact]
    public async Task Askidaki_isletme_bildirilir_silinen_isletmenin_alan_adi_serbest_kalir()
    {
        var t = await fx.CreateTenantAsync("berber", "alan");
        var admin = await fx.AdminAsync();
        var anon = fx.Anonymous();
        var id = await TenantIdAsync(admin, t.Slug);
        Assert.Equal("active", (await Body(await AddAsync(admin, id, "silinen-isletme.test"))).GetProperty("status").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/tenants/{id}/suspend", new { reason = "test" })).StatusCode);
        var site = await Body(await anon.GetAsync("/api/sites/resolve?host=silinen-isletme.test"));
        Assert.True(site.GetProperty("suspended").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/tenants/{id}?confirm={t.Slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync("/api/sites/resolve?host=silinen-isletme.test")).StatusCode);

        var next = await fx.CreateTenantAsync("berber", "alan");
        Assert.Equal(HttpStatusCode.Created, (await AddAsync(admin, await TenantIdAsync(admin, next.Slug), "silinen-isletme.test")).StatusCode);
    }

    [Fact]
    public async Task Site_profili_hizmetleri_ekibi_ve_calisma_saatlerini_verir()
    {
        var t = await fx.CreateTenantAsync("berber", "profil");
        var site = await Body(await fx.Anonymous().GetAsync(t.Path("/site")));

        Assert.Equal(t.Slug, site.GetProperty("business").GetProperty("slug").GetString());
        Assert.Equal(["Saç + sakal", "Saç kesimi", "Sakal tıraşı"],
            site.GetProperty("services").EnumerateArray().Select(s => s.GetProperty("name").GetString()));
        Assert.Equal(400m, site.GetProperty("services")[1].GetProperty("price").GetDecimal());

        // Ekip: berber şablonundaki ustalar; çalışma saatleri ustaların birleşimi (Salı–Pazar, Pazartesi kapalı).
        Assert.Equal("Usta", site.GetProperty("team").GetProperty("typeName").GetString());
        Assert.Equal(3, site.GetProperty("team").GetProperty("members").GetArrayLength());
        var hours = site.GetProperty("hours").EnumerateArray().ToList();
        Assert.Equal([2, 3, 4, 5, 6, 7], hours.Select(h => h.GetProperty("day").GetInt32()));
        Assert.All(hours, h => Assert.Equal("10:00", h.GetProperty("open").GetString()));
        Assert.Equal("20:00", hours[0].GetProperty("close").GetString());

        // Sitedeki kişi ve hizmet sayfaları için: kişinin kendi haftası, hizmetin ekiple verildiği, kişi seçimi açık mı.
        var member = site.GetProperty("team").GetProperty("members")[0];
        Assert.Equal(6, member.GetProperty("hours").GetArrayLength());
        Assert.All(site.GetProperty("services").EnumerateArray(), s => Assert.True(s.GetProperty("team").GetBoolean()));
        Assert.True(site.GetProperty("business").GetProperty("resourceChoice").GetBoolean());

        // 3'ten az değerlendirmede puan gösterilmez; müşteri verisi yok.
        Assert.Equal(JsonValueKind.Null, site.GetProperty("rating").ValueKind);
        Assert.False(site.GetProperty("suspended").GetBoolean());
        Assert.DoesNotContain("customer", site.GetRawText(), StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.NotFound, (await fx.Anonymous().GetAsync("/api/t/boyle-bir-isletme-yok/site")).StatusCode);
    }

    [Fact]
    public async Task Isletme_sahibi_site_adreslerini_ve_yonetim_baglantisini_gorur()
    {
        var t = await fx.CreateTenantAsync("berber", "websitem");
        var admin = await fx.AdminAsync();

        var site = await Body(await t.Owner.GetAsync(t.Path("/site/addresses")));
        Assert.Equal($"https://{t.Slug}.siteler.test", site.GetProperty("url").GetString());
        Assert.Equal($"https://{t.Slug}.siteler.test/yonetim", site.GetProperty("adminUrl").GetString());
        Assert.Equal($"{t.Slug}.siteler.test", site.GetProperty("subdomain").GetProperty("host").GetString());
        Assert.Equal(0, site.GetProperty("domains").GetArrayLength());
        Assert.Equal("https://onizleme.siteler.test", site.GetProperty("previewUrl").GetString());

        // Kendi alan adı doğrulanınca esas adres o olur; bekleyen alan adı listede görünür ama esas adres olmaz.
        var id = await TenantIdAsync(admin, t.Slug);
        Assert.Equal(HttpStatusCode.Created, (await AddAsync(admin, id, "websitem-bekleyen.test")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await AddAsync(admin, id, "websitem.test")).StatusCode);
        site = await Body(await t.Owner.GetAsync(t.Path("/site/addresses")));
        Assert.Equal("https://websitem.test", site.GetProperty("url").GetString());
        var statuses = site.GetProperty("domains").EnumerateArray()
            .ToDictionary(d => d.GetProperty("host").GetString()!, d => d.GetProperty("status").GetString());
        Assert.Equal("pending", statuses["websitem-bekleyen.test"]);
        Assert.Equal("active", statuses["websitem.test"]);

        // Konsoldaki kart da aynı esas adresi gösterir.
        var setup = (await Body(await admin.GetAsync($"/api/admin/tenants/{id}/domains"))).GetProperty("setup");
        Assert.Equal("https://websitem.test/yonetim", setup.GetProperty("adminUrl").GetString());

        // Yalnızca işletme sahibi: personel ve başka işletmenin sahibi göremez.
        await t.Owner.PostAsJsonAsync(t.Path("/users"), new { email = $"personel@{t.Slug}.test", name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" });
        var staff = await fx.LoginAsync($"personel@{t.Slug}.test", ApiFixture.OwnerPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(t.Path("/site/addresses"))).StatusCode);
        var other = await fx.CreateTenantAsync("berber", "websitem");
        Assert.Equal(HttpStatusCode.Forbidden, (await other.Owner.GetAsync(t.Path("/site/addresses"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous().GetAsync(t.Path("/site/addresses"))).StatusCode);

        foreach (var host in new[] { "websitem-bekleyen.test", "websitem.test" })
            await fx.ExecuteSqlAsync($"DELETE FROM TenantDomains WHERE Host = '{host}'");
    }

    [Fact]
    public async Task Profesyonel_paketteki_isletme_sahibi_kendi_alan_adini_ekler_denetler_siler()
    {
        var t = await fx.CreateTenantAsync("berber", "paket");
        var admin = await fx.AdminAsync();
        var id = await TenantIdAsync(admin, t.Slug);

        // Temel paket: ne sahip ne yönetici kendi alan adı ekleyebilir.
        var site = await Body(await t.Owner.GetAsync(t.Path("/site/addresses")));
        Assert.Equal("basic", site.GetProperty("plan").GetString());
        var denied = await t.Owner.PostAsJsonAsync(t.Path("/site/domains"), new { host = "sahip-alan.test" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal("plan", (await Body(denied)).GetProperty("code").GetString());
        var adminDenied = await admin.PostAsJsonAsync($"/api/admin/tenants/{id}/domains", new { host = "sahip-alan.test" });
        Assert.Equal("plan", (await Body(adminDenied)).GetProperty("code").GetString());

        // Paketi yalnızca platform yöneticisi değiştirir.
        Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "Professional" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "Altin" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "Professional" })).StatusCode);
        Assert.Equal("professional", (await Body(await admin.GetAsync($"/api/admin/tenants/{id}/domains"))).GetProperty("plan").GetString());

        // Sahip ekler: doğru sunucuyu gösteren hemen yayında, göstermeyen beklemede.
        var ok = await t.Owner.PostAsJsonAsync(t.Path("/site/domains"), new { host = "https://Sahip-Alan.test/" });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var okRow = await Body(ok);
        Assert.Equal("active", okRow.GetProperty("status").GetString());
        var pending = await Body(await t.Owner.PostAsJsonAsync(t.Path("/site/domains"), new { host = "sahip-bekleyen.test" }));
        Assert.Equal("pending", pending.GetProperty("status").GetString());
        var pendingId = pending.GetProperty("id").GetInt32();
        var check = await Body(await t.Owner.PostAsync(t.Path($"/site/domains/{pendingId}/verify"), null));
        Assert.Equal("pending", check.GetProperty("status").GetString());
        Assert.False(string.IsNullOrEmpty(check.GetProperty("lastError").GetString()));
        site = await Body(await t.Owner.GetAsync(t.Path("/site/addresses")));
        Assert.Equal("https://sahip-alan.test", site.GetProperty("url").GetString());
        Assert.Equal("198.51.100.7", site.GetProperty("setup").GetProperty("addresses")[0].GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await t.Owner.PostAsJsonAsync(t.Path("/site/domains"), new { host = "sahip-alan.test" })).StatusCode);

        // Başka işletmenin sahibi ve personel bu alan adlarına dokunamaz.
        var other = await fx.CreateTenantAsync("berber", "paket");
        Assert.Equal(HttpStatusCode.NotFound, (await other.Owner.PostAsync(other.Path($"/site/domains/{pendingId}/verify"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Owner.DeleteAsync(other.Path($"/site/domains/{pendingId}"))).StatusCode);
        await t.Owner.PostAsJsonAsync(t.Path("/users"), new { email = $"personel@{t.Slug}.test", name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" });
        var staff = await fx.LoginAsync($"personel@{t.Slug}.test", ApiFixture.OwnerPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync(t.Path("/site/domains"), new { host = "baska.test" })).StatusCode);

        // Alan adı varken Temel pakete inilemez; sahip silince inilebilir.
        var downgrade = await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "Basic" });
        Assert.Equal(HttpStatusCode.Conflict, downgrade.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path($"/site/domains/{pendingId}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path($"/site/domains/{okRow.GetProperty("id").GetInt32()}"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "Basic" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fx.Anonymous().GetAsync("/internal/domains/check?domain=sahip-alan.test")).StatusCode);

        // Denetim kaydı: sahibin işlemleri işletmenin kaydında, paket değişikliği platform kaydında.
        var audit = await Body(await t.Owner.GetAsync(t.Path("/audit")));
        var labels = audit.GetProperty("items").EnumerateArray().Select(a => a.GetProperty("label").GetString()).ToList();
        Assert.Contains("Web sitesine alan adı eklendi", labels);
        Assert.Contains("Web sitesinden alan adı kaldırıldı", labels);
        var adminAudit = await Body(await admin.GetAsync($"/api/admin/audit?tenantId={id}"));
        Assert.Contains(adminAudit.GetProperty("items").EnumerateArray(), a => a.GetProperty("label").GetString() == "Platform yöneticisi site paketini değiştirdi");
    }

    [Fact]
    public async Task Gelistirici_sayfasi_tanitimla_ayni_csp_ile_sunulur()
    {
        // API/webhook anlatımı tanıtım sayfasından ayrı sayfaya taşındı; aynı katı CSP ile sunulmalı.
        var res = await fx.Anonymous().GetAsync("/gelistirici.html");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var csp = res.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("script-src 'self'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("Kendi sisteminize bağlayın", html);
        Assert.Contains("/swagger", html);
        Assert.Contains("booking.created", html); // örnek webhook gövdesi
    }

    [Fact]
    public async Task Onizleme_adresi_isletmeye_bagli_degildir_ve_kisa_ad_olarak_alinamaz()
    {
        var anon = fx.Anonymous();
        var site = await Body(await anon.GetAsync("/api/sites/resolve?host=onizleme.siteler.test"));
        Assert.Equal("preview", site.GetProperty("kind").GetString());
        Assert.Equal("", site.GetProperty("slug").GetString());
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/internal/domains/check?domain=onizleme.siteler.test")).StatusCode);

        // Tanıtım sayfası önizlemeyi bu adresten çerçeveye alır; CSP yalnızca bu kökü izin verir.
        var pricing = await Body(await anon.GetAsync("/api/pricing"));
        Assert.Equal("https://onizleme.siteler.test", pricing.GetProperty("previewUrl").GetString());
        var landing = await anon.GetAsync("/");
        Assert.Contains("frame-src https://onizleme.siteler.test;", landing.Headers.GetValues("Content-Security-Policy").Single());

        foreach (var reserved in new[] { "onizleme", "www", "siteler" })
        {
            var check = await Body(await anon.GetAsync($"/api/signup/slug?value={reserved}"));
            Assert.False(check.GetProperty("available").GetBoolean());
        }
    }

    [Fact]
    public async Task Tanitim_sayfasi_dosyalari_surumlu_ve_onbellekte_kalir()
    {
        var anon = fx.Anonymous();
        var landing = await anon.GetAsync("/");
        Assert.Equal("no-cache", landing.Headers.CacheControl?.ToString());
        var html = await landing.Content.ReadAsStringAsync();
        var css = System.Text.RegularExpressions.Regex.Match(html, @"/site/site\.css\?v=[a-f0-9]{10}").Value;
        Assert.NotEmpty(css);
        Assert.Matches(@"/site/site\.js\?v=[a-f0-9]{10}", html);

        // Sürümlü dosya bir yıl önbellekte kalır; sürümsüz adres her açılışta doğrulanır; görseller bir gün.
        Assert.Equal("public, max-age=31536000, immutable", (await anon.GetAsync(css)).Headers.CacheControl?.ToString());
        Assert.Equal("no-cache", (await anon.GetAsync("/site/site.css")).Headers.CacheControl?.ToString());
        Assert.Equal("public, max-age=86400", (await anon.GetAsync("/site/media/site-onizleme-berber.jpg")).Headers.CacheControl?.ToString());
    }
}
