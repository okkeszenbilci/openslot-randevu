using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Api;

/// <summary>Owner* alanları verilirse işletmeyle birlikte işletme sahibi kullanıcısı da oluşturulur.</summary>
public record CreateTenantDto(string Name, string Slug, string? OwnerEmail = null, string? OwnerName = null, string? OwnerPassword = null);

public record CreateResourceTypeDto(string Name);

public record WorkingHourDto(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime);

public record CreateResourceDto(
    int ResourceTypeId,
    string Name,
    int Capacity = 1,
    int BufferMinutes = 0,
    List<WorkingHourDto>? WorkingHours = null);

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
    List<WorkingHourDto>? WorkingHours = null);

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
    int CancelNoticeMinutes = 0);

/// <summary>Hizmetin tamamını değiştirir (PUT). Gereksinimler gönderilen liste ile değiştirilir.</summary>
public record UpdateServiceDto(
    string Name,
    int DurationMinutes,
    int SlotStepMinutes,
    bool IsActive,
    List<RequirementDto> Requirements,
    int MinNoticeMinutes = 0,
    int? MaxAdvanceDays = null,
    int CancelNoticeMinutes = 0);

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
    DateTime CreatedAt);

/// <summary>REZ-08: personel rezervasyonu "Tamamlandı" veya "Gelmedi" olarak işaretler.</summary>
public record UpdateBookingStatusDto(BookingStatus Status);

public record ConflictView(int ResourceId, string ResourceName, int Capacity, int UsedAtPeak, DateTime At, List<int> BookingIds);

/// <summary>Kapalı dönem (K11). ResourceId null ise tüm işletme kapalıdır (resmi tatil gibi).</summary>
public record CreateTimeOffDto(int? ResourceId, DateTime Start, DateTime End, string? Reason = null);

public record TimeOffView(int Id, int? ResourceId, string? ResourceName, DateTime Start, DateTime End, string? Reason);

/// <summary>Müşterinin kendi rezervasyonunu iptali. İleride rezervasyon kodu da istenecek (REZ-09).</summary>
public record CustomerCancelDto(string CustomerPhone);

// ------------------------------------------------------------------ Kimlik doğrulama ve kullanıcılar

public record LoginDto(string Email, string Password);

public record ChangePasswordDto(string CurrentPassword, string NewPassword);

public record CreateUserDto(string Email, string Name, string Password, UserRole Role = UserRole.Staff);

public record UpdateUserDto(string Name, UserRole Role, bool IsActive);

public record ResetPasswordDto(string NewPassword);

public record UserView(int Id, string Email, string Name, UserRole Role, int? TenantId, bool IsActive, DateTime? LastLoginAt, DateTime? LockoutUntil);
