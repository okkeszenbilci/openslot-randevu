using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>E-posta şablonlarının tasarımlı önizlemesi (ayrı adres, kendi CSP'si) ve deneme gönderimi.</summary>
[Collection(ApiCollection.Name)]
public class EmailPreviewTests(ApiFixture fx)
{
    public const string PreviewCsp = "default-src 'none'; style-src 'unsafe-inline'; img-src data:; frame-ancestors 'self'";

    private static object Draft(string channel = "Email") => new
    {
        kind = "BookingCreated", channel,
        subject = channel == "Email" ? "Rezervasyonunuz alındı · {isletme}" : null,
        body = "Merhaba {ad},\n\nHizmet: {hizmet}\nTarih: {tarih}\n\n{isletme}"
    };

    [Fact]
    public async Task Isletme_eposta_onizlemesi_tasarimli_html_adresi_doner()
    {
        var t = await fx.CreateTenantAsync("berber", "onizle");
        var res = await t.Owner.PostAsJsonAsync(t.Path("/notification-templates/preview"), Draft());
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var url = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("previewUrl").GetString();
        Assert.StartsWith("/email-preview/", url);

        var page = await fx.Anonymous().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
        Assert.Equal(PreviewCsp, page.Headers.GetValues("Content-Security-Policy").Single());
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains($"Test {t.Slug}", html);
        Assert.Contains("<table", html);
        Assert.Contains(">Hizmet<", html);
    }

    [Fact]
    public async Task Bilinmeyen_onizleme_adresi_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await fx.Anonymous().GetAsync("/email-preview/olmayan-adres-123")).StatusCode);

    [Fact]
    public async Task Sms_onizlemesinde_adres_yok()
    {
        var t = await fx.CreateTenantAsync("berber", "onizle-sms");
        var body = await (await t.Owner.PostAsJsonAsync(t.Path("/notification-templates/preview"), Draft("Sms"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, body.GetProperty("previewUrl").ValueKind);
    }

    [Fact]
    public async Task Deneme_epostasi_sahibin_adresine_gider()
    {
        var t = await fx.CreateTenantAsync("berber", "deneme");
        var res = await t.Owner.PostAsJsonAsync(t.Path("/notification-templates/test"), Draft());
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        Assert.Contains($"→ sahip@{t.Slug}.test: [Deneme] Rezervasyonunuz alındı · Test {t.Slug}", fx.ServerLog);
    }

    [Fact]
    public async Task Personel_deneme_gonderemez()
    {
        var t = await fx.CreateTenantAsync("berber", "deneme-p");
        await t.Owner.PostAsJsonAsync(t.Path("/users"), new { email = $"personel@{t.Slug}.test", name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" });
        var staff = await fx.LoginAsync($"personel@{t.Slug}.test", ApiFixture.OwnerPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync(t.Path("/notification-templates/test"), Draft())).StatusCode);
    }

    [Fact]
    public void Onizleme_bellegi_sinirli_kalir()
    {
        var previews = new OpenSlot.Api.Notifications.EmailPreviews(capacity: 3);
        var tokens = Enumerable.Range(0, 10).Select(i => previews.Store($"<p>{i}</p>")).ToList();
        Assert.True(tokens.Count(t => previews.Get(t) is not null) <= 3);
    }

    [Fact]
    public async Task Smtp_yokken_deneme_gonderilmedi_der()
    {
        var t = await fx.CreateTenantAsync("berber", "deneme-log");
        var res = await t.Owner.PostAsJsonAsync(t.Path("/notification-templates/test"), Draft());
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        Assert.False((await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("delivered").GetBoolean());
    }

    [Fact]
    public async Task Deneme_gonderimi_kendi_sinirina_sahip()
    {
        var t = await fx.CreateTenantAsync("berber", "deneme-sinir");
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
            codes.Add((await t.Owner.PostAsJsonAsync(t.Path("/notification-templates/test"), Draft())).StatusCode);
        Assert.Equal(5, codes.Count(c => c == HttpStatusCode.Accepted));
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[5]);
    }
}
