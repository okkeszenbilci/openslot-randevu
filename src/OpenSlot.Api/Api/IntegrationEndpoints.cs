using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Integrations;

namespace OpenSlot.Api.Api;

public record CreateApiKeyDto(string? Name, List<string>? Scopes);
public record WebhookDto(string? Url, List<string>? Events, bool IsActive = true);

/// <summary>ENT-01 (API anahtarları) ve ENT-02 (webhook'lar). Yalnızca işletme sahibi yönetir; API anahtarıyla erişilemez.</summary>
public static class IntegrationEndpoints
{
    public const int MaxKeysPerTenant = 20;
    public const int MaxWebhooksPerTenant = 10;

    public static void MapIntegrations(this RouteGroupBuilder t)
    {
        // Kullanılabilir yetkiler ve olaylar (panel formları için).
        t.MapGet("/integrations/options", () => Results.Ok(new
        {
            Scopes = ApiScopes.All.Select(x => new { Key = x.Key, Description = x.Value }),
            Events = WebhookEvents.All.Select(x => new { Key = x.Key, Description = x.Value }),
            Header = ApiKeyFormat.HeaderName
        })).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        // ------------------------------------------------------------------ ENT-01: API anahtarları

        t.MapGet("/api-keys", async (HttpContext http, OpenSlotDbContext db) =>
            Results.Ok((await db.ApiKeys.AsNoTracking().Where(k => k.TenantId == http.TenantId())
                .OrderBy(k => k.RevokedAt != null).ThenByDescending(k => k.CreatedAt).ToListAsync())
                .Select(k => new
                {
                    k.Id, k.Name, k.Prefix, Scopes = k.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries),
                    k.CreatedAt, k.LastUsedAt, k.RevokedAt
                })))
            .WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        // Anahtar yalnızca bu yanıtta bir kez döner; sunucuda yalnızca özeti saklanır.
        t.MapPost("/api-keys", async (CreateApiKeyDto dto, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var name = dto.Name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > 100)
                return Results.BadRequest(new { error = "Anahtar adı zorunlu (en fazla 100 karakter), ör. \"HBYS entegrasyonu\"." });
            var scopes = (dto.Scopes ?? []).Select(s => s.Trim()).Distinct().ToList();
            if (scopes.Count == 0) return Results.BadRequest(new { error = "En az bir yetki seçin." });
            if (scopes.FirstOrDefault(s => !ApiScopes.All.ContainsKey(s)) is { } unknown)
                return Results.BadRequest(new { error = $"Bilinmeyen yetki: {unknown}" });
            var active = await db.ApiKeys.CountAsync(k => k.TenantId == http.TenantId() && k.RevokedAt == null);
            if (active >= MaxKeysPerTenant)
                return Results.Conflict(new { error = $"En fazla {MaxKeysPerTenant} etkin anahtar olabilir. Kullanılmayanları iptal edin." });

            var (key, prefix, hash) = ApiKeyFormat.Generate();
            var row = new ApiKey
            {
                TenantId = http.TenantId(), Name = name, Prefix = prefix, KeyHash = hash,
                Scopes = string.Join(' ', scopes.Order()), CreatedAt = clock.GetUtcNow().UtcDateTime
            };
            db.ApiKeys.Add(row);
            await db.SaveChangesAsync();
            return Results.Created($"api-keys/{row.Id}", new { row.Id, row.Name, row.Prefix, Scopes = scopes.Order(), row.CreatedAt, Key = key });
        }).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        // İptal kalıcıdır; iptal edilen anahtarla gelen sonraki istek hemen 401 alır.
        t.MapPost("/api-keys/{id:int}/revoke", async (int id, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var n = await db.ApiKeys.Where(k => k.Id == id && k.TenantId == http.TenantId() && k.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(k => k.RevokedAt, now));
            return n == 1 ? Results.NoContent() : Results.NotFound(new { error = "Etkin anahtar bulunamadı." });
        }).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        // ------------------------------------------------------------------ ENT-02: webhook'lar

        t.MapGet("/webhooks", async (HttpContext http, OpenSlotDbContext db) =>
        {
            var tenantId = http.TenantId();
            var hooks = await db.Webhooks.AsNoTracking().Where(w => w.TenantId == tenantId).OrderBy(w => w.Id).ToListAsync();
            var ids = hooks.Select(h => h.Id).ToList();
            var last = await db.WebhookDeliveries.AsNoTracking()
                .Where(d => ids.Contains(d.WebhookId))
                .GroupBy(d => d.WebhookId)
                .Select(g => g.OrderByDescending(d => d.Id).Select(d => new { d.WebhookId, Status = d.Status.ToString(), d.ResponseStatus, d.CreatedAt }).First())
                .ToListAsync();
            return Results.Ok(hooks.Select(h => new
            {
                h.Id, h.Url, Events = WebhookEvents.Parse(h.Events), h.IsActive, h.CreatedAt,
                LastDelivery = last.FirstOrDefault(l => l.WebhookId == h.Id)
            }));
        }).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        t.MapPost("/webhooks", async (WebhookDto dto, HttpContext http, OpenSlotDbContext db, IOptions<WebhookOptions> options) =>
        {
            if (Validate(dto, options.Value) is { } error) return Results.BadRequest(new { error });
            if (await db.Webhooks.CountAsync(w => w.TenantId == http.TenantId()) >= MaxWebhooksPerTenant)
                return Results.Conflict(new { error = $"En fazla {MaxWebhooksPerTenant} webhook tanımlanabilir." });
            var hook = new Webhook
            {
                TenantId = http.TenantId(), Url = dto.Url!.Trim(), IsActive = dto.IsActive,
                Events = string.Join(' ', dto.Events!.Distinct().Order())
            };
            db.Webhooks.Add(hook);
            await db.SaveChangesAsync();
            // ENT-03: imza anahtarı yalnızca burada (ve yenilenirken) gösterilir.
            return Results.Created($"webhooks/{hook.Id}", new { hook.Id, hook.Secret });
        }).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        t.MapPut("/webhooks/{id:int}", async (int id, WebhookDto dto, HttpContext http, OpenSlotDbContext db, IOptions<WebhookOptions> options) =>
        {
            if (Validate(dto, options.Value) is { } error) return Results.BadRequest(new { error });
            var hook = await db.Webhooks.FirstOrDefaultAsync(w => w.Id == id && w.TenantId == http.TenantId());
            if (hook is null) return Results.NotFound(new { error = "Webhook bulunamadı." });
            hook.Url = dto.Url!.Trim();
            hook.Events = string.Join(' ', dto.Events!.Distinct().Order());
            hook.IsActive = dto.IsActive;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        // Silinen webhook'un gönderim kaydı da silinir (bekleyenler gönderilmez).
        t.MapDelete("/webhooks/{id:int}", async (int id, HttpContext http, OpenSlotDbContext db) =>
            await db.Webhooks.Where(w => w.Id == id && w.TenantId == http.TenantId()).ExecuteDeleteAsync() == 1
                ? Results.NoContent() : Results.NotFound(new { error = "Webhook bulunamadı." }))
            .WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        // ENT-03: imza anahtarını yenile (sızdıysa). Eski anahtarla imzalı bekleyen gönderim kalmaz: imza gönderim anında atılır.
        t.MapPost("/webhooks/{id:int}/rotate-secret", async (int id, HttpContext http, OpenSlotDbContext db) =>
        {
            var secret = WebhookSignature.NewSecret();
            var n = await db.Webhooks.Where(w => w.Id == id && w.TenantId == http.TenantId())
                .ExecuteUpdateAsync(s => s.SetProperty(w => w.Secret, secret));
            return n == 1 ? Results.Ok(new { secret }) : Results.NotFound(new { error = "Webhook bulunamadı." });
        }).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        t.MapPost("/webhooks/{id:int}/test", async (int id, HttpContext http, OpenSlotDbContext db, WebhookOutbox outbox) =>
        {
            var tenantId = http.TenantId();
            if (!await db.Webhooks.AnyAsync(w => w.Id == id && w.TenantId == tenantId))
                return Results.NotFound(new { error = "Webhook bulunamadı." });
            var slug = await db.Tenants.Where(x => x.Id == tenantId).Select(x => x.Slug).FirstAsync();
            outbox.EnqueuePing(tenantId, slug, id);
            await db.SaveChangesAsync();
            return Results.Accepted();
        }).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        // Gönderim kaydı: en yeniler önce. Gövde (rezervasyon ve müşteri bilgisi) de döner.
        t.MapGet("/webhooks/deliveries", async (int? webhookId, int? limit, HttpContext http, OpenSlotDbContext db) =>
        {
            var q = db.WebhookDeliveries.AsNoTracking().Where(d => d.TenantId == http.TenantId());
            if (webhookId is { } wid) q = q.Where(d => d.WebhookId == wid);
            return Results.Ok(await q.OrderByDescending(d => d.Id).Take(Math.Clamp(limit ?? 50, 1, 200))
                .Select(d => new
                {
                    d.Id, d.WebhookId, Url = d.Webhook!.Url, d.Event, Status = d.Status.ToString(), d.Attempts,
                    d.ResponseStatus, d.DurationMs, d.LastError, d.CreatedAt, d.SentAt, d.Payload, d.NextAttemptAt
                }).ToListAsync());
        }).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);

        // Başarısız gönderimi elle yeniden kuyruğa alır (aynı gövde, aynı teslim numarası).
        t.MapPost("/webhooks/deliveries/{id:long}/retry", async (long id, HttpContext http, OpenSlotDbContext db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var n = await db.WebhookDeliveries
                .Where(d => d.Id == id && d.TenantId == http.TenantId() && d.Status == WebhookDeliveryStatus.Failed)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Status, WebhookDeliveryStatus.Pending).SetProperty(d => d.NextAttemptAt, now));
            return n == 1 ? Results.NoContent() : Results.NotFound(new { error = "Başarısız gönderim bulunamadı." });
        }).WithTags("Entegrasyon").RequireTenantRole(UserRole.Owner);
    }

    /// <summary>
    /// Yalnızca demo modu: webhook'ları denemek için örnek alıcı. Gelen son 50 isteği bellekte tutar.
    /// Panelde webhook adresi olarak http://localhost:8080/demo/webhook-inbox (kapsayıcı içinden) verilebilir;
    /// gelenler GET /demo/webhook-inbox ile görülür. Gerçek kurulumda açılmaz.
    /// </summary>
    public static void MapDemoWebhookInbox(this WebApplication app)
    {
        var inbox = new System.Collections.Concurrent.ConcurrentQueue<object>();
        app.MapPost("/demo/webhook-inbox", async (HttpRequest req) =>
        {
            using var reader = new StreamReader(req.Body);
            var body = await reader.ReadToEndAsync();
            inbox.Enqueue(new
            {
                ReceivedAt = DateTime.UtcNow,
                Event = req.Headers["X-OpenSlot-Event"].ToString(),
                Delivery = req.Headers["X-OpenSlot-Delivery"].ToString(),
                Body = System.Text.Json.JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "null" : body).RootElement.Clone()
            });
            while (inbox.Count > 50) inbox.TryDequeue(out _);
            return Results.Ok(new { received = true });
        }).WithTags("Demo").WithSummary("Örnek webhook alıcısı (yalnızca demo)");
        app.MapGet("/demo/webhook-inbox", () => Results.Ok(inbox.Reverse()))
            .WithTags("Demo").WithSummary("Örnek alıcıya gelen son webhook'lar (yalnızca demo)");
    }

    private static string? Validate(WebhookDto dto, WebhookOptions options) =>
        WebhookRules.ValidateUrl(dto.Url, options.AllowHttp) ?? WebhookRules.ValidateEvents(dto.Events);
}
