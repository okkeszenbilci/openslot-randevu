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

public record CreateServiceDto(
    string Name,
    int DurationMinutes,
    int SlotStepMinutes,
    List<RequirementDto> Requirements);

/// <summary>Hizmetin tamamını değiştirir (PUT). Gereksinimler gönderilen liste ile değiştirilir.</summary>
public record UpdateServiceDto(
    string Name,
    int DurationMinutes,
    int SlotStepMinutes,
    bool IsActive,
    List<RequirementDto> Requirements);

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
