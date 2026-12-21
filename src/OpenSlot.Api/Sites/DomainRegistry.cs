using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Sites;

/// <summary>
/// Kayıtta Profesyonel paketi seçenin yazdığı alan adı alınmış mı, boşta mı? Saf yardımcılar (birim testli):
/// kayıt edilebilir adın çıkarılması ve kayıt servislerinin yanıtlarının yorumu. Emin olunamayan her durum
/// <see cref="DomainRegistration.Unknown"/>: müşteriye yanlış "boşta" ya da "alınmış" bilgisi verilmez.
/// </summary>
public static class DomainRegistry
{
    /// <summary>.tr altında ikinci düzey uzantılar (isletmem.com.tr gibi adlar üç etiketlidir).</summary>
    private static readonly HashSet<string> TrSecondLevel =
        ["com", "net", "org", "gen", "web", "biz", "info", "av", "dr", "bel", "tel", "name", "tv", "edu", "k12", "gov", "pol", "bbs", "nom", "kep", "mil"];

    public const string FormatError = "Alan adını isletmem.com biçiminde yazın.";

    /// <summary>
    /// Kullanıcının yazdığından ("https://www.Isletmem.com.tr/") sorgulanacak ve saklanacak adı çıkarır
    /// ("isletmem.com.tr"). Platformun kendi alan adı ve onun altındaki adlar reddedilir.
    /// </summary>
    public static bool TryRegistrable(string? input, string? baseDomain, out string domain, out string error)
    {
        domain = "";
        if (!DomainNames.TryNormalize(input, out var host, out error))
        {
            if (!string.IsNullOrWhiteSpace(input) && !error.Contains("IP")) error = FormatError;
            return false;
        }
        var labels = host.Split('.');
        var take = labels[^1] == "tr" && labels.Length >= 2 && TrSecondLevel.Contains(labels[^2]) ? 3 : 2;
        if (labels.Length < take) { error = FormatError; return false; }
        var candidate = string.Join('.', labels[^take..]);
        if (DomainNames.IsUnder(candidate, baseDomain) || DomainNames.IsUnder(host, baseDomain)
            || (baseDomain is not null && DomainNames.IsUnder(baseDomain, candidate)))
        {
            error = "Bu adres OpenSlot'un kendi alan adı; kendi alan adınızı yazın.";
            return false;
        }
        domain = candidate;
        error = "";
        return true;
    }

    /// <summary>TRABIS (.tr) whois yanıtı.</summary>
    public static DomainRegistration ParseWhois(string text)
    {
        if (text.Contains("No match found", StringComparison.OrdinalIgnoreCase)) return DomainRegistration.Available;
        if (text.Contains("Domain Name:", StringComparison.OrdinalIgnoreCase)) return DomainRegistration.Registered;
        return DomainRegistration.Unknown;
    }

    /// <summary>RDAP alan adı sorgusunun HTTP durumu: 200 kayıtlı, 404 kayıt yok; başka her şey bilinmiyor.</summary>
    public static DomainRegistration FromRdapStatus(int status) => status switch
    {
        200 => DomainRegistration.Registered,
        404 => DomainRegistration.Available,
        _ => DomainRegistration.Unknown
    };

    /// <summary>IANA RDAP önyükleme dosyasından alan adının uzantısına ait RDAP adresi; yoksa null.</summary>
    public static string? RdapBase(JsonDocument bootstrap, string domain)
    {
        var tld = domain[(domain.LastIndexOf('.') + 1)..];
        if (!bootstrap.RootElement.TryGetProperty("services", out var services)) return null;
        foreach (var service in services.EnumerateArray())
        {
            if (service.GetArrayLength() < 2) continue;
            if (!service[0].EnumerateArray().Any(t => string.Equals(t.GetString(), tld, StringComparison.OrdinalIgnoreCase))) continue;
            return service[1].EnumerateArray().Select(u => u.GetString()).FirstOrDefault(u => u?.StartsWith("https://", StringComparison.Ordinal) == true)
                   ?? service[1].EnumerateArray().Select(u => u.GetString()).FirstOrDefault();
        }
        return null;
    }

    public static string Name(DomainRegistration status) => status switch
    {
        DomainRegistration.Registered => "registered",
        DomainRegistration.Available => "available",
        _ => "unknown"
    };
}

public interface IDomainRegistry
{
    /// <summary>Alan adının (kayıt edilebilir ad) durumu. Dış servis hatasında fırlatmaz, Unknown döner.</summary>
    Task<DomainRegistration> CheckAsync(string domain, CancellationToken ct);
}

/// <summary>
/// .tr → TRABIS whois (whois.trabis.gov.tr:43); diğer uzantılar → IANA önyükleme dosyasındaki RDAP servisi.
/// Her dış çağrı en fazla 4 sn; sonuç 10 dk, önyükleme dosyası 24 saat bellekte tutulur.
/// </summary>
public sealed class LiveDomainRegistry(IHttpClientFactory http, IMemoryCache cache, IOptionsMonitor<SiteOptions> options,
    ILogger<LiveDomainRegistry> log) : IDomainRegistry
{
    public const string ClientName = "rdap";
    private const string BootstrapUrl = "https://data.iana.org/rdap/dns.json";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);

    public async Task<DomainRegistration> CheckAsync(string domain, CancellationToken ct)
    {
        if (options.CurrentValue.StaticRegistry.TryGetValue(domain, out var fixedValue))
            return fixedValue.Trim().ToLowerInvariant() switch
            {
                "registered" => DomainRegistration.Registered,
                "available" => DomainRegistration.Available,
                _ => DomainRegistration.Unknown
            };

        var key = "domain-registry:" + domain;
        if (cache.TryGetValue(key, out DomainRegistration cached)) return cached;
        DomainRegistration result;
        try
        {
            result = domain.EndsWith(".tr", StringComparison.Ordinal) ? await WhoisAsync(domain, ct) : await RdapAsync(domain, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogInformation(ex, "Alan adı durumu sorgulanamadı: {Domain}", domain);
            result = DomainRegistration.Unknown;
        }
        // Bilinmeyen sonuç kısa tutulur: servis düzelince yeniden sorulsun.
        cache.Set(key, result, result == DomainRegistration.Unknown ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(10));
        return result;
    }

    private static async Task<DomainRegistration> WhoisAsync(string domain, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        using var client = new TcpClient();
        await client.ConnectAsync("whois.trabis.gov.tr", 43, timeout.Token);
        await using var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(domain + "\r\n"), timeout.Token);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = new StringBuilder();
        var buffer = new char[4096];
        int n;
        while (text.Length < 64_000 && (n = await reader.ReadAsync(buffer.AsMemory(), timeout.Token)) > 0) text.Append(buffer, 0, n);
        return DomainRegistry.ParseWhois(text.ToString());
    }

    private async Task<DomainRegistration> RdapAsync(string domain, CancellationToken ct)
    {
        var client = http.CreateClient(ClientName);
        var bootstrap = await cache.GetOrCreateAsync("domain-registry:bootstrap", async entry =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(Timeout);
            var json = await client.GetStringAsync(BootstrapUrl, timeout.Token);
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24);
            return json;
        });
        using var doc = JsonDocument.Parse(bootstrap!);
        var baseUrl = DomainRegistry.RdapBase(doc, domain);
        if (baseUrl is null) return DomainRegistration.Unknown;

        using var t = CancellationTokenSource.CreateLinkedTokenSource(ct);
        t.CancelAfter(Timeout);
        using var req = new HttpRequestMessage(HttpMethod.Get, baseUrl.TrimEnd('/') + "/domain/" + domain);
        req.Headers.Accept.ParseAdd("application/rdap+json");
        using var res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, t.Token);
        return DomainRegistry.FromRdapStatus((int)res.StatusCode);
    }
}
