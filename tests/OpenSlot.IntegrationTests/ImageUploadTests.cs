using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Logo ve kaynak fotoğrafı yükleme: tür imzadan belirlenir, adres ayarlara ve widget'a yazılır.</summary>
[Collection(ApiCollection.Name)]
public class ImageUploadTests(ApiFixture fx)
{
    // 1×1 saydam PNG.
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private static ByteArrayContent Raw(byte[] data, string type)
    {
        var c = new ByteArrayContent(data);
        c.Headers.ContentType = new MediaTypeHeaderValue(type);
        return c;
    }

    [Fact]
    public async Task Logo_yüklenir_ayarlara_kaydedilir_ve_herkese_açık_adresten_sunulur()
    {
        var t = await fx.CreateTenantAsync("berber", "logo");

        var res = await t.Owner.PostAsync(t.Path("/images"), Raw(Png, "image/png"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var url = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!;
        Assert.Matches("^/api/images/[0-9a-f-]{36}$", url);

        var image = await fx.Anonymous().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await image.Content.ReadAsByteArrayAsync());
        Assert.Contains("immutable", image.Headers.CacheControl?.ToString());

        var settings = await t.GetAsync(t.Owner, "/settings");
        var dto = JsonSerializer.Deserialize<Dictionary<string, object?>>(settings.GetRawText())!;
        dto["logoUrl"] = url;
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/settings"), dto)).StatusCode);
        Assert.Equal(url, (await t.GetAsync(fx.Anonymous(), "/widget")).GetProperty("logoUrl").GetString());
    }

    [Fact]
    public async Task Görsel_olmayan_büyük_ya_da_yetkisiz_yükleme_reddedilir()
    {
        var t = await fx.CreateTenantAsync("berber", "logoret");

        // Content-Type yalan söylese de imza denetlenir: SVG/HTML görsel sayılmaz.
        var svg = await t.Owner.PostAsync(t.Path("/images"), Raw("<svg onload=alert(1)>"u8.ToArray(), "image/png"));
        Assert.Equal(HttpStatusCode.BadRequest, svg.StatusCode);

        var big = new byte[1024 * 1024 + 1];
        Png.CopyTo(big, 0);
        Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PostAsync(t.Path("/images"), Raw(big, "image/png"))).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous().PostAsync(t.Path("/images"), Raw(Png, "image/png"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fx.Anonymous().GetAsync($"/api/images/{Guid.NewGuid()}")).StatusCode);
    }
}
