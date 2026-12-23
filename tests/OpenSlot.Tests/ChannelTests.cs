using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Tests;

/// <summary>BİL-03: Netgsm SMS kanalı (sahte HTTP ile, ağa çıkmadan).</summary>
public class ChannelTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request;
        public string? RequestBody;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    [Theory]
    [InlineData("0555 111 22 33", "905551112233")]
    [InlineData("+90 555 111 22 33", "905551112233")]
    [InlineData("5551112233", "905551112233")]
    [InlineData("0049 151 2345678", "491512345678")]
    public void Uluslararasi_bicim(string input, string expected) => Assert.Equal(expected, PhoneFormat.ToInternational(input));

    [Theory]
    [InlineData("00 123456789", null)]
    [InlineData("30", "30")]
    [InlineData("40", "40")]
    [InlineData("<html>bakım</html>", "beklenmeyen")]
    public void Netgsm_yanit_kodlari(string response, string? contains)
    {
        var error = NetgsmClient.Error(response);
        if (contains is null) Assert.Null(error);
        else Assert.Contains(contains, error);
    }

    // İşletmenin kendi Netgsm hesabı: kimlik bilgisi her gönderimde parametreyle gelir (sunucu genelinde hesap yok).
    private static readonly NetgsmCredentials Account = new("8501112233", "gizli-sifre", "BERBER");

    private static NetgsmClient Client(StubHandler stub) =>
        new(new Factory(stub), Options.Create(new NotificationOptions()), NullLogger<NetgsmClient>.Instance);

    [Fact]
    public async Task Netgsm_istegi_isletmenin_hesabiyla_gider()
    {
        var stub = new StubHandler(HttpStatusCode.OK, "00 987654321");
        await Client(stub).SendAsync(Account, "0555 111 22 33", "Randevunuz alındı ğüşiöç", default);
        var q = System.Web.HttpUtility.ParseQueryString(stub.Request!.RequestUri!.Query);
        Assert.Equal("905551112233", q["gsmno"]);
        Assert.Equal("8501112233", q["usercode"]);
        Assert.Equal("BERBER", q["msgheader"]);
        Assert.Equal("Randevunuz alındı ğüşiöç", q["message"]);
    }

    [Fact]
    public async Task Netgsm_hata_kodu_turkce_hata_firlatir_sifre_gecmez()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Client(new StubHandler(HttpStatusCode.OK, "30")).SendAsync(Account, "05551112233", "x", default));
        Assert.Equal("Netgsm: kullanıcı adı / şifre hatalı ya da API erişimi kapalı (30)", ex.Message);
        Assert.DoesNotContain("gizli-sifre", ex.Message);
    }

    [Fact]
    public async Task Netgsm_http_hatasinda_sifre_gecmez()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Client(new StubHandler(HttpStatusCode.InternalServerError, "gizli-sifre")).SendAsync(Account, "05551112233", "x", default));
        Assert.DoesNotContain("gizli-sifre", ex.Message);
    }
}
