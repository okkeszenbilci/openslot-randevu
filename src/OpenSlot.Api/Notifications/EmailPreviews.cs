using Microsoft.Extensions.Caching.Memory;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Notifications;

/// <summary>
/// Tasarımlı e-posta önizlemesi. Panelin CSP'si satır içi stile izin vermediği için HTML panelin içine (srcdoc) konamaz;
/// sunucu ürettiği HTML'i kısa süre bellekte tutar, panel onu bu adresten betik çalıştıramayan bir çerçevede açar.
/// Adres tahmin edilemez ve 10 dakika sonra geçersizdir. Bellek sınırlıdır: en çok <c>capacity</c> önizleme tutulur
/// (her biri birkaç on KB); dolduğunda yenisi eklenmez, süresi dolanlar boşaldıkça yer açılır.
/// </summary>
public class EmailPreviews(int capacity = 2000)
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = capacity });

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public const string Csp = "default-src 'none'; style-src 'unsafe-inline'; img-src data:; frame-ancestors 'self'";

    public static string Url(string token) => $"/email-preview/{token}";

    public string Store(string html)
    {
        var token = SignupTokens.NewToken();
        cache.Set(Key(token), html, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = Lifetime, Size = 1 });
        return token;
    }

    public string? Get(string token) => cache.TryGetValue(Key(token), out string? html) ? html : null;

    private static string Key(string token) => $"email-preview:{token}";
}

public static class EmailPreviewEndpoints
{
    public static void MapEmailPreview(this IEndpointRouteBuilder app) =>
        app.MapGet("/email-preview/{token}", (string token, EmailPreviews previews, HttpContext http) =>
        {
            if (previews.Get(token) is not { } html) return Results.NotFound();
            http.Response.Headers.ContentSecurityPolicy = EmailPreviews.Csp;
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";
            http.Response.Headers.CacheControl = "no-store";
            return Results.Content(html, "text/html; charset=utf-8");
        }).ExcludeFromDescription();
}
