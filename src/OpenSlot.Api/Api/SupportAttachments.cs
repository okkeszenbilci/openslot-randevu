using System.Text;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Api;

/// <summary>
/// Destek talebi ekleri. Güvenlik kuralları:
/// <list type="bullet">
/// <item>Yalnızca PDF ve görsel (PNG, JPEG, WebP, GIF); tür dosyanın ilk baytlarındaki imzadan belirlenir, dosya adına ve
/// istemcinin bildirdiği türe güvenilmez. SVG, HTML, Office belgeleri ve çalıştırılabilir dosyalar kabul edilmez.</item>
/// <item>Dosya başına 5 MB, mesaj başına 3 dosya, işletme başına günde 50 yükleme.</item>
/// <item>İndirme yalnızca oturumla: işletme yalnızca kendi taleplerindeki dosyaları, platform yöneticisi hepsini indirir.
/// Panel dosyayı oturumla çekip kendi penceresinde önizler (blob, yalnızca bu türler). Yanıt her zaman indirme olarak verilir (Content-Disposition: attachment), tarayıcı türü tahmin etmez (nosniff) ve
/// içerik açılsa bile betik çalıştıramaz (CSP sandbox).</item>
/// <item>Dosya adı temizlenir; uzantısı tespit edilen türe göre yeniden yazılır.</item>
/// <item>Yüklenip 24 saat içinde mesaja bağlanmayan dosyalar silinir.</item>
/// </list>
/// </summary>
public static class SupportAttachments
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxPerMessage = 3;
    public const int MaxPerDay = 50;
    public const int MaxNameLength = 120;
    private static readonly TimeSpan OrphanAge = TimeSpan.FromHours(24);

    private static readonly Dictionary<string, string> Extensions = new()
    {
        ["application/pdf"] = ".pdf", ["image/png"] = ".png", ["image/jpeg"] = ".jpg", ["image/webp"] = ".webp", ["image/gif"] = ".gif"
    };

    /// <summary>Dosyanın ilk baytlarından tür; kabul edilmeyen türde null.</summary>
    public static string? DetectContentType(ReadOnlySpan<byte> d)
    {
        if (d.Length >= 5 && d[..5].SequenceEqual("%PDF-"u8)) return "application/pdf";
        return ImageEndpoints.DetectContentType(d);
    }

    /// <summary>
    /// Görünen dosya adı: yol ve denetim karakterleri, tırnak ve ters bölü atılır; uzunluk sınırlanır; uzantı içeriğin
    /// gerçek türüne göre yazılır (ör. "fatura.pdf.exe" PDF ise "fatura.pdf").
    /// </summary>
    public static string SafeName(string? raw, string contentType)
    {
        var name = raw ?? "";
        name = name.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        var sb = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormC))
            if (!char.IsControl(c) && c is not ('"' or '<' or '>' or ':' or '*' or '?' or '|')) sb.Append(c);
        name = sb.ToString().Trim().Trim('.');
        var ext = Extensions[contentType];
        var dot = name.LastIndexOf('.');
        var stem = (dot > 0 ? name[..dot] : name).Trim();
        // "a.pdf.exe" gibi çift uzantıda içteki uzantılar da atılır.
        while (Path.GetExtension(stem) is { Length: > 1 and <= 6 } inner && inner[1..].All(char.IsAsciiLetterOrDigit))
            stem = stem[..^inner.Length].Trim();
        if (stem.Length == 0) stem = "ek";
        if (stem.Length > MaxNameLength - ext.Length) stem = stem[..(MaxNameLength - ext.Length)].Trim();
        return stem + ext;
    }

    public record View(int Id, string Name, string Type, int Size);

    public static void MapSupportAttachments(this RouteGroupBuilder tenant, RouteGroupBuilder admin)
    {
        UserRole[] all = [UserRole.Owner, UserRole.Staff];

        tenant.MapPost("/attachments", (HttpContext http, OpenSlotDbContext db, TimeProvider clock, CancellationToken ct) =>
            UploadAsync(http, db, clock, http.TenantId(), ct))
            .RequireTenantRole(all).RequireRateLimiting(RateLimits.PublicWrite);

        tenant.MapGet("/attachments/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
        {
            var tid = http.TenantId();
            var file = await db.SupportAttachments.AsNoTracking()
                .Where(x => x.Id == id && x.TenantId == tid && x.MessageId != null).FirstOrDefaultAsync(ct);
            return Serve(http, file);
        }).RequireTenantRole(all);

        admin.MapPost("/attachments", (HttpContext http, OpenSlotDbContext db, TimeProvider clock, CancellationToken ct) =>
            UploadAsync(http, db, clock, 0, ct))
            .RequireRole(UserRole.PlatformAdmin).RequireRateLimiting(RateLimits.PublicWrite);

        admin.MapGet("/attachments/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
        {
            var file = await db.SupportAttachments.AsNoTracking().Where(x => x.Id == id && x.MessageId != null).FirstOrDefaultAsync(ct);
            return Serve(http, file);
        }).RequireRole(UserRole.PlatformAdmin);
    }

    private static async Task<IResult> UploadAsync(HttpContext http, OpenSlotDbContext db, TimeProvider clock, int tenantId, CancellationToken ct)
    {
        const string tooLarge = "Dosya en fazla 5 MB olabilir.";
        if (http.Request.ContentLength is > MaxBytes) return Results.BadRequest(new { error = tooLarge, code = "too_large" });
        var now = clock.GetUtcNow().UtcDateTime;
        var userId = http.UserId();
        var dailyQuery = tenantId == 0
            ? db.SupportAttachments.Where(x => x.UploadedByUserId == userId)
            : db.SupportAttachments.Where(x => x.TenantId == tenantId);
        if (await dailyQuery.CountAsync(x => x.CreatedAt > now.AddDays(-1), ct) >= MaxPerDay)
            return Results.Json(new { error = $"Bir günde en fazla {MaxPerDay} dosya yüklenebilir." }, statusCode: StatusCodes.Status429TooManyRequests);

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await http.Request.Body.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxBytes) return Results.BadRequest(new { error = tooLarge, code = "too_large" });
            buffer.Write(chunk, 0, read);
        }
        var data = buffer.ToArray();
        if (data.Length == 0) return Results.BadRequest(new { error = "Dosya boş.", code = "empty" });
        if (DetectContentType(data) is not { } type)
            return Results.BadRequest(new { error = "Yalnızca PDF ya da görsel (PNG, JPEG, WebP, GIF) ekleyebilirsiniz.", code = "unsupported_type" });

        var rawName = http.Request.Headers["X-File-Name"].ToString();
        try { rawName = Uri.UnescapeDataString(rawName); } catch (UriFormatException) { rawName = ""; }

        // Bağlanmadan kalan eski yüklemeler (tüm işletmeler) temizlenir.
        var cutoff = now - OrphanAge;
        await db.SupportAttachments.Where(x => x.MessageId == null && x.CreatedAt < cutoff).ExecuteDeleteAsync(ct);

        var file = new SupportAttachment
        {
            TenantId = tenantId, UploadedByUserId = userId, FileName = SafeName(rawName, type), ContentType = type,
            Size = data.Length, Data = data, CreatedAt = now
        };
        db.SupportAttachments.Add(file);
        await db.SaveChangesAsync(ct);
        return Results.Ok(new View(file.Id, file.FileName, file.ContentType, file.Size));
    }

    private static IResult Serve(HttpContext http, SupportAttachment? file)
    {
        if (file is null) return Results.NotFound(new { error = "Dosya bulunamadı." });
        var h = http.Response.Headers;
        h.CacheControl = "private, no-store";
        h.XContentTypeOptions = "nosniff";
        h.ContentSecurityPolicy = "default-src 'none'; sandbox";
        h["Cross-Origin-Resource-Policy"] = "same-origin";
        return Results.File(file.Data, file.ContentType, fileDownloadName: file.FileName);
    }

    /// <summary>
    /// Mesaja eklenecek dosyaları doğrular: en fazla 3, hepsi bu kullanıcının yüklediği, henüz bağlanmamış ve (işletme
    /// tarafında) bu işletmeye ait. Hata varsa mesajı, yoksa dosyaları döner.
    /// </summary>
    public static async Task<(string? Error, List<SupportAttachment> Files)> ClaimAsync(OpenSlotDbContext db, int[]? ids, int userId,
        int? tenantId, CancellationToken ct)
    {
        var wanted = (ids ?? []).Distinct().ToArray();
        if (wanted.Length == 0) return (null, []);
        if (wanted.Length > MaxPerMessage) return ($"Bir mesaja en fazla {MaxPerMessage} dosya eklenebilir.", []);
        var files = await db.SupportAttachments
            .Where(x => wanted.Contains(x.Id) && x.MessageId == null && x.UploadedByUserId == userId
                && (tenantId == null || x.TenantId == tenantId))
            .ToListAsync(ct);
        return files.Count == wanted.Length ? (null, files) : ("Eklenen dosya bulunamadı; yeniden yükleyin.", []);
    }

    public static async Task<Dictionary<int, List<View>>> ForMessagesAsync(OpenSlotDbContext db, IEnumerable<int> messageIds, CancellationToken ct)
    {
        var ids = messageIds.ToArray();
        var rows = await db.SupportAttachments.AsNoTracking().Where(x => x.MessageId != null && ids.Contains(x.MessageId.Value))
            .OrderBy(x => x.Id).Select(x => new { MessageId = x.MessageId!.Value, x.Id, x.FileName, x.ContentType, x.Size }).ToListAsync(ct);
        return rows.GroupBy(x => x.MessageId).ToDictionary(g => g.Key, g => g.Select(x => new View(x.Id, x.FileName, x.ContentType, x.Size)).ToList());
    }
}
