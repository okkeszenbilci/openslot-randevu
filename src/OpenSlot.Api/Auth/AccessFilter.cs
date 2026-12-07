using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Api;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Auth;

/// <summary>
/// Token yalnızca kullanıcıyı tanıtır; rol, işletme ve aktiflik her istekte veritabanından okunur.
/// Böylece pasife alınan veya rolü değişen kullanıcının eski token'ı hemen etkisini kaybeder.
/// </summary>
public static class AccessCheck
{
    /// <summary>Erişim varsa null, yoksa 401/403 sonucu döner. tenantScoped ise TenantFilter'dan sonra çağrılmalı.</summary>
    public static async Task<IResult?> CheckAsync(HttpContext http, IReadOnlyCollection<UserRole> roles, bool tenantScoped)
    {
        if (http.Items.ContainsKey(ApiKeyAuthenticationHandler.InvalidKeyItem))
            return Results.Json(new { error = "API anahtarı geçersiz veya iptal edilmiş." }, statusCode: StatusCodes.Status401Unauthorized);
        if (http.User.FindFirst(Claims.ApiKeyId) is { } apiKey)
            return CheckApiKey(http, apiKey.Value, tenantScoped);

        if (!int.TryParse(http.User.FindFirst(Claims.UserId)?.Value, out var userId))
            return Results.Json(new { error = "Bu işlem için giriş yapmalısınız." }, statusCode: StatusCodes.Status401Unauthorized);

        var db = http.RequestServices.GetRequiredService<OpenSlotDbContext>();
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => new { u.Role, u.TenantId })
            .FirstOrDefaultAsync();
        if (user is null)
            return Results.Json(new { error = "Oturum geçersiz. Lütfen tekrar giriş yapın." }, statusCode: StatusCodes.Status401Unauthorized);

        var allowed = tenantScoped
            ? Access.CanAccessTenant(user.Role, user.TenantId, http.TenantId(), roles)
            : roles.Contains(user.Role);
        if (!allowed)
            return Results.Json(new { error = "Bu işlem için yetkiniz yok." }, statusCode: StatusCodes.Status403Forbidden);

        http.Items["UserId"] = userId;
        return null;
    }

    /// <summary>
    /// ENT-01: API anahtarı yalnızca kendi işletmesinde, uç noktanın <see cref="ApiScopeMetadata"/> ile bildirdiği
    /// yetki anahtarda varsa geçer. Panel yönetimi (kullanıcılar, ayarlar, anahtarlar…) API anahtarına kapalıdır.
    /// </summary>
    private static IResult? CheckApiKey(HttpContext http, string apiKeyId, bool tenantScoped)
    {
        var scope = http.GetEndpoint()?.Metadata.GetMetadata<ApiScopeMetadata>()?.Scope;
        if (!tenantScoped || scope is null)
            return Results.Json(new { error = "Bu uç nokta API anahtarıyla kullanılamaz." }, statusCode: StatusCodes.Status403Forbidden);
        if (http.User.FindFirst(Claims.TenantId)?.Value != http.TenantId().ToString())
            return Results.Json(new { error = "API anahtarı bu işletmeye ait değil." }, statusCode: StatusCodes.Status403Forbidden);
        if (!http.User.HasClaim(Claims.Scope, scope))
            return Results.Json(new { error = $"API anahtarının '{scope}' yetkisi yok." }, statusCode: StatusCodes.Status403Forbidden);
        http.Items["ApiKeyId"] = int.Parse(apiKeyId);
        return null;
    }

    public static int UserId(this HttpContext http) => (int)http.Items["UserId"]!;
}

public sealed class AccessFilter(UserRole[] roles, bool tenantScoped) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next) =>
        await AccessCheck.CheckAsync(ctx.HttpContext, roles, tenantScoped) ?? await next(ctx);
}

public static class AccessExtensions
{
    /// <summary>/api/t/{slug} altındaki uç nokta: yalnızca o işletmenin verilen rollerdeki kullanıcıları (ve platform yöneticisi).</summary>
    public static RouteHandlerBuilder RequireTenantRole(this RouteHandlerBuilder b, params UserRole[] roles) =>
        b.RequireAuthorization().AddEndpointFilter(new AccessFilter(roles, tenantScoped: true));

    /// <summary>ENT-01: uç nokta, bu yetkiye sahip API anahtarıyla da kullanılabilir.</summary>
    public static RouteHandlerBuilder AllowApiKey(this RouteHandlerBuilder b, string scope) =>
        b.WithMetadata(new ApiScopeMetadata(scope));

    /// <summary>İşletmeden bağımsız uç nokta: yalnızca verilen roller.</summary>
    public static RouteHandlerBuilder RequireRole(this RouteHandlerBuilder b, params UserRole[] roles) =>
        b.RequireAuthorization().AddEndpointFilter(new AccessFilter(roles, tenantScoped: false));
}
