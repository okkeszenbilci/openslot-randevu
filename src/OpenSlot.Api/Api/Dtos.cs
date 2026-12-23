using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Api;

/// <summary>Owner* alanları verilirse işletmeyle birlikte işletme sahibi kullanıcısı da oluşturulur.</summary>
public record CreateTenantDto(string Name, string Slug, string? OwnerEmail = null, string? OwnerName = null, string? OwnerPassword = null,
    string? Template = null, string? OwnerPhone = null);

public record CreateResourceTypeDto(string Name);

/// <summary>İŞL-03: işletme ayarları (GET ve PUT aynı biçim). Boş bırakılan isteğe bağlı alanlar silinir.</summary>
public record TenantSettingsDto(
    string Name,
    string TimeZone,
    string Currency,
    string PrimaryColor,
    string? LogoUrl = null,
    string? ContactPhone = null,
    string? ContactEmail = null,
    string? Address = null,
    string? PrivacyNotice = null,
    bool AllowResourceChoice = true,
    /// <summary>BİL-01/02. Gönderilmezse (null) mevcut değer korunur.</summary>
    bool? NotificationsEnabled = null,
    int? ReminderHours = null,
    /// <summary>REZ-10: 0 = sınırsız. Gönderilmezse mevcut değer korunur.</summary>
    int? MaxBookingsPerPhonePerDay = null,
    /// <summary>KVK-04: 0 = kapalı. Gönderilmezse mevcut değer korunur.</summary>
    int? DataRetentionMonths = null,
    /// <summary>Widget tasarımı (WidgetThemes). Gönderilmezse mevcut değer korunur.</summary>
    string? Theme = null,
    /// <summary>DEĞ-01. Gönderilmezse mevcut değer korunur.</summary>
    bool? ReviewRequestsEnabled = null);

public record WorkingHourDto(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

public record CreateResourceDto(
    int ResourceTypeId,
    string Name,
    int Capacity = 1,
    int BufferMinutes = 0,
    List<WorkingHourDto>? WorkingHours = null,
    string? Description = null,
    int SortOrder = 0,
    string? PhotoUrl = null);

/// <summary>
/// Kaynağın tamamını değiştirir (PUT). WorkingHours gönderilirse mevcut saatlerin yerine geçer;
/// null bırakılırsa çalışma saatleri değişmez.
/// </summary>
public record UpdateResourceDto(
    int ResourceTypeId,
    string Name,
    int Capacity,
    int BufferMinutes,
    bool IsActive,
    List<WorkingHourDto>? WorkingHours = null,
    string? Description = null,
    int SortOrder = 0,
    string? PhotoUrl = null);

public record RequirementDto(int ResourceTypeId, int Quantity = 1);

/// <param name="MinNoticeMinutes">K9: en az kaç dakika önceden rezervasyon (0 = sınır yok).</param>
/// <param name="MaxAdvanceDays">K9: en fazla kaç gün ileriye rezervasyon (null = sınır yok).</param>
/// <param name="CancelNoticeMinutes">K10: müşteri en geç başlangıçtan kaç dakika önce iptal edebilir (0 = başlangıca kadar).</param>
public record CreateServiceDto(
    string Name,
    int DurationMinutes,
    int SlotStepMinutes,
    List<RequirementDto> Requirements,
    int MinNoticeMinutes = 0,
    int? MaxAdvanceDays = null,
    int CancelNoticeMinutes = 0,
    decimal? Price = null,
    string? Description = null,
    bool RequiresApproval = false);

/// <summary>Hizmetin tamamını değiştirir (PUT). Gereksinimler gönderilen liste ile değiştirilir.</summary>
public record UpdateServiceDto(
    string Name,
    int DurationMinutes,
    int SlotStepMinutes,
    bool IsActive,
    List<RequirementDto> Requirements,
    int MinNoticeMinutes = 0,
    int? MaxAdvanceDays = null,
    int CancelNoticeMinutes = 0,
    decimal? Price = null,
    string? Description = null,
    bool RequiresApproval = false);

/// <summary>
/// DELETE sonucu. Rezervasyon geçmişi olan kayıt silinmez, pasife alınır (KAY-04).
/// FutureBookings: değişiklikten etkilenebilecek, ileri tarihli onaylı rezervasyon sayısı.
/// </summary>
public record RemoveResult(int Id, bool Deleted, bool Deactivated, int FutureBookings, string Message);

public record BookingResourceView(int ResourceId, string ResourceName, int Quantity);

public record BookingView(
    int Id,
    int ServiceId,
    string ServiceName,
    DateTime Start,
    DateTime End,
    string CustomerName,
    string CustomerPhone,
    string? Note,
    string Status,
    List<BookingResourceView> Resources,
    DateTime CreatedAt,
    string Code = "",
    int? CustomerId = null,
    string? CustomerEmail = null,
    string? CancelReason = null,
    Guid? SeriesId = null,
    int? PackageId = null,
    string? PackageName = null,
    int? PackageSessions = null,
    int? PackageUsed = null,
    int? ReviewRating = null);

/// <summary>HİZ-07: talebin reddi; gerekçe yalnızca kayıtta kalır (müşteriye iptal bildirimi gider).</summary>
public record RejectBookingDto(string? Reason = null);

/// <summary>REZ-08: personel rezervasyonu "Tamamlandı" veya "Gelmedi" olarak işaretler.</summary>
public record UpdateBookingStatusDto(BookingStatus Status);

public record ConflictView(int ResourceId, string ResourceName, int Capacity, int UsedAtPeak, DateTime At, List<int> BookingIds);

/// <summary>Kapalı dönem (K11). ResourceId null ise tüm işletme kapalıdır (resmi tatil gibi).</summary>
public record CreateTimeOffDto(int? ResourceId, DateTime Start, DateTime End, string? Reason = null);

/// <summary>ÇAL-05: bir gün (ve kapsam) için özel çalışma aralıkları; kaydedildiğinde o günün eski aralıklarının yerine geçer.</summary>
public record SpecialHoursDto(int? ResourceId, DateOnly Date, List<TimeRangeDto>? Intervals, string? Note = null);
public record TimeRangeDto(TimeOnly Start, TimeOnly End);
public record SpecialHoursView(int? ResourceId, string? ResourceName, DateOnly Date, string? Note, List<TimeRangeDto> Intervals);

/// <param name="IsExternal">TAK-02: dış takvimden eşitlendi (panelden silinemez; dış takvimde değiştirilir).</param>
public record TimeOffView(int Id, int? ResourceId, string? ResourceName, DateTime Start, DateTime End, string? Reason, bool IsExternal = false);

/// <summary>REZ-11: widget'tan bekleme listesine yazılma (KVKK onayıyla).</summary>
public record JoinWaitlistDto(int ServiceId, DateOnly Date, string CustomerName, string CustomerPhone, string? CustomerEmail = null,
    int? ConsentVersion = null);
public record WaitlistView(int Id, int ServiceId, string ServiceName, DateOnly Date, string CustomerName, string CustomerPhone,
    string? CustomerEmail, string Status, DateTime CreatedAt, DateTime? NotifiedAt,
    /// <summary>REZ-13: ayrılan saat (yerel) ve son onay anı (UTC); yalnızca "Offered" durumunda dolu.</summary>
    DateTime? HoldStart = null, DateTime? HoldUntil = null);

/// <summary>REZ-09: müşteri kendi rezervasyonunu rezervasyon kodu + telefonla görür ve iptal eder.</summary>
public record CustomerBookingDto(string Code, string CustomerPhone);

/// <summary>REZ-07: personel saat değişikliği. Kaynak verilmezse uygun kaynak yeniden seçilir.</summary>
public record RescheduleDto(DateTime Start, List<int>? PreferredResourceIds = null);

/// <summary>REZ-07: müşterinin kod + telefonla saat değiştirmesi.</summary>
public record CustomerRescheduleDto(string Code, string CustomerPhone, DateTime Start, int? PreferredResourceId = null);

/// <summary>İŞL-04: askıya alma gerekçesi (işletme sahibine panelde gösterilir).</summary>
public record SuspendTenantDto(string? Reason);

/// <summary>ÇAL-04: seçilen resmi tatilleri işletme geneli kapalı dönem olarak ekle.</summary>
public record AddHolidaysDto(int Year, List<string> Keys);

/// <summary>Müşteriye gösterilen rezervasyon özeti (telefon ve not gibi kişisel alanlar yok).</summary>
public record CustomerBookingView(
    string Code,
    string ServiceName,
    DateTime Start,
    DateTime End,
    string Status,
    List<string> Resources,
    string CustomerName,
    bool CanCancel,
    int ServiceId = 0,
    /// <summary>REZ-07: widget'ın saat değiştirme için kullandığı kaynaklar (müşterinin seçtiği doktor korunur).</summary>
    List<int>? ResourceIds = null);

// ------------------------------------------------------------------ Kimlik doğrulama ve kullanıcılar

/// <summary>RememberMe: "Bu bilgisayarda beni hatırla" — süresi dolmuş token aynı gün içinde yenilenebilir.</summary>
public record LoginDto(string Email, string Password, bool RememberMe = false);

/// <summary>Panelin oturumu yenilemesi: mevcut (süresi dolmuş olabilir) token gövdede gelir.</summary>
public record RefreshDto(string? Token);

public record ChangePasswordDto(string CurrentPassword, string NewPassword);

public record CreateUserDto(string Email, string Name, string Password, UserRole Role = UserRole.Staff);

public record UpdateUserDto(string Name, UserRole Role, bool IsActive);

public record ResetPasswordDto(string NewPassword);

public record UserView(int Id, string Email, string Name, UserRole Role, int? TenantId, bool IsActive, DateTime? LastLoginAt, DateTime? LockoutUntil, DateTime? OnboardedAt = null,
    string? Phone = null);
public record PhoneDto(string? Phone);

// ------------------------------------------------------------------ Müşteri kartı (MÜŞ-01/02, KVK-03)

public record CustomerListItem(
    int Id,
    string Name,
    string Phone,
    string? Email,
    int Total,
    int Completed,
    int NoShow,
    int Cancelled,
    int Upcoming,
    DateTime? LastVisit,
    DateTime? NextBooking,
    bool Anonymized,
    bool Blocked,
    /// <summary>PKT-01: geçerli paketlerde kalan toplam hak (paketi yoksa null).</summary>
    int? PackageLeft = null);

public record CustomerListView(int Total, List<CustomerListItem> Items);

public record CustomerCardView(
    CustomerListItem Summary,
    DateTime CreatedAt,
    DateTime? AnonymizedAt,
    int ConsentCount,
    List<BookingView> Bookings,
    string? Note,
    DateTime? BlockedAt,
    string? BlockReason);

public record UpdateCustomerDto(string Name, string? Email);
public record CustomerNoteDto(string? Note);
public record BlockCustomerDto(string? Reason);

// ------------------------------------------------------------------ Bildirimler (BİL-01..05)

public record NotificationChannelView(string Kind, string Name, bool Configured);

public record NotificationLogView(
    int Id,
    int? BookingId,
    string? BookingCode,
    string Kind,
    string Channel,
    string Recipient,
    string? Subject,
    string Body,
    string Status,
    int Attempts,
    string? LastError,
    DateTime CreatedAt,
    DateTime? SentAt,
    DateTime NextAttemptAt);

public record NotificationsView(List<NotificationChannelView> Channels, List<NotificationLogView> Items);

// ------------------------------------------------------------------ Bildirim şablonları (BİL-04)

public record NotificationTemplateDto(string? Subject, string? Body);
public record NotificationTemplatePreviewDto(string Kind, string Channel, string? Subject, string? Body);
public record PlaceholderView(string Key, string Description);
public record NotificationTemplateView(string Kind, string Channel, string? Subject, string Body, bool Custom,
    string? DefaultSubject, string DefaultBody, DateTime? UpdatedAt, int MaxLength);
public record NotificationTemplatesView(List<PlaceholderView> Placeholders, List<NotificationTemplateView> Items);

/// <summary>REZ-12: tekrarlayan randevu. IntervalDays: 7 = her hafta, 14 = iki haftada bir. Count: toplam randevu sayısı (ilki dahil).</summary>
public record CreateSeriesDto(
    int ServiceId,
    DateTime Start,
    string CustomerName,
    string CustomerPhone,
    int IntervalDays,
    int Count,
    string? Note = null,
    List<int>? PreferredResourceIds = null,
    string? CustomerEmail = null,
    bool WhatsAppConsent = false);

/// <summary>PKT-01: müşteriye seans paketi tanımlama.</summary>
public record CreatePackageDto(string Name, int Sessions, int? ServiceId = null, DateOnly? ExpiresOn = null, string? Note = null,
    decimal? Price = null);

public record PackageView(int Id, string Name, int? ServiceId, string? ServiceName, int Sessions, int Used, int Left,
    DateOnly? ExpiresOn, bool Active, string? Note, DateTime CreatedAt, decimal? Price = null);

/// <summary>DEĞ-01: müşterinin gönderdiği değerlendirme.</summary>
public record SubmitReviewDto(int Rating, string? Comment = null);

public record ReviewItemView(int Id, int BookingId, int Rating, string? Comment, string CustomerName, string ServiceName, DateTime Start,
    DateTime CreatedAt);

public record ReviewSummaryView(double? Average, int Count, int[] Distribution, List<ReviewItemView> Items);

/// <summary>TAK-02: kaynağın dış takviminin gizli iCal adresi (Google: "iCal biçiminde gizli adres", Outlook: "ICS bağlantısı").</summary>
public record ExternalCalendarDto(string? Url);
