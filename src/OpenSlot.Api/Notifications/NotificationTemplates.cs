using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Notifications;

/// <summary>Bir bildirimde kullanılabilen değerler.</summary>
public record NotificationData(
    string TenantName,
    string CustomerName,
    string ServiceName,
    DateTime Start,
    DateTime End,
    string Code,
    IReadOnlyList<string> Resources,
    string? ContactPhone,
    string? Address,
    /// <summary>DEĞ-01 / REZ-13: değerlendirme ya da bekleme listesi onay bağlantısı (yalnızca o mesajlarda dolu).</summary>
    string? Link = null,
    /// <summary>REZ-13: ayrılan saatin son onay anı (işletmenin yerel saati).</summary>
    DateTime? Deadline = null);

/// <summary>
/// Bildirim metinleri. Buradaki sabit şablonlar varsayılandır; işletme her tür × kanal için kendi metnini
/// yazabilir (BİL-04, NotificationTemplateOverrides tablosu). Değişkenler: {ad}, {saat}, {hizmet} ...
/// Saf fonksiyon: birim testi kolay.
/// </summary>
public static class NotificationTemplates
{
    private static readonly string[] Months =
        ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];
    private static readonly string[] Days = ["Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi"];

    /// <summary>8 Aralık 2026 Salı (sunucunun kültür ayarından bağımsız).</summary>
    public static string FormatDate(DateTime d) => $"{d.Day} {Months[d.Month - 1]} {d.Year} {Days[(int)d.DayOfWeek]}";

    private const string EmailFooter = "\n\nRezervasyonunuzu kodunuz ve telefon numaranızla görüntüleyip iptal edebilirsiniz.{iletisim}\n\n{isletme}";

    private static readonly Dictionary<(NotificationKind, NotificationChannelKind), (string? Subject, string Body)> Templates = new()
    {
        [(NotificationKind.BookingCreated, NotificationChannelKind.Email)] = (
            "Rezervasyonunuz alındı · {isletme}",
            "Merhaba {ad},\n\n{isletme} için rezervasyonunuz alındı.\n\n" +
            "Hizmet: {hizmet}\nTarih: {tarih}\nSaat: {saat}{kaynak}\nRezervasyon kodu: {kod}" + EmailFooter),
        [(NotificationKind.Reminder, NotificationChannelKind.Email)] = (
            "Hatırlatma: {tarih} {baslangic} · {isletme}",
            "Merhaba {ad},\n\nYaklaşan rezervasyonunuzu hatırlatırız.\n\n" +
            "Hizmet: {hizmet}\nTarih: {tarih}\nSaat: {saat}{kaynak}\nRezervasyon kodu: {kod}\n\n" +
            "Gelemeyecekseniz lütfen rezervasyonunuzu iptal edin; yeriniz başkasına verilebilsin." + EmailFooter),
        [(NotificationKind.BookingCancelled, NotificationChannelKind.Email)] = (
            "Rezervasyonunuz iptal edildi · {isletme}",
            "Merhaba {ad},\n\n{tarih} {saat} tarihli {hizmet} rezervasyonunuz iptal edildi (kod: {kod}).\n\n" +
            "Yeni bir rezervasyon için web sitemizi ziyaret edebilirsiniz.{iletisim}\n\n{isletme}"),
        [(NotificationKind.BookingRescheduled, NotificationChannelKind.Email)] = (
            "Rezervasyon saatiniz değişti · {isletme}",
            "Merhaba {ad},\n\n{isletme} rezervasyonunuzun saati değiştirildi. Güncel bilgiler:\n\n" +
            "Hizmet: {hizmet}\nTarih: {tarih}\nSaat: {saat}{kaynak}\nRezervasyon kodu: {kod} (değişmedi)" + EmailFooter),

        [(NotificationKind.BookingPending, NotificationChannelKind.Email)] = (
            "Talebiniz alındı, onay bekleniyor · {isletme}",
            "Merhaba {ad},\n\n{isletme} için rezervasyon talebiniz alındı. İşletme onayladığında size ayrıca bilgi verilecek; " +
            "o zamana kadar saatiniz sizin için ayrılmıştır.\n\n" +
            "Hizmet: {hizmet}\nTarih: {tarih}\nSaat: {saat}{kaynak}\nRezervasyon kodu: {kod}" + EmailFooter),

        [(NotificationKind.WaitlistSlotOpened, NotificationChannelKind.Email)] = (
            "{tarih} için yer açıldı · {isletme}",
            "Merhaba {ad},\n\nBekleme listesine yazıldığınız {tarih} günü için {hizmet} randevusunda yer açıldı " +
            "(ilk boş saat: {baslangic}).\n\nYer sizin için ayrılmadı: ilk rezervasyon yapan alır. " +
            "Web sitemizden hemen rezervasyon yapabilirsiniz.{iletisim}\n\n{isletme}"),

        [(NotificationKind.WaitlistHoldOffered, NotificationChannelKind.Email)] = (
            "{tarih} {baslangic} sizin için ayrıldı · {isletme}",
            "Merhaba {ad},\n\nBekleme listesine yazıldığınız {tarih} günü için {hizmet} randevusunda yer açıldı ve " +
            "{saat} saati sıradaki kişi olarak sizin için ayrıldı.\n\nRandevuyu almak için {son} saatine kadar bu bağlantıdan " +
            "onaylayın:\n\n{baglanti}\n\nBu süre içinde onaylanmazsa yer bekleme listesindeki bir sonraki kişiye verilir.{iletisim}\n\n{isletme}"),

        [(NotificationKind.ReviewRequest, NotificationChannelKind.Email)] = (
            "Ziyaretiniz nasıldı? · {isletme}",
            "Merhaba {ad},\n\n{tarih} tarihli {hizmet} randevunuz için teşekkür ederiz. Deneyiminizi 1–5 yıldızla " +
            "değerlendirmeniz bir dakikanızı alır ve bize çok yardımcı olur:\n\n{baglanti}\n\n{isletme}"),

        [(NotificationKind.BookingCreated, NotificationChannelKind.Sms)] = (null,
            "{isletme}: Sayın {ad}, {tarih} {baslangic} {hizmet} rezervasyonunuz alındı. Kod: {kod}"),
        [(NotificationKind.Reminder, NotificationChannelKind.Sms)] = (null,
            "{isletme}: Hatırlatma - {tarih} {baslangic} {hizmet} rezervasyonunuz var. Kod: {kod}"),
        [(NotificationKind.BookingCancelled, NotificationChannelKind.Sms)] = (null,
            "{isletme}: {tarih} {baslangic} {hizmet} rezervasyonunuz iptal edildi. Kod: {kod}"),
        [(NotificationKind.BookingPending, NotificationChannelKind.Sms)] = (null,
            "{isletme}: Sayın {ad}, {tarih} {baslangic} {hizmet} talebiniz alındı, onay bekleniyor. Kod: {kod}"),
        [(NotificationKind.WaitlistSlotOpened, NotificationChannelKind.Sms)] = (null,
            "{isletme}: {tarih} {hizmet} için yer açıldı (ilk boş saat {baslangic}). İlk rezervasyon yapan alır."),
        [(NotificationKind.WaitlistHoldOffered, NotificationChannelKind.Sms)] = (null,
            "{isletme}: {tarih} {baslangic} {hizmet} sizin için {son} saatine kadar ayrıldı. Onaylamak için: {baglanti}"),
        [(NotificationKind.ReviewRequest, NotificationChannelKind.Sms)] = (null,
            "{isletme}: Ziyaretiniz için teşekkürler {ad}. Bizi değerlendirir misiniz? {baglanti}"),
        [(NotificationKind.BookingRescheduled, NotificationChannelKind.Sms)] = (null,
            "{isletme}: {hizmet} rezervasyonunuzun yeni saati {tarih} {baslangic}. Kod: {kod}"),
    };

    /// <summary>BİL-04: şablonda kullanılabilecek değişkenler ve açıklamaları (panelde gösterilir).</summary>
    public static readonly IReadOnlyList<(string Key, string Description)> Placeholders =
    [
        ("{ad}", "Müşterinin adı"),
        ("{isletme}", "İşletme adı"),
        ("{hizmet}", "Hizmet adı"),
        ("{tarih}", "Tarih (8 Aralık 2026 Salı)"),
        ("{baslangic}", "Başlangıç saati (14:30)"),
        ("{saat}", "Saat aralığı (14:30 – 15:00)"),
        ("{kod}", "Rezervasyon kodu"),
        ("{kaynak}", "Yer / görevli satırı (varsa)"),
        ("{iletisim}", "İşletmenin iletişim satırı (varsa)"),
        ("{baglanti}", "Değerlendirme ya da bekleme listesi onay bağlantısı (yalnızca o mesajlarda)"),
        ("{son}", "Ayrılan saatin son onay saati (yalnızca bekleme listesinde yer ayırma mesajında)"),
    ];

    public const int MaxSubjectLength = 200;
    public const int MaxEmailBodyLength = 4000;
    /// <summary>SMS: 3 parçalı (Türkçe karakterle ~200, değişkenler dolunca uzar) üst sınırı.</summary>
    public const int MaxSmsBodyLength = 480;

    public static (string? Subject, string Body) Default(NotificationKind kind, NotificationChannelKind channel) =>
        Templates[(kind, BaseChannel(channel))];

    /// <summary>WhatsApp'ın ayrı varsayılan metni yok: kısa SMS metni kullanılır (işletme kendi şablonunu yazabilir).</summary>
    private static NotificationChannelKind BaseChannel(NotificationChannelKind c) =>
        c == NotificationChannelKind.WhatsApp ? NotificationChannelKind.Sms : c;

    private static readonly System.Text.RegularExpressions.Regex PlaceholderPattern = new(@"\{[^{}\s]{1,30}\}");

    /// <summary>BİL-04: işletmenin yazdığı şablonu doğrular. Bilinmeyen değişken (yazım hatası) reddedilir.</summary>
    public static string? Validate(NotificationChannelKind channel, string? subject, string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "Mesaj metni boş olamaz.";
        var max = channel == NotificationChannelKind.Email ? MaxEmailBodyLength : MaxSmsBodyLength;
        if (body.Trim().Length > max) return $"Mesaj metni en fazla {max} karakter olabilir.";
        if (channel == NotificationChannelKind.Email)
        {
            if (string.IsNullOrWhiteSpace(subject)) return "E-posta konusu boş olamaz.";
            if (subject.Trim().Length > MaxSubjectLength) return $"Konu en fazla {MaxSubjectLength} karakter olabilir.";
            if (subject.Contains('\n') || subject.Contains('\r')) return "Konu tek satır olmalı.";
        }
        var known = Placeholders.Select(p => p.Key).ToHashSet();
        var unknown = PlaceholderPattern.Matches($"{subject} {body}").Select(m => m.Value).Where(v => !known.Contains(v)).Distinct().ToList();
        return unknown.Count > 0 ? $"Bilinmeyen değişken: {string.Join(", ", unknown)}. Kullanılabilenler: {string.Join(" ", known)}" : null;
    }

    /// <param name="custom">BİL-04: işletmenin bu tür × kanal için yazdığı şablon; yoksa varsayılan kullanılır.</param>
    public static (string? Subject, string Body) Render(NotificationKind kind, NotificationChannelKind channel, NotificationData d,
        (string? Subject, string Body)? custom = null)
    {
        var (subject, body) = custom ?? Templates[(kind, BaseChannel(channel))];
        if (channel != NotificationChannelKind.Email) subject = null;
        var contact = string.Join(" · ", new[] { d.ContactPhone, d.Address }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var values = new Dictionary<string, string>
        {
            ["{ad}"] = d.CustomerName,
            ["{isletme}"] = d.TenantName,
            ["{hizmet}"] = d.ServiceName,
            ["{tarih}"] = FormatDate(d.Start),
            ["{baslangic}"] = d.Start.ToString("HH:mm"),
            ["{saat}"] = $"{d.Start:HH:mm} – {d.End:HH:mm}",
            ["{kod}"] = d.Code,
            ["{kaynak}"] = d.Resources.Count > 0 ? $"\nYer / görevli: {string.Join(", ", d.Resources)}" : "",
            ["{iletisim}"] = contact.Length > 0 ? $"\nİletişim: {contact}" : "",
            ["{baglanti}"] = d.Link ?? "",
            ["{son}"] = d.Deadline is { } dl ? (dl.Date == d.Start.Date ? dl.ToString("HH:mm") : $"{FormatDate(dl)} {dl:HH:mm}") : "",
        };
        // Konu başlığa yazılır: değerlerden (ör. müşteri adı) satır sonu gelse bile tek satıra indirilir.
        var filledSubject = subject is null ? null : string.Join(' ', Fill(subject, values).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        return (filledSubject, Fill(body, values));
    }

    private static string Fill(string template, Dictionary<string, string> values)
    {
        foreach (var (key, value) in values) template = template.Replace(key, value);
        return template;
    }
}
