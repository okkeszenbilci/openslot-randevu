using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Data.SqlClient;
using OpenSlot.Api.Push;

namespace OpenSlot.IntegrationTests;

/// <summary>
/// Web Push: panel bilgisayarı kaydeder, müşteri işlemi olunca sunucu şifreli bildirimi push servisine gönderir.
/// Push servisi testte yerel bir HttpListener'dır (fixture: Push__AllowInsecureEndpoints=true); gövde, tarayıcının yapacağı
/// gibi testte çözülür.
/// </summary>
[Collection(ApiCollection.Name)]
public class PushTests(ApiFixture fx)
{
    /// <summary>Bir tarayıcının push aboneliği: anahtar çifti + auth sırrı + sahte servisteki uç nokta.</summary>
    private sealed class Device : IDisposable
    {
        public readonly ECDiffieHellman Key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        public readonly byte[] Auth = RandomNumberGenerator.GetBytes(16);
        public required string Endpoint { get; init; }
        public object Body => new
        {
            endpoint = Endpoint,
            keys = new { p256dh = Base64Url.Encode(WebPushCrypto.PublicKeyBytes(Key)), auth = Base64Url.Encode(Auth) }
        };
        public void Dispose() => Key.Dispose();
    }

    private sealed record Received(string Path, Dictionary<string, string> Headers, byte[] Body);

    /// <summary>Gelen istekleri kaydeden sahte push servisi; yanıt kodu ayarlanabilir.</summary>
    private sealed class FakePushService : IDisposable
    {
        private readonly HttpListener listener = new();
        public readonly Channel<Received> Requests = Channel.CreateUnbounded<Received>();
        public HttpStatusCode Status = HttpStatusCode.Created;
        public string Base { get; }

        public FakePushService()
        {
            var port = ApiFixture.FreePort();
            Base = $"http://127.0.0.1:{port}";
            listener.Prefixes.Add($"{Base}/");
            listener.Start();
            _ = Task.Run(LoopAsync);
        }

        private async Task LoopAsync()
        {
            while (listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await listener.GetContextAsync(); } catch { return; }
                using var ms = new MemoryStream();
                await ctx.Request.InputStream.CopyToAsync(ms);
                var headers = ctx.Request.Headers.AllKeys.Where(k => k is not null).ToDictionary(k => k!, k => ctx.Request.Headers[k]!, StringComparer.OrdinalIgnoreCase);
                await Requests.Writer.WriteAsync(new Received(ctx.Request.Url!.AbsolutePath, headers, ms.ToArray()));
                ctx.Response.StatusCode = (int)Status;
                ctx.Response.Close();
            }
        }

        public async Task<Received> NextAsync(int seconds = 20)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
            return await Requests.Reader.ReadAsync(cts.Token);
        }

        public void Dispose() { listener.Stop(); listener.Close(); }
    }

    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<T?> ScalarAsync<T>(string sql, params (string Name, object Value)[] args)
    {
        await using var conn = new SqlConnection(fx.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
        var r = await cmd.ExecuteScalarAsync();
        return r is null or DBNull ? default : (T)r;
    }

    private Task<int> SubscriptionCountAsync(string endpoint) =>
        ScalarAsync<int>("SELECT COUNT(*) FROM PushSubscriptions WHERE Endpoint = @e", ("@e", endpoint));

    /// <summary>Görev bu rezervasyonun olayını işleyene kadar bekler (gönderim olmadığını kanıtlamak için).</summary>
    private async Task WaitPushedAsync(int bookingId)
    {
        for (var i = 0; i < 100; i++)
        {
            var pending = await ScalarAsync<int>("SELECT COUNT(*) FROM PanelEvents WHERE BookingId = @b AND PushedAt IS NULL", ("@b", bookingId));
            var total = await ScalarAsync<int>("SELECT COUNT(*) FROM PanelEvents WHERE BookingId = @b", ("@b", bookingId));
            if (total > 0 && pending == 0)
            {
                // Olay gönderimden önce işaretlenir: turun gönderim ve kayıt temizliği kısmı da bitsin.
                await Task.Delay(1500);
                return;
            }
            await Task.Delay(200);
        }
        Assert.Fail("Olay 20 saniyede işlenmedi.");
    }

    private static async Task<int> BookAsync(TestTenant t, string name = "Ayşe Kaya", DayOfWeek day = DayOfWeek.Saturday, int index = 0)
    {
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(day)))[index];
        var res = await t.BookPublicAsync(service, slot, name: name);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await Body(res)).GetProperty("id").GetInt32();
    }

    private static JsonElement Decrypt(Received r, Device d) =>
        JsonDocument.Parse(WebPushTestDecryptor.Decrypt(r.Body, d.Key, d.Auth)).RootElement;

    [Fact]
    public async Task Widget_rezervasyonu_sifreli_ve_vapid_imzali_push_gonderir()
    {
        var t = await fx.CreateTenantAsync("berber", "push");
        using var push = new FakePushService();
        using var device = new Device { Endpoint = $"{push.Base}/send/{Guid.NewGuid():N}" };

        var key = (await Body(await t.Owner.GetAsync(t.Path("/push/key")))).GetProperty("publicKey").GetString()!;
        Assert.Equal(65, Base64Url.Decode(key).Length);
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/push/subscription"), device.Body)).StatusCode);

        var bookingId = await BookAsync(t, "Push Müşterisi");
        var r = await push.NextAsync();

        Assert.Equal(new Uri(device.Endpoint).AbsolutePath, r.Path);
        Assert.Equal("aes128gcm", r.Headers["Content-Encoding"]);
        Assert.Equal("86400", r.Headers["TTL"]);
        Assert.Equal("high", r.Headers["Urgency"]);
        // VAPID: k = sunucunun genel anahtarı; JWT bu anahtarla doğrulanır, aud = push servisinin kökeni.
        var auth = r.Headers["Authorization"];
        Assert.StartsWith("vapid t=", auth);
        var parts = auth["vapid ".Length..].Split(", ").ToDictionary(x => x[..x.IndexOf('=')], x => x[(x.IndexOf('=') + 1)..]);
        Assert.Equal(key, parts["k"]);
        var jwt = parts["t"].Split('.');
        var pub = Base64Url.Decode(key);
        using (var verifier = ECDsa.Create(new ECParameters
               { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = pub[1..33], Y = pub[33..65] } }))
            Assert.True(verifier.VerifyData(Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}"), Base64Url.Decode(jwt[2]), HashAlgorithmName.SHA256));
        Assert.Equal(push.Base, JsonDocument.Parse(Base64Url.Decode(jwt[1])).RootElement.GetProperty("aud").GetString());

        var payload = Decrypt(r, device);
        Assert.Equal("Yeni randevu", payload.GetProperty("title").GetString());
        var body = payload.GetProperty("body").GetString()!;
        Assert.StartsWith("Push Müşterisi · Saç kesimi · ", body);
        Assert.Matches(@"· \d{1,2} (Ocak|Şubat|Mart|Nisan|Mayıs|Haziran|Temmuz|Ağustos|Eylül|Ekim|Kasım|Aralık) Cumartesi \d{2}:\d{2}$", body);
        var eventId = await ScalarAsync<long>("SELECT TOP 1 Id FROM PanelEvents WHERE BookingId = @b", ("@b", bookingId));
        Assert.Equal($"openslot-{eventId}", payload.GetProperty("tag").GetString());
        Assert.Equal(eventId, payload.GetProperty("id").GetInt64());
        Assert.Equal(t.Slug, payload.GetProperty("slug").GetString());
        Assert.Equal("/panel/#/rezervasyonlar", payload.GetProperty("url").GetString());

        // Başarılı gönderim kaydedilir; aynı olay ikinci kez gönderilmez.
        await Task.Delay(2500);
        Assert.NotNull(await ScalarAsync<DateTime?>("SELECT LastSuccessAt FROM PushSubscriptions WHERE Endpoint = @e", ("@e", device.Endpoint)));
        Assert.False(push.Requests.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Iptal_ve_saat_degisikligi_de_gonderilir_panel_islemi_gonderilmez()
    {
        var t = await fx.CreateTenantAsync("berber", "push");
        using var push = new FakePushService();
        using var device = new Device { Endpoint = $"{push.Base}/send/{Guid.NewGuid():N}" };
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/push/subscription"), device.Body)).StatusCode);

        // Panelden alınan rezervasyon olay üretmez, dolayısıyla push da yok.
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slots = await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday));
        var panel = await t.Owner.PostAsJsonAsync(t.Path("/bookings"), new { serviceId = service, start = slots[3], customerName = "Panel Müşterisi", customerPhone = "0555 000 11 22" });
        Assert.Equal(HttpStatusCode.Created, panel.StatusCode);

        const string phone = "0555 430 00 01";
        var res = await t.BookPublicAsync(service, slots[0], phone: phone, name: "İptal Eden");
        var code = (await Body(res)).GetProperty("code").GetString()!;
        Assert.Equal("Yeni randevu", Decrypt(await push.NextAsync(), device).GetProperty("title").GetString());

        var client = fx.Anonymous();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(t.Path("/bookings/customer-reschedule"),
            new { code, customerPhone = phone, start = slots[2] })).StatusCode);
        var moved = Decrypt(await push.NextAsync(), device);
        Assert.Equal("Randevu saati değişti", moved.GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(t.Path("/bookings/customer-cancel"),
            new { code, customerPhone = phone })).StatusCode);
        var p = Decrypt(await push.NextAsync(), device);
        Assert.Equal("Randevu iptal edildi", p.GetProperty("title").GetString());
        Assert.StartsWith("İptal Eden · Saç kesimi · ", p.GetProperty("body").GetString());
        await Task.Delay(2500);
        Assert.False(push.Requests.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Servis_410_donerse_abonelik_silinir()
    {
        var t = await fx.CreateTenantAsync("berber", "push");
        using var push = new FakePushService { Status = HttpStatusCode.Gone };
        using var device = new Device { Endpoint = $"{push.Base}/send/{Guid.NewGuid():N}" };
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/push/subscription"), device.Body)).StatusCode);
        Assert.Equal(1, await SubscriptionCountAsync(device.Endpoint));

        await BookAsync(t);
        await push.NextAsync();
        // Olay gönderimden önce işaretlenir; kayıt yanıt gelince silinir.
        for (var i = 0; i < 50 && await SubscriptionCountAsync(device.Endpoint) > 0; i++) await Task.Delay(200);
        Assert.Equal(0, await SubscriptionCountAsync(device.Endpoint));
    }

    [Fact]
    public async Task Abonelikten_cikinca_ve_sifre_degisince_gonderilmez()
    {
        var t = await fx.CreateTenantAsync("berber", "push");
        using var push = new FakePushService();
        using var gone = new Device { Endpoint = $"{push.Base}/send/{Guid.NewGuid():N}" };
        using var stale = new Device { Endpoint = $"{push.Base}/send/{Guid.NewGuid():N}" };
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/push/subscription"), gone.Body)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/push/subscription"), stale.Body)).StatusCode);

        // Çıkış: bilgisayar kendi aboneliğini siler.
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsJsonAsync(t.Path("/push/unsubscribe"), new { endpoint = gone.Endpoint })).StatusCode);
        Assert.Equal(0, await SubscriptionCountAsync(gone.Endpoint));

        // Şifre değişti: o şifreyle kaydedilen bilgisayarlara artık gönderilmez (kayıt da silinir).
        var change = await t.Owner.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = ApiFixture.OwnerPassword, newPassword = "YeniSifre2026!" });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        var bookingId = await BookAsync(t);
        await WaitPushedAsync(bookingId);
        Assert.False(push.Requests.Reader.TryRead(out _));
        Assert.Equal(0, await SubscriptionCountAsync(stale.Endpoint));
    }

    [Fact]
    public async Task Pasif_kullaniciya_gonderilmez_ayni_cihaz_yeni_kullaniciya_tasinir()
    {
        var t = await fx.CreateTenantAsync("berber", "push");
        using var push = new FakePushService();
        using var device = new Device { Endpoint = $"{push.Base}/send/{Guid.NewGuid():N}" };

        var created = await t.Owner.PostAsJsonAsync(t.Path("/users"),
            new { email = $"personel@{t.Slug}.test", name = "Personel", password = ApiFixture.OwnerPassword, role = "Staff" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var staffId = (await Body(created)).GetProperty("id").GetInt32();
        var staff = await fx.LoginAsync($"personel@{t.Slug}.test", ApiFixture.OwnerPassword);

        // Aynı bilgisayar önce sahipte, sonra personelde: kayıt personelin olur (iki kayıt açılmaz).
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/push/subscription"), device.Body)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await staff.PutAsJsonAsync(t.Path("/push/subscription"), device.Body)).StatusCode);
        Assert.Equal(1, await SubscriptionCountAsync(device.Endpoint));
        Assert.Equal(staffId, await ScalarAsync<int>("SELECT UserId FROM PushSubscriptions WHERE Endpoint = @e", ("@e", device.Endpoint)));

        // Sahibin çıkışı başkasının aboneliğini silemez.
        await t.Owner.PostAsJsonAsync(t.Path("/push/unsubscribe"), new { endpoint = device.Endpoint });
        Assert.Equal(1, await SubscriptionCountAsync(device.Endpoint));

        // Personel pasife alınınca gönderilmez.
        var deactivate = await t.Owner.PutAsJsonAsync(t.Path($"/users/{staffId}"), new { name = "Personel", role = "Staff", isActive = false });
        Assert.True(deactivate.IsSuccessStatusCode, await deactivate.Content.ReadAsStringAsync());
        var bookingId = await BookAsync(t);
        await WaitPushedAsync(bookingId);
        Assert.False(push.Requests.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Gecersiz_abonelik_reddedilir_platform_yoneticisi_kullanamaz()
    {
        var t = await fx.CreateTenantAsync("berber", "push");
        using var device = new Device { Endpoint = "https://fcm.googleapis.com/fcm/send/abc" };
        var good = (JsonElement)JsonSerializer.SerializeToElement(device.Body);
        var p256 = good.GetProperty("keys").GetProperty("p256dh").GetString();
        var auth = good.GetProperty("keys").GetProperty("auth").GetString();

        async Task Bad(object body)
        {
            var res = await t.Owner.PutAsJsonAsync(t.Path("/push/subscription"), body);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        }
        await Bad(new { endpoint = "", keys = new { p256dh = p256, auth } });
        await Bad(new { endpoint = "nota url", keys = new { p256dh = p256, auth } });
        await Bad(new { endpoint = device.Endpoint, keys = new { p256dh = "AAAA", auth } });
        await Bad(new { endpoint = device.Endpoint, keys = new { p256dh = p256, auth = "AAAA" } });
        await Bad(new { endpoint = device.Endpoint, keys = new { p256dh = p256 } });
        await Bad(new { endpoint = "https://ornek.com/" + new string('a', 2100), keys = new { p256dh = p256, auth } });

        var admin = await fx.AdminAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(t.Path("/push/key"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync(t.Path("/push/subscription"), device.Body)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous().GetAsync(t.Path("/push/key"))).StatusCode);
    }
}
