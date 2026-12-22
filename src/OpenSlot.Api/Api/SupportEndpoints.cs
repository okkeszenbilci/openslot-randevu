using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Signup;
using OpenSlot.Api.Sites;

namespace OpenSlot.Api.Api;

/// <summary>Destek iletişim bilgileri (panelde görünür). Email boşsa Pricing:ContactEmail kullanılır.</summary>
public sealed class SupportOptions
{
    public string? Email { get; set; }
    public string? Phone { get; set; }
    /// <summary>WhatsApp numarası, ülke koduyla ve yalnızca rakam (ör. 905551112233).</summary>
    public string? WhatsApp { get; set; }
}

public record NewSupportTicketDto(string? Category, string? Subject, string? Body, int[]? AttachmentIds = null);
public record SupportMessageDto(string? Body, int[]? AttachmentIds = null);

/// <summary>Destek talebi kuralları (saf; birim testli).</summary>
public static class SupportRules
{
    public const int MaxSubject = 150;
    public const int MaxBody = 4000;
    public const int MaxPerDay = 20;

    public static readonly IReadOnlyDictionary<string, (SupportCategory Value, string Label)> Categories =
        new Dictionary<string, (SupportCategory, string)>
        {
            ["general"] = (SupportCategory.General, "Genel soru"),
            ["booking"] = (SupportCategory.Booking, "Randevu sistemi"),
            ["website"] = (SupportCategory.Website, "Web sitesi"),
            ["domain"] = (SupportCategory.Domain, "Alan adı"),
            ["billing"] = (SupportCategory.Billing, "Paket ve ödeme"),
            ["bug"] = (SupportCategory.Bug, "Hata bildirimi")
        };

    public static string Key(SupportCategory c) => Categories.First(x => x.Value.Value == c).Key;
    public static string Label(SupportCategory c) => Categories.First(x => x.Value.Value == c).Value.Label;
    public static string Key(SupportStatus s) => s switch { SupportStatus.Answered => "answered", SupportStatus.Closed => "closed", _ => "open" };

    public static string? Validate(string? category, string? subject, string? body, bool isNew)
    {
        if (isNew)
        {
            if (string.IsNullOrWhiteSpace(category) || !Categories.ContainsKey(category.Trim())) return "Konu seçin.";
            if (string.IsNullOrWhiteSpace(subject)) return "Başlık yazın.";
            if (subject.Trim().Length > MaxSubject) return $"Başlık en fazla {MaxSubject} karakter olabilir.";
        }
        if (string.IsNullOrWhiteSpace(body)) return "Mesaj yazın.";
        if (body.Trim().Length > MaxBody) return $"Mesaj en fazla {MaxBody} karakter olabilir.";
        return null;
    }

    /// <summary>İşletme yazınca talep yanıtımızı bekler (kapalıysa yeniden açılır); biz yazınca işletmeyi bekler.</summary>
    public static SupportStatus AfterMessage(SupportStatus current, bool fromPlatform) =>
        fromPlatform ? SupportStatus.Answered : SupportStatus.Open;
}

/// <summary>
/// Destek talepleri: işletme panelinden açılır ve yazışılır (/api/t/{slug}/support), platform yöneticisi konsoldan
/// yanıtlar ve kapatır (/api/admin/support). Yeni talep ve işletme mesajı destek adresine, yanıt talebi açana e-postayla gider.
/// </summary>
public static class SupportEndpoints
{
    public const string PlatformAuthor = "OpenSlot ekibi";

    public static void MapSupport(this IEndpointRouteBuilder app)
    {
        var tenant = app.MapGroup("/api/t/{slug}/support").AddEndpointFilter<TenantFilter>().WithTags("Destek");
        UserRole[] all = [UserRole.Owner, UserRole.Staff];

        tenant.MapGet("", async (HttpContext http, OpenSlotDbContext db, IOptionsMonitor<SupportOptions> support,
            IOptionsMonitor<PricingOptions> pricing, CancellationToken ct) =>
        {
            var tid = http.TenantId();
            var tickets = await db.SupportTickets.AsNoTracking().Where(x => x.TenantId == tid).OrderByDescending(x => x.LastMessageAt)
                .Select(x => new
                {
                    x.Id, x.Category, x.Subject, x.Status, x.CreatedAt, x.LastMessageAt,
                    Unread = x.Messages.Any(m => m.FromPlatform && (x.TenantReadAt == null || m.CreatedAt > x.TenantReadAt))
                }).ToListAsync(ct);
            return Results.Ok(new
            {
                contact = Contact(support.CurrentValue, pricing.CurrentValue),
                categories = SupportRules.Categories.Select(c => new { key = c.Key, label = c.Value.Label }),
                tickets = tickets.Select(x => new
                {
                    x.Id, category = SupportRules.Key(x.Category), categoryLabel = SupportRules.Label(x.Category), x.Subject,
                    status = SupportRules.Key(x.Status), x.CreatedAt, x.LastMessageAt, unread = x.Unread
                })
            });
        }).RequireTenantRole(all);

        tenant.MapGet("/unread", async (HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
        {
            var tid = http.TenantId();
            var count = await db.SupportTickets.CountAsync(x => x.TenantId == tid
                && x.Messages.Any(m => m.FromPlatform && (x.TenantReadAt == null || m.CreatedAt > x.TenantReadAt)), ct);
            return Results.Ok(new { count });
        }).RequireTenantRole(all);

        tenant.MapPost("", async (NewSupportTicketDto dto, HttpContext http, OpenSlotDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (SupportRules.Validate(dto.Category, dto.Subject, dto.Body, isNew: true) is { } error) return Results.BadRequest(new { error });
            var tid = http.TenantId();
            var now = clock.GetUtcNow().UtcDateTime;
            if (await db.SupportTickets.CountAsync(x => x.TenantId == tid && x.CreatedAt > now.AddDays(-1), ct) >= SupportRules.MaxPerDay)
                return Results.Json(new { error = $"Bir günde en fazla {SupportRules.MaxPerDay} destek talebi açılabilir. Açık taleplerinize yazarak devam edebilirsiniz." },
                    statusCode: StatusCodes.Status429TooManyRequests);
            var me = await Me(db, http, ct);
            var (attachError, files) = await SupportAttachments.ClaimAsync(db, dto.AttachmentIds, me.Id, tid, ct);
            if (attachError is not null) return Results.BadRequest(new { error = attachError });
            var ticket = new SupportTicket
            {
                TenantId = tid, CreatedByUserId = me.Id, Category = SupportRules.Categories[dto.Category!.Trim()].Value,
                Subject = dto.Subject!.Trim(), Status = SupportStatus.Open, CreatedAt = now, LastMessageAt = now, TenantReadAt = now
            };
            ticket.Messages.Add(new SupportMessage { AuthorUserId = me.Id, AuthorName = me.Name, Body = dto.Body!.Trim(), CreatedAt = now });
            db.SupportTickets.Add(ticket);
            await db.SaveChangesAsync(ct);
            await LinkAsync(db, files, ticket.Messages[0], ticket.TenantId, ct);
            await NotifyPlatformAsync(http.RequestServices, db, ticket, ticket.Messages[0], isNew: true, ct);
            return Results.Created($"/api/t/{http.Request.RouteValues["slug"]}/support/{ticket.Id}", new { ticket.Id });
        }).RequireTenantRole(all).RequireRateLimiting(RateLimits.PublicWrite);

        tenant.MapGet("/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var ticket = await db.SupportTickets.Include(x => x.Messages)
                .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == http.TenantId(), ct);
            if (ticket is null) return NotFound();
            ticket.TenantReadAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
            return Results.Ok(Detail(ticket, forPlatform: false, await SupportAttachments.ForMessagesAsync(db, ticket.Messages.Select(m => m.Id), ct)));
        }).RequireTenantRole(all);

        tenant.MapPost("/{id:int}/messages", async (int id, SupportMessageDto dto, HttpContext http, OpenSlotDbContext db,
            TimeProvider clock, CancellationToken ct) =>
        {
            var ticket = await db.SupportTickets.FirstOrDefaultAsync(x => x.Id == id && x.TenantId == http.TenantId(), ct);
            if (ticket is null) return NotFound();
            if (SupportRules.Validate(null, null, dto.Body, isNew: false) is { } error) return Results.BadRequest(new { error });
            var me = await Me(db, http, ct);
            var (attachError, files) = await SupportAttachments.ClaimAsync(db, dto.AttachmentIds, me.Id, ticket.TenantId, ct);
            if (attachError is not null) return Results.BadRequest(new { error = attachError });
            var now = clock.GetUtcNow().UtcDateTime;
            var message = new SupportMessage { TicketId = ticket.Id, AuthorUserId = me.Id, AuthorName = me.Name, Body = dto.Body!.Trim(), CreatedAt = now };
            db.SupportMessages.Add(message);
            ticket.Status = SupportRules.AfterMessage(ticket.Status, fromPlatform: false);
            ticket.LastMessageAt = now;
            ticket.TenantReadAt = now;
            await db.SaveChangesAsync(ct);
            await LinkAsync(db, files, message, ticket.TenantId, ct);
            await NotifyPlatformAsync(http.RequestServices, db, ticket, message, isNew: false, ct);
            return Results.Ok(new { status = SupportRules.Key(ticket.Status) });
        }).RequireTenantRole(all).RequireRateLimiting(RateLimits.PublicWrite);

        // ---------------------------------------------------------------- Platform konsolu
        var admin = app.MapGroup("/api/admin/support").WithTags("Destek").RequireAuthorization();

        admin.MapGet("", async (string? status, OpenSlotDbContext db, CancellationToken ct) =>
        {
            var q = db.SupportTickets.AsNoTracking();
            q = (status ?? "open") switch
            {
                "open" => q.Where(x => x.Status == SupportStatus.Open),
                "answered" => q.Where(x => x.Status == SupportStatus.Answered),
                "closed" => q.Where(x => x.Status == SupportStatus.Closed),
                _ => q
            };
            var rows = await q.OrderByDescending(x => x.LastMessageAt).Take(500)
                .Join(db.Tenants, x => x.TenantId, t => t.Id, (x, t) => new
                {
                    x.Id, x.Category, x.Subject, x.Status, x.CreatedAt, x.LastMessageAt, x.TenantId,
                    TenantName = t.Name, TenantSlug = t.Slug, Messages = x.Messages.Count
                }).ToListAsync(ct);
            return Results.Ok(rows.Select(x => new
            {
                x.Id, category = SupportRules.Key(x.Category), categoryLabel = SupportRules.Label(x.Category), x.Subject,
                status = SupportRules.Key(x.Status), x.CreatedAt, x.LastMessageAt, x.TenantId, x.TenantName, x.TenantSlug, messageCount = x.Messages
            }));
        }).RequireRole(UserRole.PlatformAdmin);

        admin.MapGet("/open-count", async (OpenSlotDbContext db, CancellationToken ct) =>
            Results.Ok(new { count = await db.SupportTickets.CountAsync(x => x.Status == SupportStatus.Open, ct) }))
            .RequireRole(UserRole.PlatformAdmin);

        admin.MapGet("/{id:int}", async (int id, OpenSlotDbContext db, CancellationToken ct) =>
        {
            var ticket = await db.SupportTickets.AsNoTracking().Include(x => x.Messages).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (ticket is null) return NotFound();
            var tenant = await db.Tenants.AsNoTracking().Where(t => t.Id == ticket.TenantId).Select(t => new { t.Id, t.Name, t.Slug }).FirstAsync(ct);
            var owner = await db.Users.AsNoTracking().Where(u => u.TenantId == ticket.TenantId && u.Role == UserRole.Owner).OrderBy(u => u.Id)
                .Select(u => new { u.Name, u.Email, u.Phone }).FirstOrDefaultAsync(ct);
            var opener = ticket.CreatedByUserId is { } uid
                ? await db.Users.AsNoTracking().Where(u => u.Id == uid).Select(u => new { u.Name, u.Email, u.Phone }).FirstOrDefaultAsync(ct)
                : null;
            var d = Detail(ticket, forPlatform: true, await SupportAttachments.ForMessagesAsync(db, ticket.Messages.Select(m => m.Id), ct));
            return Results.Ok(new { d.Id, d.Category, d.CategoryLabel, d.Subject, d.Status, d.CreatedAt, d.LastMessageAt, d.Messages,
                tenant, owner, opener });
        }).RequireRole(UserRole.PlatformAdmin);

        admin.MapPost("/{id:int}/messages", async (int id, SupportMessageDto dto, HttpContext http, OpenSlotDbContext db,
            TimeProvider clock, CancellationToken ct) =>
        {
            var ticket = await db.SupportTickets.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (ticket is null) return NotFound();
            if (SupportRules.Validate(null, null, dto.Body, isNew: false) is { } error) return Results.BadRequest(new { error });
            var me = await Me(db, http, ct);
            var (attachError, files) = await SupportAttachments.ClaimAsync(db, dto.AttachmentIds, me.Id, null, ct);
            if (attachError is not null) return Results.BadRequest(new { error = attachError });
            var now = clock.GetUtcNow().UtcDateTime;
            var message = new SupportMessage { TicketId = ticket.Id, AuthorUserId = me.Id, AuthorName = me.Name, FromPlatform = true, Body = dto.Body!.Trim(), CreatedAt = now };
            db.SupportMessages.Add(message);
            ticket.Status = SupportRules.AfterMessage(ticket.Status, fromPlatform: true);
            ticket.LastMessageAt = now;
            http.Items["TenantId"] = ticket.TenantId; // denetim kaydı işletmeye bağlansın
            await db.SaveChangesAsync(ct);
            await LinkAsync(db, files, message, ticket.TenantId, ct);
            await NotifyTenantAsync(http.RequestServices, db, ticket, message, ct);
            return Results.Ok(new { status = SupportRules.Key(ticket.Status) });
        }).RequireRole(UserRole.PlatformAdmin).RequireRateLimiting(RateLimits.PublicWrite);

        tenant.MapSupportAttachments(admin);

        admin.MapPost("/{id:int}/close", (int id, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
            SetStatusAsync(id, SupportStatus.Closed, http, db, ct)).RequireRole(UserRole.PlatformAdmin);
        admin.MapPost("/{id:int}/reopen", (int id, HttpContext http, OpenSlotDbContext db, CancellationToken ct) =>
            SetStatusAsync(id, SupportStatus.Open, http, db, ct)).RequireRole(UserRole.PlatformAdmin);
    }

    /// <summary>Doğrulanmış ekleri gönderilen mesaja bağlar (işletme kimliği de talepten yazılır).</summary>
    private static async Task LinkAsync(OpenSlotDbContext db, List<SupportAttachment> files, SupportMessage message, int tenantId, CancellationToken ct)
    {
        if (files.Count == 0) return;
        foreach (var f in files) { f.MessageId = message.Id; f.TenantId = tenantId; }
        await db.SaveChangesAsync(ct);
    }

    private static IResult NotFound() => Results.NotFound(new { error = "Destek talebi bulunamadı." });

    private static async Task<IResult> SetStatusAsync(int id, SupportStatus status, HttpContext http, OpenSlotDbContext db, CancellationToken ct)
    {
        var ticket = await db.SupportTickets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (ticket is null) return NotFound();
        ticket.Status = status;
        http.Items["TenantId"] = ticket.TenantId;
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { status = SupportRules.Key(status) });
    }

    private static async Task<(int Id, string Name)> Me(OpenSlotDbContext db, HttpContext http, CancellationToken ct)
    {
        var id = http.UserId();
        var name = await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.Name).FirstAsync(ct);
        return (id, name);
    }

    private static object? Contact(SupportOptions s, PricingOptions p)
    {
        string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        var email = Clean(s.Email) ?? Clean(p.ContactEmail);
        var phone = Clean(s.Phone);
        var whatsapp = Clean(s.WhatsApp) is { } w ? new string(w.Where(char.IsAsciiDigit).ToArray()) : null;
        if (string.IsNullOrEmpty(whatsapp)) whatsapp = null;
        return email is null && phone is null && whatsapp is null ? null : new { email, phone, whatsapp };
    }

    public sealed record MessageView(int Id, string Body, bool FromPlatform, string Author, DateTime CreatedAt,
        IReadOnlyList<SupportAttachments.View> Attachments);
    public sealed record TicketView(int Id, string Category, string CategoryLabel, string Subject, string Status, DateTime CreatedAt,
        DateTime LastMessageAt, IReadOnlyList<MessageView> Messages);

    private static TicketView Detail(SupportTicket t, bool forPlatform, Dictionary<int, List<SupportAttachments.View>> files) =>
        new(t.Id, SupportRules.Key(t.Category), SupportRules.Label(t.Category),
        t.Subject, SupportRules.Key(t.Status), t.CreatedAt, t.LastMessageAt,
        t.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Select(m => new MessageView(m.Id, m.Body, m.FromPlatform, m.FromPlatform && !forPlatform ? PlatformAuthor : m.AuthorName, m.CreatedAt,
                files.TryGetValue(m.Id, out var f) ? f : [])).ToList());

    private static string? PublicBase(IServiceProvider services) =>
        services.GetRequiredService<IOptions<SignupOptions>>().Value.PublicBaseUrl?.TrimEnd('/');

    /// <summary>Yeni talep ya da işletmenin yeni mesajı → Telegram (bağlıysa) ve destek adresi. Adres yoksa ya da gönderilemezse sessizce geçilir.</summary>
    private static async Task NotifyPlatformAsync(IServiceProvider services, OpenSlotDbContext db, SupportTicket ticket, SupportMessage message,
        bool isNew, CancellationToken ct)
    {
        var tenantName = await db.Tenants.AsNoTracking().Where(t => t.Id == ticket.TenantId).Select(t => t.Name).FirstAsync(ct);
        await services.GetRequiredService<OpenSlot.Api.Telegram.TelegramAlerts>().SupportAsync(ticket.Id, tenantName, ticket.Subject, isNew);
        var s = services.GetRequiredService<IOptionsMonitor<SupportOptions>>().CurrentValue;
        var p = services.GetRequiredService<IOptionsMonitor<PricingOptions>>().CurrentValue;
        var to = (string.IsNullOrWhiteSpace(s.Email) ? p.ContactEmail : s.Email)?.Trim();
        if (string.IsNullOrEmpty(to)) return;
        try
        {
            var tenant = await db.Tenants.AsNoTracking().Where(t => t.Id == ticket.TenantId).Select(t => new { t.Name, t.Slug }).FirstAsync(ct);
            var baseUrl = PublicBase(services);
            var mail = await PlatformEmails.RenderAsync(db, PlatformEmailKind.SupportNew, to, new Dictionary<string, string>
            {
                ["{durum}"] = isNew ? "Yeni destek talebi" : "Destek talebine yeni mesaj", ["{isletme}"] = tenant.Name, ["{kisa_ad}"] = tenant.Slug,
                ["{konu}"] = SupportRules.Label(ticket.Category), ["{baslik}"] = ticket.Subject, ["{yazan}"] = message.AuthorName,
                ["{mesaj}"] = message.Body, ["{baglanti}"] = baseUrl is null ? "" : $"{baseUrl}/panel/#/admin/destek/{ticket.Id}"
            }, ct);
            await services.GetRequiredService<SignupMailer>().SendAsync(mail, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SupportEndpoints)).LogWarning(ex, "Destek talebi e-postayla bildirilemedi.");
        }
    }

    /// <summary>Platformun yanıtı → talebi açan kullanıcı (artık yoksa işletme sahibi).</summary>
    private static async Task NotifyTenantAsync(IServiceProvider services, OpenSlotDbContext db, SupportTicket ticket, SupportMessage message, CancellationToken ct)
    {
        try
        {
            var to = await db.Users.AsNoTracking().Where(u => u.Id == ticket.CreatedByUserId && u.IsActive && u.TenantId == ticket.TenantId)
                         .Select(u => new { u.Name, u.Email }).FirstOrDefaultAsync(ct)
                     ?? await db.Users.AsNoTracking().Where(u => u.TenantId == ticket.TenantId && u.Role == UserRole.Owner && u.IsActive)
                         .OrderBy(u => u.Id).Select(u => new { u.Name, u.Email }).FirstOrDefaultAsync(ct);
            if (to is null) return;
            var baseUrl = PublicBase(services);
            var mail = await PlatformEmails.RenderAsync(db, PlatformEmailKind.SupportReply, to.Email, new Dictionary<string, string>
            {
                ["{ad}"] = to.Name, ["{baslik}"] = ticket.Subject, ["{mesaj}"] = message.Body,
                ["{baglanti}"] = baseUrl is null ? "" : $"{baseUrl}/panel/#/destek/{ticket.Id}"
            }, ct);
            await services.GetRequiredService<SignupMailer>().SendAsync(mail, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SupportEndpoints)).LogWarning(ex, "Destek yanıtı e-postayla bildirilemedi.");
        }
    }
}
