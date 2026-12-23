using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenSlot.Api.Data;
using OpenSlot.Api.Notifications;

namespace OpenSlot.IntegrationTests;

/// <summary>
/// İşletmenin kendi Netgsm hesabı: panelden bağlama, deneme SMS'i ve müşteri SMS'lerinin bu hesaptan gitmesi.
/// Netgsm testte sahtedir (<see cref="FakeNetgsm"/>). Gönderim görevi test sürecinde ayrıca kurulur: API'nin yazdığı
/// şifreyi başka bir süreç çözebildiği de böylece denenir (anahtarlar veritabanında).
/// </summary>
[Collection(ApiCollection.Name)]
public class SmsAccountTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<int> TenantIdAsync(TestTenant t) =>
        (await Body(await t.Owner.GetAsync("/api/auth/me"))).GetProperty("tenant").GetProperty("id").GetInt32();

    /// <summary>Gönderim görevi (API sürecinden ayrı). <paramref name="smsProvider"/> "log" ise hesabı olmayana sahte SMS.</summary>
    private ServiceProvider Worker(string smsProvider = "log")
    {
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddDbContext<OpenSlotDbContext>(o => o.UseSqlServer(fx.ConnectionString));
        s.AddSingleton(TimeProvider.System);
        s.Configure<NotificationOptions>(o => { o.Sms.Provider = smsProvider; o.Sms.Netgsm.BaseUrl = fx.Netgsm.BaseUrl; });
        s.AddSingleton<INotificationChannel, LogSmsChannel>();
        s.AddSmsAccounts();
        s.AddWhatsAppForTests(fx);
        s.AddSingleton<NotificationWorker>();
        return s.BuildServiceProvider();
    }

    private async Task SendDueAsync(int tenantId, string smsProvider = "log")
    {
        await using var sp = Worker(smsProvider);
        using var scope = sp.CreateScope();
        await sp.GetRequiredService<NotificationWorker>().SendDueAsync(scope.ServiceProvider, default, tenantId);
    }

    private static async Task<List<JsonElement>> SmsLogsAsync(TestTenant t) =>
        (await t.GetAsync(t.Owner, "/notifications")).GetProperty("items").EnumerateArray()
            .Where(n => n.GetProperty("channel").GetString() == "Sms").ToList();

    private static async Task BookAsync(TestTenant t, string phone)
    {
        var service = await t.ServiceIdAsync("Sakal tıraşı");
        var slots = await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday));
        Assert.Equal(HttpStatusCode.Created, (await t.BookPublicAsync(service, slots[0], phone: phone)).StatusCode);
    }

    [Fact]
    public async Task Sahip_netgsm_hesabini_baglar_sifre_geri_donmez()
    {
        var t = await fx.CreateTenantAsync("berber", "sms");
        var code = $"k{Guid.NewGuid():N}"[..20];
        Assert.False((await t.GetAsync(t.Owner, "/sms")).GetProperty("connected").GetBoolean());

        var noPassword = await t.Owner.PutAsJsonAsync(t.Path("/sms"), new { userCode = code, header = "BERBER" });
        Assert.Equal(HttpStatusCode.BadRequest, noPassword.StatusCode);
        Assert.Equal("Netgsm şifresini yazın.", (await Body(noPassword)).GetProperty("error").GetString());
        var longHeader = await t.Owner.PutAsJsonAsync(t.Path("/sms"), new { userCode = code, password = "gizli-123", header = "COKUZUNBASLIK" });
        Assert.Equal("Gönderici adı en fazla 11 karakter olabilir.", (await Body(longHeader)).GetProperty("error").GetString());

        Assert.Equal(HttpStatusCode.NoContent,
            (await t.Owner.PutAsJsonAsync(t.Path("/sms"), new { userCode = code, password = "gizli-123", header = "BERBER" })).StatusCode);
        var raw = await (await t.Owner.GetAsync(t.Path("/sms"))).Content.ReadAsStringAsync();
        Assert.DoesNotContain("gizli-123", raw);
        var view = JsonDocument.Parse(raw).RootElement;
        Assert.True(view.GetProperty("connected").GetBoolean());
        Assert.True(view.GetProperty("hasPassword").GetBoolean());
        Assert.Equal("BERBER", view.GetProperty("header").GetString());

        // Şifre boş bırakılırsa kayıtlı şifre korunur; başlık değişir.
        Assert.Equal(HttpStatusCode.NoContent,
            (await t.Owner.PutAsJsonAsync(t.Path("/sms"), new { userCode = code, password = "", header = "YENIBERBER" })).StatusCode);
        var test = await t.Owner.PostAsJsonAsync(t.Path("/sms/test"), new { phone = "0555 444 33 22" });
        Assert.Equal(HttpStatusCode.OK, test.StatusCode);
        var sent = Assert.Single(fx.Netgsm.RequestsFor(code));
        Assert.Equal("gizli-123", sent["password"]);
        Assert.Equal("YENIBERBER", sent["msgheader"]);
        Assert.Equal("905554443322", sent["gsmno"]);

        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path("/sms"))).StatusCode);
        Assert.False((await t.GetAsync(t.Owner, "/sms")).GetProperty("connected").GetBoolean());
    }

    [Fact]
    public async Task Deneme_sms_hatali_hesapta_turkce_hata()
    {
        var t = await fx.CreateTenantAsync("berber", "sms");
        var before = await t.Owner.PostAsJsonAsync(t.Path("/sms/test"), new { phone = "0555 444 33 22" });
        Assert.Equal(HttpStatusCode.Conflict, before.StatusCode);
        Assert.Equal("Önce Netgsm hesabınızı kaydedin.", (await Body(before)).GetProperty("error").GetString());

        Assert.Equal(HttpStatusCode.NoContent,
            (await t.Owner.PutAsJsonAsync(t.Path("/sms"), new { userCode = "hatali", password = "yanlis-sifre", header = "BERBER" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await t.Owner.PostAsJsonAsync(t.Path("/sms/test"), new { phone = "12" })).StatusCode);
        var res = await t.Owner.PostAsJsonAsync(t.Path("/sms/test"), new { phone = "0555 444 33 22" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var error = (await Body(res)).GetProperty("error").GetString()!;
        Assert.Contains("kullanıcı adı / şifre hatalı", error);
        Assert.DoesNotContain("yanlis-sifre", error);
    }

    [Fact]
    public async Task Rezervasyon_smsi_isletmenin_hesabiyla_gider()
    {
        var a = await fx.CreateTenantAsync("berber", "sms");
        var b = await fx.CreateTenantAsync("berber", "sms");
        var code = $"k{Guid.NewGuid():N}"[..20];
        Assert.Equal(HttpStatusCode.NoContent,
            (await a.Owner.PutAsJsonAsync(a.Path("/sms"), new { userCode = code, password = "a-sifresi", header = "ABERBER" })).StatusCode);
        await BookAsync(a, "0532 111 22 33");
        await BookAsync(b, "0532 999 88 77");

        await SendDueAsync(await TenantIdAsync(a));
        await SendDueAsync(await TenantIdAsync(b));

        // A'nın SMS'i A'nın hesabıyla, A'nın başlığıyla; B'nin SMS'i A'nın hesabından gitmez (B'de sahte SMS).
        var sent = Assert.Single(fx.Netgsm.RequestsFor(code));
        Assert.Equal("ABERBER", sent["msgheader"]);
        Assert.Equal("a-sifresi", sent["password"]);
        Assert.Equal("905321112233", sent["gsmno"]);
        Assert.Equal("Sent", Assert.Single(await SmsLogsAsync(a)).GetProperty("status").GetString());
        Assert.Equal("Sent", Assert.Single(await SmsLogsAsync(b)).GetProperty("status").GetString());
        Assert.Contains("Netgsm (ABERBER)", (await ChannelNamesAsync(a)));
    }

    private static async Task<string> ChannelNamesAsync(TestTenant t) =>
        string.Join("|", (await t.GetAsync(t.Owner, "/notifications")).GetProperty("channels").EnumerateArray()
            .Select(c => c.GetProperty("name").GetString()));

    [Fact]
    public async Task Hesap_kaldirilinca_bekleyen_sms_basarisiz_olur()
    {
        var t = await fx.CreateTenantAsync("berber", "sms");
        Assert.Equal(HttpStatusCode.NoContent,
            (await t.Owner.PutAsJsonAsync(t.Path("/sms"), new { userCode = "kaldirilan", password = "x-sifre", header = "BERBER" })).StatusCode);
        await BookAsync(t, "0532 111 22 44");
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path("/sms"))).StatusCode);

        // Üretimde sahte SMS yoktur: hesap kalmayınca kayıt yeniden denenmeden başarısız olur.
        await SendDueAsync(await TenantIdAsync(t), smsProvider: "");
        var log = Assert.Single(await SmsLogsAsync(t));
        Assert.Equal("Failed", log.GetProperty("status").GetString());
        Assert.Equal("SMS hesabı bağlı değil.", log.GetProperty("lastError").GetString());
        Assert.Empty(fx.Netgsm.RequestsFor("kaldirilan"));
    }

    [Fact]
    public async Task Personel_sms_ayarini_goremez()
    {
        var t = await fx.CreateTenantAsync("berber", "sms");
        var email = $"personel@{t.Slug}.test";
        Assert.Equal(HttpStatusCode.Created, (await t.Owner.PostAsJsonAsync(t.Path("/users"),
            new { email, name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" })).StatusCode);
        var staff = await fx.LoginAsync(email, ApiFixture.OwnerPassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(t.Path("/sms"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await staff.PutAsJsonAsync(t.Path("/sms"), new { userCode = "x", password = "y", header = "Z" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await staff.PostAsJsonAsync(t.Path("/sms/test"), new { phone = "0555 444 33 22" })).StatusCode);
    }
}
