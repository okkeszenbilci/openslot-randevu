using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Sites;

/// <summary>
/// Satış e-postası: paket istekleri buraya bildirilir; panelde "Soru sorun" bağlantısı olarak görünür. Ayrı destek adresi
/// (Support:Email) yoksa destek talepleri de buraya gider. Tek satırdır, konsoldaki Bildirimler sayfasından düzenlenir.
/// </summary>
public sealed class SalesContact
{
    /// <summary>Tek satır: her zaman 1.</summary>
    public int Id { get; set; } = 1;
    public string? Email { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Kayıtlı adres; girilmediyse null.</summary>
    public static Task<string?> EmailAsync(OpenSlotDbContext db, CancellationToken ct = default) =>
        db.SalesContact.AsNoTracking().Select(x => x.Email).FirstOrDefaultAsync(ct);
}

public record SalesContactDto(string? Email);

public static class SalesContactEndpoints
{
    public const int MaxEmail = 200;

    public static void MapSalesContact(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin/sales-contact").WithTags("Admin").RequireAuthorization();

        g.MapGet("", async (OpenSlotDbContext db, CancellationToken ct) => Results.Ok(new { email = await SalesContact.EmailAsync(db, ct) }))
            .RequireRole(UserRole.PlatformAdmin);

        g.MapPut("", async (SalesContactDto dto, OpenSlotDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();
            if (email is not null && !IsValid(email)) return Results.BadRequest(new { error = "E-posta adresi geçerli değil." });
            var row = await db.SalesContact.FirstOrDefaultAsync(ct);
            if (row is null) db.SalesContact.Add(row = new SalesContact());
            row.Email = email;
            row.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { email });
        }).RequireRole(UserRole.PlatformAdmin);
    }

    public static bool IsValid(string v) =>
        v.Length <= MaxEmail && MailAddress.TryCreate(v, out var a) && a.Address == v && a.Host.Contains('.', StringComparison.Ordinal);
}
