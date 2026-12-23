namespace OpenSlot.Api.Domain;

/// <summary>Platformu kullanan işletme (hastane, halı saha, spor salonu...). Her şey bir Tenant'a bağlıdır.</summary>
public class Tenant
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>URL'de kullanılan kısa ad: /api/t/{slug}/...</summary>
    public string Slug { get; set; } = "";

    // İŞL-03: işletme ayarları. Saat dilimi "şu an"ın hesaplanmasında kullanılır (K9, K10, REZ-08);
    // rezervasyon saatleri bu dilimde, saat dilimi bilgisi olmadan saklanır.
    public string TimeZone { get; set; } = DefaultTimeZone;
    public string Currency { get; set; } = "TRY";
    public string? LogoUrl { get; set; }
    public string PrimaryColor { get; set; } = "#2563EB";
    /// <summary>İşletme sitesinin paketi. Kendi alan adı yalnızca Profesyonel pakette eklenebilir.</summary>
    public SitePlan SitePlan { get; set; } = SitePlan.Basic;
    /// <summary>Randevu sisteminin paketi; kuralları Plans/PlanRules. Denemenin bitişi <see cref="PlanUntil"/>'den hesaplanır.</summary>
    public TenantPlan Plan { get; set; }
    /// <summary>Denemenin ya da eski koşulların son günü (dahil); diğer paketlerde null.</summary>
    public DateOnly? PlanUntil { get; set; }
    /// <summary>Bu paket dönemi için gönderilmiş bilgi e-postaları; paket değişince sıfırlanır.</summary>
    public PlanNotices PlanNoticesSent { get; set; }
    /// <summary>"Aylık randevu sayısı aşıldı" e-postasının en son gönderildiği ay (ayın ilk günü).</summary>
    public DateOnly? FreeLimitNoticeMonth { get; set; }
    /// <summary>İşletmenin istediği paket (kayıtta ya da panelin Paket sayfasında seçilir); null = talep yok.
    /// Platform yöneticisi paketi değiştirdiğinde talep kapanır.</summary>
    public PlanRequest? RequestedSitePlan { get; set; }
    public DateTime? SitePlanRequestedAt { get; set; }
    /// <summary>Kayıtta (site isteyenin) yazdığı alan adı ve o anki durumu; satış ekibi alan adını bağlarken başvuru.</summary>
    public string? RequestedDomain { get; set; }
    public DomainRegistration? RequestedDomainStatus { get; set; }
    /// <summary>Site paketinin ödendiği son gün (ödeme kayıtlarından, <see cref="SitePayment"/>); null = kayıt yok.
    /// Süre geçince site kendiliğinden kapanmaz: yönetici konsolda gecikeni görür ve karar verir.</summary>
    public DateOnly? SitePaidUntil { get; set; }
    /// <summary>Kayıtta kabul edilen kullanım koşulları ve gizlilik politikasının sürümü ve zamanı (Legal/LegalPages).</summary>
    public string? TermsVersion { get; set; }
    public DateTime? TermsAcceptedAt { get; set; }
    /// <summary>Widget tasarımı (Templates/WidgetThemes): yazı tipi, köşeler, başlık süslemesi. Renk ayrıca seçilir.</summary>
    public string Theme { get; set; } = "modern";
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Address { get; set; }

    public const string DefaultTimeZone = "Europe/Istanbul";

    // KVK-01: widget'ta gösterilen aydınlatma metni. Null ise widget kendi varsayılan metnini kullanır.
    // Metin her değiştiğinde sürüm artar; rıza kaydı hangi sürümün onaylandığını saklar (KVK-02).
    public string? PrivacyNotice { get; set; }
    public int PrivacyNoticeVersion { get; set; } = 1;
    /// <summary>İşletme, izin veren müşterilerine OpenSlot numarasından WhatsApp bildirimi gönderiyor (Pro).</summary>
    public bool WhatsAppEnabled { get; set; }

    // WİD-02: müşteri widget'ta belirli bir kaynak (doktor, eğitmen) seçebilsin mi?
    public bool AllowResourceChoice { get; set; } = true;

    // BİL-01/02: müşteriye bildirim gönderilsin mi; hatırlatma başlangıçtan kaç saat önce (0 = hatırlatma yok).
    public bool NotificationsEnabled { get; set; } = true;
    public int ReminderHours { get; set; } = 24;
    /// <summary>DEĞ-01: randevudan sonra müşteriye değerlendirme bağlantısı gönderilsin mi?</summary>
    public bool ReviewRequestsEnabled { get; set; } = true;

    // REZ-10: kötüye kullanıma karşı aynı telefonun bir günde (widget'tan) yapabileceği rezervasyon sayısı. 0 = sınırsız.
    public int MaxBookingsPerPhonePerDay { get; set; }

    // KVK-04: son rezervasyonundan bu kadar ay geçen müşteri otomatik anonimleştirilir. 0 = kapalı (elle).
    public int DataRetentionMonths { get; set; }

    // İŞL-04: platform yöneticisi işletmeyi askıya alabilir; askıdaki işletme yeni rezervasyon kabul etmez.
    public DateTime? SuspendedAt { get; set; }
    public string? SuspensionReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<ResourceType> ResourceTypes { get; set; } = new();
    public List<Resource> Resources { get; set; } = new();
    public List<Service> Services { get; set; } = new();
}

/// <summary>Kaynak türü: "Doktor", "Muayene Odası", "Saha", "Krampon", "Salon"...</summary>
public class ResourceType
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public string Name { get; set; } = "";

    public Tenant? Tenant { get; set; }
    public List<Resource> Resources { get; set; } = new();
}

/// <summary>Rezerve edilebilen somut kaynak: "Dr. Ayşe Yılmaz", "Oda 3", "Saha A".</summary>
public class Resource
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int ResourceTypeId { get; set; }
    public string Name { get; set; } = "";

    // KAY-05: panelde ve widget'ta gösterilen açıklama ve fotoğraf; küçük SortOrder önce listelenir.
    public string? Description { get; set; }
    /// <summary>KAY-05: fotoğraf adresi (yalnızca https; dosya sunucuya yüklenmez, işletmenin sitesindeki görsel).</summary>
    public string? PhotoUrl { get; set; }
    public int SortOrder { get; set; }

    /// <summary>Aynı anda kaç birim kullanılabilir. Doktor = 1, yoga salonu = 20, krampon = 10.</summary>
    public int Capacity { get; set; } = 1;

    /// <summary>Her rezervasyondan sonra bırakılacak boşluk (temizlik, hazırlık) dakika olarak.</summary>
    public int BufferMinutes { get; set; }

    public bool IsActive { get; set; } = true;

    public Tenant? Tenant { get; set; }
    public ResourceType? ResourceType { get; set; }
    public List<WorkingHour> WorkingHours { get; set; } = new();

    /// <summary>TAK-01: abone olunabilen iCal akışının gizli anahtarı (/ical/{anahtar}.ics). Boşsa akış kapalı.</summary>
    public string? CalendarToken { get; set; }

    /// <summary>
    /// TAK-02: kişinin Google / Outlook / Apple takviminin gizli iCal adresi. Düzenli aralıklarla okunur; oradaki
    /// etkinlikler bu kaynak için kapalı dönem sayılır (dış takvimde dolu olan saat OpenSlot'ta da dolu görünür).
    /// </summary>
    public string? ExternalCalendarUrl { get; set; }
    /// <summary>Son başarılı eşitleme anı (UTC).</summary>
    public DateTime? ExternalCalendarSyncedAt { get; set; }
    /// <summary>Son eşitleme hatası (başarılı eşitlemede temizlenir).</summary>
    public string? ExternalCalendarError { get; set; }
}

/// <summary>Kaynağın haftalık çalışma saatleri. Aynı gün için birden fazla aralık olabilir (öğle arası).</summary>
public class WorkingHour
{
    public int Id { get; set; }
    public int ResourceId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public Resource? Resource { get; set; }
}

/// <summary>Müşterinin aldığı hizmet: "Muayene (20 dk)", "Maç (60 dk)", "Yoga Dersi".</summary>
public class Service
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    public int DurationMinutes { get; set; }

    // HİZ-04: bilgi amaçlı fiyat (işletmenin para biriminde) ve açıklama. Ödeme alınmaz.
    public decimal? Price { get; set; }
    public string? Description { get; set; }

    /// <summary>Müşteriye hangi aralıklarla başlangıç saati önerileceği (ör. 15 dk'da bir).</summary>
    public int SlotStepMinutes { get; set; } = 15;

    /// <summary>K9: Başlangıca en az bu kadar dakika kala rezervasyon yapılabilir (0 = sınır yok).</summary>
    public int MinNoticeMinutes { get; set; }

    /// <summary>K9: En fazla kaç gün sonrasına rezervasyon yapılabilir (null = sınır yok).</summary>
    public int? MaxAdvanceDays { get; set; }

    /// <summary>K10: Müşteri, başlangıca en az bu kadar dakika kala iptal edebilir (0 = her zaman). İşletme her zaman iptal edebilir.</summary>
    public int CancelNoticeMinutes { get; set; }

    /// <summary>HİZ-07: müşteri (widget) rezervasyonu "Onay bekliyor" olarak oluşur; işletme onaylayınca kesinleşir.</summary>
    public bool RequiresApproval { get; set; }

    public bool IsActive { get; set; } = true;

    public Tenant? Tenant { get; set; }
    public List<ServiceRequirement> Requirements { get; set; } = new();
}

/// <summary>
/// Hizmetin ihtiyaç duyduğu kaynaklar. Motorun kalbi burası:
/// "Muayene" = 1 Doktor + 1 Oda, "Maç" = 1 Saha, "Yoga" = Salon'dan 1 kişilik yer.
/// </summary>
public class ServiceRequirement
{
    public int Id { get; set; }
    public int ServiceId { get; set; }
    public int ResourceTypeId { get; set; }

    /// <summary>Kaynaktan kaç birim kullanılacak (krampon: 10 çift, yoga: 1 kişi).</summary>
    public int Quantity { get; set; } = 1;

    public Service? Service { get; set; }
    public ResourceType? ResourceType { get; set; }
}

/// <summary>
/// Kapalı dönem (K11): çalışma saatine rağmen kaynağın kullanılamadığı aralık (izin, bakım, resmi tatil).
/// ResourceId null ise işletmenin TÜM kaynakları için geçerlidir.
/// </summary>
public class TimeOff
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int? ResourceId { get; set; }

    /// <summary>İşletmenin yerel saatiyle; bitiş anı dahil değildir.</summary>
    public DateTime Start { get; set; }
    public DateTime End { get; set; }

    public string? Reason { get; set; }

    /// <summary>TAK-02: dış takvimden eşitlenen meşgul aralık. Eşitleme bunları siler ve yeniden yazar; elle düzenlenmez.</summary>
    public bool IsExternal { get; set; }

    public Resource? Resource { get; set; }
}

/// <summary>Kayıtta istenen alan adının durumu: alınmış, boşta (satın alınmamış) ya da otomatik kontrol edilemedi.</summary>
public enum DomainRegistration { Registered, Available, Unknown }

public enum UserRole
{
    /// <summary>OpenSlot kurulumunu işleten kişi. Hiçbir işletmeye bağlı değildir (TenantId = null).</summary>
    PlatformAdmin = 1,
    /// <summary>İşletme sahibi: işletmedeki her şeyi yönetir.</summary>
    Owner = 2,
    /// <summary>Personel (doktor, eğitmen, resepsiyon): takvimi görür, rezervasyon iptal eder.</summary>
    Staff = 3
}

/// <summary>Yönetim paneli kullanıcısı (YET-01..06). Müşteriler kullanıcı değildir; giriş yapmadan rezervasyon yapar.</summary>
public class User
{
    public int Id { get; set; }
    /// <summary>null yalnızca Platform Yöneticisi için.</summary>
    public int? TenantId { get; set; }

    /// <summary>Küçük harfe çevrilmiş, tüm sistemde benzersiz.</summary>
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Platformun kullanıcıya ulaşacağı telefon (kayıtta sahipten alınır). Sitede ve müşteri e-postalarında görünmez.</summary>
    public string? Phone { get; set; }
    /// <summary>ASP.NET Core PasswordHasher (PBKDF2) çıktısı. Şifrenin kendisi hiçbir yerde saklanmaz.</summary>
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>YET-06: art arda başarısız giriş sayısı ve kilit bitiş zamanı (UTC).</summary>
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntil { get; set; }

    public DateTime? LastLoginAt { get; set; }
    /// <summary>Panel tanıtım turunu bitirdiği ya da atladığı an. null ise ilk girişte tur gösterilir.</summary>
    public DateTime? OnboardedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum BookingStatus
{
    Confirmed = 1,
    Cancelled = 2,
    Completed = 3,
    NoShow = 4,
    /// <summary>HİZ-07: onay gerektiren hizmette widget'tan gelen talep. Kapasiteyi tutar; işletme onaylar veya reddeder.</summary>
    Pending = 5
}

public class Booking
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int ServiceId { get; set; }

    /// <summary>İşletmenin yerel saatiyle başlangıç/bitiş.</summary>
    public DateTime Start { get; set; }
    public DateTime End { get; set; }

    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    /// <summary>İsteğe bağlı; verilirse onay, iptal ve hatırlatma e-postası gönderilir (BİL-01/02).</summary>
    public string? CustomerEmail { get; set; }
    public string? Note { get; set; }
    /// <summary>Müşterinin WhatsApp bildirimi izni (UTC); boşsa bu randevu için WhatsApp mesajı gitmez.</summary>
    public DateTime? WhatsAppConsentAt { get; set; }

    /// <summary>MÜŞ-01: telefon numarasıyla eşleştirilen müşteri kartı.</summary>
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    /// <summary>REZ-09: müşteriye verilen kod. Kod + telefon ile rezervasyonunu görür ve iptal eder.</summary>
    public string Code { get; set; } = "";

    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>HİZ-07: reddedilen talebin gerekçesi (yalnızca panelde görünür).</summary>
    public string? CancelReason { get; set; }

    /// <summary>REZ-12: tekrarlayan randevu serisi (ör. 8 hafta boyunca her Salı). Aynı seriden açılanlar aynı değeri taşır.</summary>
    public Guid? SeriesId { get; set; }

    /// <summary>PKT-01: bu rezervasyonun hakkını düştüğü seans paketi. İptal edilirse hak geri gelir (sayım iptalleri saymaz).</summary>
    /// <summary>RAP-05: rezervasyon anındaki hizmet fiyatı (sonradan fiyat değişse de ciro raporu değişmez). Fiyatsız hizmette null.</summary>
    public decimal? Price { get; set; }
    public int? PackageId { get; set; }
    public CustomerPackage? Package { get; set; }

    /// <summary>DEĞ-01: değerlendirme bağlantısındaki gizli anahtar; değerlendirme isteği kuyruğa alınırken üretilir.</summary>
    public string? ReviewToken { get; set; }
    public Review? Review { get; set; }

    public Service? Service { get; set; }
    public List<BookingResource> Resources { get; set; } = new();
}

/// <summary>Rezervasyonun hangi kaynakları, kaç birim kullandığı.</summary>
public class BookingResource
{
    public int BookingId { get; set; }
    public int ResourceId { get; set; }
    public int Quantity { get; set; } = 1;

    public Booking? Booking { get; set; }
    public Resource? Resource { get; set; }
}

/// <summary>
/// KVK-02: açık rıza kaydı. Hangi metin sürümünün, ne zaman (UTC), hangi IP adresinden onaylandığı.
/// Rezervasyon silinirse kayıt da silinir.
/// </summary>
public class Consent
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int BookingId { get; set; }
    public int TextVersion { get; set; }
    public DateTime GivenAt { get; set; } = DateTime.UtcNow;
    public string? IpAddress { get; set; }

    public Booking? Booking { get; set; }
}

/// <summary>
/// MÜŞ-01: müşteri kartı. Müşteriler hesap açmaz; rezervasyonlar telefon numarasıyla (biçimden bağımsız)
/// aynı karta bağlanır. Sayılar (gelmeme, iptal) rezervasyonlardan hesaplanır, ayrıca saklanmaz.
/// </summary>
/// <summary>
/// PKT-01: müşteriye satılan seans paketi (ör. 10 seans fizik tedavi). Her rezervasyon bir hak düşer; kalan hak
/// = Sessions − iptal edilmemiş bağlı rezervasyon sayısı. ServiceId boşsa her hizmette kullanılır.
/// </summary>
public class CustomerPackage
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? ServiceId { get; set; }
    public Service? Service { get; set; }
    public string Name { get; set; } = "";
    public int Sessions { get; set; }
    /// <summary>Bu tarihten (dahil) sonraki randevulara uygulanmaz.</summary>
    public DateOnly? ExpiresOn { get; set; }
    /// <summary>RAP-05: paketin satış fiyatı; ciroya satıldığı gün yazılır (paketten kullanılan seanslar ciroya ayrıca girmez).</summary>
    public decimal? Price { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Booking> Bookings { get; set; } = new();
}

/// <summary>DEĞ-01: randevu sonrası müşteri değerlendirmesi (1–5 yıldız + isteğe bağlı yorum). Rezervasyon başına bir tane.</summary>
public class Review
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int BookingId { get; set; }
    public Booking? Booking { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Customer
{
    public int Id { get; set; }
    public int TenantId { get; set; }

    /// <summary>Eşleştirme anahtarı: telefonun son 10 rakamı (bkz. BookingEngine.PhoneKey). İşletme içinde benzersiz.</summary>
    public string PhoneKey { get; set; } = "";
    /// <summary>Son girildiği biçimiyle telefon.</summary>
    public string Phone { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Email { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>KVK-03: kişisel verileri anonimleştirildiyse zamanı (UTC). İstatistik korunur.</summary>
    public DateTime? AnonymizedAt { get; set; }

    /// <summary>MÜŞ-03: personel içi not (müşteri görmez).</summary>
    public string? Note { get; set; }
    /// <summary>MÜŞ-04: engellendiyse zamanı (UTC). Engelli müşteri widget'tan rezervasyon yapamaz; panelden yapılabilir.</summary>
    public DateTime? BlockedAt { get; set; }
    public string? BlockReason { get; set; }

    public List<Booking> Bookings { get; set; } = new();
    public List<CustomerPackage> Packages { get; set; } = new();
}

/// <summary>
/// ÇAL-05: belirli bir tarih için özel çalışma aralığı (ör. arife yarım gün, hafta sonu ek mesai).
/// ResourceId null: işletme geneli, kaynakların normal saatlerini daraltır. Dolu: o kaynağın o günkü saatlerinin yerine geçer.
/// Aynı (kaynak, tarih) için birden çok satır = birden çok aralık (öğle arası).
/// </summary>
public class SpecialHour
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int? ResourceId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string? Note { get; set; }

    public Resource? Resource { get; set; }
}

/// <summary>Platform e-postasının (kayıt doğrulama, şifre sıfırlama ...) yönetici tarafından yazılmış metni.</summary>
public class PlatformEmailTemplate
{
    /// <summary>PlatformEmailKind adı.</summary>
    public string Key { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// BİL-04: işletmenin bir bildirim türü × kanal için yazdığı metin. Kayıt yoksa varsayılan şablon kullanılır.
/// </summary>
public class NotificationTemplateOverride
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public NotificationKind Kind { get; set; }
    public NotificationChannelKind Channel { get; set; }
    public string? Subject { get; set; }
    public string Body { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Masaüstü bildirimleri: müşterinin kendi işlemi (widget/site rezervasyonu, onay talebi, kendi iptali, kendi saat
/// değişikliği). Panel bunları yoklayıp bildirim gösterir. Kişisel veri tutulmaz: ad, hizmet ve saat okunurken
/// rezervasyondan gelir. 7 gün sonra silinir.
/// </summary>
public class PanelEvent
{
    public long Id { get; set; }
    public int TenantId { get; set; }
    public int BookingId { get; set; }
    public PanelEventKind Kind { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Web Push görevinin olayı işlediği an; null ise henüz gönderilmedi.</summary>
    public DateTime? PushedAt { get; set; }
}

/// <summary>
/// Bir bilgisayarın (tarayıcının) Web Push aboneliği. Uç nokta tarayıcı üreticisinin push servisindedir; içerik
/// P256dh + Auth ile şifrelenir. Şifre değişince (PasswordStamp uyuşmaz) ya da servis "yok" deyince silinir.
/// </summary>
public class PushSubscription
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int TenantId { get; set; }
    public string Endpoint { get; set; } = "";
    /// <summary>Uç noktanın SHA-256 özeti (hex); benzersiz.</summary>
    public string EndpointHash { get; set; } = "";
    public string P256dh { get; set; } = "";
    public string Auth { get; set; } = "";
    /// <summary>Kayıt anındaki parola özeti (<c>TokenService.PasswordStamp</c>).</summary>
    public string PasswordStamp { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastSuccessAt { get; set; }
}

/// <summary>Platform genelinde sunucunun kendi ürettiği gizli değerler (ör. "vapid": Web Push anahtar çifti).</summary>
public class PlatformSecret
{
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
}

public enum PanelEventKind
{
    BookingCreated = 1,
    BookingPending = 2,
    BookingCancelled = 3,
    BookingRescheduled = 4
}

public enum NotificationKind
{
    BookingCreated = 1,
    BookingCancelled = 2,
    Reminder = 3,
    /// <summary>REZ-07: saat değişikliği. Bir rezervasyonda birden çok kez olabilir.</summary>
    BookingRescheduled = 4,
    /// <summary>HİZ-07: talep alındı, işletmenin onayı bekleniyor. Onaylanınca BookingCreated gider; reddedilince BookingCancelled.</summary>
    BookingPending = 5,
    /// <summary>REZ-11: bekleme listesindeki müşteriye "yer açıldı" (rezervasyona değil bekleme kaydına bağlı).</summary>
    WaitlistSlotOpened = 6,
    /// <summary>DEĞ-01: randevudan sonra "bizi değerlendirin" bağlantısı.</summary>
    ReviewRequest = 7,
    /// <summary>REZ-13: bekleme listesinde sıradaki kişiye süreli olarak ayrılan saat ve onay bağlantısı.</summary>
    WaitlistHoldOffered = 8
}

public enum WaitlistStatus
{
    /// <summary>Yer açılmasını bekliyor.</summary>
    Waiting = 1,
    /// <summary>Yer açıldı mesajı gönderildi (bir kez; ilk rezervasyon yapan alır).</summary>
    Notified = 2,
    /// <summary>Müşteri o gün için rezervasyon yaptı.</summary>
    Booked = 3,
    /// <summary>REZ-13: sıradaki kişi olarak bir saat süreli olarak onun için ayrıldı; onay bağlantısı gönderildi.</summary>
    Offered = 4,
    /// <summary>REZ-13: ayrılan saat süresi içinde onaylanmadı; yer sıradakine geçti.</summary>
    Expired = 5
}

/// <summary>
/// REZ-11: dolu bir gün için bekleme listesi. Bir iptal / ret / saat değişikliği o günde yer açarsa bekleyenlerin
/// hepsine bir kez "yer açıldı" mesajı gider; ilk rezervasyon yapan alır (yer tutulmaz). Widget'tan KVKK onayıyla alınır.
/// </summary>
public class WaitlistEntry
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int ServiceId { get; set; }
    public DateOnly Date { get; set; }
    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    /// <summary>Telefonun yalnızca rakamlı son 10 hanesi (aynı kişi aynı güne iki kez yazılmasın).</summary>
    public string PhoneKey { get; set; } = "";
    public string? CustomerEmail { get; set; }
    /// <summary>KVK-01: onaylanan aydınlatma metni sürümü ve IP.</summary>
    public int ConsentVersion { get; set; }
    public string? IpAddress { get; set; }
    public WaitlistStatus Status { get; set; } = WaitlistStatus.Waiting;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? NotifiedAt { get; set; }

    // REZ-13: süreli yer ayırma. Ayrılan saat (işletmenin yerel saati), son onay anı (UTC), tutulan kaynaklar
    // ("kaynakId:miktar,..." biçiminde) ve müşteriye giden onay bağlantısının anahtarı.
    public DateTime? HoldStart { get; set; }
    public DateTime? HoldEnd { get; set; }
    public DateTime? HoldUntil { get; set; }
    public string? HoldResources { get; set; }
    public string? HoldToken { get; set; }

    public Service? Service { get; set; }
}

public enum NotificationChannelKind
{
    Email = 1,
    Sms = 2,
    /// <summary>Platformun ortak WhatsApp numarası; metinler Meta onaylı sabit şablonlardır (<see cref="WhatsApp.WhatsAppTemplates"/>).</summary>
    WhatsApp = 3
}

public enum NotificationStatus
{
    /// <summary>Gönderilmeyi (veya yeniden denenmeyi) bekliyor.</summary>
    Pending = 1,
    Sent = 2,
    /// <summary>Tüm denemeler başarısız oldu (BİL-05).</summary>
    Failed = 3
}

/// <summary>
/// BİL-05: gönderilecek ve gönderilmiş bildirimler (giden kutusu + log). Rezervasyonla aynı işlemde
/// eklenir; arka plan görevi gönderir, başarısız olursa artan aralıklarla yeniden dener.
/// Aynı rezervasyon için aynı tür ve kanalda tek kayıt olur (hatırlatma iki kez gitmez).
/// </summary>
public class NotificationLog
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    /// <summary>Rezervasyon bildirimi; bekleme listesi mesajında boştur (<see cref="WaitlistEntryId"/> dolu).</summary>
    public int? BookingId { get; set; }
    public int? WaitlistEntryId { get; set; }
    public NotificationKind Kind { get; set; }
    public NotificationChannelKind Channel { get; set; }

    public string Recipient { get; set; } = "";
    public string? Subject { get; set; }
    public string Body { get; set; } = "";

    public NotificationStatus Status { get; set; } = NotificationStatus.Pending;
    public int Attempts { get; set; }
    /// <summary>UTC; bekleyen kayıt bu zamandan sonra gönderilir.</summary>
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SentAt { get; set; }
    /// <summary>WhatsApp şablonunun değişkenleri (JSON dizisi).</summary>
    public string? TemplateValues { get; set; }
    /// <summary>Meta'nın mesaj kimliği: "iletilemedi" bildirimi bununla eşleşir.</summary>
    public string? ExternalId { get; set; }

    public Booking? Booking { get; set; }
    public WaitlistEntry? WaitlistEntry { get; set; }
}

/// <summary>
/// ENT-01: işletmenin kendi yazılımı (HBYS, CRM, ERP…) için API anahtarı. Anahtarın kendisi saklanmaz: yalnızca
/// SHA-256 özeti ve görünür ön eki tutulur; anahtar oluşturulduğunda bir kez gösterilir. İptal edilen anahtar
/// hemen geçersizdir (her istekte veritabanından kontrol edilir).
/// </summary>
public class ApiKey
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Anahtarın ilk kısmı (ör. "osk_3fk9q2xa"): listede tanımak ve hızlı aramak için.</summary>
    public string Prefix { get; set; } = "";
    /// <summary>Tam anahtarın SHA-256 özeti (onaltılık, 64 karakter).</summary>
    public string KeyHash { get; set; } = "";
    /// <summary>Boşlukla ayrılmış yetkiler, ör. "bookings:read bookings:write".</summary>
    public string Scopes { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastUsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

/// <summary>ENT-02: rezervasyon olaylarında işletmenin adresine POST gönderilir.</summary>
public class Webhook
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public string Url { get; set; } = "";
    /// <summary>Boşlukla ayrılmış olay adları, ör. "booking.created booking.cancelled".</summary>
    public string Events { get; set; } = "";
    /// <summary>
    /// ENT-03: HMAC imza anahtarı (whsec_…). İmza için düz hali gerekir; bu yüzden özeti değil kendisi saklanır
    /// (API anahtarının aksine). Panelde yalnızca oluşturulurken ve yenilenirken bir kez gösterilir.
    /// </summary>
    public string Secret { get; set; } = Integrations.WebhookSignature.NewSecret();
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum WebhookDeliveryStatus : byte { Pending = 0, Sent = 1, Failed = 2 }

/// <summary>
/// ENT-02: webhook giden kutusu ve gönderim kaydı. Rezervasyon değişikliğiyle aynı işlemde eklenir; arka plan
/// görevi gönderir. Gövde eklendiği andaki hâliyle saklanır (sonradan değişse de aynı içerik gider).
/// </summary>
public class WebhookDelivery
{
    public long Id { get; set; }
    public int TenantId { get; set; }
    public int WebhookId { get; set; }
    public string Event { get; set; } = "";
    public string Payload { get; set; } = "";
    public WebhookDeliveryStatus Status { get; set; } = WebhookDeliveryStatus.Pending;
    public int Attempts { get; set; }
    /// <summary>UTC; bekleyen kayıt bu zamandan sonra gönderilir.</summary>
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public int? ResponseStatus { get; set; }
    public int? DurationMs { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SentAt { get; set; }

    public Webhook? Webhook { get; set; }
}

/// <summary>
/// KVK-05: denetim kaydı. Panelden / API anahtarıyla yapılan her değişiklik (ve kişisel veri dışa aktarımı) kim, ne zaman,
/// hangi IP'den bilgisiyle tutulur. İstek gövdesi saklanmaz (kişisel veri içermesin). İşletme silinse de kayıt kalır
/// (yabancı anahtar yok). Kayıtlar yalnızca eklenir; uygulamada güncelleme / silme yolu yoktur.
/// </summary>
public class AuditLog
{
    public long Id { get; set; }
    public int? TenantId { get; set; }
    public int? UserId { get; set; }
    public int? ApiKeyId { get; set; }
    /// <summary>Kullanıcının e-postası, "API anahtarı #3" veya giriş denemesindeki e-posta.</summary>
    public string Actor { get; set; } = "";
    /// <summary>Uç nokta şablonu: "POST /api/t/{slug}/bookings/{id}/cancel".</summary>
    public string Action { get; set; } = "";
    public string Path { get; set; } = "";
    public string? EntityId { get; set; }
    public int StatusCode { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// İşletmenin kendi kendine kaydı: e-posta doğrulanana kadar bekleyen istek. İşletme ve sahibi hesabı ancak
/// doğrulama bağlantısına tıklanınca oluşur. Bağlantıdaki kod yalnızca SHA-256 özetiyle saklanır; şifre hash'lidir.
/// Süresi dolan istekler (varsayılan 24 saat) silinir ve kısa adı serbest bırakır.
/// </summary>
/// <summary>
/// Paketin (Pro, Pro + Site ya da eski site paketleri) elle kaydedilen ödemesi (havale, nakit...; online ödeme yok). Her kayıt bir dönemi kapsar;
/// işletmenin <see cref="Tenant.SitePaidUntil"/> değeri kayıtların en geç bitişidir.
/// </summary>
public class SitePayment
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public SitePlan Plan { get; set; }
    /// <summary>Ödeme anındaki randevu paketi; Pro ile Pro + Site ödemesini eski site paketlerinden ayırır.</summary>
    public TenantPlan TenantPlan { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidUntil { get; set; }
    public string? Note { get; set; }
    public int? RecordedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class SignupRequest
{
    public int Id { get; set; }
    public string BusinessName { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Template { get; set; }
    /// <summary>Kayıtta seçilen paket; null = Ücretsiz.</summary>
    public PlanRequest? RequestedSitePlan { get; set; }
    /// <summary>Sahibin iletişim telefonu (zorunlu; eski istekler boş olabilir).</summary>
    public string? OwnerPhone { get; set; }
    /// <summary>Profesyonel pakette istenen alan adı (kayıt edilebilir ad) ve kayıt anındaki durumu.</summary>
    public string? RequestedDomain { get; set; }
    public DomainRegistration? RequestedDomainStatus { get; set; }
    /// <summary>Başvuruda onaylanan yasal metinlerin sürümü.</summary>
    public string? TermsVersion { get; set; }
    public string OwnerName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    /// <summary>Doğrulama kodunun SHA-256 özeti (64 karakter hex).</summary>
    public string TokenHash { get; set; } = "";
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
}

/// <summary>
/// "Şifremi unuttum" isteği: e-postaya giden tek kullanımlık bağlantı. Kodun kendisi saklanmaz, yalnızca SHA-256
/// özeti; kullanıcı başına tek geçerli istek vardır (yenisi eskisini geçersiz kılar).
/// </summary>
public class PasswordResetToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string TokenHash { get; set; } = "";
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
}

/// <summary>
/// İşletmenin yüklediği görsel (logo, kaynak fotoğrafı). Veritabanında tutulur: yedekleme betiği onu da kapsar,
/// birden fazla sunucuda ortak disk gerekmez. Adresi /api/images/{Id}; Id tahmin edilemez (Guid).
/// </summary>
public class StoredImage
{
    public Guid Id { get; set; }
    public int TenantId { get; set; }
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Randevu sisteminin paketi. Ücretsiz ile süresi dolan deneme sınırlıdır; Pro ve eski koşullar sınırsızdır
/// (Plans/PlanRules). Ücretli paketi platform yöneticisi açar.
/// </summary>
public enum TenantPlan
{
    Free = 0,
    /// <summary>Yeni kaydın kartsız Pro denemesi; <see cref="Tenant.PlanUntil"/> geçince Ücretsiz gibi davranır.</summary>
    Trial = 1,
    /// <summary>Ücretli. Site de varsa (SitePlan.Professional) "Pro + Site"tır. Ödeme gecikse de kendiliğinden kapanmaz.</summary>
    Pro = 2,
    /// <summary>Paketlerden önce kayıtlı işletme: 1 yıl sınırsız kullanım ve eski site paketi fiyatları. Kendiliğinden kapanmaz.</summary>
    Legacy = 3
}

/// <summary>Gönderilmiş paket bilgi e-postaları.</summary>
[Flags]
public enum PlanNotices { None = 0, TrialEnding = 1, TrialEnded = 2, LegacyEnding = 4 }

/// <summary>İşletmenin istediği paket. Basic ve Professional yalnızca eski koşullardaki işletmelerin site paketleridir.</summary>
public enum PlanRequest { Basic = 0, Professional = 1, Pro = 2, ProSite = 3 }

/// <summary>İşletme sitesi paketi. Ödeme sistemde alınmaz; paketi platform yöneticisi konsoldan değiştirir.</summary>
public enum SitePlan
{
    /// <summary>Hazır site, alt alan adında ({kısa-ad}.SITES_BASE_DOMAIN).</summary>
    Basic = 0,
    /// <summary>Hazır site ve işletmenin kendi alan adı (en fazla Sites:MaxDomainsPerTenant).</summary>
    Professional = 1,
    /// <summary>
    /// Site kapalı: hiçbir adreste açılmaz. Yeni işletmeler böyle başlar; platform yöneticisi ödeme alınca Temel ya da
    /// Profesyonel'e geçirir (ödeme sistem dışında). Sayısal değeri 2: bu durumdan önce açılmış işletmeler (0) Temel kalır.
    /// </summary>
    None = 2
}

/// <summary>Alan adının durumu. Yalnızca etkin alan adlarına sertifika verilir ve site açılır.</summary>
public enum DomainStatus
{
    /// <summary>Eklendi; DNS kaydı henüz sunucuyu göstermiyor ya da doğrulanmadı.</summary>
    Pending = 0,
    /// <summary>DNS doğrulandı; site bu alan adında yayında.</summary>
    Active = 1
}

/// <summary>
/// İşletme sitesinin yayınlandığı, müşteriye ait alan adı (ör. berberali.com, www.berberali.com).
/// Müşteri DNS'te alan adını sunucuya yönlendirir; doğrulama başarılı olunca alan adı etkinleşir.
/// </summary>
public class TenantDomain
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    /// <summary>Küçük harf, ASCII (IDN punycode), sonda nokta yok.</summary>
    public string Host { get; set; } = "";
    public DomainStatus Status { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? VerifiedAt { get; set; }
    public DateTime? LastCheckedAt { get; set; }
    /// <summary>Son doğrulama başarısızsa nedeni (yöneticiye gösterilir).</summary>
    public string? LastError { get; set; }
}

/// <summary>Destek talebinin konusu.</summary>
public enum SupportCategory { General, Booking, Website, Domain, Billing, Bug }

/// <summary>Open: yanıtımızı bekliyor · Answered: işletmeyi bekliyor · Closed: kapandı.</summary>
public enum SupportStatus { Open, Answered, Closed }

/// <summary>İşletmenin panelden açtığı destek talebi; platform yöneticisi konsoldan yanıtlar.</summary>
public class SupportTicket
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int? CreatedByUserId { get; set; }
    public SupportCategory Category { get; set; }
    public string Subject { get; set; } = "";
    public SupportStatus Status { get; set; } = SupportStatus.Open;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastMessageAt { get; set; } = DateTime.UtcNow;
    /// <summary>İşletmenin talebi en son açtığı an; sonrasındaki platform mesajları "okunmamış" sayılır.</summary>
    public DateTime? TenantReadAt { get; set; }
    public List<SupportMessage> Messages { get; set; } = [];
}

/// <summary>
/// Destek mesajına eklenen dosya (PDF ya da görsel). Önce yüklenir (MessageId boş), mesaj gönderilince ona bağlanır.
/// İçerik veritabanında durur; yalnızca talebin işletmesi ve platform yöneticisi indirebilir.
/// </summary>
public class SupportAttachment
{
    public int Id { get; set; }
    /// <summary>Platform yöneticisinin yüklediği dosyada mesaja bağlanınca talebin işletmesi yazılır; o zamana dek 0.</summary>
    public int TenantId { get; set; }
    public int? MessageId { get; set; }
    public int UploadedByUserId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public int Size { get; set; }
    public byte[] Data { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class SupportMessage
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int? AuthorUserId { get; set; }
    public string AuthorName { get; set; } = "";
    /// <summary>true: OpenSlot ekibinin yanıtı; false: işletmenin mesajı.</summary>
    public bool FromPlatform { get; set; }
    public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// İşletmenin kendi Netgsm hesabı: müşteri SMS'leri bu hesaptan, işletmenin onaylı başlığıyla gider.
/// Şifre Data Protection ile şifreli saklanır, API hiçbir zaman geri döndürmez.
/// </summary>
public class TenantSmsAccount
{
    public int TenantId { get; set; }
    public string UserCode { get; set; } = "";
    public string ProtectedPassword { get; set; } = "";
    /// <summary>Netgsm'de onaylı gönderici adı (en fazla 11 karakter).</summary>
    public string Header { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>ASP.NET Data Protection anahtarları: sunucu güncellemesinde kaybolmasın diye veritabanında saklanır.</summary>
public class DataProtectionKey
{
    public int Id { get; set; }
    public string FriendlyName { get; set; } = "";
    public string Xml { get; set; } = "";
}
