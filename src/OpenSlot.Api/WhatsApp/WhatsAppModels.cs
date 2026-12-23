using OpenSlot.Api.Domain;

namespace OpenSlot.Api.WhatsApp;

/// <summary>
/// Platformun tek WhatsApp numarası (Meta Cloud API; tek satır). Erişim anahtarı ve uygulama gizli anahtarı Data
/// Protection ile şifreli durur, API'den geri dönmez.
/// </summary>
public sealed class WhatsAppSettings
{
    /// <summary>Tek satır: her zaman 1.</summary>
    public int Id { get; set; } = 1;
    public string PhoneNumberId { get; set; } = "";
    /// <summary>WhatsApp Business hesabının kimliği (WABA).</summary>
    public string BusinessAccountId { get; set; } = "";
    public string ProtectedToken { get; set; } = "";
    public string ProtectedAppSecret { get; set; } = "";
    /// <summary>Meta'nın bildirim adresini doğrularken göndereceği kod; bağlanırken üretilir.</summary>
    public string VerifyToken { get; set; } = "";
    public string DisplayPhone { get; set; } = "";
    public string VerifiedName { get; set; } = "";
    /// <summary>Meta'daki numara durumu; CONNECTED değilse numara etkinleştirilmelidir.</summary>
    public string PhoneStatus { get; set; } = "";
    /// <summary>Tüm işletmeler için ana düğme.</summary>
    public bool Enabled { get; set; }
    public DateTime? WebhookVerifiedAt { get; set; }
    public DateTime? LastSentAt { get; set; }
    /// <summary>Hesabı ilgilendiren son hata (anahtar, ödeme, şablon…); başarılı gönderimde temizlenir.</summary>
    public string? LastError { get; set; }
}

/// <summary>Şablonun Meta'daki onay durumu.</summary>
public sealed class WhatsAppTemplate
{
    public NotificationKind Kind { get; set; }
    /// <summary>APPROVED, PENDING, REJECTED, PAUSED…</summary>
    public string Status { get; set; } = "";
    /// <summary>Meta'nın verdiği kategori; UTILITY dışı daha pahalıdır.</summary>
    public string Category { get; set; } = "";
    public string? Reason { get; set; }
    public bool Approved => Status == "APPROVED";
}

/// <summary>WhatsApp'tan yazmış kişi: "DUR" kaydı ve son otomatik yanıt. Mesajın metni saklanmaz.</summary>
public sealed class WhatsAppContact
{
    /// <summary>Ülke kodlu, yalnızca rakam (905551112233).</summary>
    public string Phone { get; set; } = "";
    public DateTime? OptedOutAt { get; set; }
    public DateTime? LastReplyAt { get; set; }
}
