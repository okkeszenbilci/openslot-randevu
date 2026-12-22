using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OpenSlot.Api.Signup;

namespace OpenSlot.IntegrationTests;

/// <summary>OpenSlot'un kendi e-postaları: platform konsolundan düzenleme, önizleme, deneme.</summary>
[Collection(ApiCollection.Name)]
public class PlatformEmailTests(ApiFixture fx)
{
    private static async Task<JsonElement> Json(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public void Varsayilan_dogrulama_metni_mevcut_metinle_ayni()
    {
        var (subject, body) = PlatformEmails.Default(PlatformEmailKind.SignupVerify);
        var filled = PlatformEmails.Fill(body, new Dictionary<string, string>
            { ["{ad}"] = "Elif", ["{isletme}"] = "Diş Kliniği", ["{baglanti}"] = "https://x.test/panel/#/dogrula/abc", ["{sure}"] = "24" });
        Assert.Equal("OpenSlot: e-posta adresinizi doğrulayın", subject);
        Assert.Contains("Merhaba Elif,", filled);
        Assert.Contains("\"Diş Kliniği\" için OpenSlot kaydınızı tamamlamak üzere aşağıdaki bağlantıyı açın:", filled);
        Assert.Contains("https://x.test/panel/#/dogrula/abc", filled);
        Assert.Contains("Bağlantı 24 saat geçerlidir", filled);
    }

    [Fact]
    public async Task Liste_bes_e_postayi_degiskenleriyle_doner()
    {
        var items = (await Json(await (await fx.AdminAsync()).GetAsync("/api/admin/email-templates"))).GetProperty("items");
        Assert.Equal(["SignupVerify", "PasswordReset", "SignupApproved", "AlreadyRegistered", "SitePlanRequest", "SupportNew", "SupportReply",
            "TrialEnding", "TrialEnded", "LegacyEnding", "FreeLimit"],
            items.EnumerateArray().Select(i => i.GetProperty("key").GetString()));
        var verify = items[0];
        Assert.False(verify.GetProperty("custom").GetBoolean());
        Assert.Contains(verify.GetProperty("placeholders").EnumerateArray(), p => p.GetProperty("key").GetString() == "{baglanti}");
    }

    [Fact]
    public async Task Baglantisiz_metin_reddedilir()
    {
        var res = await (await fx.AdminAsync()).PutAsJsonAsync("/api/admin/email-templates/SignupVerify",
            new { subject = "Doğrulayın", body = "Merhaba {ad}, kaydınızı tamamlayın." });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("{baglanti}", (await Json(res)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Bilinmeyen_degisken_reddedilir()
    {
        var res = await (await fx.AdminAsync()).PutAsJsonAsync("/api/admin/email-templates/PasswordReset",
            new { subject = "Şifre", body = "Merhaba {isim}\n\n{baglanti}" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("{isim}", (await Json(res)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Ozel_metin_kayitta_kullanilir_ve_varsayilana_donulur()
    {
        var admin = await fx.AdminAsync();
        var marker = $"Hoş geldiniz-{Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync("/api/admin/email-templates/SignupVerify",
            new { subject = "Kaydınızı tamamlayın", body = $"Merhaba {{ad}},\n\n{marker}\n\n{{baglanti}}" })).StatusCode);
        try
        {
            var email = $"ozel-{Guid.NewGuid():N}@deneme.test";
            var res = await fx.Anonymous().PostAsJsonAsync("/api/signup", new
            {
                businessName = "Özel Metin", slug = $"ozel-{Guid.NewGuid().ToString("N")[..8]}", ownerName = "Elif Kaya", email,
                password = "Deneme2026x", acceptTerms = true, phone = "0555 123 45 67", template = "berber"
            });
            Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
            Assert.Contains($"→ {email}: Kaydınızı tamamlayın", fx.ServerLog);
            Assert.Contains(marker, fx.ServerLog);
            var verify = (await Json(await admin.GetAsync("/api/admin/email-templates"))).GetProperty("items")[0];
            Assert.True(verify.GetProperty("custom").GetBoolean());
        }
        finally
        {
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync("/api/admin/email-templates/SignupVerify")).StatusCode);
        }
        var after = (await Json(await admin.GetAsync("/api/admin/email-templates"))).GetProperty("items")[0];
        Assert.False(after.GetProperty("custom").GetBoolean());
    }

    [Fact]
    public async Task Yonetici_olmayan_erisemez()
    {
        var t = await fx.CreateTenantAsync("berber", "eposta-yetki");
        Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.GetAsync("/api/admin/email-templates")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.PutAsJsonAsync("/api/admin/email-templates/SignupVerify",
            new { subject = "x", body = "{baglanti}" })).StatusCode);
    }

    [Fact]
    public async Task Platform_onizlemesi_OpenSlot_markasiyla_ve_deneme_yoneticiye_gider()
    {
        var admin = await fx.AdminAsync();
        var (subject, body) = PlatformEmails.Default(PlatformEmailKind.PasswordReset);
        var preview = await Json(await admin.PostAsJsonAsync("/api/admin/email-templates/preview", new { key = "PasswordReset", subject, body }));
        var html = await (await fx.Anonymous().GetAsync(preview.GetProperty("previewUrl").GetString())).Content.ReadAsStringAsync();
        Assert.Contains("OpenSlot", html);
        Assert.Contains("Şifreyi yenile", html);

        var test = await admin.PostAsJsonAsync("/api/admin/email-templates/test", new { key = "PasswordReset", subject, body });
        Assert.Equal(HttpStatusCode.Accepted, test.StatusCode);
        Assert.Contains($"→ {ApiFixture.AdminEmail}: [Deneme] {subject}", fx.ServerLog);
    }

    [Theory]
    [InlineData("7")]
    [InlineData("SignupVerify,PasswordReset")]
    [InlineData("signupverify")]
    public async Task Gecersiz_anahtar_404_doner(string key)
    {
        var admin = await fx.AdminAsync();
        var put = await admin.PutAsJsonAsync($"/api/admin/email-templates/{Uri.EscapeDataString(key)}", new { subject = "Konu", body = "{baglanti}" });
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        var preview = await admin.PostAsJsonAsync("/api/admin/email-templates/preview", new { key, subject = "Konu", body = "{baglanti}" });
        Assert.Equal(HttpStatusCode.NotFound, preview.StatusCode);
        var items = (await Json(await admin.GetAsync("/api/admin/email-templates"))).GetProperty("items");
        Assert.False(items[1].GetProperty("custom").GetBoolean()); // PasswordReset değişmedi
    }
}
