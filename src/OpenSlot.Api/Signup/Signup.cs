using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Api.Signup;

/// <summary>İşletmenin kendi kendine kaydı (e-posta doğrulamalı). Yapılandırma bölümü: "Signup".</summary>
public class SignupOptions
{
    /// <summary>Kapatılırsa yalnızca platform yöneticisi işletme açabilir.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Doğrulama bağlantısının kök adresi (ör. https://randevu.ornek.com). Bilerek yapılandırmadan okunur, isteğin Host
    /// başlığından değil: aksi halde saldırgan sahte Host ile kurbana kendi alan adına giden bir bağlantı yollatıp
    /// kodu ele geçirebilirdi. Boşsa kayıt kapalıdır.
    /// </summary>
    public string? PublicBaseUrl { get; set; }

    /// <summary>Doğrulama bağlantısının geçerlilik süresi.</summary>
    public int TokenHours { get; set; } = 24;

    /// <summary>Aynı e-postaya yeni bağlantı istemeden önce beklenecek süre.</summary>
    public int ResendSeconds { get; set; } = 60;

    /// <summary>Şifre sıfırlama bağlantısının geçerlilik süresi (dakika).</summary>
    public int ResetMinutes { get; set; } = 60;

    /// <summary>
    /// Yalnızca geliştirme / test: SMTP yoksa bağlantıyı uygulama loguna yazar. Üretimde açık bırakılmamalıdır
    /// (log okuyan herkes hesap doğrulayabilir).
    /// </summary>
    public bool LogLinks { get; set; }
}

/// <summary>Doğrulama kodu: 32 rastgele bayt (base64url). Veritabanına yalnızca SHA-256 özeti yazılır.</summary>
public static class SignupTokens
{
    public static string NewToken() => Base64Url(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    /// <summary>Kod adresin # kısmında: sunucu ve vekil sunucu loglarına, Referer başlığına düşmez.</summary>
    public static string VerifyLink(string baseUrl, string token) => $"{baseUrl.TrimEnd('/')}/panel/#/dogrula/{token}";

    public static string ResetLink(string baseUrl, string token) => $"{baseUrl.TrimEnd('/')}/panel/#/sifre-yenile/{token}";

    /// <summary>Bağlantıdan gelen kodun biçimi (43 karakter base64url). Biçimsiz giriş veritabanına sorulmaz.</summary>
    public static bool LooksValid(string? token) =>
        token is { Length: 43 } && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private const string ShortAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    public const int ShortLength = 12;

    /// <summary>
    /// SMS'e sığan kısa kod: 12 harf/rakam (~71 bit rastgelelik). Müşteriye giden değerlendirme ve bekleme listesi
    /// bağlantılarında kullanılır; uçlar hız sınırlı olduğundan tahmin edilemez.
    /// </summary>
    public static string NewShortToken() => RandomNumberGenerator.GetString(ShortAlphabet, ShortLength);

    /// <summary>Müşteri bağlantısının kodu: yeni kısa kod ya da daha önce gönderilmiş uzun kod.</summary>
    public static bool LooksValidLink(string? token) =>
        LooksValid(token) || token is { Length: ShortLength } && token.All(char.IsAsciiLetterOrDigit);

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>Doğrulama e-postasını SMTP kanalıyla gönderir; SMTP yoksa (yalnızca geliştirmede) loga yazar.</summary>
public class SignupMailer(IEnumerable<INotificationChannel> channels, IOptions<SignupOptions> options, ILogger<SignupMailer> logger)
{
    private INotificationChannel? Email =>
        channels.FirstOrDefault(c => c.Kind == Domain.NotificationChannelKind.Email && c.IsConfigured);

    public bool IsAvailable => Email is not null || options.Value.LogLinks;

    /// <summary>Gerçekten e-posta gidiyor mu (SMTP). Yalnızca LogLinks açıksa ileti sunucu kaydına yazılır.</summary>
    public bool HasSmtp => Email is not null;

    /// <summary>Kayıt açık mı: ayar açık, kök adres tanımlı ve e-posta gönderilebiliyor.</summary>
    public bool SignupOpen =>
        options.Value.Enabled && Uri.TryCreate(options.Value.PublicBaseUrl, UriKind.Absolute, out _) && IsAvailable;

    /// <summary>E-postayla bağlantı gönderilebilir mi (şifre sıfırlama için; kayıt ayarından bağımsız).</summary>
    public bool CanSendLinks => Uri.TryCreate(options.Value.PublicBaseUrl, UriKind.Absolute, out _) && IsAvailable;

    public async Task SendAsync(OutgoingMessage message, CancellationToken ct)
    {
        if (Email is { } channel)
        {
            await channel.SendAsync(message, ct);
            return;
        }
        // Yalnızca geliştirme / test (Signup:LogLinks). Uyarı düzeyinde: test ortamı yalnızca uyarıları toplar.
        logger.LogWarning("Kayıt e-postası (SMTP yok, Signup:LogLinks açık) → {Recipient}: {Subject}\n{Body}",
            message.Recipient, message.Subject, message.Body);
    }
}
