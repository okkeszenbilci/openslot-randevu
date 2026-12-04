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

    /// <summary>İşletmeden bağımsız uç nokta: yalnızca verilen roller.</summary>
    public static RouteHandlerBuilder RequireRole(this RouteHandlerBuilder b, params UserRole[] roles) =>
        b.RequireAuthorization().AddEndpointFilter(new AccessFilter(roles, tenantScoped: false));
}
