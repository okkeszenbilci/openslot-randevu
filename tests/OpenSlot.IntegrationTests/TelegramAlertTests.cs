using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenSlot.IntegrationTests;

/// <summary>Platform yöneticisinin Telegram bildirimleri (sahte Telegram sunucusuyla).</summary>
[Collection("api")]
public class TelegramAlertTests(ApiFixture fx)
{
    private const string Path = "/api/admin/telegram";
    private static async Task<JsonElement> Body(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<string> WaitAsync(long chat, string contains)
    {
        for (var i = 0; i < 60; i++)
        {
            if (fx.Telegram.SentTo(chat).FirstOrDefault(t => t.Contains(contains)) is { } found) return found;
            await Task.Delay(250);
        }
        throw new Xunit.Sdk.XunitException($"Telegram mesajı gelmedi: {contains}\n{string.Join("\n", fx.Telegram.SentTo(chat))}");
    }

    [Fact]
    public async Task Bot_baglanir_uc_olay_bildirilir_kapatilan_gelmez_kisisel_veri_gitmez()
    {
        var t = await fx.CreateTenantAsync("berber", "tg", openSite: false);
        var admin = await fx.AdminAsync();
        fx.Telegram.Updates = """[{"update_id":1,"message":{"chat":{"id":42,"type":"private","first_name":"Yönetici"}}},{"update_id":2,"message":{"chat":{"id":403,"type":"private","first_name":"Engelli"}}}]""";
        try
        {
            // Yalnızca platform yöneticisi.
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.GetAsync(Path)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous().GetAsync(Path)).StatusCode);

            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Path}/token", new { token = "anahtar-degil" })).StatusCode);
            var rejected = await admin.PutAsJsonAsync($"{Path}/token", new { token = "999999999:AAWrongTokenForIntegrationTests_012345678" });
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            Assert.Contains("kabul etmedi", (await Body(rejected)).GetProperty("error").GetString());

            var saved = await admin.PutAsJsonAsync($"{Path}/token", new { token = FakeTelegram.Token });
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            var raw = await saved.Content.ReadAsStringAsync() + await admin.GetStringAsync(Path);
            Assert.Contains("openslot_test_bot", raw);
            Assert.DoesNotContain(FakeTelegram.Token[12..], raw);

            // Sohbet: yalnızca bota yazmış olan seçilebilir.
            Assert.Equal(2, (await Body(await admin.GetAsync($"{Path}/chats"))).GetArrayLength());
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Path}/chat", new { chatId = 999 })).StatusCode);
            Assert.True((await Body(await admin.PutAsJsonAsync($"{Path}/chat", new { chatId = 42 }))).GetProperty("connected").GetBoolean());
            Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Path}/test", null)).StatusCode);
            Assert.Contains(fx.Telegram.SentTo(42), x => x.StartsWith('✅'));

            // 1. Yeni üyelik: doğrulanınca, istenen paketle tek mesaj.
            var slug = $"tg-{Guid.NewGuid().ToString("N")[..8]}";
            var email = $"sahip@{slug}.test";
            Assert.Equal(HttpStatusCode.Accepted, (await fx.Anonymous().PostAsJsonAsync("/api/signup", new
            {
                businessName = $"Salon {slug}", slug, ownerName = "Gizli Kişi", email, password = "Kayit2026ok", acceptTerms = true,
                phone = "0555 987 65 43", template = "berber", sitePlan = "pro"
            })).StatusCode);
            var token = "";
            for (var i = 0; i < 40 && token == ""; i++)
            {
                token = Regex.Match(fx.ServerLog, Regex.Escape(email) + @"[\s\S]*?dogrula/([A-Za-z0-9_-]+)").Groups[1].Value;
                await Task.Delay(100);
            }
            Assert.Equal(HttpStatusCode.Created, (await fx.Anonymous().PostAsJsonAsync("/api/signup/verify", new { token })).StatusCode);
            var signup = await WaitAsync(42, $"Salon {slug}");
            Assert.Contains("Pro istiyor", signup);
            Assert.Contains("/panel/#/admin/isletme/", signup);

            // 2. Destek talebi: başlık gider, içerik gitmez.
            Assert.Equal(HttpStatusCode.Created, (await t.Owner.PostAsJsonAsync(t.Path("/support"),
                new { category = "bug", subject = $"Takvim {slug}", body = "Hasta Ayşe Yılmaz 0555 111 22 33" })).StatusCode);
            Assert.Contains("/panel/#/admin/destek/", await WaitAsync(42, $"Takvim {slug}"));

            // 3. Paket isteği.
            Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "prosite" })).StatusCode);
            await WaitAsync(42, "Pro + Site paketini istiyor");

            var all = string.Join("\n", fx.Telegram.SentTo(42));
            foreach (var secret in new[] { "Gizli Kişi", "987 65 43", email, "Ayşe", "111 22 33" }) Assert.DoesNotContain(secret, all);
            Assert.Single(fx.Telegram.SentTo(42), x => x.Contains($"Salon {slug}"));

            // Kapatılan olay gelmez; ardından açık olan gelir (sıra beklendi demektir).
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Path}/events", new { signup = true, support = false, planRequest = true })).StatusCode);
            await t.Owner.PostAsJsonAsync(t.Path("/support"), new { category = "bug", subject = $"Sessiz {slug}", body = "x" });
            await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "pro" });
            await WaitAsync(42, ", Pro paketini istiyor");
            Assert.DoesNotContain(fx.Telegram.SentTo(42), x => x.Contains($"Sessiz {slug}"));

            // Bot engellenirse istek yine başarılı, neden konsolda görünür.
            await admin.PutAsJsonAsync($"{Path}/chat", new { chatId = 403 });
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"{Path}/test", null)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await t.Owner.PutAsJsonAsync(t.Path("/site/request"), new { plan = "prosite" })).StatusCode);
            string? error = null;
            for (var i = 0; i < 40 && error is null; i++)
            {
                await Task.Delay(250);
                error = (await Body(await admin.GetAsync(Path))).GetProperty("lastError").GetString();
            }
            Assert.Contains("engellenmiş", error);
            // Anahtar sunucu loguna düşmez.
            Assert.DoesNotContain(FakeTelegram.Token[12..], fx.ServerLog);
        }
        finally
        {
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Path)).StatusCode);
        }
        Assert.False((await Body(await admin.GetAsync(Path))).GetProperty("hasToken").GetBoolean());
    }
}
