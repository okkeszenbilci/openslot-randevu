using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Canlı ortam sağlık kontrolleri: kapsayıcı/yük dengeleyici bunlara bakar.</summary>
[Collection(ApiCollection.Name)]
public class HealthTests(ApiFixture fx)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")] // gerçek SQL Server'a bağlanır
    public async Task Sağlık_uçları_girişsiz_çalışır_ve_ayrıntı_vermez(string path)
    {
        using var client = fx.Anonymous();
        var res = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("no-store", res.Headers.CacheControl?.ToString());
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("healthy", body.GetProperty("status").GetString());
        Assert.Single(body.EnumerateObject()); // hata iletisi, bağlantı bilgisi vb. dışarı verilmez
    }
}
