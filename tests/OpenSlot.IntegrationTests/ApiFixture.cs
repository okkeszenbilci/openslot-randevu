using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace OpenSlot.IntegrationTests;

/// <summary>
/// Entegrasyon testi ortamı: Testcontainers ile gerçek bir SQL Server 2022 kapsayıcısı açılır; API, derlenmiş haliyle
/// ayrı bir süreçte gerçek Kestrel sunucusuyla (rastgele bir yerel portta) bu veritabanına bağlanarak başlatılır.
/// Migration'lar açılışta uygulanır. Tüm testler aynı sunucuyu paylaşır; her test kendi işletmesini (benzersiz slug)
/// açtığı için birbirini etkilemez. Docker çalışıyor olmalı.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    // Yalnızca bu test ortamına ait değerler.
    public const string AdminEmail = "admin@integration.test";
    public const string AdminPassword = "Admin2026test";
    public const string OwnerPassword = "Owner2026test";
    /// <summary>Test sunucusunun JWT imza anahtarı: testler süresi dolmuş / eski token'ları kendisi üretebilsin.</summary>
    public const string JwtKey = "integration-test-only-signing-key-0123456789-abcdefghijklmnop";

    private readonly MsSqlContainer _db = new MsSqlBuilder().WithImage("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private Process? _api;
    private readonly StringBuilder _log = new();
    private Uri _baseUri = null!;
    private int _seq;

    /// <summary>Sahte Netgsm: işletmelerin kendi hesabıyla giden SMS'ler buraya gelir (gerçek Netgsm'e çıkılmaz).</summary>
    public FakeNetgsm Netgsm { get; } = new();

    /// <summary>Sahte Telegram Bot API (gerçek Telegram'a çıkılmaz).</summary>
    public FakeTelegram Telegram { get; } = new();
    /// <summary>Sahte Meta WhatsApp Cloud API (gerçek Meta'ya çıkılmaz).</summary>
    public FakeMeta Meta { get; } = new();

    /// <summary>Testin API'nin yapamadığı bir durumu (ör. 14 ay önceki rezervasyon) kurması için doğrudan SQL.</summary>
    public string ConnectionString { get; private set; } = "";

    public async Task ExecuteSqlAsync(string sql, params (string Name, object Value)[] args)
    {
        await using var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>İşletmenin ilk rezervasyonunu <paramref name="count"/> kez çoğaltır (kaynak ataması olmadan; yalnızca sayım testi için).</summary>
    public Task CopyBookingAsync(int tenantId, int count) => ExecuteSqlAsync(
        "INSERT INTO Bookings (TenantId, ServiceId, [Start], [End], CustomerName, CustomerPhone, Code, Status, CreatedAt) " +
        "SELECT b.TenantId, b.ServiceId, b.[Start], b.[End], b.CustomerName, b.CustomerPhone, LEFT(REPLACE(CAST(NEWID() AS varchar(36)), '-', ''), 12), b.Status, b.CreatedAt " +
        "FROM (SELECT TOP 1 * FROM Bookings WHERE TenantId = @t) b CROSS JOIN (SELECT TOP (@n) 1 AS x FROM sys.all_objects) n",
        ("@t", tenantId), ("@n", count));

    public static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        var cs = new SqlConnectionStringBuilder(_db.GetConnectionString())
            { InitialCatalog = "OpenSlotIntegration", TrustServerCertificate = true }.ConnectionString;
        ConnectionString = cs;

        var port = FreePort();
        _baseUri = new Uri($"http://127.0.0.1:{port}");
        var projectDir = FindProjectDir();
        var dll = Path.Combine(AppContext.BaseDirectory, "OpenSlot.Api.dll");

        var psi = new ProcessStartInfo("dotnet", $"\"{dll}\"")
        {
            WorkingDirectory = projectDir, // wwwroot ve appsettings buradan okunur
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        var env = psi.Environment;
        env["ASPNETCORE_ENVIRONMENT"] = "Development";
        env["ASPNETCORE_URLS"] = _baseUri.ToString();
        env["DOTNET_ROLL_FORWARD"] = "Major";
        env["ConnectionStrings__OpenSlot"] = cs;
        env["Demo__Seed"] = "false";
        env["Demo__EnableNaiveEndpoint"] = "false";
        env["Jwt__Key"] = JwtKey;
        env["Bootstrap__AdminEmail"] = AdminEmail;
        env["Bootstrap__AdminPassword"] = AdminPassword;
        env["Notifications__WorkerEnabled"] = "false"; // giden kutusu doğrudan kontrol edilir
        env["Privacy__RetentionWorkerEnabled"] = "false"; // KVK-04: testte elle çalıştırılır
        env["Bookings__PendingExpiryIntervalSeconds"] = "1"; // HİZ-08: saati geçen onay talepleri hızlı kapansın
        env["Notifications__Sms__Provider"] = "log";
        env["Notifications__Sms__Netgsm__BaseUrl"] = Netgsm.BaseUrl;
        env["Notifications__Email__Host"] = "";
        env["RateLimit__LoginPerMinute"] = "100000";
        env["RateLimit__RefreshPerMinute"] = "100000";
        // Web Push: testteki sahte push servisi yerel http adresinde çalışır; gönderim görevi saniyede bir.
        env["Push__AllowInsecureEndpoints"] = "true";
        env["Push__IntervalSeconds"] = "1";
        env["RateLimit__PublicReadPerMinute"] = "100000";
        env["RateLimit__PublicWritePerMinute"] = "100000";
        env["RateLimit__SignupPerMinute"] = "100000";
        // Kendi kendine kayıt: SMTP olmadığı için doğrulama bağlantısı loga yazılır, test oradan okur.
        env["Signup__PublicBaseUrl"] = _baseUri.ToString();
        env["Signup__LogLinks"] = "true";
        env["Telegram__BaseUrl"] = Telegram.BaseUrl;
        env["Telegram__WorkerIntervalSeconds"] = "1";
        env["WhatsApp__BaseUrl"] = Meta.BaseUrl;
        env["Plans__WorkerIntervalSeconds"] = "2"; // paket bilgi e-postaları testte saniyeler içinde
        env["Pricing__SiteBasicMonthly"] = "149";
        env["Pricing__SiteProfessionalMonthly"] = "499";
        // Destek talepleri bu adrese bildirilir (SMTP yok, loga yazılır); panelde iletişim kutusunda görünür.
        env["Support__Email"] = "destek@openslot.test";
        env["Support__WhatsApp"] = "905551112233";
        // İşletme siteleri: gerçek DNS yerine sabit kayıtlar (sunucu 198.51.100.7 kabul edilir).
        env["Sites__BaseDomain"] = "siteler.test";
        env["Sites__ServerAddresses__0"] = "198.51.100.7";
        env["Sites__CnameTarget"] = "hedef.siteler.test";
        env["Sites__StaticDns__dogru-sunucu.test"] = "198.51.100.7";
        env["Sites__StaticDns__www.dogru-sunucu.test"] = "198.51.100.7";
        env["Sites__StaticDns__baska-sunucu.test"] = "203.0.113.10";
        env["Sites__StaticDns__karisik-sunucu.test"] = "198.51.100.7,203.0.113.10";
        env["Sites__StaticDns__silinen-isletme.test"] = "198.51.100.7";
        env["Sites__StaticDns__sonradan-duzelen.test"] = "203.0.113.10";
        env["Sites__StaticDns__duzelmis.test"] = "198.51.100.7";
        env["Sites__StaticDns__websitem.test"] = "198.51.100.7";
        env["Sites__StaticDns__websitem-bekleyen.test"] = "203.0.113.10";
        env["Sites__StaticDns__sahip-alan.test"] = "198.51.100.7";
        env["Sites__StaticDns__sahip-bekleyen.test"] = "203.0.113.10";
        // Kayıt formundaki alan adı kontrolü: gerçek RDAP/whois yerine sabit yanıtlar.
        env["Sites__StaticRegistry__bos-alan.test"] = "available";
        env["Sites__StaticRegistry__alinmis-alan.test"] = "registered";
        env["Logging__LogLevel__Default"] = "Warning";
        // ENT-02: testteki webhook alıcısı yerel bir HttpListener (http, 127.0.0.1).
        env["Webhooks__AllowHttp"] = "true";
        env["Webhooks__AllowPrivateNetworks"] = "true";
        env["Webhooks__WorkerIntervalSeconds"] = "1";
        env["Webhooks__RetrySchedule"] = "2,2"; // ENT-03: testte yeniden deneme saniyeler içinde
        // TAK-02: testteki dış takvim yerel bir HttpListener'dan (http, 127.0.0.1) sunulur; arka plan eşitlemesi kapalı.
        env["CalendarSync__AllowHttp"] = "true";
        env["CalendarSync__AllowPrivateNetworks"] = "true";
        env["CalendarSync__Enabled"] = "false";

        _api = Process.Start(psi)!;
        _api.OutputDataReceived += (_, e) => { lock (_log) _log.AppendLine(e.Data); };
        _api.ErrorDataReceived += (_, e) => { lock (_log) _log.AppendLine(e.Data); };
        _api.BeginOutputReadLine();
        _api.BeginErrorReadLine();

        // Sunucu hazır olana kadar bekle (migration dahil).
        using var probe = Anonymous();
        for (var i = 0; i < 120; i++)
        {
            if (_api.HasExited) break;
            try
            {
                var res = await probe.GetAsync("/api/t/hazir-mi/widget");
                if (res.StatusCode == HttpStatusCode.NotFound)
                {
                    // Satış e-postası konsoldan girilir: paket talepleri bu adrese bildirilir (SMTP yok, loga yazılır).
                    using var admin = await AdminAsync();
                    (await admin.PutAsJsonAsync("/api/admin/sales-contact", new { email = "satis@openslot.test" })).EnsureSuccessStatusCode();
                    return;
                }
            }
            catch (HttpRequestException) { /* henüz dinlemiyor */ }
            await Task.Delay(500);
        }
        throw new InvalidOperationException($"API başlatılamadı:\n{_log}");
    }

    public async Task DisposeAsync()
    {
        Netgsm.Dispose();
        Telegram.Dispose();
        Meta.Dispose();
        if (_api is { HasExited: false })
        {
            _api.Kill(entireProcessTree: true);
            await _api.WaitForExitAsync();
        }
        _api?.Dispose();
        await _db.DisposeAsync();
    }

    /// <summary>Sunucu çıktısı: başarısız testte nedeni görmek için.</summary>
    public string ServerLog { get { lock (_log) return _log.ToString(); } }

    public static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    private static string FindProjectDir()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "OpenSlot.Api");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException("src/OpenSlot.Api bulunamadı.");
    }

    public HttpClient Anonymous() => new() { BaseAddress = _baseUri, Timeout = TimeSpan.FromSeconds(60) };

    public async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = Anonymous();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var token = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public Task<HttpClient> AdminAsync() => LoginAsync(AdminEmail, AdminPassword);

    /// <summary>Şablonla yeni işletme + sahibi açar; sahibin oturumunu döner.</summary>
    public async Task<TestTenant> CreateTenantAsync(string template, string prefix = "t", bool openSite = true)
    {
        var slug = $"{prefix}-{Interlocked.Increment(ref _seq)}-{Guid.NewGuid().ToString("N")[..6]}";
        var ownerEmail = $"sahip@{slug}.test";
        var admin = await AdminAsync();
        var res = await admin.PostAsJsonAsync("/api/tenants", new
        {
            name = $"Test {slug}", slug, ownerEmail, ownerName = "Test Sahibi", ownerPassword = OwnerPassword, template
        });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        // Yeni işletmenin sitesi kapalı başlar; testler çoğunlukla açık siteyle çalışır (kapalı başlangıç ayrıca denetlenir).
        if (openSite)
        {
            var id = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/tenants/{id}/site-plan", new { plan = "Basic" })).StatusCode);
        }
        return new TestTenant(slug, await LoginAsync(ownerEmail, OwnerPassword), this);
    }

    /// <summary>İşletme saatine göre bugünden en az 2 gün sonraki ilk <paramref name="day"/>.</summary>
    public static DateOnly Next(DayOfWeek day)
    {
        var d = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Istanbul).DateTime).AddDays(2);
        while (d.DayOfWeek != day) d = d.AddDays(1);
        return d;
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

public record TestTenant(string Slug, HttpClient Owner, ApiFixture Fixture)
{
    public string Path(string p) => $"/api/t/{Slug}{p}";

    public async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        var res = await client.GetAsync(Path(path));
        Assert.True(res.IsSuccessStatusCode, $"GET {path} → {(int)res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return await res.Content.ReadFromJsonAsync<JsonElement>();
    }

    public async Task<int> ServiceIdAsync(string name) =>
        (await GetAsync(Owner, "/services")).EnumerateArray().First(s => s.GetProperty("name").GetString() == name).GetProperty("id").GetInt32();

    public async Task<List<DateTime>> SlotsAsync(int serviceId, DateOnly date) =>
        (await GetAsync(Owner, $"/services/{serviceId}/availability?date={date:yyyy-MM-dd}")).EnumerateArray()
            .Select(s => s.GetProperty("start").GetDateTime()).ToList();

    /// <summary>Widget'tan (girişsiz) rezervasyon: güncel aydınlatma metni sürümüyle.</summary>
    public async Task<HttpResponseMessage> BookPublicAsync(int serviceId, DateTime start, string phone = "0555 111 22 33",
        string name = "Ayşe Kaya", string? email = null, int? consentVersion = -1, bool whatsAppConsent = false)
    {
        var client = Fixture.Anonymous();
        if (consentVersion == -1)
            consentVersion = (await GetAsync(client, "/widget")).GetProperty("privacyNoticeVersion").GetInt32();
        return await client.PostAsJsonAsync(Path("/bookings"), new
        {
            serviceId, start, customerName = name, customerPhone = phone, customerEmail = email, consentVersion, whatsAppConsent
        });
    }
}

/// <summary>
/// Sahte Netgsm HTTP GET API'si (127.0.0.1, boş port). Kullanıcı kodu "hatali" ise "30" (kullanıcı adı / şifre hatalı),
/// diğerlerinde "00 1" (kabul) döner. Gelen isteklerin sorgu parametreleri saklanır.
/// </summary>
public sealed class FakeNetgsm : IDisposable
{
    private readonly System.Net.HttpListener _listener = new();
    private readonly List<Dictionary<string, string>> _requests = [];
    public string BaseUrl { get; }

    public FakeNetgsm()
    {
        var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        probe.Start();
        var port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        BaseUrl = $"http://127.0.0.1:{port}/sms/send/get";
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        _listener.Start();
        _ = Task.Run(async () =>
        {
            while (_listener.IsListening)
            {
                System.Net.HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); } catch { return; }
                var q = ctx.Request.QueryString;
                var dict = q.AllKeys.Where(k => k is not null).ToDictionary(k => k!, k => q[k] ?? "");
                lock (_requests) _requests.Add(dict);
                var body = Encoding.UTF8.GetBytes(dict.GetValueOrDefault("usercode") == "hatali" ? "30" : "00 1");
                ctx.Response.StatusCode = 200;
                await ctx.Response.OutputStream.WriteAsync(body);
                ctx.Response.Close();
            }
        });
    }

    /// <summary>Bu kullanıcı koduyla gelen istekler.</summary>
    public List<Dictionary<string, string>> RequestsFor(string userCode)
    {
        lock (_requests) return _requests.Where(r => r.GetValueOrDefault("usercode") == userCode).ToList();
    }

    public void Dispose() { try { _listener.Stop(); _listener.Close(); } catch { } }
}

/// <summary>Yerel sahte Telegram: getMe, getUpdates ve sendMessage. "403" bitişli sohbet, botu engellemiş kişi gibi davranır.</summary>
public sealed class FakeTelegram : IDisposable
{
    public const string Token = "123456789:AAFakeTokenForIntegrationTests_0123456789";
    private readonly System.Net.HttpListener _listener = new();
    private readonly List<(long Chat, string Text)> _sent = [];
    public string BaseUrl { get; }
    /// <summary>getUpdates sonucu (JSON dizisi).</summary>
    public string Updates { get; set; } = "[]";

    public FakeTelegram()
    {
        BaseUrl = $"http://127.0.0.1:{ApiFixture.FreePort()}";
        _listener.Prefixes.Add(BaseUrl + "/");
        _listener.Start();
        _ = Task.Run(async () =>
        {
            while (_listener.IsListening)
            {
                System.Net.HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); } catch { return; }
                using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                var (status, body) = Answer(ctx.Request.Url!.AbsolutePath, await reader.ReadToEndAsync());
                ctx.Response.StatusCode = status;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
                ctx.Response.Close();
            }
        });
    }

    private (int, string) Answer(string path, string body)
    {
        if (!path.StartsWith($"/bot{Token}/")) return (401, """{"ok":false,"error_code":401,"description":"Unauthorized"}""");
        switch (path[(path.LastIndexOf('/') + 1)..])
        {
            case "getMe": return (200, """{"ok":true,"result":{"id":123456789,"is_bot":true,"username":"openslot_test_bot"}}""");
            case "getUpdates": return (200, $$"""{"ok":true,"result":{{Updates}}}""");
            default:
                var json = JsonDocument.Parse(body).RootElement;
                var chat = json.GetProperty("chat_id").GetInt64();
                if (chat == 403) return (403, """{"ok":false,"error_code":403,"description":"Forbidden: bot was blocked by the user"}""");
                lock (_sent) _sent.Add((chat, json.GetProperty("text").GetString()!));
                return (200, """{"ok":true,"result":{"message_id":1}}""");
        }
    }

    public List<string> SentTo(long chat) { lock (_sent) return _sent.Where(x => x.Chat == chat).Select(x => x.Text).ToList(); }
    public void Dispose() { try { _listener.Stop(); _listener.Close(); } catch { } }
}
