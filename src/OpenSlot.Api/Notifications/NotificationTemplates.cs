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
    string? Address);

/// <summary>
/// Bildirim metinleri. Değişkenler BİL-04'teki adlandırmayla ({ad}, {saat}, {hizmet} ...) yazıldı;
/// işletmenin şablonları düzenleyebilmesi (BİL-04) ileride eklendiğinde bu sabit şablonlar varsayılan olur.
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

        [(NotificationKind.BookingCreated, NotificationChannelKind.Sms)] = (null,
            "{isletme}: Sayın {ad}, {tarih} {baslangic} {hizmet} rezervasyonunuz alındı. Kod: {kod}"),
        [(NotificationKind.Reminder, NotificationChannelKind.Sms)] = (null,
            "{isletme}: Hatırlatma - {tarih} {baslangic} {hizmet} rezervasyonunuz var. Kod: {kod}"),
        [(NotificationKind.BookingCancelled, NotificationChannelKind.Sms)] = (null,
            "{isletme}: {tarih} {baslangic} {hizmet} rezervasyonunuz iptal edildi. Kod: {kod}"),
        [(NotificationKind.BookingRescheduled, NotificationChannelKind.Sms)] = (null,
            "{isletme}: {hizmet} rezervasyonunuzun yeni saati {tarih} {baslangic}. Kod: {kod}"),
    };

    public static (string? Subject, string Body) Render(NotificationKind kind, NotificationChannelKind channel, NotificationData d)
    {
        var (subject, body) = Templates[(kind, channel)];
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
        };
        return (subject is null ? null : Fill(subject, values), Fill(body, values));
    }

    private static string Fill(string template, Dictionary<string, string> values)
    {
        foreach (var (key, value) in values) template = template.Replace(key, value);
        return template;
    }
}
