using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Api;

/// <summary>
/// Logo ve kaynak fotoğrafı yükleme. Panel dosyayı ham gövde olarak gönderir (multipart yok); tür, dosya başlığındaki
/// imzadan belirlenir, istemcinin bildirdiği Content-Type'a güvenilmez. SVG kabul edilmez (betik taşıyabilir).
/// </summary>
public static class ImageEndpoints
{
    public const int MaxBytes = 1024 * 1024;
    public const string PathPrefix = "/api/images/";

    /// <summary>Dosyanın ilk baytlarından görsel türü; tanınmazsa null.</summary>
    public static string? DetectContentType(ReadOnlySpan<byte> d)
    {
        if (d.Length >= 8 && d[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return "image/jpeg";
        if (d.Length >= 12 && d[..4].SequenceEqual("RIFF"u8) && d[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        if (d.Length >= 6 && (d[..6].SequenceEqual("GIF87a"u8) || d[..6].SequenceEqual("GIF89a"u8))) return "image/gif";
        return null;
    }

    /// <summary>"/api/images/{guid}" biçimindeki yerel görsel adresi mi?</summary>
    public static bool IsLocalImagePath(string url) =>
        url.StartsWith(PathPrefix, StringComparison.Ordinal) && Guid.TryParseExact(url[PathPrefix.Length..], "D", out _);

    public static void MapImageUploads(this RouteGroupBuilder t)
    {
        t.MapPost("/images", async (HttpContext http, OpenSlotDbContext db) =>
        {
            if (http.Request.ContentLength is > MaxBytes)
                return Results.BadRequest(new { error = "Görsel en fazla 1 MB olabilir.", code = "too_large" });

            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await http.Request.Body.ReadAsync(chunk, http.RequestAborted)) > 0)
            {
                if (buffer.Length + read > MaxBytes)
                    return Results.BadRequest(new { error = "Görsel en fazla 1 MB olabilir.", code = "too_large" });
                buffer.Write(chunk, 0, read);
            }
            var data = buffer.ToArray();
            if (data.Length == 0) return Results.BadRequest(new { error = "Dosya boş.", code = "empty" });
            if (DetectContentType(data) is not { } type)
                return Results.BadRequest(new { error = "Yalnızca PNG, JPEG, WebP veya GIF yükleyebilirsiniz.", code = "unsupported_type" });

            var tenantId = http.TenantId();
            await RemoveOrphansAsync(db, tenantId);
            var image = new StoredImage { Id = Guid.NewGuid(), TenantId = tenantId, ContentType = type, Data = data };
            db.StoredImages.Add(image);
            await db.SaveChangesAsync();
            return Results.Created($"{PathPrefix}{image.Id}", new { url = $"{PathPrefix}{image.Id}" });
        }).WithTags("Ayarlar").RequireTenantRole(UserRole.Owner)
          .Accepts<byte[]>("image/png", "image/jpeg", "image/webp", "image/gif");
    }

    /// <summary>Herkese açık görsel adresi: panel, widget (başka sitelerde) ve e-postalar buradan yükler.</summary>
    public static void MapImages(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/images/{id:guid}", async (Guid id, HttpContext http, OpenSlotDbContext db) =>
        {
            var image = await db.StoredImages.AsNoTracking().Where(x => x.Id == id)
                .Select(x => new { x.ContentType, x.Data }).FirstOrDefaultAsync();
            if (image is null) return Results.NotFound();
            var h = http.Response.Headers;
            // Adres içerikle birlikte değişir (yeni yükleme = yeni Guid): sonsuza dek önbelleğe alınabilir.
            h.CacheControl = "public, max-age=31536000, immutable";
            h.XContentTypeOptions = "nosniff";
            h.ContentSecurityPolicy = "default-src 'none'; sandbox";
            h["Cross-Origin-Resource-Policy"] = "cross-origin";
            return Results.File(image.Data, image.ContentType);
        }).WithTags("Widget").ExcludeFromDescription();
    }

    /// <summary>
    /// Logo ya da fotoğraf değiştirilince eski görsel sahipsiz kalır. Bir saatten eski ve hiçbir yerde kullanılmayan
    /// görseller yeni yüklemede silinir (yeni yüklenip henüz kaydedilmemiş olanlar korunur).
    /// </summary>
    static async Task RemoveOrphansAsync(OpenSlotDbContext db, int tenantId)
    {
        var cutoff = DateTime.UtcNow.AddHours(-1);
        var used = await db.Tenants.Where(x => x.Id == tenantId && x.LogoUrl != null).Select(x => x.LogoUrl!)
            .Concat(db.Resources.Where(x => x.TenantId == tenantId && x.PhotoUrl != null).Select(x => x.PhotoUrl!))
            .ToListAsync();
        var keep = used.Where(IsLocalImagePath).Select(u => Guid.Parse(u[PathPrefix.Length..])).ToList();
        await db.StoredImages.Where(x => x.TenantId == tenantId && x.CreatedAt < cutoff && !keep.Contains(x.Id))
            .ExecuteDeleteAsync();
    }
}
