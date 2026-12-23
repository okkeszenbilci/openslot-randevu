using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.Api.WhatsApp;

/// <summary>Meta'nın reddettiği ya da ulaşılamayan istek. İleti konsolda ve gönderim kaydında gösterilir, anahtar içermez.</summary>
public sealed class WhatsAppException(string message, bool permanent, bool account = false, bool obsolete = false) : Exception(message)
{
    /// <summary>Mesajın içeriği artık geçersiz (saat geçti, randevu değişti): SMS'le de gönderilmez.</summary>
    public bool Obsolete { get; } = obsolete;
    /// <summary>Yeniden denemek işe yaramaz.</summary>
    public bool Permanent { get; } = permanent;
    /// <summary>Tek mesajı değil hesabı ilgilendirir (anahtar, ödeme, şablon): yöneticiye gösterilir.</summary>
    public bool Account { get; } = account;
}

public sealed record WhatsAppPhone(string DisplayPhone, string VerifiedName, string Status);
public sealed record WhatsAppTemplateState(string Name, string Status, string Category, string? Reason);

/// <summary>Meta WhatsApp Cloud API istemcisi. Anahtar yalnızca Authorization başlığında gider.</summary>
public sealed class WhatsAppClient(IHttpClientFactory http, IConfiguration config)
{
    /// <summary>Numara gerçekten bu WhatsApp hesabına ait mi; ait değilse null.</summary>
    public async Task<WhatsAppPhone?> GetPhoneAsync(string token, string accountId, string phoneNumberId, CancellationToken ct)
    {
        var json = await CallAsync(token, HttpMethod.Get, $"{accountId}/phone_numbers?fields=id,display_phone_number,verified_name,status&limit=100", null, ct);
        foreach (var p in json.GetProperty("data").EnumerateArray())
            if (Text(p, "id") == phoneNumberId)
                return new WhatsAppPhone(Text(p, "display_phone_number") ?? "", Text(p, "verified_name") ?? "", Text(p, "status") ?? "");
        return null;
    }

    /// <summary>Uygulamanın bu hesabın bildirimlerini almasını sağlar.</summary>
    public Task SubscribeAsync(string token, string accountId, CancellationToken ct) =>
        CallAsync(token, HttpMethod.Post, $"{accountId}/subscribed_apps", new { }, ct);

    public Task RegisterAsync(string token, string phoneNumberId, string pin, CancellationToken ct) =>
        CallAsync(token, HttpMethod.Post, $"{phoneNumberId}/register", new { messaging_product = "whatsapp", pin }, ct);

    public async Task<List<WhatsAppTemplateState>> GetTemplatesAsync(string token, string accountId, CancellationToken ct)
    {
        var json = await CallAsync(token, HttpMethod.Get, $"{accountId}/message_templates?fields=name,language,status,category,rejected_reason&limit=250", null, ct);
        return json.GetProperty("data").EnumerateArray().Where(t => Text(t, "language") == WhatsAppTemplates.Language)
            .Select(t => new WhatsAppTemplateState(Text(t, "name") ?? "", (Text(t, "status") ?? "").ToUpperInvariant(),
                (Text(t, "category") ?? "").ToUpperInvariant(), Text(t, "rejected_reason") is { } r and not "NONE" ? r : null)).ToList();
    }

    public Task CreateTemplateAsync(string token, string accountId, WhatsAppTemplateText t, CancellationToken ct) =>
        CallAsync(token, HttpMethod.Post, $"{accountId}/message_templates", new
        {
            name = t.Name, language = WhatsAppTemplates.Language, category = "UTILITY", parameter_format = "POSITIONAL",
            components = new object[]
            {
                new { type = "BODY", text = t.Body, example = new { body_text = new[] { WhatsAppTemplates.Sample } } },
                new { type = "FOOTER", text = WhatsAppTemplates.Footer }
            }
        }, ct);

    /// <summary>Onaylı şablonla gönderir; Meta'nın mesaj kimliğini döner.</summary>
    public Task<string> SendTemplateAsync(string token, string phoneNumberId, string to, string template, IEnumerable<string> values, CancellationToken ct) =>
        SendAsync(token, phoneNumberId, new
        {
            messaging_product = "whatsapp", recipient_type = "individual", to, type = "template",
            template = new
            {
                name = template, language = new { code = WhatsAppTemplates.Language },
                components = new[] { new { type = "body", parameters = values.Select(v => new { type = "text", text = v }) } }
            }
        }, ct);

    /// <summary>Serbest metin: yalnızca son 24 saatte bize yazmış kişiye gider.</summary>
    public Task<string> SendTextAsync(string token, string phoneNumberId, string to, string body, CancellationToken ct) =>
        SendAsync(token, phoneNumberId, new
        {
            messaging_product = "whatsapp", recipient_type = "individual", to, type = "text", text = new { preview_url = false, body }
        }, ct);

    private async Task<string> SendAsync(string token, string phoneNumberId, object body, CancellationToken ct)
    {
        var json = await CallAsync(token, HttpMethod.Post, $"{phoneNumberId}/messages", body, ct);
        return json.TryGetProperty("messages", out var m) && m.GetArrayLength() > 0 ? Text(m[0], "id") ?? "" : "";
    }

    private async Task<JsonElement> CallAsync(string token, HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var baseUrl = (config["WhatsApp:BaseUrl"] ?? "https://graph.facebook.com").TrimEnd('/');
        using var req = new HttpRequestMessage(method, $"{baseUrl}/{config["WhatsApp:ApiVersion"] ?? "v27.0"}/{path}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) req.Content = JsonContent.Create(body);
        JsonElement json;
        int status;
        try
        {
            using var res = await http.CreateClient(nameof(WhatsAppClient)).SendAsync(req, ct);
            status = (int)res.StatusCode;
            json = await res.Content.ReadFromJsonAsync<JsonElement>(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new WhatsAppException("Meta'ya ulaşılamadı.", permanent: false);
        }
        if (status is >= 200 and < 300) return json;
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty("error", out var e) || e.ValueKind != JsonValueKind.Object)
            throw new WhatsAppException($"Meta isteği reddetti ({status}).", permanent: status is < 500 and not 429);
        var code = e.TryGetProperty("code", out var c) && c.TryGetInt32(out var n) ? n : 0;
        throw Error(code, status, Text(e, "error_user_msg") ?? Text(e, "message"));
    }

    /// <summary>Meta hata kodu → Türkçe neden. Kaynak: Cloud API "Error codes".</summary>
    public static WhatsAppException Error(int code, int status, string? detail) => code switch
    {
        0 or 190 => new("Erişim anahtarı geçersiz ya da süresi dolmuş. Meta'dan yeni bir kalıcı anahtar alıp kaydedin.", true, true),
        3 or 10 or (>= 200 and <= 299) => new("Erişim anahtarının izni yetersiz. Anahtara business_management, whatsapp_business_management ve whatsapp_business_messaging izinlerini verin.", true, true),
        368 or 131031 => new("Meta bu WhatsApp hesabını kısıtlamış. WhatsApp Manager'daki uyarıya bakın.", true, true),
        131042 => new("Meta ödeme yöntemini kabul etmedi. WhatsApp Manager'da ödeme kartını kontrol edin.", true, true),
        133010 => new("Numara henüz etkinleştirilmemiş.", true, true),
        133005 => new("İki adımlı doğrulama PIN'i yanlış.", true),
        133016 => new("Çok sık etkinleştirme denendi. 72 saat sonra yeniden deneyin.", true),
        132001 or 132007 or 132015 or 132016 => new("Mesaj şablonu Meta'da onaylı değil ya da durdurulmuş.", true, true),
        131026 => new("Mesaj iletilemedi: numara WhatsApp kullanmıyor olabilir.", true),
        1 or 2 or 4 or 80007 or 130429 or 131000 or 131016 or 131048 or 131056 or 133004 =>
            new("Meta şu an mesajı almadı (yoğunluk ya da gönderim sınırı).", false),
        _ => new($"Meta isteği reddetti ({(code > 0 ? code : status)}){(detail is null ? "." : $": {(detail.Length > 200 ? detail[..200] : detail)}")}",
            permanent: status is < 500 and not 429)
    };

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
}
