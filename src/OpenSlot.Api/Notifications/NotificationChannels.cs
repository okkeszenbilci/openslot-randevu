using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Notifications;

public class NotificationOptions
{
    public EmailOptions Email { get; set; } = new();
    public SmsOptions Sms { get; set; } = new();
    public WhatsAppOptions WhatsApp { get; set; } = new();
    /// <summary>Arka plan görevinin kaç saniyede bir çalışacağı (hatırlatma taraması + gönderim).</summary>
    public int WorkerIntervalSeconds { get; set; } = 30;
    public bool WorkerEnabled { get; set; } = true;
}

public class EmailOptions
{
    /// <summary>Boşsa e-posta kanalı kapalıdır.</summary>
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string From { get; set; } = "OpenSlot <bildirim@openslot.local>";
}

public class SmsOptions
{
    /// <summary>
    /// SMS sağlayıcısı: "log" (sahte: mesajı uygulama loguna yazar) veya "netgsm". Boşsa SMS kapalı.
    /// Yeni sağlayıcı INotificationChannel uygulayan bir sınıfla eklenir.
    /// </summary>
    public string? Provider { get; set; }
    public NetgsmOptions Netgsm { get; set; } = new();
}

/// <summary>BİL-03: Netgsm hesabı. Gizli değerler ortam değişkeninden gelir (Notifications__Sms__Netgsm__Password).</summary>
public class NetgsmOptions
{
    public string? UserCode { get; set; }
    public string? Password { get; set; }
    /// <summary>Netgsm panelinde onaylı gönderici adı (başlık).</summary>
    public string? Header { get; set; }
    /// <summary>HTTP GET gönderim adresi; hesabınızın belgesine göre değiştirilebilir.</summary>
    public string BaseUrl { get; set; } = "https://api.netgsm.com.tr/sms/send/get";
}

/// <summary>
/// BİL-03: WhatsApp Business Cloud API. Provider: "log" (sahte) veya "cloud". İşletmenin başlattığı mesaj, müşterinin
/// son 24 saatte yazmadığı durumda yalnızca Meta'da onaylı şablonla gönderilebilir: TemplateName verilirse mesaj
/// metni şablonun tek değişkenine ({{1}}) konur.
/// </summary>
public class WhatsAppOptions
{
    public string? Provider { get; set; }
    public string? PhoneNumberId { get; set; }
    public string? AccessToken { get; set; }
    public string ApiVersion { get; set; } = "v21.0";
    public string? TemplateName { get; set; }
    public string TemplateLanguage { get; set; } = "tr";
    public string BaseUrl { get; set; } = "https://graph.facebook.com";
}

/// <param name="Brand">E-postada görünen ad ve renk (yalnızca e-posta); yoksa OpenSlot.</param>
public record OutgoingMessage(string Recipient, string? Subject, string Body, EmailBrand? Brand = null);

/// <summary>BİL-03: bildirim kanalı eklentisi (adapter). Yeni sağlayıcı = bu arayüzü uygulayan bir sınıf.</summary>
public interface INotificationChannel
{
    NotificationChannelKind Kind { get; }
    /// <summary>Panelde gösterilen ad ("SMTP", "Sahte SMS (log)").</summary>
    string DisplayName { get; }
    bool IsConfigured { get; }
    /// <summary>Başarısızlıkta istisna fırlatır; gönderici yeniden dener (BİL-05).</summary>
    Task SendAsync(OutgoingMessage message, CancellationToken ct);
}

/// <summary>E-posta, SMTP ile (geliştirmede Mailpit, üretimde işletmenin SMTP sunucusu).</summary>
public class SmtpEmailChannel(IOptions<NotificationOptions> options) : INotificationChannel
{
    private EmailOptions O => options.Value.Email;

    public NotificationChannelKind Kind => NotificationChannelKind.Email;
    public string DisplayName => IsConfigured ? $"SMTP ({O.Host}:{O.Port})" : "SMTP";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(O.Host);

    public async Task SendAsync(OutgoingMessage message, CancellationToken ct)
    {
        using var client = new SmtpClient(O.Host!, O.Port) { EnableSsl = O.EnableSsl, Timeout = 15_000 };
        if (!string.IsNullOrEmpty(O.UserName))
            client.Credentials = new NetworkCredential(O.UserName, O.Password);

        using var mail = BuildMessage(O.From, message);
        await client.SendMailAsync(mail, ct);
    }

    /// <summary>
    /// İletinin kendisi. Spam filtrelerine takılmamak için iki ayrıntı: .NET Message-ID eklemez (SpamAssassin MISSING_MID),
    /// gönderen alan adıyla biz ekleriz; Türkçe metni varsayılan base64 yerine okunur kalan quoted-printable ile kodlarız
    /// (MIME_BASE64_TEXT). Görünüm: <see cref="EmailHtml"/>.
    /// </summary>
    public static MailMessage BuildMessage(string fromSetting, OutgoingMessage message)
    {
        var from = new MailAddress(fromSetting); // "OpenSlot <bildirim@...>" biçimini ayrıştırır
        var mail = new MailMessage(new MailAddress(from.Address, from.DisplayName, Encoding.UTF8), new MailAddress(message.Recipient))
        {
            Subject = message.Subject ?? "",
            SubjectEncoding = Encoding.UTF8
        };
        // Düz metin ve aynı metnin tasarımlı HTML hâli (multipart/alternative): HTML göstermeyen programlar metni okur.
        foreach (var (content, type) in new[]
                 {
                     (message.Body, "text/plain"),
                     (EmailHtml.Render(message.Brand ?? EmailBrand.OpenSlot, message.Subject, message.Body), "text/html")
                 })
        {
            var view = AlternateView.CreateAlternateViewFromString(content, Encoding.UTF8, type);
            view.TransferEncoding = System.Net.Mime.TransferEncoding.QuotedPrintable;
            mail.AlternateViews.Add(view);
        }
        mail.Headers.Add("Message-ID", $"<{Guid.NewGuid():N}@{from.Host}>");
        return mail;
    }
}

/// <summary>
/// Sahte SMS sağlayıcısı (PDF risk tablosu: "SMS için adapter + sahte (mock) sağlayıcı").
/// Mesajı uygulama loguna yazar; telefonun yalnızca son 4 hanesi görünür.
/// </summary>
public class LogSmsChannel(IOptions<NotificationOptions> options, ILogger<LogSmsChannel> logger) : INotificationChannel
{
    public NotificationChannelKind Kind => NotificationChannelKind.Sms;
    public string DisplayName => "Sahte SMS (uygulama logu)";
    public bool IsConfigured => string.Equals(options.Value.Sms.Provider, "log", StringComparison.OrdinalIgnoreCase);

    public Task SendAsync(OutgoingMessage message, CancellationToken ct)
    {
        var digits = new string(message.Recipient.Where(char.IsDigit).ToArray());
        logger.LogInformation("SMS (sahte) → ***{Last4}: {Body}", digits.Length >= 4 ? digits[^4..] : digits, message.Body);
        return Task.CompletedTask;
    }
}

/// <summary>Telefonu uluslararası biçime çevirir (Türkiye varsayılan): "0555 111 22 33" → "905551112233".</summary>
public static class PhoneFormat
{
    public static string ToInternational(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("00")) return digits[2..];
        if (digits.Length == 11 && digits[0] == '0') return "90" + digits[1..];
        if (digits.Length == 10 && digits[0] == '5') return "90" + digits;
        return digits;
    }

    public static string Mask(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return "***" + (digits.Length >= 4 ? digits[^4..] : digits);
    }
}

/// <summary>
/// BİL-03: Netgsm SMS (HTTP GET API). Yanıt "00 &lt;görev no&gt;" ise kabul edilmiştir; diğer kodlar hata sayılır ve
/// gönderici artan aralıklarla yeniden dener (BİL-05). İstek adresi kimlik bilgisi içerdiği için loglanmaz.
/// </summary>
public class NetgsmSmsChannel(IOptions<NotificationOptions> options, IHttpClientFactory http, ILogger<NetgsmSmsChannel> logger) : INotificationChannel
{
    private NetgsmOptions O => options.Value.Sms.Netgsm;

    public NotificationChannelKind Kind => NotificationChannelKind.Sms;
    public string DisplayName => IsConfigured ? $"Netgsm ({O.Header})" : "Netgsm";
    public bool IsConfigured => string.Equals(options.Value.Sms.Provider, "netgsm", StringComparison.OrdinalIgnoreCase)
                                && !string.IsNullOrWhiteSpace(O.UserCode) && !string.IsNullOrWhiteSpace(O.Password) && !string.IsNullOrWhiteSpace(O.Header);

    /// <summary>Netgsm yanıt kodları (bilinenler); bilinmeyen kod ham haliyle hata mesajına girer.</summary>
    public static string? Error(string response)
    {
        var code = response.Trim().Split(' ', 2)[0];
        return code switch
        {
            "00" or "01" or "02" => null,
            "20" => "Netgsm: mesaj metni hatalı veya çok uzun (20)",
            "30" => "Netgsm: kullanıcı adı / şifre hatalı ya da API erişimi kapalı (30)",
            "40" => "Netgsm: gönderici adı (başlık) tanımlı değil (40)",
            "50" or "51" => $"Netgsm: hesap / abonelik hatası ({code})",
            "70" => "Netgsm: eksik veya hatalı parametre (70)",
            "80" => "Netgsm: gönderim sınırı aşıldı (80)",
            "85" => "Netgsm: aynı numaraya kısa sürede çok fazla mesaj (85)",
            _ => $"Netgsm: beklenmeyen yanıt ({Truncate(response.Trim())})"
        };
    }

    private static string Truncate(string s) => s.Length <= 40 ? s : s[..40];

    public async Task SendAsync(OutgoingMessage message, CancellationToken ct)
    {
        var query = new Dictionary<string, string?>
        {
            ["usercode"] = O.UserCode, ["password"] = O.Password, ["msgheader"] = O.Header,
            ["gsmno"] = PhoneFormat.ToInternational(message.Recipient), ["message"] = message.Body, ["dil"] = "TR"
        };
        var url = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(O.BaseUrl, query);
        using var client = http.CreateClient(nameof(NetgsmSmsChannel));
        using var res = await client.GetAsync(url, ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode) throw new InvalidOperationException($"Netgsm HTTP {(int)res.StatusCode}");
        if (Error(body) is { } error) throw new InvalidOperationException(error);
        logger.LogInformation("SMS (Netgsm) → {Phone} kabul edildi", PhoneFormat.Mask(message.Recipient));
    }
}

/// <summary>Sahte WhatsApp sağlayıcısı (geliştirme ve test): mesajı uygulama loguna yazar.</summary>
public class LogWhatsAppChannel(IOptions<NotificationOptions> options, ILogger<LogWhatsAppChannel> logger) : INotificationChannel
{
    public NotificationChannelKind Kind => NotificationChannelKind.WhatsApp;
    public string DisplayName => "Sahte WhatsApp (uygulama logu)";
    public bool IsConfigured => string.Equals(options.Value.WhatsApp.Provider, "log", StringComparison.OrdinalIgnoreCase);

    public Task SendAsync(OutgoingMessage message, CancellationToken ct)
    {
        logger.LogInformation("WhatsApp (sahte) → {Phone}: {Body}", PhoneFormat.Mask(message.Recipient), message.Body);
        return Task.CompletedTask;
    }
}

/// <summary>BİL-03: WhatsApp Business Cloud API (POST {BaseUrl}/{sürüm}/{PhoneNumberId}/messages, Bearer token).</summary>
public class CloudWhatsAppChannel(IOptions<NotificationOptions> options, IHttpClientFactory http, ILogger<CloudWhatsAppChannel> logger) : INotificationChannel
{
    private WhatsAppOptions O => options.Value.WhatsApp;

    public NotificationChannelKind Kind => NotificationChannelKind.WhatsApp;
    public string DisplayName => IsConfigured ? $"WhatsApp Cloud API{(O.TemplateName is { } t ? $" (şablon: {t})" : "")}" : "WhatsApp Cloud API";
    public bool IsConfigured => string.Equals(O.Provider, "cloud", StringComparison.OrdinalIgnoreCase)
                                && !string.IsNullOrWhiteSpace(O.PhoneNumberId) && !string.IsNullOrWhiteSpace(O.AccessToken);

    /// <summary>İstek gövdesi (saf fonksiyon, birim testli). Şablon değişkeni satır sonu içeremez: " · " ile birleştirilir.</summary>
    public static object Payload(WhatsAppOptions o, string to, string body) => string.IsNullOrWhiteSpace(o.TemplateName)
        ? new { messaging_product = "whatsapp", recipient_type = "individual", to, type = "text", text = new { preview_url = false, body } }
        : new
        {
            messaging_product = "whatsapp", recipient_type = "individual", to, type = "template",
            template = new
            {
                name = o.TemplateName, language = new { code = o.TemplateLanguage },
                components = new[]
                {
                    new { type = "body", parameters = new[] { new { type = "text", text = string.Join(" · ",
                        body.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) } } }
                }
            }
        };

    public async Task SendAsync(OutgoingMessage message, CancellationToken ct)
    {
        using var client = http.CreateClient(nameof(CloudWhatsAppChannel));
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{O.BaseUrl.TrimEnd('/')}/{O.ApiVersion}/{O.PhoneNumberId}/messages")
        {
            Content = System.Net.Http.Json.JsonContent.Create(Payload(O, PhoneFormat.ToInternational(message.Recipient), message.Body))
        };
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", O.AccessToken);
        using var res = await client.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode)
        {
            var detail = await res.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"WhatsApp HTTP {(int)res.StatusCode}: {(detail.Length > 300 ? detail[..300] : detail)}");
        }
        logger.LogInformation("WhatsApp → {Phone} kabul edildi", PhoneFormat.Mask(message.Recipient));
    }
}
