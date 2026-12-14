using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenSlot.Api.Data;

namespace OpenSlot.Api.Hosting;

/// <summary>
/// Canlı ortam ayarları: ters vekil (Caddy/Nginx) arkasında gerçek istemci IP'si ve https bilgisi, sağlık kontrolleri
/// ve "katı üretim" denetimi (demo değerleriyle açılmayı engeller).
/// </summary>
public static class Deployment
{
    public const string LiveTag = "live";
    public const string ReadyTag = "ready";

    // ------------------------------------------------------------------ Ters vekil

    /// <summary>
    /// ReverseProxy:Enabled=true ise X-Forwarded-For / X-Forwarded-Proto yalnızca güvenilen adreslerden kabul edilir:
    /// ReverseProxy:KnownNetworks (CIDR, virgülle) ve ReverseProxy:KnownProxies (IP, virgülle). Başka bir adresten gelen
    /// başlık yok sayılır; böylece istemci sahte X-Forwarded-For ile hız sınırını aşamaz.
    /// </summary>
    public static void AddReverseProxy(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1; // yalnızca en yakın vekilin eklediği değer
            foreach (var network in ParseNetworks(config["ReverseProxy:KnownNetworks"])) o.KnownNetworks.Add(network);
            foreach (var proxy in ParseAddresses(config["ReverseProxy:KnownProxies"])) o.KnownProxies.Add(proxy);
        });
    }

    public static bool ReverseProxyEnabled(IConfiguration config) => config.GetValue<bool>("ReverseProxy:Enabled");

    /// <summary>"172.30.0.0/24, 10.0.0.0/8" → ağ listesi. Hatalı değer açılışta açık bir hata verir.</summary>
    public static IReadOnlyList<Microsoft.AspNetCore.HttpOverrides.IPNetwork> ParseNetworks(string? value)
    {
        var list = new List<Microsoft.AspNetCore.HttpOverrides.IPNetwork>();
        foreach (var item in Split(value))
        {
            var parts = item.Split('/');
            if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var prefix) || !int.TryParse(parts[1], out var length)
                || length < 0 || length > (prefix.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? 128 : 32))
                throw new InvalidOperationException($"ReverseProxy:KnownNetworks geçersiz: \"{item}\" (beklenen biçim: 172.30.0.0/24)");
            list.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(prefix, length));
        }
        return list;
    }

    public static IReadOnlyList<IPAddress> ParseAddresses(string? value) =>
        Split(value).Select(item => IPAddress.TryParse(item, out var ip)
            ? ip
            : throw new InvalidOperationException($"ReverseProxy:KnownProxies geçersiz: \"{item}\"")).ToList();

    private static IEnumerable<string> Split(string? value) =>
        (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // ------------------------------------------------------------------ Sağlık kontrolleri

    /// <summary>
    /// /health/live: süreç ayakta mı (veritabanına bakmaz; yeniden başlatma kararı için).
    /// /health/ready: veritabanına bağlanabiliyor mu (trafik yönlendirme kararı için).
    /// </summary>
    public static void AddOpenSlotHealthChecks(this IServiceCollection services) =>
        services.AddHealthChecks()
            .AddCheck("process", () => HealthCheckResult.Healthy(), tags: [LiveTag])
            .AddCheck<DatabaseHealthCheck>("database", tags: [ReadyTag]);

    public static void MapOpenSlotHealthChecks(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new() { Predicate = c => c.Tags.Contains(LiveTag), ResponseWriter = WriteStatus });
        app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains(ReadyTag), ResponseWriter = WriteStatus });
    }

    private static Task WriteStatus(HttpContext ctx, HealthReport report)
    {
        ctx.Response.Headers.CacheControl = "no-store";
        // Ayrıntı (hata iletisi, bağlantı bilgisi) dışarı verilmez; yalnızca durum.
        return ctx.Response.WriteAsJsonAsync(new { status = report.Status.ToString().ToLowerInvariant() });
    }

    private sealed class DatabaseHealthCheck(OpenSlotDbContext db) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
        {
            try
            {
                return await db.Database.CanConnectAsync(ct)
                    ? HealthCheckResult.Healthy()
                    : HealthCheckResult.Unhealthy("Veritabanına bağlanılamıyor.");
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy("Veritabanına bağlanılamıyor.", ex);
            }
        }
    }

    // ------------------------------------------------------------------ Katı üretim denetimi

    /// <summary>
    /// Production:Strict=true ise uygulama demo/geliştirme değerleriyle açılmaz. Boş liste = sorun yok.
    /// Saf fonksiyon: birim testli.
    /// </summary>
    public static IReadOnlyList<string> ProductionProblems(IConfiguration config)
    {
        var problems = new List<string>();
        if (!config.GetValue<bool>("Production:Strict")) return problems;

        var jwtKey = config["Jwt:Key"] ?? "";
        if (System.Text.Encoding.UTF8.GetByteCount(jwtKey) < 32 || jwtKey.Contains("dev-only", StringComparison.OrdinalIgnoreCase)
            || jwtKey.Contains("CHANGE-ME", StringComparison.OrdinalIgnoreCase))
            problems.Add("Jwt__Key en az 32 karakterlik rastgele bir değer olmalı (örnek/geliştirme anahtarı kullanılamaz).");
        if (config.GetValue<bool>("Demo:Seed"))
            problems.Add("Demo__Seed kapalı olmalı (demo işletmeleri ve bilinen şifreli hesaplar açılır).");
        if (config.GetValue<bool>("Demo:EnableNaiveEndpoint"))
            problems.Add("Demo__EnableNaiveEndpoint kapalı olmalı.");
        if (config.GetValue<bool>("Webhooks:AllowHttp") || config.GetValue<bool>("Webhooks:AllowPrivateNetworks"))
            problems.Add("Webhooks__AllowHttp ve Webhooks__AllowPrivateNetworks kapalı olmalı (SSRF koruması).");
        if (config.GetValue<bool>("CalendarSync:AllowHttp") || config.GetValue<bool>("CalendarSync:AllowPrivateNetworks"))
            problems.Add("CalendarSync__AllowHttp ve CalendarSync__AllowPrivateNetworks kapalı olmalı (SSRF koruması).");
        if (config.GetValue<bool>("Signup:LogLinks"))
            problems.Add("Signup__LogLinks kapalı olmalı (doğrulama bağlantıları loga yazılır).");
        var baseUrl = config["Signup:PublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl) || !baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            problems.Add("Signup__PublicBaseUrl dışarıdan erişilen https adresi olmalı (e-postadaki bağlantılar bununla kurulur).");
        var adminPassword = config["Bootstrap:AdminPassword"];
        if (!string.IsNullOrEmpty(adminPassword) && (adminPassword.Length < 12 || adminPassword == "Admin2026dev"))
            problems.Add("Bootstrap__AdminPassword en az 12 karakter olmalı ve örnek şifre kullanılamaz.");
        if (config.GetSection("Sites:StaticDns").GetChildren().Any())
            problems.Add("Sites__StaticDns boş olmalı (yalnızca geliştirme/test içindir; gerçek DNS denetimini atlatır).");
        return problems;
    }

    public static void EnsureProductionReady(IConfiguration config)
    {
        var problems = ProductionProblems(config);
        if (problems.Count > 0)
            throw new InvalidOperationException(
                "Production:Strict açık ama yapılandırma canlı ortam için uygun değil:\n- " + string.Join("\n- ", problems));
    }
}
