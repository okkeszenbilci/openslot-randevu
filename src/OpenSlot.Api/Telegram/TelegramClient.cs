using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenSlot.Api.Telegram;

/// <summary>Telegram'ın reddettiği ya da ulaşılamayan istek; <see cref="Exception.Message"/> konsolda gösterilir (anahtar içermez).</summary>
public sealed class TelegramException(string message, int status = 0, long? migratedTo = null, int? retryAfter = null) : Exception(message)
{
    public int Status { get; } = status;
    /// <summary>Grup "süper grup"a dönüştüyse yeni kimliği.</summary>
    public long? MigratedTo { get; } = migratedTo;
    public int? RetryAfter { get; } = retryAfter;
}

/// <summary>Botun mesaj atabileceği bir sohbet (kişi ya da grup).</summary>
public sealed record TelegramChat(long Id, string Name, bool IsGroup);

/// <summary>
/// Telegram Bot API istemcisi. Anahtar adresin içinde gittiği için istemcinin HTTP logları kapalıdır
/// (<see cref="TelegramServices.AddTelegram"/>) ve hata iletilerine adres yazılmaz.
/// </summary>
public sealed partial class TelegramClient(IHttpClientFactory http, IConfiguration config)
{
    [GeneratedRegex(@"^\d{5,20}:[A-Za-z0-9_-]{30,80}$")]
    private static partial Regex TokenPattern();

    /// <summary>BotFather'ın verdiği anahtara benziyor mu (ör. 123456789:AAE...).</summary>
    public static bool LooksLikeToken(string? token) => token is not null && TokenPattern().IsMatch(token);

    /// <summary>Anahtarı doğrular; botun kullanıcı adını döner.</summary>
    public async Task<string> GetBotNameAsync(string token, CancellationToken ct) =>
        (await CallAsync(token, "getMe", null, ct)).GetProperty("username").GetString()!;

    /// <summary>Son 24 saatte bota yazan kişiler ve botun eklendiği gruplar (en yeni önce).</summary>
    public async Task<List<TelegramChat>> GetChatsAsync(string token, CancellationToken ct) =>
        ParseChats(await CallAsync(token, "getUpdates", new { limit = 100 }, ct));

    public Task SendAsync(string token, long chatId, string text, CancellationToken ct) =>
        CallAsync(token, "sendMessage", new { chat_id = chatId, text, link_preview_options = new { is_disabled = true } }, ct);

    /// <summary>getUpdates yanıtından sohbetler. Botun çıkarıldığı gruplar ve kanallar alınmaz.</summary>
    public static List<TelegramChat> ParseChats(JsonElement updates)
    {
        var chats = new Dictionary<long, TelegramChat>();
        foreach (var update in updates.EnumerateArray().Reverse())
        {
            var removed = false;
            if (!update.TryGetProperty("message", out var source))
            {
                if (!update.TryGetProperty("my_chat_member", out source)) continue;
                removed = source.TryGetProperty("new_chat_member", out var me) && me.TryGetProperty("status", out var st)
                          && st.GetString() is "left" or "kicked";
            }
            if (!source.TryGetProperty("chat", out var c)) continue;
            var id = c.GetProperty("id").GetInt64();
            var type = c.GetProperty("type").GetString();
            if (chats.ContainsKey(id) || type is not ("private" or "group" or "supergroup")) continue;
            var name = type == "private"
                ? string.Join(' ', new[] { Text(c, "first_name"), Text(c, "last_name") }.Where(x => x is not null))
                : Text(c, "title") ?? "";
            if (type == "private" && Text(c, "username") is { } user) name = $"{name} (@{user})".Trim();
            // Çıkarılmış olanı da işaretle: aynı sohbetin daha eski bir mesajı onu geri getirmesin.
            chats[id] = new TelegramChat(removed ? 0 : id, name.Length == 0 ? "Adsız sohbet" : name, type != "private");
        }
        return chats.Values.Where(x => x.Id != 0).Take(10).ToList();
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString() : null;

    private async Task<JsonElement> CallAsync(string token, string method, object? body, CancellationToken ct)
    {
        var baseUrl = (config["Telegram:BaseUrl"] ?? "https://api.telegram.org").TrimEnd('/');
        JsonElement json;
        int status;
        try
        {
            using var res = await http.CreateClient(nameof(TelegramClient)).PostAsJsonAsync($"{baseUrl}/bot{token}/{method}", body ?? new { }, ct);
            status = (int)res.StatusCode;
            json = await res.Content.ReadFromJsonAsync<JsonElement>(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new TelegramException("Telegram'a ulaşılamadı. Biraz sonra yeniden deneyin.");
        }
        if (json.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True) return json.GetProperty("result");

        long? migrated = null;
        int? retry = null;
        if (json.TryGetProperty("parameters", out var p))
        {
            if (p.TryGetProperty("migrate_to_chat_id", out var m)) migrated = m.GetInt64();
            if (p.TryGetProperty("retry_after", out var r)) retry = r.GetInt32();
        }
        throw new TelegramException(status switch
        {
            401 or 404 => "Telegram bu anahtarı kabul etmedi. @BotFather'daki anahtarı yeniden kopyalayın.",
            403 => "Bot bu sohbete yazamıyor: engellenmiş ya da gruptan çıkarılmış olabilir.",
            409 => "Bu bot başka bir uygulamada kullanılıyor. OpenSlot için @BotFather'dan ayrı bir bot açın.",
            429 => "Telegram çok sık istek yapıldığını söylüyor. Biraz sonra yeniden deneyin.",
            _ => $"Telegram isteği reddetti ({status})."
        }, status, migrated, retry);
    }
}
