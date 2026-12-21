using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Destek talebi ekleri: yükleme, mesaja bağlama, indirme ve erişim kuralları.</summary>
[Collection(ApiCollection.Name)]
public class SupportAttachmentTests(ApiFixture fx)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] Pdf = "%PDF-1.4\n%deneme\n"u8.ToArray();

    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    private static Task<HttpResponseMessage> Upload(HttpClient client, string path, byte[] data, string name, string type = "application/octet-stream")
    {
        var content = new ByteArrayContent(data);
        content.Headers.ContentType = new MediaTypeHeaderValue(type);
        var req = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        req.Headers.Add("X-File-Name", Uri.EscapeDataString(name));
        return client.SendAsync(req);
    }

    [Fact]
    public async Task Ek_yuklenir_mesaja_baglanir_ve_yalnizca_yetkili_indirir()
    {
        var t = await fx.CreateTenantAsync("berber", "ek");
        var admin = await fx.AdminAsync();

        // Yükleme: tür içerikten, ad temizlenir.
        var png = await Upload(t.Owner, t.Path("/support/attachments"), Png, "ekran görüntüsü.html", "text/html");
        Assert.Equal(HttpStatusCode.OK, png.StatusCode);
        var pngView = await Body(png);
        Assert.Equal("image/png", pngView.GetProperty("type").GetString());
        Assert.Equal("ekran görüntüsü.png", pngView.GetProperty("name").GetString());
        var pngId = pngView.GetProperty("id").GetInt32();
        var pdfId = (await Body(await Upload(t.Owner, t.Path("/support/attachments"), Pdf, "fatura.pdf.exe"))).GetProperty("id").GetInt32();

        // Bağlanmadan önce indirilemez.
        Assert.Equal(HttpStatusCode.NotFound, (await t.Owner.GetAsync(t.Path($"/support/attachments/{pngId}"))).StatusCode);

        var created = await t.Owner.PostAsJsonAsync(t.Path("/support"),
            new { category = "bug", subject = "Ekli talep", body = "Ekran görüntüsü ekte.", attachmentIds = new[] { pngId, pdfId } });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ticketId = (await Body(created)).GetProperty("id").GetInt32();

        var detail = await Body(await t.Owner.GetAsync(t.Path($"/support/{ticketId}")));
        var files = detail.GetProperty("messages")[0].GetProperty("attachments");
        Assert.Equal(2, files.GetArrayLength());
        Assert.Equal("fatura.pdf", files[1].GetProperty("name").GetString());

        // İndirme: her zaman ek olarak, türü tahmin edilmez, betik çalıştırılamaz, önbelleğe alınmaz.
        var download = await t.Owner.GetAsync(t.Path($"/support/attachments/{pdfId}"));
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(Pdf, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("sandbox", download.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("no-store", download.Headers.CacheControl?.ToString());

        // Başka işletme, anonim ziyaretçi göremez; platform yöneticisi görür.
        var other = await fx.CreateTenantAsync("berber", "ek-baska");
        Assert.Equal(HttpStatusCode.NotFound, (await other.Owner.GetAsync(other.Path($"/support/attachments/{pdfId}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous().GetAsync(t.Path($"/support/attachments/{pdfId}"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/admin/support/attachments/{pdfId}")).StatusCode);
        Assert.Equal(2, (await Body(await admin.GetAsync($"/api/admin/support/{ticketId}"))).GetProperty("messages")[0].GetProperty("attachments").GetArrayLength());

        // Aynı dosya ikinci kez bağlanamaz; başka işletmenin yüklemesi bağlanamaz.
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PostAsJsonAsync(t.Path($"/support/{ticketId}/messages"),
            new { body = "Tekrar", attachmentIds = new[] { pngId } })).StatusCode);
        var foreign = (await Body(await Upload(other.Owner, other.Path("/support/attachments"), Png, "x.png"))).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PostAsJsonAsync(t.Path($"/support/{ticketId}/messages"),
            new { body = "Başkasının dosyası", attachmentIds = new[] { foreign } })).StatusCode);

        // Platform yöneticisi yanıtına dosya ekler; işletme indirir.
        var adminFile = (await Body(await Upload(admin, "/api/admin/support/attachments", Png, "adimlar.png"))).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/admin/support/{ticketId}/messages",
            new { body = "Adımlar ekte.", attachmentIds = new[] { adminFile } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await t.Owner.GetAsync(t.Path($"/support/attachments/{adminFile}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Owner.GetAsync(other.Path($"/support/attachments/{adminFile}"))).StatusCode);
    }

    [Fact]
    public async Task Tehlikeli_ya_da_buyuk_dosya_ve_fazla_ek_reddedilir()
    {
        var t = await fx.CreateTenantAsync("berber", "ek-red");
        foreach (var (data, name) in new[]
        {
            ("<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>"u8.ToArray(), "resim.svg"),
            ("<html><script>alert(1)</script></html>"u8.ToArray(), "sayfa.pdf"),
            (new byte[] { 0x4D, 0x5A, 0x90, 0x00 }, "program.exe"),
            (new byte[] { 0x50, 0x4B, 0x03, 0x04 }, "belge.docx"),
            (Array.Empty<byte>(), "bos.png"),
        })
        {
            var res = await Upload(t.Owner, t.Path("/support/attachments"), data, name);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        }
        var big = new byte[5 * 1024 * 1024 + 1];
        Pdf.CopyTo(big, 0);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(t.Owner, t.Path("/support/attachments"), big, "buyuk.pdf")).StatusCode);

        var ids = new List<int>();
        for (var i = 0; i < 4; i++)
            ids.Add((await Body(await Upload(t.Owner, t.Path("/support/attachments"), Png, $"{i}.png"))).GetProperty("id").GetInt32());
        var tooMany = await t.Owner.PostAsJsonAsync(t.Path("/support"), new { category = "bug", subject = "Çok ek", body = "x", attachmentIds = ids });
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Contains("en fazla 3", (await Body(tooMany)).GetProperty("error").GetString());
    }
}
