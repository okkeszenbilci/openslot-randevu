using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Yasal metinlerdeki satıcı bilgileri: platform konsolundan girilir, veritabanında durur, sayfalarda görünür.</summary>
[Collection(ApiCollection.Name)]
public class LegalAdminTests(ApiFixture fx)
{
    private static async Task<JsonElement> Json(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Konsoldan_girilen_bilgiler_yasal_sayfalarda_gorunur()
    {
        var admin = await fx.AdminAsync();
        var anon = fx.Anonymous();
        var empty = new { companyName = "", address = "", taxOffice = "", taxNumber = "", mersis = "", email = "", phone = "", kep = "", court = "" };
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/admin/legal", empty)).StatusCode);
            Assert.Contains("[unvan girilmedi]", await anon.GetStringAsync("/yasal/kullanim-kosullari"));
            var overview = await Json(await admin.GetAsync("/api/admin/overview"));
            Assert.Contains("unvan", overview.GetProperty("legalMissing").EnumerateArray().Select(x => x.GetString()));

            var save = await admin.PutAsJsonAsync("/api/admin/legal", new
            {
                companyName = "  Örnek Yazılım <Ltd.> Şti.  ", address = "Atatürk Cad. No: 1\r\nKadıköy / İstanbul", taxOffice = "Kadıköy",
                taxNumber = "1234567890", mersis = "", email = "destek@ornek.test", phone = "0216 000 00 00", kep = "", court = "İstanbul (Anadolu)"
            });
            Assert.Equal(HttpStatusCode.OK, save.StatusCode);
            Assert.Empty((await Json(save)).GetProperty("missing").EnumerateArray());

            var info = await Json(await admin.GetAsync("/api/admin/legal"));
            Assert.Equal("Örnek Yazılım <Ltd.> Şti.", info.GetProperty("companyName").GetString());
            Assert.Equal("Atatürk Cad. No: 1 Kadıköy / İstanbul", info.GetProperty("address").GetString());
            Assert.Equal(JsonValueKind.Null, info.GetProperty("mersis").ValueKind);

            // Sayfa yeni bilgiyi hemen gösterir (HTML kaçışlı); isteğe bağlı boş alanlar hiç görünmez.
            var page = await anon.GetStringAsync("/yasal/mesafeli-satis");
            Assert.Contains(WebUtility.HtmlEncode("Örnek Yazılım <Ltd.> Şti."), page);
            Assert.DoesNotContain("<Ltd.>", page);
            Assert.Contains("destek@ornek.test", page);
            Assert.DoesNotContain("girilmedi", page);
            Assert.DoesNotContain("MERSİS", page);
            Assert.Contains(WebUtility.HtmlEncode("İstanbul (Anadolu)"), await anon.GetStringAsync("/yasal/kullanim-kosullari"));
            Assert.Empty((await Json(await admin.GetAsync("/api/admin/overview"))).GetProperty("legalMissing").EnumerateArray());

            // Geçersiz girişler kaydedilmez.
            foreach (var bad in new object[]
            {
                new { companyName = "A", address = "B", taxNumber = "12AB", email = "x@ornek.test" },
                new { companyName = "A", address = "B", taxNumber = "1", email = "gecersiz" },
                new { companyName = new string('a', 201), address = "B", taxNumber = "1", email = "x@ornek.test" },
            })
                Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/legal", bad)).StatusCode);
            Assert.Equal("Örnek Yazılım <Ltd.> Şti.", (await Json(await admin.GetAsync("/api/admin/legal"))).GetProperty("companyName").GetString());

            // Yalnızca platform yöneticisi.
            var t = await fx.CreateTenantAsync("berber", "yasal");
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.GetAsync("/api/admin/legal")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.PutAsJsonAsync("/api/admin/legal", empty)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/admin/legal")).StatusCode);
        }
        finally
        {
            await admin.PutAsJsonAsync("/api/admin/legal", empty);
        }
    }
}
