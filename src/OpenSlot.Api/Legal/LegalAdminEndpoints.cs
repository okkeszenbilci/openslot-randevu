using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Legal;

public record LegalInfoDto(string? CompanyName, string? Address, string? TaxOffice, string? TaxNumber, string? Mersis,
    string? Email, string? Phone, string? Kep, string? Court);

/// <summary>Platform konsolu → Yasal bilgiler: yasal metinlerdeki hizmet sağlayıcı bilgilerini okur ve kaydeder.</summary>
public static class LegalAdminEndpoints
{
    // Alan adı, görünen ad, en fazla uzunluk (veritabanındaki sütunlarla aynı).
    private static readonly (string Name, string Label, int Max)[] Limits =
    [
        ("CompanyName", "Unvan", 200), ("Address", "Adres", 400), ("TaxOffice", "Vergi dairesi", 100),
        ("TaxNumber", "Vergi numarası", 20), ("Mersis", "MERSİS numarası", 20), ("Email", "E-posta", 200),
        ("Phone", "Telefon", 30), ("Kep", "KEP adresi", 200), ("Court", "Yetkili mahkeme yeri", 100),
    ];

    public static void MapLegalAdmin(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin/legal").WithTags("Admin").RequireAuthorization();

        g.MapGet("", async (OpenSlotDbContext db) =>
        {
            var info = await LegalPages.LoadAsync(db);
            return Results.Ok(new
            {
                info.CompanyName, info.Address, info.TaxOffice, info.TaxNumber, info.Mersis, info.Email, info.Phone,
                info.Kep, info.Court, info.UpdatedAt, missing = info.Missing()
            });
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapPut("", async (LegalInfoDto dto, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["CompanyName"] = Clean(dto.CompanyName), ["Address"] = Clean(dto.Address), ["TaxOffice"] = Clean(dto.TaxOffice),
                ["TaxNumber"] = Clean(dto.TaxNumber), ["Mersis"] = Clean(dto.Mersis), ["Email"] = Clean(dto.Email),
                ["Phone"] = Clean(dto.Phone), ["Kep"] = Clean(dto.Kep), ["Court"] = Clean(dto.Court),
            };
            foreach (var (name, label, max) in Limits)
                if (values[name] is { } v && v.Length > max)
                    return Results.BadRequest(new { error = $"{label} en fazla {max} karakter olabilir." });
            if (values["Email"] is { } email && !LooksLikeEmail(email))
                return Results.BadRequest(new { error = "E-posta adresi geçerli değil." });
            if (values["TaxNumber"] is { } tax && !tax.All(char.IsAsciiDigit))
                return Results.BadRequest(new { error = "Vergi numarası yalnızca rakamlardan oluşmalı." });
            if (values["Mersis"] is { } mersis && !mersis.All(char.IsAsciiDigit))
                return Results.BadRequest(new { error = "MERSİS numarası yalnızca rakamlardan oluşmalı." });

            var row = await db.LegalInfo.FirstOrDefaultAsync();
            if (row is null) db.LegalInfo.Add(row = new LegalInfo());
            row.CompanyName = values["CompanyName"]; row.Address = values["Address"]; row.TaxOffice = values["TaxOffice"];
            row.TaxNumber = values["TaxNumber"]; row.Mersis = values["Mersis"]; row.Email = values["Email"];
            row.Phone = values["Phone"]; row.Kep = values["Kep"]; row.Court = values["Court"];
            row.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync();
            return Results.Ok(new { missing = row.Missing(), row.UpdatedAt });
        }).RequireRole(UserRole.PlatformAdmin);
    }

    /// <summary>Baştaki ve sondaki boşluklar atılır; satır sonları boşluğa döner; boş metin "girilmedi" sayılır.</summary>
    private static string? Clean(string? v)
    {
        if (string.IsNullOrWhiteSpace(v)) return null;
        return string.Join(' ', v.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim())).Trim();
    }

    private static bool LooksLikeEmail(string v) =>
        MailAddress.TryCreate(v, out var a) && a.Address == v && v.Contains('.', StringComparison.Ordinal);
}
