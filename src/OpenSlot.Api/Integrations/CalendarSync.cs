using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;

namespace OpenSlot.Api.Integrations;

/// <summary>TAK-02: dış takvim eşitlemesi ayarları (CalendarSync bölümü).</summary>
public class CalendarSyncOptions
{
    public bool Enabled { get; set; } = true;
    /// <summary>Tüm bağlı takvimlerin kaç dakikada bir okunacağı.</summary>
    public int IntervalMinutes { get; set; } = 15;
    /// <summary>Bugünden itibaren kaç günlük etkinlik alınır.</summary>
    public int DaysAhead { get; set; } = 180;
    /// <summary>Takvim dosyasının en büyük boyutu (bayt).</summary>
    public int MaxBytes { get; set; } = 5 * 1024 * 1024;
    public int TimeoutSeconds { get; set; } = 20;
    /// <summary>Yalnızca geliştirme / test: yerel ağdaki takvim adreslerine izin verir (SSRF korumasını kapatır).</summary>
    public bool AllowPrivateNetworks { get; set; }
    /// <summary>Yalnızca geliştirme / test: http:// adreslere izin verir.</summary>
    public bool AllowHttp { get; set; }
}

/// <summary>
/// TAK-02: iCalendar (RFC 5545) dosyasından meşgul aralıkları çıkarır. Google, Outlook ve Apple'ın "gizli iCal adresi"
/// için yeterli alt küme desteklenir: tüm gün / saatli etkinlikler, UTC / TZID / yüzen saat, DURATION, iptal edilmiş
/// ve "serbest" (TRANSP:TRANSPARENT) etkinliklerin atlanması, RRULE (DAILY / WEEKLY + BYDAY / MONTHLY / YEARLY;
/// INTERVAL, COUNT, UNTIL), EXDATE ve tek bir tekrarı değiştiren RECURRENCE-ID. Sonuç işletmenin yerel saatiyle döner.
/// Saf fonksiyon: ağ ve veritabanından bağımsız test edilir.
/// </summary>
public static class IcsImport
{
    public sealed record Busy(DateTime Start, DateTime End);

    private sealed record Prop(string Name, Dictionary<string, string> Params, string Value);

    /// <summary>Zaman damgası ve nasıl yorumlanacağı: UTC, belirli bir saat dilimi ya da yüzen (işletmenin saati).</summary>
    private readonly record struct Stamp(DateTime Wall, bool Utc, TimeZoneInfo? Zone, bool AllDay);

    public static List<Busy> Parse(string ics, TimeZoneInfo target, DateTime fromLocal, DateTime toLocal, int max = 5000)
    {
        var events = ReadEvents(ics);
        // RECURRENCE-ID'li kayıtlar ana serinin o tekrarının yerine geçer: ana seriden o an çıkarılır.
        var overridden = events
            .Select(e => (Uid: Get(e, "UID")?.Value, Rid: Get(e, "RECURRENCE-ID")))
            .Where(x => x.Uid is not null && x.Rid is not null)
            .Select(x => (x.Uid!, ParseStamp(x.Rid!, target) is { } rs ? ToTarget(rs, target) : null))
            .Where(x => x.Item2 is not null)
            .Select(x => (x.Item1, x.Item2!.Value))
            .ToHashSet();

        var result = new List<Busy>();
        foreach (var e in events)
        {
            if (result.Count >= max) break;
            if (Get(e, "STATUS")?.Value.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase) == true) continue;
            if (Get(e, "TRANSP")?.Value.Equals("TRANSPARENT", StringComparison.OrdinalIgnoreCase) == true) continue;
            if (Get(e, "DTSTART") is not { } dtStart) continue;
            var start = ParseStamp(dtStart, target);
            if (start is not { } s) continue;

            var end = Get(e, "DTEND") is { } dtEnd ? ParseStamp(dtEnd, target) : null;
            var length = end is { } en ? en.Wall - s.Wall
                : Get(e, "DURATION") is { } dur && ParseDuration(dur.Value) is { } d ? d
                : s.AllDay ? TimeSpan.FromDays(1) : TimeSpan.Zero;
            if (length <= TimeSpan.Zero) continue;

            var uid = Get(e, "UID")?.Value;
            var isOverride = Get(e, "RECURRENCE-ID") is not null;
            var exdates = e.Where(p => p.Name == "EXDATE")
                .SelectMany(p => p.Value.Split(',').Select(v => ParseStamp(p with { Value = v.Trim() }, target)))
                .Select(x => x is { } st ? ToTarget(st, target) : null)
                .Where(x => x is not null).Select(x => x!.Value).ToHashSet();

            var rule = isOverride ? null : Get(e, "RRULE")?.Value;
            foreach (var occurrence in Occurrences(s, rule, toLocal, target))
            {
                if (ToTarget(occurrence, target) is not { } localStart) continue;
                if (localStart >= toLocal) break;
                if (exdates.Contains(localStart)) continue;
                if (uid is not null && !isOverride && overridden.Contains((uid, localStart))) continue;
                var localEnd = ToTarget(occurrence with { Wall = occurrence.Wall + length }, target) ?? localStart + length;
                if (localEnd <= fromLocal) continue;
                result.Add(new Busy(localStart, localEnd));
                if (result.Count >= max) break;
            }
        }
        return Merge(result);
    }

    /// <summary>Üst üste binen ve bitişik aralıkları birleştirir (daha az satır).</summary>
    public static List<Busy> Merge(IEnumerable<Busy> items)
    {
        var merged = new List<Busy>();
        foreach (var b in items.OrderBy(x => x.Start))
        {
            if (merged.Count > 0 && b.Start <= merged[^1].End)
            {
                if (b.End > merged[^1].End) merged[^1] = merged[^1] with { End = b.End };
            }
            else merged.Add(b);
        }
        return merged;
    }

    // ---------------------------------------------------------------- tekrar kuralı

    private static IEnumerable<Stamp> Occurrences(Stamp first, string? rule, DateTime toLocal, TimeZoneInfo target)
    {
        if (string.IsNullOrWhiteSpace(rule))
        {
            yield return first;
            yield break;
        }
        var parts = rule.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2)).Where(p => p.Length == 2)
            .ToDictionary(p => p[0].ToUpperInvariant(), p => p[1], StringComparer.OrdinalIgnoreCase);
        var freq = parts.GetValueOrDefault("FREQ")?.ToUpperInvariant();
        var interval = int.TryParse(parts.GetValueOrDefault("INTERVAL"), out var iv) && iv > 0 ? iv : 1;
        int? count = int.TryParse(parts.GetValueOrDefault("COUNT"), out var c) && c > 0 ? c : null;
        DateTime? until = parts.GetValueOrDefault("UNTIL") is { } u
            && ParseStamp(new Prop("UNTIL", new(), u), target) is { } us ? ToTarget(us, target) : null;
        var byDay = parts.GetValueOrDefault("BYDAY")?.Split(',')
            .Select(d => d.Trim().ToUpperInvariant()).Select(d => d.Length >= 2 ? d[^2..] : d)
            .Select(DayOf).Where(d => d is not null).Select(d => d!.Value).Distinct().ToList();

        var emitted = 0;
        bool Done(Stamp st)
        {
            if (count is { } n && emitted >= n) return true;
            var local = ToTarget(st, target);
            return local is { } l && (l >= toLocal || (until is { } un && l > un));
        }

        if (freq == "WEEKLY" && byDay is { Count: > 0 })
        {
            // Haftanın pazartesisinden başlayarak her aralık haftasında BYDAY günleri (DTSTART'tan önceki atlanır).
            var weekStart = first.Wall.Date.AddDays(-(((int)first.Wall.DayOfWeek + 6) % 7));
            var days = byDay.OrderBy(d => ((int)d + 6) % 7).ToList();
            for (var week = 0; week < 5000; week++)
            {
                var monday = weekStart.AddDays(7 * interval * week);
                foreach (var day in days)
                {
                    var wall = monday.AddDays(((int)day + 6) % 7) + first.Wall.TimeOfDay;
                    if (wall < first.Wall) continue;
                    var st = first with { Wall = wall };
                    if (Done(st)) yield break;
                    emitted++;
                    yield return st;
                }
            }
            yield break;
        }

        for (var i = 0; i < 20000; i++)
        {
            DateTime wall;
            switch (freq)
            {
                case "DAILY": wall = first.Wall.AddDays((double)interval * i); break;
                case "WEEKLY": wall = first.Wall.AddDays(7.0 * interval * i); break;
                case "MONTHLY":
                    wall = first.Wall.AddMonths(interval * i);
                    if (wall.Day != first.Wall.Day) continue; // ör. 31'i olmayan ay atlanır
                    break;
                case "YEARLY":
                    wall = first.Wall.AddYears(interval * i);
                    if (wall.Day != first.Wall.Day) continue; // 29 Şubat
                    break;
                default:
                    yield return first; // desteklenmeyen sıklık: yalnızca ilk tekrar
                    yield break;
            }
            var st = first with { Wall = wall };
            if (Done(st)) yield break;
            emitted++;
            yield return st;
        }
    }

    private static DayOfWeek? DayOf(string d) => d switch
    {
        "MO" => DayOfWeek.Monday, "TU" => DayOfWeek.Tuesday, "WE" => DayOfWeek.Wednesday, "TH" => DayOfWeek.Thursday,
        "FR" => DayOfWeek.Friday, "SA" => DayOfWeek.Saturday, "SU" => DayOfWeek.Sunday, _ => null
    };

    // ---------------------------------------------------------------- okuma

    private static List<List<Prop>> ReadEvents(string ics)
    {
        // Satır katlama (RFC 5545 §3.1): boşluk ya da sekmeyle başlayan satır bir öncekinin devamıdır.
        var lines = new List<string>();
        foreach (var raw in ics.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (raw.Length > 0 && (raw[0] == ' ' || raw[0] == '\t') && lines.Count > 0) lines[^1] += raw[1..];
            else lines.Add(raw);
        }

        var events = new List<List<Prop>>();
        List<Prop>? current = null;
        var depth = 0; // VEVENT içindeki VALARM gibi alt bileşenler atlanır
        foreach (var line in lines)
        {
            if (line.Length == 0) continue;
            if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase)) { current = new(); depth = 0; continue; }
            if (current is null) continue;
            if (line.StartsWith("BEGIN:", StringComparison.OrdinalIgnoreCase)) { depth++; continue; }
            if (line.StartsWith("END:", StringComparison.OrdinalIgnoreCase))
            {
                if (depth > 0) { depth--; continue; }
                if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase)) { events.Add(current); current = null; }
                continue;
            }
            if (depth == 0 && ParseLine(line) is { } p) current.Add(p);
        }
        return events;
    }

    private static Prop? ParseLine(string line)
    {
        var colon = IndexOfUnquoted(line, ':');
        if (colon <= 0) return null;
        var head = line[..colon].Split(';');
        var ps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in head.Skip(1))
        {
            var eq = p.IndexOf('=');
            if (eq > 0) ps[p[..eq]] = p[(eq + 1)..].Trim('"');
        }
        return new Prop(head[0].ToUpperInvariant(), ps, line[(colon + 1)..].Trim());
    }

    private static int IndexOfUnquoted(string s, char ch)
    {
        var quoted = false;
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '"') quoted = !quoted;
            else if (s[i] == ch && !quoted) return i;
        }
        return -1;
    }

    private static Prop? Get(List<Prop> e, string name) => e.FirstOrDefault(p => p.Name == name);

    private static Stamp? ParseStamp(Prop p, TimeZoneInfo target)
    {
        var v = p.Value.Trim();
        var allDay = p.Params.TryGetValue("VALUE", out var kind) && kind.Equals("DATE", StringComparison.OrdinalIgnoreCase) || v.Length == 8;
        if (allDay)
            return DateTime.TryParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? new Stamp(d, false, null, true) : null;
        var utc = v.EndsWith('Z');
        if (!DateTime.TryParseExact(v.TrimEnd('Z'), ["yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm"], CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var wall)) return null;
        // Bilinmeyen TZID (ör. Outlook'un özel adları) işletmenin saati kabul edilir.
        var zone = !utc && p.Params.TryGetValue("TZID", out var tzid) ? TenantTime.Find(tzid.Trim('/')) : null;
        return new Stamp(wall, utc, zone, false);
    }

    private static DateTime? ToTarget(Stamp s, TimeZoneInfo target)
    {
        var wall = DateTime.SpecifyKind(s.Wall, DateTimeKind.Unspecified);
        try
        {
            if (s.Utc) return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(s.Wall, DateTimeKind.Utc), target);
            if (s.Zone is { } z && z.Id != target.Id) return TimeZoneInfo.ConvertTime(wall, z, target);
            return wall;
        }
        catch (ArgumentException)
        {
            // Yaz saatine geçişte var olmayan saat: bir saat ileri alınır.
            return s.Zone is { } z ? TimeZoneInfo.ConvertTime(wall.AddHours(1), z, target) : wall;
        }
    }

    /// <summary>RFC 5545 süresi: P1D, PT1H30M, P1W, -PT15M (negatif / geçersizse null).</summary>
    public static TimeSpan? ParseDuration(string value)
    {
        var v = value.Trim().ToUpperInvariant();
        if (v.StartsWith('+')) v = v[1..];
        if (!v.StartsWith('P')) return null;
        var total = TimeSpan.Zero;
        var number = new StringBuilder();
        var inTime = false;
        foreach (var ch in v[1..])
        {
            if (char.IsDigit(ch)) { number.Append(ch); continue; }
            if (ch == 'T') { inTime = true; continue; }
            if (number.Length == 0) return null;
            var n = int.Parse(number.ToString(), CultureInfo.InvariantCulture);
            number.Clear();
            total += (ch, inTime) switch
            {
                ('W', false) => TimeSpan.FromDays(7 * n),
                ('D', false) => TimeSpan.FromDays(n),
                ('H', true) => TimeSpan.FromHours(n),
                ('M', true) => TimeSpan.FromMinutes(n),
                ('S', true) => TimeSpan.FromSeconds(n),
                _ => TimeSpan.MinValue
            };
            if (total < TimeSpan.Zero) return null;
        }
        return number.Length == 0 ? total : null;
    }
}

/// <summary>TAK-02: takvim dosyasını indirir. Testlerde sahte bir uygulamayla değiştirilir.</summary>
public interface ICalendarFetcher
{
    Task<string> FetchAsync(string url, CancellationToken ct);
}

/// <summary>
/// Webhook gönderimindeki SSRF korumasıyla aynı: bağlanılan IP adresi yerel / özel ağdaysa bağlantı kurulmaz (DNS
/// rebinding ve yönlendirmeler dahil, çünkü kontrol her bağlantıda yapılır). Boyut sınırı aşılırsa okuma durur.
/// </summary>
public class HttpCalendarFetcher : ICalendarFetcher
{
    private readonly HttpClient http;
    private readonly int maxBytes;

    public HttpCalendarFetcher(IOptions<CalendarSyncOptions> options)
    {
        var o = options.Value;
        maxBytes = o.MaxBytes;
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 3,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectCallback = async (ctx, ct) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
                var allowed = o.AllowPrivateNetworks ? addresses : addresses.Where(a => !WebhookRules.IsPrivate(a)).ToArray();
                if (allowed.Length == 0)
                    throw new HttpRequestException("Takvim adresi yerel/özel bir ağa çözülüyor; güvenlik nedeniyle okunmadı.");
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(allowed, ctx.DnsEndPoint.Port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
        http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(Math.Clamp(o.TimeoutSeconds, 3, 120)) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("OpenSlot-CalendarSync/1.0");
        http.DefaultRequestHeaders.Accept.ParseAdd("text/calendar");
    }

    public async Task<string> FetchAsync(string url, CancellationToken ct)
    {
        using var res = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!res.IsSuccessStatusCode)
            throw new HttpRequestException($"Takvim sunucusu {(int)res.StatusCode} döndü.");
        if (res.Content.Headers.ContentLength > maxBytes)
            throw new HttpRequestException("Takvim dosyası çok büyük.");
        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > maxBytes) throw new HttpRequestException("Takvim dosyası çok büyük.");
        }
        var text = Encoding.UTF8.GetString(buffer.ToArray());
        if (!text.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
            throw new HttpRequestException("Adres bir iCal takvimi döndürmedi (BEGIN:VCALENDAR bulunamadı).");
        return text;
    }
}

/// <summary>
/// TAK-02: kaynağın dış takvimini okur ve oradaki meşgul aralıkları o kaynağın kapalı dönemleri olarak yazar
/// (öncekiler silinip yeniden yazılır). Böylece personelin Google / Outlook takvimindeki toplantı ya da izin
/// OpenSlot'ta o saati doldurur; OpenSlot randevuları da TAK-01 aboneliğiyle onun takvimine gider (iki yönlü).
/// </summary>
public class CalendarSyncService(OpenSlotDbContext db, ICalendarFetcher fetcher, IOptions<CalendarSyncOptions> options,
    TimeProvider clock, ILogger<CalendarSyncService> logger)
{
    public const string ExternalReason = "Dış takvimde dolu";

    public record Result(bool Ok, int Busy, string? Error, DateTime? SyncedAt);

    /// <summary>Adresi doğrular ve https'e çevirir (webcal:// → https://). Geçersizse hata mesajı döner.</summary>
    public static (string? Url, string? Error) NormalizeUrl(string? url, bool allowHttp = false)
    {
        var u = url?.Trim();
        if (string.IsNullOrEmpty(u)) return (null, "Takvim adresi zorunlu.");
        if (u.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) u = "https://" + u["webcal://".Length..];
        if (u.Length > 1000) return (null, "Adres en fazla 1000 karakter olabilir.");
        if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || !(uri.Scheme == Uri.UriSchemeHttps || allowHttp && uri.Scheme == Uri.UriSchemeHttp))
            return (null, "Takvimin gizli iCal adresini girin (https:// ya da webcal:// ile başlar).");
        if (!string.IsNullOrEmpty(uri.UserInfo)) return (null, "Adreste kullanıcı adı/şifre olamaz.");
        return (u, null);
    }

    public async Task<Result> SyncAsync(int resourceId, CancellationToken ct = default)
    {
        var resource = await db.Resources.FirstOrDefaultAsync(r => r.Id == resourceId, ct);
        if (resource?.ExternalCalendarUrl is not { } url) return new Result(false, 0, "Dış takvim bağlı değil.", null);
        var tz = await db.Tenants.AsNoTracking().Where(t => t.Id == resource.TenantId).Select(t => t.TimeZone).FirstAsync(ct);
        var zone = TenantTime.Find(tz) ?? TimeZoneInfo.Utc;
        var today = TenantTime.LocalNow(clock.GetUtcNow(), tz).Date;
        var from = today.AddDays(-1);
        var to = today.AddDays(Math.Clamp(options.Value.DaysAhead, 1, 730));

        List<IcsImport.Busy> busy;
        try
        {
            var ics = await fetcher.FetchAsync(url, ct);
            busy = IcsImport.Parse(ics, zone, from, to);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            var message = ex is TaskCanceledException ? "Zaman aşımı: takvim sunucusu yanıt vermedi." : ex.GetBaseException().Message;
            if (message.Length > 300) message = message[..300];
            resource.ExternalCalendarError = message;
            await db.SaveChangesAsync(ct);
            logger.LogWarning("Dış takvim okunamadı: kaynak {ResourceId}: {Error}", resourceId, message);
            return new Result(false, 0, message, resource.ExternalCalendarSyncedAt);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.TimeOffs.Where(x => x.ResourceId == resourceId && x.IsExternal).ExecuteDeleteAsync(ct);
        db.TimeOffs.AddRange(busy.Select(b => new TimeOff
        {
            TenantId = resource.TenantId, ResourceId = resourceId, Start = b.Start, End = b.End,
            Reason = ExternalReason, IsExternal = true
        }));
        resource.ExternalCalendarSyncedAt = clock.GetUtcNow().UtcDateTime;
        resource.ExternalCalendarError = null;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new Result(true, busy.Count, null, resource.ExternalCalendarSyncedAt);
    }
}

/// <summary>TAK-02: bağlı tüm dış takvimleri düzenli aralıklarla eşitler (birden fazla sunucuda yalnızca biri).</summary>
public class CalendarSyncWorker(IServiceScopeFactory scopes, IOptions<CalendarSyncOptions> options, ILogger<CalendarSyncWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, options.Value.IntervalMinutes)));
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Dış takvim eşitleme görevi çalışırken hata oluştu");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
        await using var exclusive = await Hosting.DistributedLock.TryAcquireAsync(db, Hosting.DistributedLock.Names.CalendarSync, ct: ct);
        if (exclusive is null) return;
        var ids = await db.Resources.AsNoTracking()
            .Where(r => r.ExternalCalendarUrl != null && r.IsActive)
            .Join(db.Tenants.Where(t => t.SuspendedAt == null), r => r.TenantId, t => t.Id, (r, _) => r.Id)
            .ToListAsync(ct);
        foreach (var id in ids)
        {
            using var itemScope = scopes.CreateScope();
            await itemScope.ServiceProvider.GetRequiredService<CalendarSyncService>().SyncAsync(id, ct);
        }
    }
}
