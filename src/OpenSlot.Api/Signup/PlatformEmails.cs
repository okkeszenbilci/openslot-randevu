using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Api.Signup;

/// <summary>OpenSlot'un kendi gönderdiği e-postalar (işletmelerin müşteri bildirimleri değil).</summary>
public enum PlatformEmailKind { SignupVerify, PasswordReset, SignupApproved, AlreadyRegistered, SitePlanRequest, SupportNew, SupportReply }

/// <summary>
/// Platform e-postalarının metinleri. Buradakiler varsayılandır; platform yöneticisi konsoldan konu ve metni
/// değiştirebilir (PlatformEmailTemplates tablosu). Değişkenler {ad}, {baglanti} ... gönderimde doldurulur.
/// </summary>
public static partial class PlatformEmails
{
    public const int MaxSubjectLength = 200;
    public const int MaxBodyLength = 4000;

    private record Definition(string Label, string Subject, string Body, (string Key, string Description)[] Placeholders,
        Dictionary<string, string> Sample);

    private static readonly Dictionary<PlatformEmailKind, Definition> Definitions = new()
    {
        [PlatformEmailKind.SignupVerify] = new("Kayıt doğrulama",
            "OpenSlot: e-posta adresinizi doğrulayın",
            "Merhaba {ad},\n\n\"{isletme}\" için OpenSlot kaydınızı tamamlamak üzere aşağıdaki bağlantıyı açın:\n\n{baglanti}\n\n" +
            "Bağlantı {sure} saat geçerlidir ve tek kullanımlıktır. İşletmeniz ve yönetim paneli hesabınız bağlantıyı açtığınızda oluşturulur.\n\n" +
            "Bu kaydı siz yapmadıysanız bu e-postayı yok sayın; hiçbir hesap oluşturulmaz.",
            [("{ad}", "Kaydolanın adı"), ("{isletme}", "İşletme adı"), ("{baglanti}", "Doğrulama bağlantısı"), ("{sure}", "Geçerlilik süresi (saat)")],
            new() { ["{ad}"] = "Elif Kaya", ["{isletme}"] = "Örnek Diş Kliniği", ["{baglanti}"] = "https://ornek.openslot/panel/#/dogrula/ornek", ["{sure}"] = "24" }),

        [PlatformEmailKind.PasswordReset] = new("Şifre sıfırlama",
            "OpenSlot: şifre sıfırlama",
            "Merhaba {ad},\n\nOpenSlot yönetim paneli hesabınız için şifre sıfırlama isteği aldık. Yeni şifrenizi belirlemek için aşağıdaki bağlantıyı açın:\n\n" +
            "{baglanti}\n\nBağlantı {sure} dakika geçerlidir ve tek kullanımlıktır.\n\nBu isteği siz yapmadıysanız bu e-postayı yok sayın; şifreniz değişmez.",
            [("{ad}", "Kullanıcının adı"), ("{baglanti}", "Şifre yenileme bağlantısı"), ("{sure}", "Geçerlilik süresi (dakika)")],
            new() { ["{ad}"] = "Elif Kaya", ["{baglanti}"] = "https://ornek.openslot/panel/#/sifre-yenile/ornek", ["{sure}"] = "60" }),

        [PlatformEmailKind.SignupApproved] = new("İşletme onaylandı",
            "OpenSlot: işletmeniz açıldı",
            "Merhaba {ad},\n\n\"{isletme}\" için yaptığınız OpenSlot kaydı platform yöneticisi tarafından onaylandı. Kayıt sırasında belirlediğiniz şifreyle giriş yapabilirsiniz:\n\n" +
            "{baglanti}\n\nŞifrenizi hatırlamıyorsanız giriş ekranındaki \"Şifremi unuttum\" bağlantısıyla yenisini belirleyebilirsiniz.",
            [("{ad}", "İşletme sahibinin adı"), ("{isletme}", "İşletme adı"), ("{baglanti}", "Panel giriş adresi")],
            new() { ["{ad}"] = "Elif Kaya", ["{isletme}"] = "Örnek Diş Kliniği", ["{baglanti}"] = "https://ornek.openslot/panel/" }),

        [PlatformEmailKind.AlreadyRegistered] = new("Bu e-posta zaten kayıtlı",
            "OpenSlot: bu e-posta ile zaten bir hesabınız var",
            "Merhaba,\n\nBu e-posta adresiyle yeni bir OpenSlot işletmesi oluşturma isteği aldık; ancak adres zaten kayıtlı. Mevcut hesabınızla giriş yapabilirsiniz:\n\n" +
            "{baglanti}\n\nŞifrenizi hatırlamıyorsanız giriş ekranındaki \"Şifremi unuttum\" bağlantısıyla yenisini belirleyebilirsiniz.\n\n" +
            "Bu isteği siz yapmadıysanız bu e-postayı yok sayın; hesabınızda hiçbir değişiklik yapılmadı.",
            [("{baglanti}", "Panel giriş adresi")],
            new() { ["{baglanti}"] = "https://ornek.openslot/panel/" }),

        [PlatformEmailKind.SitePlanRequest] = new("Site paketi talebi (satış e-postasına)",
            "OpenSlot: {isletme} {paket} paket istiyor",
            "{durum} bir işletme web sitesi paketi istedi.\n\nİşletme: {isletme} ({kisa_ad})\nPaket: {paket}\nSahibi: {sahip} <{eposta}>\nTelefon: {telefon}\nAlan adı: {alan_adi}\n\n" +
            "Ödeme alındıktan sonra paketi Platform konsolu → İşletmeler → {isletme} → \"Site paketi\" alanından açın.\n{baglanti}",
            [("{durum}", "\"Yeni kayıt olan\" ya da \"Kayıtlı\""), ("{isletme}", "İşletme adı"), ("{kisa_ad}", "İşletmenin kısa adı"),
             ("{paket}", "İstenen paket"), ("{sahip}", "İşletme sahibinin adı"), ("{eposta}", "İşletme sahibinin e-postası"),
             ("{telefon}", "İşletme sahibinin telefonu"), ("{alan_adi}", "Kayıtta istenen alan adı ve durumu"),
             ("{baglanti}", "Konsolda işletmenin adresi")],
            new() { ["{durum}"] = "Yeni kayıt olan", ["{isletme}"] = "Örnek Diş Kliniği", ["{kisa_ad}"] = "ornek-dis", ["{paket}"] = "Temel",
                    ["{sahip}"] = "Elif Kaya", ["{eposta}"] = "elif@ornek.com", ["{telefon}"] = "0555 123 45 67",
                    ["{alan_adi}"] = "ornekdis.com (henüz alınmamış, satın alınması gerekiyor)", ["{baglanti}"] = "https://ornek.openslot/panel/#/admin/isletme/1" }),
        [PlatformEmailKind.SupportNew] = new("Destek talebi (destek adresine)",
            "OpenSlot destek: {baslik}",
            "{durum}.\n\nİşletme: {isletme} ({kisa_ad})\nKonu: {konu}\nBaşlık: {baslik}\nYazan: {yazan}\n\n{mesaj}\n\n" +
            "Yanıtlamak için Platform konsolu → Destek talepleri:\n{baglanti}",
            [("{durum}", "\"Yeni destek talebi\" ya da \"Destek talebine yeni mesaj\""), ("{isletme}", "İşletme adı"), ("{kisa_ad}", "İşletmenin kısa adı"),
             ("{konu}", "Talebin konusu"), ("{baslik}", "Talebin başlığı"), ("{yazan}", "Mesajı yazan kullanıcı"), ("{mesaj}", "Mesaj"),
             ("{baglanti}", "Konsolda talebin adresi")],
            new() { ["{durum}"] = "Yeni destek talebi", ["{isletme}"] = "Örnek Diş Kliniği", ["{kisa_ad}"] = "ornek-dis", ["{konu}"] = "Web sitesi",
                    ["{baslik}"] = "Galeriye fotoğraf yükleyemiyorum", ["{yazan}"] = "Elif Kaya",
                    ["{mesaj}"] = "Merhaba, galeriye fotoğraf eklerken hata alıyorum.", ["{baglanti}"] = "https://ornek.openslot/panel/#/admin/destek/1" }),
        [PlatformEmailKind.SupportReply] = new("Destek yanıtı (işletmeye)",
            "Destek talebinize yanıt verdik: {baslik}",
            "Merhaba {ad},\n\n\"{baslik}\" başlıklı destek talebinize yanıt verdik:\n\n{mesaj}\n\n" +
            "Yazışmanın tamamını panelinizdeki Destek sayfasında görebilir, oradan yanıt yazabilirsiniz:\n{baglanti}",
            [("{ad}", "Talebi açan kullanıcının adı"), ("{baslik}", "Talebin başlığı"), ("{mesaj}", "Yanıtımız"), ("{baglanti}", "Panelde talebin adresi")],
            new() { ["{ad}"] = "Elif Kaya", ["{baslik}"] = "Galeriye fotoğraf yükleyemiyorum",
                    ["{mesaj}"] = "Merhaba, sorunu giderdik; yeniden dener misiniz?", ["{baglanti}"] = "https://ornek.openslot/panel/#/destek/1" }),
    };

    /// <summary>Bağlantısı olmadan işe yaramayan e-postalar.</summary>
    private static readonly HashSet<PlatformEmailKind> LinkRequired =
        [PlatformEmailKind.SignupVerify, PlatformEmailKind.PasswordReset, PlatformEmailKind.SignupApproved, PlatformEmailKind.AlreadyRegistered];

    public static IReadOnlyList<PlatformEmailKind> Kinds { get; } = Enum.GetValues<PlatformEmailKind>();

    /// <summary>Adından tür (birebir ad; Enum.TryParse sayıları ve "A,B" birleşimlerini de kabul ettiği için kullanılmaz).</summary>
    public static PlatformEmailKind? Find(string? key) => Kinds.Cast<PlatformEmailKind?>().FirstOrDefault(k => k.ToString() == key);

    public static string Label(PlatformEmailKind kind) => Definitions[kind].Label;
    public static (string Subject, string Body) Default(PlatformEmailKind kind) => (Definitions[kind].Subject, Definitions[kind].Body);
    public static IReadOnlyList<(string Key, string Description)> Placeholders(PlatformEmailKind kind) => Definitions[kind].Placeholders;
    public static IReadOnlyDictionary<string, string> Sample(PlatformEmailKind kind) => Definitions[kind].Sample;

    public static string? Validate(PlatformEmailKind kind, string? subject, string? body)
    {
        if (string.IsNullOrWhiteSpace(subject)) return "E-posta konusu boş olamaz.";
        if (subject.Trim().Length > MaxSubjectLength) return $"Konu en fazla {MaxSubjectLength} karakter olabilir.";
        if (subject.Contains('\n') || subject.Contains('\r')) return "Konu tek satır olmalı.";
        if (string.IsNullOrWhiteSpace(body)) return "Mesaj metni boş olamaz.";
        if (body.Trim().Length > MaxBodyLength) return $"Mesaj metni en fazla {MaxBodyLength} karakter olabilir.";
        var known = Definitions[kind].Placeholders.Select(p => p.Key).ToHashSet();
        var unknown = Placeholder().Matches($"{subject} {body}").Select(m => m.Value).Where(v => !known.Contains(v)).Distinct().ToList();
        if (unknown.Count > 0) return $"Bilinmeyen değişken: {string.Join(", ", unknown)}. Kullanılabilenler: {string.Join(" ", known)}";
        if (LinkRequired.Contains(kind) && !body.Contains("{baglanti}"))
            return "Metin {baglanti} değişkenini içermeli; bağlantısız e-posta işe yaramaz.";
        return null;
    }

    /// <summary>Değişkenleri tek geçişte doldurur (değerin içindeki "{ad}" gibi metinler yeniden doldurulmaz).</summary>
    public static string Fill(string template, IReadOnlyDictionary<string, string> values) =>
        Placeholder().Replace(template, m => values.TryGetValue(m.Value, out var v) ? v : m.Value);

    /// <summary>Gönderilecek e-posta: yöneticinin yazdığı metin varsa o, yoksa varsayılan.</summary>
    public static async Task<OutgoingMessage> RenderAsync(OpenSlotDbContext db, PlatformEmailKind kind, string recipient,
        IReadOnlyDictionary<string, string> values, CancellationToken ct)
    {
        var key = kind.ToString();
        var custom = await db.PlatformEmailTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Key == key, ct);
        var (subject, body) = custom is null ? Default(kind) : (custom.Subject, custom.Body);
        return new OutgoingMessage(recipient, Fill(subject, values).Trim(), Fill(body, values).Trim());
    }

    [GeneratedRegex(@"\{[^{}\s]{1,30}\}")] private static partial Regex Placeholder();
}
