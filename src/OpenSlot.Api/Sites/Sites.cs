using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;

namespace OpenSlot.Api.Sites;

/// <summary>
/// İşletme sitelerinin yayın ayarları ("Sites" bölümü).
/// <para><see cref="BaseDomain"/>: her işletmeye kendiliğinden verilen alt alan adının kökü ({slug}.BaseDomain).</para>
/// <para><see cref="ServerAddresses"/>: müşterinin A/AAAA kaydıyla göstermesi gereken sunucu adresleri; doğrulama buna bakar.</para>
/// <para><see cref="CnameTarget"/>: www gibi alt alan adları için önerilen CNAME hedefi (yalnızca talimatta gösterilir).</para>
/// <para><see cref="StaticDns"/>: yalnızca geliştirme ve test için; "alanadi" → "ip1,ip2". Gerçek DNS'in yerine geçer.</para>
/// </summary>
public sealed class SiteOptions
{
    public string? BaseDomain { get; set; }
    public string[] ServerAddresses { get; set; } = [];
    public string? CnameTarget { get; set; }
    public int MaxDomainsPerTenant { get; set; } = 10;
    /// <summary>Sitelerin portu; protokolün varsayılanı değilse (yerelde 8088) bağlantılara eklenir.</summary>
    public int? PublicPort { get; set; }
    /// <summary>
    /// Sitelerin protokolü: canlıda https. Yerel geliştirmede http (sertifika kurmadan açılsın diye; siteler
    /// *.openslot.localhost adreslerinde, tarayıcılar .localhost'u kendiliğinden bu bilgisayara yönlendirir).
    /// </summary>
    public string PublicScheme { get; set; } = "https";
    public Dictionary<string, string> StaticDns { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>
    /// Yalnızca geliştirme ve test: alan adı → "registered" / "available" / "unknown". Kayıt formundaki alan adı
    /// kontrolü burada bulduğunu dış servise sormadan döner (bkz. <see cref="LiveDomainRegistry"/>).
    /// </summary>
    public Dictionary<string, string> StaticRegistry { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string? NormalizedBaseDomain => DomainNames.TryNormalize(BaseDomain, allowLocal: true, out var host, out _) ? host : null;

    public IReadOnlyList<IPAddress> Addresses => ServerAddresses
        .SelectMany(a => a.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Select(a => IPAddress.TryParse(a, out var ip) ? Canonical(ip) : null)
        .OfType<IPAddress>().Distinct().ToList();

    /// <summary>Canlı önizlemenin alt alan adı: onizleme.{BaseDomain}. Hiçbir işletmeye verilmez.</summary>
    public const string PreviewLabel = "onizleme";

    /// <summary>Tanıtım sayfasındaki canlı önizlemenin kökü (ör. https://onizleme.openslot.app); site alan adı yoksa null.</summary>
    public string? PreviewOrigin => NormalizedBaseDomain is { } b ? SiteUrl($"{PreviewLabel}.{b}") : null;

    /// <summary>Panelde gösterilen site bağlantısı.</summary>
    public string SiteUrl(string host)
    {
        var scheme = PublicScheme == "http" ? "http" : "https";
        var defaultPort = scheme == "http" ? 80 : 443;
        return PublicPort is null || PublicPort == defaultPort ? $"{scheme}://{host}" : $"{scheme}://{host}:{PublicPort}";
    }

    internal static IPAddress Canonical(IPAddress ip) => ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
}

/// <summary>
/// Paketlerin aylık fiyatı (TL, KDV hariç). Site* alanları yalnızca eski koşullardaki işletmelere gösterilir; boşsa
/// fiyat yerine "Bilgi alın" yazar. Ödeme sistemde alınmaz.
/// </summary>
public sealed class PricingOptions
{
    public decimal? ProMonthly { get; set; } = 399;
    public decimal? ProSiteMonthly { get; set; } = 649;
    public decimal? Pro => ProMonthly is > 0 ? ProMonthly : null;
    public decimal? ProSite => ProSiteMonthly is > 0 ? ProSiteMonthly : null;
    public decimal? SiteBasicMonthly { get; set; }
    public decimal? SiteProfessionalMonthly { get; set; }
    /// <summary>Satış e-postası: paket talepleri buraya bildirilir; panelde "Soru sorun" bağlantısı.</summary>
    public string? ContactEmail { get; set; }
}

/// <summary>Alan adı biçimi: küçük harfe çevirme, IDN (ör. "çiçek.com") → punycode, doğrulama.</summary>
public static class DomainNames
{
    private static readonly IdnMapping Idn = new();

    /// <summary>
    /// Kullanıcının yazdığı ya da Host başlığından gelen değeri ("https://www.Berber.com/", "berber.com:443") sade
    /// alan adına çevirir. Geçersizse <paramref name="error"/> Türkçe nedeni taşır.
    /// </summary>
    /// <param name="allowLocal">
    /// .localhost / .local uzantısına izin verilir mi. Müşterinin eklediği alan adında asla (internette çalışmaz); yalnızca
    /// sistemin kendi site alan adı ayarında ve gelen isteğin çözülmesinde (yerel geliştirme: *.openslot.localhost).
    /// </param>
    public static bool TryNormalize(string? input, out string host, out string error) => TryNormalize(input, false, out host, out error);

    public static bool TryNormalize(string? input, bool allowLocal, out string host, out string error)
    {
        host = "";
        error = "Alan adı gerekli.";
        var s = (input ?? "").Trim();
        if (s.Length == 0) return false;

        var scheme = s.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0) s = s[(scheme + 3)..];
        var cut = s.IndexOfAny(['/', '?', '#']);
        if (cut >= 0) s = s[..cut];
        if (s.Contains('@')) { error = "Alan adı kullanıcı bilgisi içeremez."; return false; }
        if (s.StartsWith('[')) { error = "IP adresi alan adı olarak eklenemez."; return false; }
        var colon = s.LastIndexOf(':');
        if (colon >= 0)
        {
            if (!int.TryParse(s[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out _))
            { error = "Alan adı geçersiz."; return false; }
            s = s[..colon];
        }
        s = s.TrimEnd('.');
        if (s.Length == 0) return false;
        if (IPAddress.TryParse(s, out _)) { error = "IP adresi alan adı olarak eklenemez."; return false; }

        string ascii;
        try { ascii = Idn.GetAscii(s.ToLowerInvariant()); }
        catch (ArgumentException) { error = "Alan adı geçersiz karakter içeriyor."; return false; }

        if (ascii.Length > 253) { error = "Alan adı çok uzun."; return false; }
        var labels = ascii.Split('.');
        if (labels.Length < 2) { error = "Alan adı uzantısıyla birlikte yazılmalı (ör. berberali.com)."; return false; }
        foreach (var l in labels)
        {
            if (l.Length is 0 or > 63 || l[0] == '-' || l[^1] == '-' || !l.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            { error = "Alan adı geçersiz. Yalnızca harf, rakam, tire ve nokta kullanılabilir."; return false; }
        }
        if (labels[^1].All(char.IsAsciiDigit)) { error = "Alan adı geçersiz."; return false; }
        if (!allowLocal && labels[^1] is "localhost" or "local" or "internal") { error = "Bu alan adı internette kullanılamaz."; return false; }

        host = ascii;
        error = "";
        return true;
    }

    /// <summary>Gösterim için punycode'u okunur hale getirir (xn--iek-... → çiçek).</summary>
    public static string Display(string host)
    {
        try { return Idn.GetUnicode(host); } catch (ArgumentException) { return host; }
    }

    /// <summary>host, base'in kendisi ya da bir alt alan adı mı?</summary>
    public static bool IsUnder(string host, string? baseDomain) =>
        baseDomain is { Length: > 0 } && (host == baseDomain || host.EndsWith("." + baseDomain, StringComparison.Ordinal));
}

/// <summary>Alan adının IP adreslerini çözer. Testte ve geliştirmede <see cref="SiteOptions.StaticDns"/> kullanılır.</summary>
public interface IDomainResolver
{
    /// <summary>Kayıt yoksa boş liste döner; DNS'e ulaşılamazsa <see cref="DomainResolutionException"/> fırlatır.</summary>
    Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken ct);
}

public sealed class DomainResolutionException(string message) : Exception(message);

public sealed class DnsDomainResolver(IOptionsMonitor<SiteOptions> options) : IDomainResolver
{
    public async Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken ct)
    {
        if (options.CurrentValue.StaticDns.TryGetValue(host, out var fixedIps))
            return fixedIps.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(a => IPAddress.TryParse(a, out var ip) ? ip : null).OfType<IPAddress>().ToList();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            return await Dns.GetHostAddressesAsync(host, timeout.Token);
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.HostNotFound or SocketError.NoData)
        {
            return [];
        }
        catch (SocketException)
        {
            throw new DomainResolutionException("DNS sunucusuna ulaşılamadı; birazdan yeniden deneyin.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new DomainResolutionException("DNS sorgusu zaman aşımına uğradı; birazdan yeniden deneyin.");
        }
    }
}

/// <summary>Doğrulama sonucu: başarılıysa <see cref="Error"/> null.</summary>
public sealed record DomainCheck(bool Ok, string? Error, IReadOnlyList<string> Found);

/// <summary>
/// Alan adı yalnızca tüm A/AAAA kayıtları bu sunucuyu gösteriyorsa doğrulanır. Eski bir kayıt başka yeri gösteriyorsa
/// ziyaretçilerin bir kısmı yanlış sunucuya gider ve sertifika alınamaz; bu yüzden "en az biri" yetmez.
/// </summary>
public sealed class DomainVerifier(IDomainResolver resolver, IOptionsMonitor<SiteOptions> options)
{
    public async Task<DomainCheck> CheckAsync(string host, CancellationToken ct)
    {
        var expected = options.CurrentValue.Addresses;
        if (expected.Count == 0)
            return new(false, "Sunucu adresi ayarlanmamış (Sites:ServerAddresses). Doğrulama yapılamıyor.", []);

        IReadOnlyList<IPAddress> found;
        try { found = await resolver.ResolveAsync(host, ct); }
        catch (DomainResolutionException ex) { return new(false, ex.Message, []); }

        var ips = found.Select(SiteOptions.Canonical).Distinct().ToList();
        var shown = ips.Select(ip => ip.ToString()).ToList();
        if (ips.Count == 0)
            return new(false, "Alan adı için DNS kaydı bulunamadı. Kaydı yeni eklediyseniz yayılması birkaç saat sürebilir.", shown);

        var wrong = ips.Where(ip => !expected.Contains(ip)).Select(ip => ip.ToString()).ToList();
        if (wrong.Count == ips.Count)
            return new(false, $"Alan adı başka bir sunucuyu gösteriyor ({string.Join(", ", wrong)}).", shown);
        if (wrong.Count > 0)
            return new(false, $"Alan adının bazı kayıtları hâlâ başka bir sunucuyu gösteriyor ({string.Join(", ", wrong)}); bu kayıtlar silinmeli.", shown);
        return new(true, null, shown);
    }
}
