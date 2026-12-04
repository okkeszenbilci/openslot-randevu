namespace OpenSlot.Api.Domain;

/// <summary>Platformu kullanan işletme (hastane, halı saha, spor salonu...). Her şey bir Tenant'a bağlıdır.</summary>
public class Tenant
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>URL'de kullanılan kısa ad: /api/t/{slug}/...</summary>
    public string Slug { get; set; } = "";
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

    /// <summary>Aynı anda kaç birim kullanılabilir. Doktor = 1, yoga salonu = 20, krampon = 10.</summary>
    public int Capacity { get; set; } = 1;

    /// <summary>Her rezervasyondan sonra bırakılacak boşluk (temizlik, hazırlık) dakika olarak.</summary>
    public int BufferMinutes { get; set; }

    public bool IsActive { get; set; } = true;

    public Tenant? Tenant { get; set; }
    public ResourceType? ResourceType { get; set; }
    public List<WorkingHour> WorkingHours { get; set; } = new();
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

    /// <summary>Müşteriye hangi aralıklarla başlangıç saati önerileceği (ör. 15 dk'da bir).</summary>
    public int SlotStepMinutes { get; set; } = 15;

    /// <summary>K9: Başlangıca en az bu kadar dakika kala rezervasyon yapılabilir (0 = sınır yok).</summary>
    public int MinNoticeMinutes { get; set; }

    /// <summary>K9: En fazla kaç gün sonrasına rezervasyon yapılabilir (null = sınır yok).</summary>
    public int? MaxAdvanceDays { get; set; }

    /// <summary>K10: Müşteri, başlangıca en az bu kadar dakika kala iptal edebilir (0 = her zaman). İşletme her zaman iptal edebilir.</summary>
    public int CancelNoticeMinutes { get; set; }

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

    public Resource? Resource { get; set; }
}

public enum BookingStatus
{
    Confirmed = 1,
    Cancelled = 2,
    Completed = 3,
    NoShow = 4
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
    public string? Note { get; set; }

    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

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
