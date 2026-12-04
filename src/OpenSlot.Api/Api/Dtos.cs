namespace OpenSlot.Api.Api;

public record CreateTenantDto(string Name, string Slug);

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
    string Status,
    List<BookingResourceView> Resources);

public record ConflictView(int ResourceId, string ResourceName, int Capacity, int UsedAtPeak, DateTime At, List<int> BookingIds);

/// <summary>Kapalı dönem (K11). ResourceId null ise tüm işletme kapalıdır (resmi tatil gibi).</summary>
public record CreateTimeOffDto(int? ResourceId, DateTime Start, DateTime End, string? Reason = null);

public record TimeOffView(int Id, int? ResourceId, string? ResourceName, DateTime Start, DateTime End, string? Reason);

/// <summary>Müşterinin kendi rezervasyonunu iptali. İleride rezervasyon kodu da istenecek (REZ-09).</summary>
public record CustomerCancelDto(string CustomerPhone);
