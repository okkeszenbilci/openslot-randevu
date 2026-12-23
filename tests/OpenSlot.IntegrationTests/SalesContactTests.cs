using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Satış e-postası: konsoldan girilir, fiyat ve paket uçlarında hemen görünür.</summary>
[Collection(ApiCollection.Name)]
public class SalesContactTests(ApiFixture fx)
{
    private const string Path = "/api/admin/sales-contact";
    private static async Task<string?> EmailAsync(HttpClient c, string path, Func<JsonElement, JsonElement>? at = null)
    {
        var json = await c.GetFromJsonAsync<JsonElement>(path);
        return (at is null ? json : at(json)).GetProperty(path == Path ? "email" : "contactEmail").GetString();
    }

    [Fact]
    public async Task Konsoldan_girilen_adres_isletmelere_gorunur()
    {
        var admin = await fx.AdminAsync();
        var anon = fx.Anonymous();
        var t = await fx.CreateTenantAsync("berber", "satis");
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Path, new { email = "  yeni-satis@openslot.test " })).StatusCode);
            Assert.Equal("yeni-satis@openslot.test", await EmailAsync(admin, Path));
            Assert.Equal("yeni-satis@openslot.test", await EmailAsync(anon, "/api/pricing"));
            Assert.Equal("yeni-satis@openslot.test", await EmailAsync(t.Owner, $"/api/t/{t.Slug}/plan", x => x.GetProperty("prices")));
            Assert.Equal("yeni-satis@openslot.test", await EmailAsync(t.Owner, $"/api/t/{t.Slug}/site/addresses", x => x.GetProperty("prices")));

            // Geçersiz adres kaydedilmez, eskisi durur.
            foreach (var bad in new[] { "gecersiz", "a@b", "Ad <a@ornek.test>", new string('a', 200) + "@ornek.test" })
                Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Path, new { email = bad })).StatusCode);
            Assert.Equal("yeni-satis@openslot.test", await EmailAsync(admin, Path));

            // Boş bırakılınca kaldırılır.
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Path, new { email = " " })).StatusCode);
            Assert.Null(await EmailAsync(anon, "/api/pricing"));

            // Yalnızca platform yöneticisi.
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.GetAsync(Path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.PutAsJsonAsync(Path, new { email = "x@ornek.test" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync(Path)).StatusCode);
        }
        finally
        {
            await admin.PutAsJsonAsync(Path, new { email = "satis@openslot.test" });
        }
    }
}
