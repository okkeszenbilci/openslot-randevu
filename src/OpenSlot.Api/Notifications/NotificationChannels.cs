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
    /// SMS sağlayıcısı. Şimdilik yalnızca "log" (sahte sağlayıcı: mesajı uygulama loguna yazar).
    /// Gerçek sağlayıcı (ör. Netgsm) INotificationChannel uygulayan yeni bir sınıfla eklenir. Boşsa SMS kapalı.
    /// </summary>
    public string? Provider { get; set; }
}

public record OutgoingMessage(string Recipient, string? Subject, string Body);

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

        var from = new MailAddress(O.From); // "OpenSlot <bildirim@...>" biçimini ayrıştırır
        using var mail = new MailMessage(new MailAddress(from.Address, from.DisplayName, Encoding.UTF8), new MailAddress(message.Recipient))
        {
            Subject = message.Subject ?? "",
            SubjectEncoding = Encoding.UTF8,
            Body = message.Body,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false
        };
        await client.SendMailAsync(mail, ct);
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
