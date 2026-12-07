using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Api;

/// <summary>Owner* alanları verilirse işletmeyle birlikte işletme sahibi kullanıcısı da oluşturulur.</summary>
public record CreateTenantDto(string Name, string Slug, string? OwnerEmail = null, string? OwnerName = null, string? OwnerPassword = null,
    string? Template = null);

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
    int? MaxBookingsPerPhonePerDay = null);

public record WorkingHourDto(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

public record CreateResourceDto(
    int ResourceTypeId,
    string Name,
    int Capacity = 1,
    int BufferMinutes = 0,
    List<WorkingHourDto>? WorkingHours = null,
    string? Description = null,
    int SortOrder = 0);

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
    int SortOrder = 0);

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
    string? Description = null);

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
    string? Description = null);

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
    string? CustomerEmail = null);

/// <summary>REZ-08: personel rezervasyonu "Tamamlandı" veya "Gelmedi" olarak işaretler.</summary>
public record UpdateBookingStatusDto(BookingStatus Status);

public record ConflictView(int ResourceId, string ResourceName, int Capacity, int UsedAtPeak, DateTime At, List<int> BookingIds);

/// <summary>Kapalı dönem (K11). ResourceId null ise tüm işletme kapalıdır (resmi tatil gibi).</summary>
public record CreateTimeOffDto(int? ResourceId, DateTime Start, DateTime End, string? Reason = null);

public record TimeOffView(int Id, int? ResourceId, string? ResourceName, DateTime Start, DateTime End, string? Reason);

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

public record LoginDto(string Email, string Password);

public record ChangePasswordDto(string CurrentPassword, string NewPassword);

public record CreateUserDto(string Email, string Name, string Password, UserRole Role = UserRole.Staff);

public record UpdateUserDto(string Name, UserRole Role, bool IsActive);

public record ResetPasswordDto(string NewPassword);

public record UserView(int Id, string Email, string Name, UserRole Role, int? TenantId, bool IsActive, DateTime? LastLoginAt, DateTime? LockoutUntil);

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
    bool Anonymized);

public record CustomerListView(int Total, List<CustomerListItem> Items);

public record CustomerCardView(
    CustomerListItem Summary,
    DateTime CreatedAt,
    DateTime? AnonymizedAt,
    int ConsentCount,
    List<BookingView> Bookings);

public record UpdateCustomerDto(string Name, string? Email);

// ------------------------------------------------------------------ Bildirimler (BİL-01..05)

public record NotificationChannelView(string Kind, string Name, bool Configured);

public record NotificationLogView(
    int Id,
    int BookingId,
    string BookingCode,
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
