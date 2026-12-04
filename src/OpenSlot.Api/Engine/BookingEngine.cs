using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Engine;

public record BookingRequest(
    int ServiceId,
    DateTime Start,
    string CustomerName,
    string CustomerPhone,
    string? Note = null,
    /// <summary>İsteğe bağlı: müşteri belirli bir kaynak seçtiyse (ör. belirli bir doktor).</summary>
    List<int>? PreferredResourceIds = null);

public enum BookingError
{
    None,
    ServiceNotFound,
    InvalidRequest,
    InPast,
    NoAvailableResource
}

public record BookingResult(Domain.Booking? Booking, BookingError Error, string? Message)
{
    public bool Success => Error == BookingError.None;
    public static BookingResult Ok(Domain.Booking b) => new(b, BookingError.None, null);
    public static BookingResult Fail(BookingError e, string msg) => new(null, e, msg);
}

public record SlotDto(DateTime Start, DateTime End);

/// <summary>
/// Rezervasyon motoru. Müsaitlik hesaplama ve rezervasyon oluşturma AYNI kuralı kullanır
/// (<see cref="TryAssign"/>), böylece "listede boş görünüyordu ama alınamadı" durumu
/// yalnızca gerçek bir yarış durumunda oluşur.
/// </summary>
public class BookingEngine(OpenSlotDbContext db, ILogger<BookingEngine> logger)
{
    private const int MaxDeadlockRetries = 3;

    // ---------------------------------------------------------------------------------
    // Rezervasyon oluşturma
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Çakışmaya karşı güvenli rezervasyon.
    /// İlgili kaynak satırları UPDLOCK + HOLDLOCK ile kilitlenir; aynı kaynağa aynı anda gelen
    /// ikinci istek, ilki commit edilene kadar bekler ve sonra güncel veriyi görür.
    /// </summary>
    public async Task<BookingResult> CreateAsync(int tenantId, BookingRequest req, CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await CreateCoreAsync(tenantId, req, useLocking: true, ct);
            }
            catch (Exception ex) when (IsDeadlock(ex) && attempt < MaxDeadlockRetries)
            {
                logger.LogWarning("Deadlock, yeniden deneniyor ({Attempt})", attempt);
                db.ChangeTracker.Clear();
                await Task.Delay(Random.Shared.Next(20, 80), ct);
            }
        }
    }

    /// <summary>
    /// SADECE DEMO İÇİN: kilitsiz "önce kontrol et, sonra kaydet" yaklaşımı.
    /// Çoğu randevu sistemi böyle yazılır ve eşzamanlı isteklerde çift rezervasyon üretir.
    /// Yük testinde güvenli yöntemle karşılaştırmak için var.
    /// </summary>
    public Task<BookingResult> CreateNaiveAsync(int tenantId, BookingRequest req, CancellationToken ct = default)
        => CreateCoreAsync(tenantId, req, useLocking: false, ct);

    private async Task<BookingResult> CreateCoreAsync(int tenantId, BookingRequest req, bool useLocking, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.CustomerName) || string.IsNullOrWhiteSpace(req.CustomerPhone))
            return BookingResult.Fail(BookingError.InvalidRequest, "Müşteri adı ve telefonu zorunlu.");

        var service = await LoadServiceAsync(tenantId, req.ServiceId, ct);
        if (service is null)
            return BookingResult.Fail(BookingError.ServiceNotFound, "Hizmet bulunamadı.");
        if (service.Requirements.Count == 0)
            return BookingResult.Fail(BookingError.InvalidRequest, "Bu hizmet için kaynak gereksinimi tanımlanmamış.");

        var start = req.Start;
        var end = start.AddMinutes(service.DurationMinutes);
        if (start < DateTime.Now)
            return BookingResult.Fail(BookingError.InPast, "Geçmiş bir saate rezervasyon yapılamaz.");

        await using var tx = useLocking ? await db.Database.BeginTransactionAsync(ct) : null;

        var candidateIds = await GetCandidateResourceIdsAsync(tenantId, service, req.PreferredResourceIds, ct);
        if (candidateIds.Count == 0)
            return BookingResult.Fail(BookingError.NoAvailableResource, "Uygun kaynak yok.");

        if (useLocking)
            await LockResourcesAsync(candidateIds, ct);

        // Kilit alındıktan SONRA güncel durumu oku.
        var ctx = await LoadContextAsync(candidateIds, start, end, ct);
        var assignment = TryAssign(service, start, end, ctx);
        if (assignment is null)
            return BookingResult.Fail(BookingError.NoAvailableResource, "Seçilen saat dolu veya çalışma saatleri dışında.");

        var booking = new Domain.Booking
        {
            TenantId = tenantId,
            ServiceId = service.Id,
            Start = start,
            End = end,
            CustomerName = req.CustomerName.Trim(),
            CustomerPhone = req.CustomerPhone.Trim(),
            Note = req.Note,
            Resources = assignment.Select(a => new BookingResource { ResourceId = a.ResourceId, Quantity = a.Quantity }).ToList()
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync(ct);

        if (tx is not null)
            await tx.CommitAsync(ct);

        return BookingResult.Ok(booking);
    }

    public async Task<bool> CancelAsync(int tenantId, int bookingId, CancellationToken ct = default)
    {
        var affected = await db.Bookings
            .Where(b => b.TenantId == tenantId && b.Id == bookingId && b.Status == BookingStatus.Confirmed)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Cancelled), ct);
        return affected == 1;
    }

    // ---------------------------------------------------------------------------------
    // Müsaitlik
    // ---------------------------------------------------------------------------------

    public async Task<List<SlotDto>?> GetAvailabilityAsync(int tenantId, int serviceId, DateOnly date, CancellationToken ct = default)
    {
        var service = await LoadServiceAsync(tenantId, serviceId, ct);
        if (service is null) return null;

        var candidateIds = await GetCandidateResourceIdsAsync(tenantId, service, null, ct);
        if (candidateIds.Count == 0) return new();

        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        var ctx = await LoadContextAsync(candidateIds, dayStart, dayEnd, ct);

        // Gün içindeki en erken ve en geç çalışma saatleri arasında tara.
        var todays = ctx.Resources.Values
            .SelectMany(r => r.WorkingHours)
            .Where(w => w.DayOfWeek == date.DayOfWeek)
            .ToList();
        if (todays.Count == 0) return new();

        var from = dayStart + todays.Min(w => w.StartTime).ToTimeSpan();
        var to = dayStart + todays.Max(w => w.EndTime).ToTimeSpan();
        var now = DateTime.Now;

        var slots = new List<SlotDto>();
        for (var s = from; s.AddMinutes(service.DurationMinutes) <= to; s = s.AddMinutes(service.SlotStepMinutes))
        {
            if (s < now) continue;
            var e = s.AddMinutes(service.DurationMinutes);
            if (TryAssign(service, s, e, ctx) is not null)
                slots.Add(new SlotDto(s, e));
        }
        return slots;
    }

    // ---------------------------------------------------------------------------------
    // Ortak kural: verilen aralık için her gereksinime bir kaynak atanabiliyor mu?
    // ---------------------------------------------------------------------------------

    public record Assignment(int ResourceId, int Quantity);

    public sealed class EngineContext
    {
        public required Dictionary<int, Resource> Resources { get; init; }
        /// <summary>Kaynak Id → o kaynağı kullanan aktif rezervasyonlar (Start, End, Quantity).</summary>
        public required ILookup<int, (DateTime Start, DateTime End, int Quantity)> Usage { get; init; }
    }

    /// <summary>
    /// Saf fonksiyon (veritabanına gitmez): unit test yazmak kolay.
    /// Her gereksinim için sırayla ilk uygun kaynağı seçer. Bulamazsa null döner.
    /// </summary>
    public static List<Assignment>? TryAssign(Service service, DateTime start, DateTime end, EngineContext ctx)
    {
        var result = new List<Assignment>();
        var used = new HashSet<int>();

        foreach (var reqmt in service.Requirements.OrderBy(r => r.Id))
        {
            var chosen = ctx.Resources.Values
                .Where(r => r.ResourceTypeId == reqmt.ResourceTypeId && !used.Contains(r.Id))
                .OrderBy(r => r.Id)
                .FirstOrDefault(r => IsWithinWorkingHours(r, start, end)
                                     && UsedCapacity(ctx, r, start, end) + reqmt.Quantity <= r.Capacity);

            if (chosen is null) return null;
            used.Add(chosen.Id);
            result.Add(new Assignment(chosen.Id, reqmt.Quantity));
        }
        return result;
    }

    public static bool IsWithinWorkingHours(Resource r, DateTime start, DateTime end)
    {
        if (start.Date != end.Date && end.TimeOfDay != TimeSpan.Zero) return false; // gece yarısını aşan rezervasyon (MVP dışı)
        var s = TimeOnly.FromDateTime(start);
        var e = end.TimeOfDay == TimeSpan.Zero && end > start ? TimeOnly.MaxValue : TimeOnly.FromDateTime(end);
        return r.WorkingHours.Any(w => w.DayOfWeek == start.DayOfWeek && w.StartTime <= s && e <= w.EndTime);
    }

    /// <summary>
    /// [start, end + tampon) aralığıyla kesişen rezervasyonların kullandığı toplam birim.
    /// Not: Kapasite > 1 olan kaynaklarda kesişen rezervasyonlar birbirleriyle kesişmese bile
    /// toplanır (temkinli yaklaşım). Sabit seanslı grup derslerinde sonuç birebir doğrudur.
    /// </summary>
    public static int UsedCapacity(EngineContext ctx, Resource r, DateTime start, DateTime end)
    {
        var buffer = TimeSpan.FromMinutes(r.BufferMinutes);
        return ctx.Usage[r.Id]
            .Where(u => u.Start < end + buffer && u.End + buffer > start)
            .Sum(u => u.Quantity);
    }

    // ---------------------------------------------------------------------------------
    // Veri erişimi
    // ---------------------------------------------------------------------------------

    private Task<Service?> LoadServiceAsync(int tenantId, int serviceId, CancellationToken ct) =>
        db.Services.AsNoTracking()
            .Include(s => s.Requirements)
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Id == serviceId && s.IsActive, ct);

    private async Task<List<int>> GetCandidateResourceIdsAsync(int tenantId, Service service, List<int>? preferred, CancellationToken ct)
    {
        var typeIds = service.Requirements.Select(r => r.ResourceTypeId).Distinct().ToList();
        var candidates = await db.Resources.AsNoTracking()
            .Where(r => r.TenantId == tenantId && r.IsActive && typeIds.Contains(r.ResourceTypeId))
            .Select(r => new { r.Id, r.ResourceTypeId })
            .ToListAsync(ct);

        if (preferred is { Count: > 0 })
        {
            // Müşteri bir türden kaynak seçtiyse o türde sadece seçtiklerini kullan; diğer türler serbest.
            var preferredTypes = candidates.Where(c => preferred.Contains(c.Id)).Select(c => c.ResourceTypeId).ToHashSet();
            candidates = candidates.Where(c => !preferredTypes.Contains(c.ResourceTypeId) || preferred.Contains(c.Id)).ToList();
        }

        return candidates.Select(c => c.Id).OrderBy(id => id).ToList();
    }

    /// <summary>
    /// Kaynak satırlarını transaction sonuna kadar kilitler. Id sırasıyla kilitlenir ki iki
    /// istek kaynakları ters sırada kilitleyip birbirini beklemesin (deadlock önleme).
    /// </summary>
    private async Task LockResourcesAsync(List<int> resourceIds, CancellationToken ct)
    {
        var parameters = resourceIds.Select((id, i) => new SqlParameter($"@p{i}", id)).ToArray<object>();
        var inList = string.Join(", ", resourceIds.Select((_, i) => $"@p{i}"));
        var sql = $"SELECT [Id] AS [Value] FROM [Resources] WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE [Id] IN ({inList}) ORDER BY [Id]";
        await db.Database.SqlQueryRaw<int>(sql, parameters).ToListAsync(ct);
    }

    private async Task<EngineContext> LoadContextAsync(List<int> resourceIds, DateTime from, DateTime to, CancellationToken ct)
    {
        var resources = await db.Resources.AsNoTracking()
            .Include(r => r.WorkingHours)
            .Where(r => resourceIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, ct);

        // Tampon süreleri de kapsayacak kadar geniş bir pencere yükle.
        var maxBuffer = resources.Values.Select(r => r.BufferMinutes).DefaultIfEmpty(0).Max();
        var windowFrom = from.AddMinutes(-maxBuffer);
        var windowTo = to.AddMinutes(maxBuffer);

        var usage = await db.BookingResources.AsNoTracking()
            .Where(br => resourceIds.Contains(br.ResourceId)
                         && br.Booking!.Status == BookingStatus.Confirmed
                         && br.Booking.Start < windowTo
                         && br.Booking.End > windowFrom)
            .Select(br => new { br.ResourceId, br.Booking!.Start, br.Booking.End, br.Quantity })
            .ToListAsync(ct);

        return new EngineContext
        {
            Resources = resources,
            Usage = usage.ToLookup(u => u.ResourceId, u => (u.Start, u.End, u.Quantity))
        };
    }

    private static bool IsDeadlock(Exception ex) =>
        ex is SqlException { Number: 1205 } || ex.InnerException is SqlException { Number: 1205 };
}
