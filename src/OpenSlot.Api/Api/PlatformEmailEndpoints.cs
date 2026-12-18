using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Api;

public record PlatformEmailTemplateDto(string? Subject, string? Body);
public record PlatformEmailDraftDto(string? Key, string? Subject, string? Body);

/// <summary>Platform konsolu → E-postalar: OpenSlot'un kendi e-postalarının metni, önizlemesi ve denemesi.</summary>
public static class PlatformEmailEndpoints
{
    public static void MapPlatformEmails(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin/email-templates").WithTags("Admin").RequireAuthorization();

        g.MapGet("", async (OpenSlotDbContext db) =>
        {
            var custom = await db.PlatformEmailTemplates.AsNoTracking().ToDictionaryAsync(x => x.Key);
            var items = PlatformEmails.Kinds.Select(kind =>
            {
                var (subject, body) = PlatformEmails.Default(kind);
                custom.TryGetValue(kind.ToString(), out var c);
                return new
                {
                    key = kind.ToString(), label = PlatformEmails.Label(kind),
                    subject = c?.Subject ?? subject, body = c?.Body ?? body, custom = c is not null,
                    defaultSubject = subject, defaultBody = body, updatedAt = c?.UpdatedAt, maxLength = PlatformEmails.MaxBodyLength,
                    placeholders = PlatformEmails.Placeholders(kind).Select(p => new { key = p.Key, description = p.Description })
                };
            });
            return Results.Ok(new { items });
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapPut("/{key}", async (string key, PlatformEmailTemplateDto dto, OpenSlotDbContext db, TimeProvider clock) =>
        {
            if (PlatformEmails.Find(key) is not { } kind) return Results.NotFound(new { error = "E-posta bulunamadı." });
            if (PlatformEmails.Validate(kind, dto.Subject, dto.Body) is { } error) return Results.BadRequest(new { error });
            var row = await db.PlatformEmailTemplates.FirstOrDefaultAsync(x => x.Key == kind.ToString());
            if (row is null) db.PlatformEmailTemplates.Add(row = new PlatformEmailTemplate { Key = kind.ToString() });
            row.Subject = dto.Subject!.Trim();
            row.Body = dto.Body!.Trim().Replace("\r\n", "\n");
            row.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                // Aynı anda başka bir yönetici ilk kaydı yaptı: onun satırını bu metinle güncelle (son yazan kazanır).
                db.ChangeTracker.Clear();
                await db.PlatformEmailTemplates.Where(x => x.Key == kind.ToString()).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Subject, dto.Subject!.Trim())
                    .SetProperty(x => x.Body, dto.Body!.Trim().Replace("\r\n", "\n"))
                    .SetProperty(x => x.UpdatedAt, clock.GetUtcNow().UtcDateTime));
            }
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapDelete("/{key}", async (string key, OpenSlotDbContext db) =>
        {
            if (PlatformEmails.Find(key) is not { } kind) return Results.NotFound(new { error = "E-posta bulunamadı." });
            await db.PlatformEmailTemplates.Where(x => x.Key == kind.ToString()).ExecuteDeleteAsync();
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapPost("/preview", (PlatformEmailDraftDto dto, EmailPreviews previews) =>
        {
            if (Draft(dto) is not { } d) return Results.NotFound(new { error = "E-posta bulunamadı." });
            if (d.Error is { } error) return Results.BadRequest(new { error });
            var previewUrl = EmailPreviews.Url(previews.Store(EmailHtml.Render(EmailBrand.OpenSlot, d.Subject, d.Body)));
            return Results.Ok(new { subject = d.Subject, body = d.Body, previewUrl });
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapPost("/test", async (PlatformEmailDraftDto dto, HttpContext http, OpenSlotDbContext db, SignupMailer mailer) =>
        {
            if (Draft(dto) is not { } d) return Results.NotFound(new { error = "E-posta bulunamadı." });
            if (d.Error is { } error) return Results.BadRequest(new { error });
            if (!mailer.IsAvailable) return Results.BadRequest(new { error = "E-posta gönderimi ayarlı değil." });
            var me = await db.Users.AsNoTracking().Where(u => u.Id == http.UserId()).Select(u => u.Email).FirstAsync();
            try { await mailer.SendAsync(new OutgoingMessage(me, $"[Deneme] {d.Subject}", d.Body), http.RequestAborted); }
            catch (Exception ex)
            {
                return Results.Json(new { error = $"E-posta gönderilemedi: {ex.GetBaseException().Message}" }, statusCode: StatusCodes.Status502BadGateway);
            }
            return Results.Accepted(value: new { email = me, delivered = mailer.HasSmtp });
        }).RequireRole(UserRole.PlatformAdmin).RequireRateLimiting(RateLimits.TestEmail);
    }

    private record Rendered(string Subject, string Body, string? Error);

    /// <summary>Taslağı örnek değerlerle doldurur; tür bilinmiyorsa null.</summary>
    private static Rendered? Draft(PlatformEmailDraftDto dto)
    {
        if (PlatformEmails.Find(dto.Key) is not { } kind) return null;
        if (PlatformEmails.Validate(kind, dto.Subject, dto.Body) is { } error) return new Rendered("", "", error);
        var sample = PlatformEmails.Sample(kind);
        return new Rendered(PlatformEmails.Fill(dto.Subject!, sample).Trim(), PlatformEmails.Fill(dto.Body!.Replace("\r\n", "\n"), sample).Trim(), null);
    }
}
