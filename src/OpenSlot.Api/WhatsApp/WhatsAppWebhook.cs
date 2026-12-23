using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Api.WhatsApp;

/// <summary>
/// Meta'nın bildirimleri: iletilemeyen mesaj, şablon onayı ve müşterinin yazdığı mesaj. Meta aynı bildirimi birden çok kez
/// gönderebilir; her adım yinelemeye dayanıklıdır. Gelen mesajın metni saklanmaz, loga yazılmaz.
/// </summary>
public sealed class WhatsAppWebhook(OpenSlotDbContext db, WhatsAppService service, WhatsAppClient client, NotificationOutbox outbox,
    TimeProvider clock, ILogger<WhatsAppWebhook> logger)
{
    private static readonly TimeSpan ReplyEvery = TimeSpan.FromDays(1);

    /// <summary>X-Hub-Signature-256: gövdenin uygulama gizli anahtarıyla HMAC-SHA256 özeti.</summary>
    public static bool ValidSignature(byte[] body, string? header, string appSecret)
    {
        const string prefix = "sha256=";
        if (header is null || !header.StartsWith(prefix, StringComparison.Ordinal) || appSecret.Length == 0) return false;
        byte[] given;
        try { given = Convert.FromHexString(header[prefix.Length..]); }
        catch (FormatException) { return false; }
        return CryptographicOperations.FixedTimeEquals(given, HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), body));
    }

    /// <summary>"DUR", "dur.", "STOP": yalnızca bu sözcükten oluşan mesaj.</summary>
    public static bool IsOptOut(string? text)
    {
        var word = new string((text ?? "").Where(char.IsLetter).ToArray()).ToUpperInvariant();
        return word is "DUR" or "STOP";
    }

    public async Task HandleAsync(JsonElement payload, WhatsAppSettings s, CancellationToken ct)
    {
        foreach (var entry in Items(payload, "entry"))
        {
            if (Text(entry, "id") != s.BusinessAccountId) continue;
            foreach (var change in Items(entry, "changes"))
            {
                if (!change.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Object) continue;
                switch (Text(change, "field"))
                {
                    case "message_template_status_update":
                        await TemplateAsync(value, ct);
                        break;
                    case "messages" when value.TryGetProperty("metadata", out var meta) && Text(meta, "phone_number_id") == s.PhoneNumberId:
                        foreach (var status in Items(value, "statuses")) await StatusAsync(status, ct);
                        foreach (var message in Items(value, "messages")) await MessageAsync(message, s, ct);
                        break;
                }
            }
        }
    }

    private async Task TemplateAsync(JsonElement v, CancellationToken ct)
    {
        if (Text(v, "message_template_language") != WhatsAppTemplates.Language) return;
        var name = Text(v, "message_template_name");
        if (WhatsAppTemplates.All.FirstOrDefault(t => t.Name == name) is not { } template || Text(v, "event") is not { Length: <= 40 } status) return;
        var reason = Text(v, "reason") is { } r and not "NONE" ? r[..Math.Min(r.Length, 300)] : null;
        await db.WhatsAppTemplates.Where(t => t.Kind == template.Kind).ExecuteUpdateAsync(u => u
            .SetProperty(t => t.Status, status.ToUpperInvariant()).SetProperty(t => t.Reason, reason), ct);
    }

    /// <summary>Meta mesajı kabul edip sonra iletemediyse kayıt başarısız olur ve işletmenin SMS'i varsa SMS gider.</summary>
    private async Task StatusAsync(JsonElement status, CancellationToken ct)
    {
        if (Text(status, "status") != "failed" || Text(status, "id") is not { } id) return;
        var error = Items(status, "errors").FirstOrDefault();
        var code = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("code", out var c) && c.TryGetInt32(out var n) ? n : -1;
        var reason = code < 0 ? new WhatsAppException("Mesaj iletilemedi.", true)
            : WhatsAppClient.Error(code, 400, Text(error, "title") ?? Text(error, "message"));
        if (reason.Account) await service.SetErrorAsync(reason.Message, ct);
        var log = await db.NotificationLogs.AsNoTracking().Where(l => l.ExternalId == id).Select(l => new { l.Id }).FirstOrDefaultAsync(ct);
        if (log is null) return;
        var changed = await db.NotificationLogs.Where(l => l.Id == log.Id && l.Status == NotificationStatus.Sent).ExecuteUpdateAsync(u => u
            .SetProperty(l => l.Status, NotificationStatus.Failed).SetProperty(l => l.LastError, reason.Message), ct);
        if (changed == 1) await outbox.FallBackToSmsAsync(log.Id, ct);
    }

    private async Task MessageAsync(JsonElement message, WhatsAppSettings s, CancellationToken ct)
    {
        if (Text(message, "from") is not { Length: >= 8 and <= 20 } from || !from.All(char.IsAsciiDigit)) return;
        // Tepki ve sistem bildirimi yanıt beklemez.
        if (Text(message, "type") is "reaction" or "system") return;
        var text = message.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.Object ? Text(t, "body") : null;
        var now = clock.GetUtcNow().UtcDateTime;
        if (!await db.WhatsAppContacts.AnyAsync(c => c.Phone == from, ct))
        {
            db.WhatsAppContacts.Add(new WhatsAppContact { Phone = from });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { } // aynı anda gelen ikinci bildirim eklemiş
            db.ChangeTracker.Clear();
        }

        if (IsOptOut(text))
        {
            var stopped = await db.WhatsAppContacts.Where(c => c.Phone == from && c.OptedOutAt == null)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.OptedOutAt, now), ct);
            if (stopped == 1) await ReplyAsync(s, from, "Tamam, bu numaraya artık WhatsApp mesajı göndermeyeceğiz.", ct);
            return;
        }

        var before = now - ReplyEvery;
        var claimed = await db.WhatsAppContacts
            .Where(c => c.Phone == from && c.OptedOutAt == null && (c.LastReplyAt == null || c.LastReplyAt < before))
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.LastReplyAt, now), ct);
        if (claimed != 1) return;
        var last = await db.NotificationLogs.AsNoTracking().Where(l => l.Recipient == from && l.Channel == NotificationChannelKind.WhatsApp)
            .OrderByDescending(l => l.Id).Join(db.Tenants, l => l.TenantId, x => x.Id, (l, x) => new { x.Name, x.ContactPhone }).FirstOrDefaultAsync(ct);
        await ReplyAsync(s, from, last?.ContactPhone is { Length: > 0 } phone
            ? $"Bu numara yanıtları okumaz. Randevunuzla ilgili {last.Name} işletmesini {phone} numarasından arayın."
            : "Bu numara yanıtları okumaz. Randevunuzla ilgili lütfen işletmeyi arayın.", ct);
    }

    private async Task ReplyAsync(WhatsAppSettings s, string to, string text, CancellationToken ct)
    {
        if (!s.Enabled) return;
        try { await client.SendTextAsync(service.Unprotect(s.ProtectedToken), s.PhoneNumberId, to, text, ct); }
        catch (WhatsAppException ex) { logger.LogWarning("WhatsApp otomatik yanıtı gönderilemedi: {Error}", ex.Message); }
    }

    private static IEnumerable<JsonElement> Items(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object) : [];

    private static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
