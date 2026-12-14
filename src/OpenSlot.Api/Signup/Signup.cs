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

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

public static class SignupMessages
{
    public static OutgoingMessage Verify(string email, string ownerName, string businessName, string link, int hours) => new(
        email,
        "OpenSlot: e-posta adresinizi doğrulayın",
        $"""
        Merhaba {ownerName},

        "{businessName}" için OpenSlot kaydınızı tamamlamak üzere aşağıdaki bağlantıyı açın:

        {link}

        Bağlantı {hours} saat geçerlidir ve tek kullanımlıktır. İşletmeniz ve yönetim paneli hesabınız bağlantıyı
        açtığınızda oluşturulur.

        Bu kaydı siz yapmadıysanız bu e-postayı yok sayın; hiçbir hesap oluşturulmaz.
        """);

    public static OutgoingMessage PasswordReset(string email, string name, string link, int minutes) => new(
        email,
        "OpenSlot: şifre sıfırlama",
        $"""
        Merhaba {name},

        OpenSlot yönetim paneli hesabınız için şifre sıfırlama isteği aldık. Yeni şifrenizi belirlemek için
        aşağıdaki bağlantıyı açın:

        {link}

        Bağlantı {minutes} dakika geçerlidir ve tek kullanımlıktır.

        Bu isteği siz yapmadıysanız bu e-postayı yok sayın; şifreniz değişmez.
        """);

    /// <summary>Platform yöneticisi kaydı e-posta doğrulaması olmadan onayladı.</summary>
    public static OutgoingMessage Approved(string email, string ownerName, string businessName, string loginUrl) => new(
        email,
        "OpenSlot: işletmeniz açıldı",
        $"""
        Merhaba {ownerName},

        "{businessName}" için yaptığınız OpenSlot kaydı platform yöneticisi tarafından onaylandı. Kayıt sırasında
        belirlediğiniz şifreyle giriş yapabilirsiniz:

        {loginUrl}

        Şifrenizi hatırlamıyorsanız giriş ekranındaki "Şifremi unuttum" bağlantısıyla yenisini belirleyebilirsiniz.
        """);

    /// <summary>
    /// E-posta zaten kayıtlıysa yanıt aynı kalır (kimin kayıtlı olduğu dışarıdan anlaşılmasın); adresin sahibine
    /// bilgi verilir.
    /// </summary>
    public static OutgoingMessage AlreadyRegistered(string email, string loginUrl) => new(
        email,
        "OpenSlot: bu e-posta ile zaten bir hesabınız var",
        $"""
        Merhaba,

        Bu e-posta adresiyle yeni bir OpenSlot işletmesi oluşturma isteği aldık; ancak adres zaten kayıtlı.
        Mevcut hesabınızla giriş yapabilirsiniz:

        {loginUrl}

        Şifrenizi hatırlamıyorsanız giriş ekranındaki "Şifremi unuttum" bağlantısıyla yenisini belirleyebilirsiniz.

        Bu isteği siz yapmadıysanız bu e-postayı yok sayın; hesabınızda hiçbir değişiklik yapılmadı.
        """);
}

/// <summary>Doğrulama e-postasını SMTP kanalıyla gönderir; SMTP yoksa (yalnızca geliştirmede) loga yazar.</summary>
public class SignupMailer(IEnumerable<INotificationChannel> channels, IOptions<SignupOptions> options, ILogger<SignupMailer> logger)
{
    private INotificationChannel? Email =>
        channels.FirstOrDefault(c => c.Kind == Domain.NotificationChannelKind.Email && c.IsConfigured);

    public bool IsAvailable => Email is not null || options.Value.LogLinks;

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
