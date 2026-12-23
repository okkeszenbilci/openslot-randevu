using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Api.WhatsApp;

public sealed record WhatsAppTemplateText(NotificationKind Kind, string Name, string Title, string Body);

/// <summary>
/// Meta'ya onaylatılan sabit metinler. Numara bütün işletmelerin ortak numarası olduğundan işletme değiştiremez. Hizmet adı
/// yazılmaz (kliniklerde sağlık bilgisi sayılabilir), kampanya içermez. Metin değişirse <c>Name</c> de değişmelidir:
/// Meta onaylı şablonu adıyla tanır.
/// Değişkenler: {{1}} müşteri, {{2}} işletme, {{3}} tarih, {{4}} saat, {{5}} işletmenin telefonu.
/// </summary>
public static class WhatsAppTemplates
{
    public const string Language = "tr";
    public const string Footer = "Mesaj almak istemiyorsanız DUR yazın.";

    public static readonly WhatsAppTemplateText[] All =
    [
        new(NotificationKind.BookingCreated, "openslot_randevu_onay_v1", "Onay",
            "Merhaba {{1}}, {{2}} randevunuz onaylandı: {{3}}, saat {{4}}. Sorularınız için {{5}} numarasını arayabilirsiniz."),
        new(NotificationKind.Reminder, "openslot_randevu_hatirlatma_v1", "Hatırlatma",
            "Merhaba {{1}}, {{2}} randevunuzu hatırlatırız: {{3}}, saat {{4}}. Değişiklik için {{5}} numarasını arayabilirsiniz."),
        new(NotificationKind.BookingRescheduled, "openslot_randevu_degisiklik_v1", "Saat değişikliği",
            "Merhaba {{1}}, {{2}} randevunuzun yeni zamanı: {{3}}, saat {{4}}. Sorularınız için {{5}} numarasını arayabilirsiniz."),
        new(NotificationKind.BookingCancelled, "openslot_randevu_iptal_v1", "İptal",
            "Merhaba {{1}}, {{2}} için {{3}}, saat {{4}} randevunuz iptal edildi. Sorularınız için {{5}} numarasını arayabilirsiniz.")
    ];

    public static readonly string[] Sample = ["Ayşe", "Örnek Kuaför", "24 Aralık 2026 Perşembe", "14:30", "0212 555 12 34"];

    public static WhatsAppTemplateText? Find(NotificationKind kind) => All.FirstOrDefault(t => t.Kind == kind);

    public static string[] Parameters(string customer, string tenant, DateTime start, string phone) =>
        [Clean(customer), Clean(tenant), NotificationTemplates.FormatDate(start), start.ToString("HH:mm"), Clean(phone)];

    /// <summary>Kayıtta ve panelde görünen dolu metin.</summary>
    public static string Fill(WhatsAppTemplateText t, IReadOnlyList<string> values)
    {
        // Tek geçişte: müşteri adına yazılmış "{{5}}" gibi bir metin yeniden doldurulmaz.
        var body = System.Text.RegularExpressions.Regex.Replace(t.Body, @"\{\{([1-5])\}\}", m => values[m.Groups[1].Value[0] - '1']);
        return $"{body}\n\n{Footer}";
    }

    /// <summary>Meta değişkende satır sonu, sekme ve art arda boşluk kabul etmez; boş değer de reddedilir.</summary>
    private static string Clean(string value)
    {
        var line = string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length == 0 ? "-" : line.Length <= 100 ? line : line[..99].TrimEnd() + "…";
    }
}
