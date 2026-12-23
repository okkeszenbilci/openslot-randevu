using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Api.Engine;

public record BookingRequest(
    int ServiceId,
    DateTime Start,
    string CustomerName,
    string CustomerPhone,
    string? Note = null,
    /// <summary>İsteğe bağlı: müşteri belirli bir kaynak seçtiyse (ör. belirli bir doktor).</summary>
    List<int>? PreferredResourceIds = null,
    /// <summary>KVK-01: widget'tan gelen isteklerde müşterinin onayladığı aydınlatma metni sürümü.</summary>
    int? ConsentVersion = null,
    /// <summary>İsteğe bağlı; verilirse onay ve hatırlatma e-postası gönderilir (BİL-01/02).</summary>
    string? CustomerEmail = null,
    /// <summary>Müşteri randevu mesajlarını WhatsApp'tan almaya izin verdi.</summary>
    bool WhatsAppConsent = false);

public enum BookingError
{
    None,
    ServiceNotFound,
    InvalidRequest,
    InPast,
    /// <summary>K9: minimum önceden rezervasyon süresinden az kaldı.</summary>
    TooSoon,
    /// <summary>K9: maksimum ileri tarihten sonra.</summary>
    TooFar,
    NoAvailableResource,
    /// <summary>REZ-10: aynı telefonla o güne ayrılan rezervasyon sınırı doldu.</summary>
    DailyLimit,
    /// <summary>İŞL-04: işletme askıya alınmış.</summary>
    TenantSuspended,
    /// <summary>REZ-07: saat değiştirilecek rezervasyon yok / değiştirilemez durumda.</summary>
    NotFound,
    /// <summary>K10: müşterinin değişiklik / iptal süresi geçti.</summary>
    TooLate
}

public enum CancelOutcome
{
    Cancelled,
    /// <summary>Rezervasyon yok, zaten iptal/tamamlanmış ya da telefon eşleşmiyor.</summary>
    NotFound,
    /// <summary>K10: iptal süresi geçti; müşteri iptal edemez, işletmeyle iletişime geçmeli.</summary>
    TooLate
}

public record BookingResult(Domain.Booking? Booking, BookingError Error, string? Message)
{
    public bool Success => Error == BookingError.None;
    public static BookingResult Ok(Domain.Booking b) => new(b, BookingError.None, null);
    public static BookingResult Fail(BookingError e, string msg) => new(null, e, msg);
}

public record SlotDto(DateTime Start, DateTime End);

/// <summary>REZ-13: bekleme listesinde bu kişiye ayrılmış saat, kendi rezervasyonu için dolu sayılmaz.</summary>
public sealed record HoldExemption(string PhoneKey, int ServiceId);

/// <summary>REZ-13: sıradaki kişi için ayrılan saat.</summary>
public sealed record WaitlistHold(DateTime Start, DateTime End, DateTime HoldUntilUtc, string Token);

/// <summary>REZ-12: tekrarın alınamayan haftası ve nedeni.</summary>
public record SeriesSkip(DateTime Start, string Reason);

/// <summary>REZ-12: seri sonucu. Failure doluysa hiçbir tekrar denenmedi (geçersiz istek, hizmet yok, askı).</summary>
public record SeriesResult(Guid? SeriesId, List<Domain.Booking> Created, List<SeriesSkip> Skipped, BookingResult? Failure);

/// <summary>
/// Rezervasyon motoru. Müsaitlik hesaplama ve rezervasyon oluşturma AYNI kuralı kullanır
/// (<see cref="TryAssign"/>), böylece "listede boş görünüyordu ama alınamadı" durumu
/// yalnızca gerçek bir yarış durumunda oluşur.
/// </summary>
public class BookingEngine(OpenSlotDbContext db, ILogger<BookingEngine> logger, TimeProvider clock, NotificationOutbox notifications,
    Integrations.WebhookOutbox webhooks)
{
    private const int MaxDeadlockRetries = 3;

    /// <summary>
    /// İşletmenin saat dilimindeki "şu an" (İŞL-03). Testlerde sahte saat verilebilsin diye
    /// TimeProvider'dan alınır.
    /// </summary>
    private async Task<DateTime> NowAsync(int tenantId, CancellationToken ct) => (await RulesAsync(tenantId, ct)).Now;

    /// <summary>Rezervasyon alırken gereken işletme kuralları: yerel "şu an", askı (İŞL-04), günlük sınır (REZ-10).</summary>
    private sealed record TenantRules(DateTime Now, bool Suspended, int MaxPerPhonePerDay);

    private async Task<TenantRules> RulesAsync(int tenantId, CancellationToken ct)
    {
        var t = await db.Tenants.AsNoTracking().Where(t => t.Id == tenantId)
            .Select(t => new { t.TimeZone, t.SuspendedAt, t.MaxBookingsPerPhonePerDay }).FirstOrDefaultAsync(ct);
        return new TenantRules(TenantTime.LocalNow(clock.GetUtcNow(), t?.TimeZone), t?.SuspendedAt is not null, t?.MaxBookingsPerPhonePerDay ?? 0);
    }

    public const string SuspendedMessage = "Bu işletme şu anda rezervasyon kabul etmiyor.";

    // ---------------------------------------------------------------------------------
    // Rezervasyon oluşturma
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Çakışmaya karşı güvenli rezervasyon. <paramref name="consent"/> verildiyse istek müşteriden (widget) gelmiştir:
    /// günlük telefon sınırı (REZ-10) yalnızca o zaman uygulanır; panelden personel sınırsız ekleyebilir.
    /// İlgili kaynak satırları UPDLOCK + HOLDLOCK ile kilitlenir; aynı kaynağa aynı anda gelen
    /// ikinci istek, ilki commit edilene kadar bekler ve sonra güncel veriyi görür.
    /// </summary>
    public Task<BookingResult> CreateAsync(int tenantId, BookingRequest req, ConsentInfo? consent = null, CancellationToken ct = default)
        => CreateWithRetryAsync(tenantId, req, consent, null, ct);

    /// <summary>
    /// REZ-12: tekrarlayan randevu. İlk randevudan başlayarak her <paramref name="intervalDays"/> günde bir, toplam
    /// <paramref name="count"/> randevu açar. Her tekrar ayrı ayrı (aynı kurallar ve kilitle) alınır; dolu, kapalı ya da
    /// kural dışı kalan haftalar atlanır ve nedeniyle birlikte döner. Personel girişi sayılır (rıza ve günlük sınır yok).
    /// </summary>
    public async Task<SeriesResult> CreateSeriesAsync(int tenantId, BookingRequest req, int intervalDays, int count, CancellationToken ct = default)
    {
        var seriesId = Guid.NewGuid();
        var created = new List<Domain.Booking>();
        var skipped = new List<SeriesSkip>();
        for (var i = 0; i < count; i++)
        {
            var start = req.Start.AddDays((double)intervalDays * i);
            db.ChangeTracker.Clear();
            var r = await CreateWithRetryAsync(tenantId, req with { Start = start }, null, seriesId, ct);
            if (r.Success) created.Add(r.Booking!);
            else if (r.Error is BookingError.InvalidRequest or BookingError.ServiceNotFound or BookingError.TenantSuspended)
                return new SeriesResult(null, [], [], r);
            else skipped.Add(new SeriesSkip(start, r.Message ?? "Alınamadı."));
        }
        return new SeriesResult(created.Count > 0 ? seriesId : null, created, skipped, null);
    }

    private async Task<BookingResult> CreateWithRetryAsync(int tenantId, BookingRequest req, ConsentInfo? consent, Guid? seriesId, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await CreateCoreAsync(tenantId, req, consent, useLocking: true, ct, seriesId);
            }
            catch (Exception ex) when ((IsDeadlock(ex) || IsUniqueViolation(ex)) && attempt < MaxDeadlockRetries)
            {
                // Benzersizlik ihlali: aynı yeni müşteri (telefon) iki farklı kaynağa aynı anda rezervasyon yaptı;
                // ikinci deneme artık var olan müşteri kartını bulur.
                logger.LogWarning("Deadlock / eşzamanlı müşteri kaydı, yeniden deneniyor ({Attempt})", attempt);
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
    public Task<BookingResult> CreateNaiveAsync(int tenantId, BookingRequest req, ConsentInfo? consent = null, CancellationToken ct = default)
        => CreateCoreAsync(tenantId, req, consent, useLocking: false, ct);

    private async Task<BookingResult> CreateCoreAsync(int tenantId, BookingRequest req, ConsentInfo? consent, bool useLocking, CancellationToken ct,
        Guid? seriesId = null)
    {
        if (Api.Validation.ValidateCustomer(req.CustomerName, req.CustomerPhone, req.Note, req.CustomerEmail) is { } invalid)
            return BookingResult.Fail(BookingError.InvalidRequest, invalid);

        var service = await LoadServiceAsync(tenantId, req.ServiceId, ct);
        if (service is null)
            return BookingResult.Fail(BookingError.ServiceNotFound, "Hizmet bulunamadı.");
        if (service.Requirements.Count == 0)
            return BookingResult.Fail(BookingError.InvalidRequest, "Bu hizmet için kaynak gereksinimi tanımlanmamış.");

        var rules = await RulesAsync(tenantId, ct);
        if (rules.Suspended)
            return BookingResult.Fail(BookingError.TenantSuspended, SuspendedMessage);
        var start = req.Start;
        var end = start.AddMinutes(service.DurationMinutes);
        var (timingError, timingMessage) = CheckTiming(service, start, rules.Now);
        // REZ-12: ileri tarih sınırı müşterinin kendi rezervasyonu içindir; personelin açtığı seri (ör. 8 haftalık tedavi) aşabilir.
        if (timingError == BookingError.TooFar && seriesId is not null) timingError = BookingError.None;
        if (timingError != BookingError.None)
            return BookingResult.Fail(timingError, timingMessage!);

        await using var tx = useLocking ? await db.Database.BeginTransactionAsync(ct) : null;

        var candidateIds = await GetCandidateResourceIdsAsync(tenantId, service, req.PreferredResourceIds, ct);
        if (candidateIds.Count == 0)
            return BookingResult.Fail(BookingError.NoAvailableResource, "Uygun kaynak yok.");

        if (useLocking)
            await LockResourcesAsync(candidateIds, ct);

        // Kilit alındıktan SONRA güncel durumu oku. Bekleme listesinde bu kişiye ayrılmış saat onun için boş sayılır.
        var ctx = await LoadContextAsync(tenantId, candidateIds, start, end, ct,
            exempt: new HoldExemption(PhoneKey(req.CustomerPhone), service.Id));
        var assignment = TryAssign(service, start, end, ctx);
        if (assignment is null)
            return BookingResult.Fail(BookingError.NoAvailableResource, "Seçilen saat dolu veya çalışma saatleri dışında.");

        if (consent is not null && await DailyLimitErrorAsync(tenantId, req.CustomerPhone, start, rules.MaxPerPhonePerDay, null, useLocking, ct) is { } limit)
            return BookingResult.Fail(BookingError.DailyLimit, limit);

        var email = Api.Validation.Clean(req.CustomerEmail) is { } e ? Api.Validation.NormalizeEmail(e) : null;
        // HİZ-07: onay gerektiren hizmette müşteri talebi "Onay bekliyor" olur ve kapasiteyi tutar; personel girişi doğrudan onaylıdır.
        var pending = service.RequiresApproval && consent is not null;
        var customer = await UpsertCustomerAsync(tenantId, req.CustomerName.Trim(), req.CustomerPhone.Trim(), email, ct);
        var booking = new Domain.Booking
        {
            SeriesId = seriesId,
            PackageId = await PickPackageAsync(tenantId, customer, service.Id, start, useLocking, ct),
            Status = pending ? BookingStatus.Pending : BookingStatus.Confirmed,
            TenantId = tenantId,
            ServiceId = service.Id,
            Price = service.Price,
            Start = start,
            End = end,
            CustomerName = req.CustomerName.Trim(),
            CustomerPhone = req.CustomerPhone.Trim(),
            CustomerEmail = email,
            Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(),
            Code = BookingCode.New(),
            WhatsAppConsentAt = req.WhatsAppConsent ? clock.GetUtcNow().UtcDateTime : null,
            Customer = customer,
            Resources = assignment.Select(a => new BookingResource { ResourceId = a.ResourceId, Quantity = a.Quantity }).ToList()
        };
        db.Bookings.Add(booking);
        // Rıza kaydı ve onay bildirimi rezervasyonla aynı SaveChanges'ta: biri olmadan diğeri oluşmaz.
        if (consent is not null)
            db.Consents.Add(new Consent { TenantId = tenantId, Booking = booking, TextVersion = consent.TextVersion, IpAddress = consent.IpAddress });
        await notifications.EnqueueAsync(booking, pending ? NotificationKind.BookingPending : NotificationKind.BookingCreated, ct);
        await db.SaveChangesAsync(ct);
        // REZ-11: bu kişi bu gün için bekleme listesindeyse kaydı kapanır (aynı işlemde).
        var day = DateOnly.FromDateTime(start);
        var phoneKey = PhoneKey(booking.CustomerPhone);
        await db.WaitlistEntries
            .Where(w => w.TenantId == tenantId && w.ServiceId == service.Id && w.Date == day && w.PhoneKey == phoneKey && w.Status != WaitlistStatus.Booked)
            .ExecuteUpdateAsync(u => u.SetProperty(w => w.Status, WaitlistStatus.Booked), ct);
        // Webhook gövdesi rezervasyon numarasını içerdiği için kayıttan sonra eklenir; aynı işlem içinde kalır
        // (commit'ten önce), yani rezervasyon ve webhook ya birlikte kaydedilir ya hiç.
        await webhooks.EnqueueAsync(booking, Integrations.WebhookEvents.BookingCreated, ct);
        // Masaüstü bildirimi yalnızca müşterinin kendi rezervasyonu için: rıza yalnızca girişsiz müşteriden gelir
        // (personel ve API anahtarı rızasız çağırır). Webhook gibi aynı işlem içinde, commit'ten önce.
        if (consent is not null)
            db.PanelEvents.Add(new PanelEvent { TenantId = tenantId, BookingId = booking.Id,
                Kind = pending ? PanelEventKind.BookingPending : PanelEventKind.BookingCreated });
        if (db.ChangeTracker.HasChanges()) await db.SaveChangesAsync(ct);

        if (tx is not null)
            await tx.CommitAsync(ct);

        return BookingResult.Ok(booking);
    }

    /// <summary>İşletme tarafından iptal: iptal politikası (K10) uygulanmaz. Müşteriye iptal bildirimi gider (BİL-01).</summary>
    public async Task<bool> CancelAsync(int tenantId, int bookingId, CancellationToken ct = default)
    {
        var booking = await db.Bookings.Include(b => b.Service).Include(b => b.Resources).ThenInclude(r => r.Resource)
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == bookingId && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending), ct);
        if (booking is null) return false;
        booking.Status = BookingStatus.Cancelled;
        await EnqueueCancelNoticeAsync(tenantId, booking, ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        return true;
    }

    /// <summary>Geçmiş rezervasyonun iptali için müşteriye mesaj gitmez.</summary>
    private async Task EnqueueCancelNoticeAsync(int tenantId, Domain.Booking booking, CancellationToken ct)
    {
        // Webhook her iptalde gider (işletmenin sistemi geçmiş kaydı da güncellesin); müşteriye mesaj yalnızca ileri tarihliyse.
        await webhooks.EnqueueAsync(booking, Integrations.WebhookEvents.BookingCancelled, ct);
        if (booking.Start > await NowAsync(tenantId, ct))
            await notifications.EnqueueAsync(booking, NotificationKind.BookingCancelled, ct);
    }

    // ---------------------------------------------------------------------------------
    // REZ-07: saat değiştirme
    // ---------------------------------------------------------------------------------

    /// <summary>İşletme tarafından saat değiştirme (personel). İptal politikası uygulanmaz.</summary>
    public Task<BookingResult> RescheduleAsync(int tenantId, int bookingId, DateTime newStart, List<int>? preferredResourceIds,
        CancellationToken ct = default) =>
        WithRetry(() => RescheduleCoreAsync(tenantId, bookingId, newStart, preferredResourceIds, byCustomer: false, ct), ct);

    /// <summary>
    /// Müşterinin kod + telefonla saat değiştirmesi. Değişiklik bir iptal sayıldığı için hizmetin iptal süresi (K10)
    /// geçmemiş olmalı; yeni saatte günlük telefon sınırı (REZ-10) uygulanır.
    /// </summary>
    public async Task<BookingResult> CustomerRescheduleAsync(int tenantId, string? code, string? phone, DateTime newStart,
        int? preferredResourceId = null, CancellationToken ct = default)
    {
        var booking = await FindForCustomerAsync(tenantId, code, phone, ct);
        if (booking is null || !IsActiveStatus(booking.Status))
            return BookingResult.Fail(BookingError.NotFound, "Rezervasyon bulunamadı.");
        if (!CanCustomerCancel(booking.Service!, booking.Start, await NowAsync(tenantId, ct)))
            return BookingResult.Fail(BookingError.TooLate, "Değişiklik süresi geçti. Lütfen işletmeyle iletişime geçin.");
        // Widget, müşterinin seçtiği kaynağı (ör. doktor) gönderir; yalnızca rezervasyonun mevcut kaynaklarından biri
        // olabilir. Diğer türler (oda gibi) yeniden atanır.
        if (preferredResourceId is { } pr && booking.Resources.All(r => r.ResourceId != pr))
            return BookingResult.Fail(BookingError.InvalidRequest, "Rezervasyon bu kaynakla yapılmamış.");
        var keep = preferredResourceId is { } p ? new List<int> { p } : null;
        db.ChangeTracker.Clear();
        return await WithRetry(() => RescheduleCoreAsync(tenantId, booking.Id, newStart, keep, byCustomer: true, ct), ct);
    }

    private async Task<BookingResult> WithRetry(Func<Task<BookingResult>> action, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await action();
            }
            catch (Exception ex) when (IsDeadlock(ex) && attempt < MaxDeadlockRetries)
            {
                logger.LogWarning("Deadlock, saat değişikliği yeniden deneniyor ({Attempt})", attempt);
                db.ChangeTracker.Clear();
                await Task.Delay(Random.Shared.Next(20, 80), ct);
            }
        }
    }

    /// <summary>
    /// Saat değişikliği tek işlemde: rezervasyon kilitlenir, yeni saat için kaynaklar kilitlenip yeniden atanır,
    /// rezervasyonun kendi eski kullanımı hesaba katılmaz (15 dk kaydırmak mümkündür). Yeni saat uygun değilse
    /// hiçbir şey değişmez. Rezervasyon kaydı ve kodu aynı kalır; müşteriye "saat değişti" bildirimi gider ve
    /// hatırlatma yeni saate göre yeniden planlanır.
    /// </summary>
    private async Task<BookingResult> RescheduleCoreAsync(int tenantId, int bookingId, DateTime newStart, List<int>? preferred,
        bool byCustomer, CancellationToken ct)
    {
        var rules = await RulesAsync(tenantId, ct);
        if (rules.Suspended)
            return BookingResult.Fail(BookingError.TenantSuspended, SuspendedMessage);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT [Id] FROM [Bookings] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {bookingId}", ct);
        var booking = await db.Bookings.FirstOrDefaultAsync(
            b => b.TenantId == tenantId && b.Id == bookingId && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending), ct);
        if (booking is null)
            return BookingResult.Fail(BookingError.NotFound, "Saati değiştirilebilecek onaylı rezervasyon bulunamadı.");
        if (booking.Start <= rules.Now)
            return BookingResult.Fail(BookingError.InPast, "Başlamış veya geçmiş rezervasyonun saati değiştirilemez.");

        var service = await LoadServiceAsync(tenantId, booking.ServiceId, ct);
        if (service is null)
            return BookingResult.Fail(BookingError.InvalidRequest, "Bu hizmet artık sunulmuyor; yeni rezervasyon oluşturun.");
        var newEnd = newStart.AddMinutes(service.DurationMinutes);
        var (timingError, timingMessage) = CheckTiming(service, newStart, rules.Now);
        if (timingError != BookingError.None)
            return BookingResult.Fail(timingError, timingMessage!);
        if (newStart == booking.Start && preferred is not { Count: > 0 })
            return BookingResult.Fail(BookingError.InvalidRequest, "Yeni saat mevcut saatle aynı.");

        var candidateIds = await GetCandidateResourceIdsAsync(tenantId, service, preferred, ct);
        if (candidateIds.Count == 0)
            return BookingResult.Fail(BookingError.NoAvailableResource, "Uygun kaynak yok.");
        await LockResourcesAsync(candidateIds, ct);
        var ctx = await LoadContextAsync(tenantId, candidateIds, newStart, newEnd, ct, excludeBookingId: booking.Id);
        var assignment = TryAssign(service, newStart, newEnd, ctx);
        if (assignment is null)
            return BookingResult.Fail(BookingError.NoAvailableResource, "Seçilen saat dolu veya çalışma saatleri dışında.");

        if (byCustomer && newStart.Date != booking.Start.Date
            && await DailyLimitErrorAsync(tenantId, booking.CustomerPhone, newStart, rules.MaxPerPhonePerDay, booking.Id, true, ct) is { } limit)
            return BookingResult.Fail(BookingError.DailyLimit, limit);

        // Eski kaynak kullanımı ve eski saate göre planlanmış hatırlatma silinir.
        await db.BookingResources.Where(r => r.BookingId == booking.Id).ExecuteDeleteAsync(ct);
        await db.NotificationLogs.Where(l => l.BookingId == booking.Id && l.Kind == NotificationKind.Reminder).ExecuteDeleteAsync(ct);

        booking.Start = newStart;
        booking.End = newEnd;
        booking.Resources = assignment.Select(a => new BookingResource { BookingId = booking.Id, ResourceId = a.ResourceId, Quantity = a.Quantity }).ToList();
        await notifications.EnqueueAsync(booking, NotificationKind.BookingRescheduled, ct);
        await webhooks.EnqueueAsync(booking, Integrations.WebhookEvents.BookingRescheduled, ct);
        if (byCustomer)
            db.PanelEvents.Add(new PanelEvent { TenantId = tenantId, BookingId = booking.Id, Kind = PanelEventKind.BookingRescheduled });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return BookingResult.Ok(booking);
    }

    /// <summary>
    /// REZ-10: aynı telefonla o güne ayrılmış (iptal edilmemiş) rezervasyon sayısı sınıra ulaştıysa hata mesajı.
    /// Aynı telefondan eş zamanlı iki istek sınırı aşmasın diye telefon için bir uygulama kilidi alınır
    /// (kaynak kilitleri farklı kaynaklarda olabilir).
    /// </summary>
    private async Task<string?> DailyLimitErrorAsync(int tenantId, string phone, DateTime start, int max, int? excludeBookingId,
        bool useLocking, CancellationToken ct)
    {
        if (max <= 0) return null;
        var key = PhoneKey(phone);
        if (useLocking)
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"EXEC sp_getapplock @Resource = {$"openslot:phone:{tenantId}:{key}"}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000", ct);
        var day = start.Date;
        var count = await db.Bookings.CountAsync(b => b.TenantId == tenantId && b.Status != BookingStatus.Cancelled
                                                       && b.Customer!.PhoneKey == key && b.Start >= day && b.Start < day.AddDays(1)
                                                       && (excludeBookingId == null || b.Id != excludeBookingId), ct);
        return count >= max ? $"Aynı telefon numarasıyla bir günde en fazla {max} rezervasyon yapılabilir." : null;
    }

    /// <summary>
    /// MÜŞ-01: rezervasyonu telefon numarasıyla müşteri kartına bağlar; kart yoksa oluşturur.
    /// Ad ve telefon son girilen biçimiyle güncellenir; e-posta yalnızca verildiyse değişir.
    /// </summary>
    private async Task<Customer> UpsertCustomerAsync(int tenantId, string name, string phone, string? email, CancellationToken ct)
    {
        var key = PhoneKey(phone);
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.TenantId == tenantId && c.PhoneKey == key, ct);
        if (customer is null)
        {
            customer = new Customer { TenantId = tenantId, PhoneKey = key };
            db.Customers.Add(customer);
        }
        customer.Name = name;
        customer.Phone = phone;
        if (email is not null) customer.Email = email;
        return customer;
    }

    /// <summary>
    /// REZ-09: müşterinin kendi rezervasyonu. Kod ve telefon birlikte eşleşmeli; eşleşmezse null döner
    /// ve hangisinin yanlış olduğu söylenmez (başkasının rezervasyonunun varlığı sızdırılmaz).
    /// </summary>
    public async Task<Domain.Booking?> FindForCustomerAsync(int tenantId, string? code, string? phone, CancellationToken ct = default)
    {
        var normalized = BookingCode.Normalize(code);
        if (normalized.Length == 0 || normalized.Length > 12) return null;
        var booking = await db.Bookings.Include(b => b.Service)
            .Include(b => b.Resources).ThenInclude(r => r.Resource)
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Code == normalized, ct);
        return booking is not null && PhonesMatch(booking.CustomerPhone, phone) ? booking : null;
    }

    /// <summary>Müşterinin şu an iptal edebilip edemeyeceği (onaylı ve K10 süresi geçmemiş).</summary>
    public async Task<bool> CanCustomerCancelAsync(int tenantId, Domain.Booking booking, CancellationToken ct = default) =>
        IsActiveStatus(booking.Status) && CanCustomerCancel(booking.Service!, booking.Start, await NowAsync(tenantId, ct));

    /// <summary>
    /// Müşteri tarafından iptal (REZ-09). Kod ve telefon eşleşmeli, iptal süresi (K10) geçmemiş olmalı.
    /// </summary>
    public async Task<CancelOutcome> CustomerCancelAsync(int tenantId, string? code, string? phone, CancellationToken ct = default)
    {
        var booking = await FindForCustomerAsync(tenantId, code, phone, ct);
        if (booking is null || !IsActiveStatus(booking.Status))
            return CancelOutcome.NotFound;

        if (!CanCustomerCancel(booking.Service!, booking.Start, await NowAsync(tenantId, ct)))
            return CancelOutcome.TooLate;

        booking.Status = BookingStatus.Cancelled;
        await EnqueueCancelNoticeAsync(tenantId, booking, ct);
        db.PanelEvents.Add(new PanelEvent { TenantId = tenantId, BookingId = booking.Id, Kind = PanelEventKind.BookingCancelled });
        await db.SaveChangesAsync(ct);
        return CancelOutcome.Cancelled;
    }

    /// <summary>REZ-08: durum değiştirme. Bulunamazsa found=false; kural ihlalinde error dolu döner.</summary>
    public async Task<(bool Found, string? Error)> UpdateStatusAsync(int tenantId, int bookingId, BookingStatus target, CancellationToken ct = default)
    {
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == bookingId, ct);
        if (booking is null) return (false, null);

        var error = CheckStatusChange(booking.Status, target, booking.Start, await NowAsync(tenantId, ct));
        if (error is not null) return (true, error);

        booking.Status = target;
        await db.SaveChangesAsync(ct);
        return (true, null);
    }

    /// <summary>Kapasiteyi tutan, henüz sonuçlanmamış durumlar: onaylı ve onay bekleyen (HİZ-07).</summary>
    public static bool IsActiveStatus(BookingStatus s) => s is BookingStatus.Confirmed or BookingStatus.Pending;

    /// <summary>
    /// HİZ-07: onay bekleyen talebi onayla veya reddet. null = bulunamadı, false = durum uygun değil.
    /// Onayda müşteriye onay bildirimi ve booking.confirmed webhook'u; retde iptal bildirimi ve booking.cancelled gider.
    /// Rezervasyon satırı kilitlenir: aynı anda müşteri iptali veya ikinci bir karar çakışmaz.
    /// </summary>
    public async Task<bool?> DecideAsync(int tenantId, int bookingId, bool approve, string? reason, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT [Id] FROM [Bookings] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {bookingId}", ct);
        var booking = await db.Bookings.Include(b => b.Service).Include(b => b.Resources).ThenInclude(r => r.Resource)
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == bookingId, ct);
        if (booking is null) return null;
        if (booking.Status != BookingStatus.Pending) return false;

        if (approve)
        {
            if (booking.Start <= await NowAsync(tenantId, ct)) return false; // saati geçmiş talep onaylanmaz, reddedilir
            booking.Status = BookingStatus.Confirmed;
            await notifications.EnqueueAsync(booking, NotificationKind.BookingCreated, ct);
            await webhooks.EnqueueAsync(booking, Integrations.WebhookEvents.BookingConfirmed, ct);
        }
        else
        {
            booking.Status = BookingStatus.Cancelled;
            booking.CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            await EnqueueCancelNoticeAsync(tenantId, booking, ct);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    /// <summary>HİZ-08: saati gelince onaylanmamış talebin iptal nedeni (panelde ve rezervasyon ayrıntısında görünür).</summary>
    public const string PendingExpiredReason = "Saati gelene kadar onaylanmadığı için otomatik olarak kapatıldı.";

    /// <summary>
    /// HİZ-08: saati gelmiş (başlangıcı geçmiş) ve hâlâ onay bekleyen talepleri iptal eder. Bu talepler artık onaylanamaz
    /// (<see cref="DecideAsync"/>); kapasiteyi boşuna tutmasınlar ve müşteri cevapsız kalmasın diye müşteriye iptal mesajı,
    /// işletmenin sistemine booking.cancelled webhook'u gider. Her talep satır kilidiyle ayrı işlenir: aynı anda gelen
    /// personel kararıyla çakışmaz. Dönen değer: kapatılan talep sayısı.
    /// </summary>
    public async Task<int> ExpireOverduePendingAsync(int tenantId, CancellationToken ct = default)
    {
        var now = await NowAsync(tenantId, ct);
        var ids = await db.Bookings.AsNoTracking()
            .Where(b => b.TenantId == tenantId && b.Status == BookingStatus.Pending && b.Start <= now)
            .OrderBy(b => b.Start).Select(b => b.Id).Take(200).ToListAsync(ct);
        var expired = 0;
        foreach (var id in ids)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT [Id] FROM [Bookings] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}", ct);
            var booking = await db.Bookings.Include(b => b.Service).Include(b => b.Resources).ThenInclude(r => r.Resource)
                .FirstOrDefaultAsync(b => b.Id == id && b.TenantId == tenantId, ct);
            if (booking is { Status: BookingStatus.Pending } && booking.Start <= now)
            {
                booking.Status = BookingStatus.Cancelled;
                booking.CancelReason = PendingExpiredReason;
                await webhooks.EnqueueAsync(booking, Integrations.WebhookEvents.BookingCancelled, ct);
                // Saat geçmiş olsa da mesaj gider: müşteri talebine hiç cevap almamıştı.
                await notifications.EnqueueAsync(booking, NotificationKind.BookingCancelled, ct);
                await db.SaveChangesAsync(ct);
                expired++;
            }
            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
        if (expired > 0) logger.LogInformation("İşletme {TenantId}: saati geçen {Count} onay talebi kapatıldı", tenantId, expired);
        return expired;
    }

    /// <summary>
    /// Yalnızca Tamamlandı ve Gelmedi işaretlenebilir; ikisi arasında düzeltme yapılabilir.
    /// Onaylı'ya geri dönüş yoktur: o arada başka rezervasyon alınmış olabilir ve kapasite aşılır.
    /// İptal için ayrı uç nokta kullanılır.
    /// </summary>
    public static string? CheckStatusChange(BookingStatus current, BookingStatus target, DateTime start, DateTime now)
    {
        if (target is not (BookingStatus.Completed or BookingStatus.NoShow))
            return "Yalnızca 'Tamamlandı' veya 'Gelmedi' olarak işaretlenebilir. İptal için iptal işlemini kullanın.";
        if (current == BookingStatus.Cancelled)
            return "İptal edilmiş rezervasyonun durumu değiştirilemez.";
        if (current == BookingStatus.Pending)
            return "Onay bekleyen talep önce onaylanmalı.";
        if (start > now)
            return "Rezervasyon saati gelmeden 'Tamamlandı' veya 'Gelmedi' işaretlenemez.";
        return null;
    }

    /// <summary>
    /// Telefonları biçimden bağımsız karşılaştırır: "0555 111 22 33", "+90 555 111 22 33" ve "5551112233" aynıdır.
    /// Yalnızca rakamlar alınır, 10 haneden uzunsa ülke/şehir öneki atılıp son 10 hane karşılaştırılır.
    /// </summary>
    public static bool PhonesMatch(string? a, string? b)
    {
        var na = PhoneKey(a);
        return na.Length >= 7 && na == PhoneKey(b);
    }

    /// <summary>
    /// MÜŞ-01: müşteri eşleştirme anahtarı. Yalnızca rakamlar; 10 haneden uzunsa son 10 hane
    /// ("+90 555 111 22 33" ve "0555 111 22 33" → "5551112233").
    /// </summary>
    public static string PhoneKey(string? phone)
    {
        var digits = new string((phone ?? "").Where(char.IsDigit).ToArray());
        return digits.Length > 10 ? digits[^10..] : digits;
    }

    // ---------------------------------------------------------------------------------
    // Müsaitlik
    // ---------------------------------------------------------------------------------

    /// <param name="preferredResourceId">WİD-02: müşteri belirli bir kaynak seçtiyse o türde yalnızca o kullanılır.</param>
    public async Task<List<SlotDto>?> GetAvailabilityAsync(int tenantId, int serviceId, DateOnly date,
        int? preferredResourceId = null, CancellationToken ct = default)
    {
        var days = await GetSlotsByDayAsync(tenantId, serviceId, date, date, preferredResourceId, firstOnly: false, ct);
        return days?.GetValueOrDefault(date) ?? (days is null ? null : new());
    }

    /// <summary>
    /// Widget'ın aylık takvimi için: aralıktaki (from ve to dahil) en az bir boş saati olan günler.
    /// Tek sorgu turuyla tüm aralığın bağlamı yüklenir; her gün için ilk boş saat bulununca o gün geçilir.
    /// </summary>
    public async Task<List<DateOnly>?> GetAvailableDaysAsync(int tenantId, int serviceId, DateOnly from, DateOnly to,
        int? preferredResourceId = null, CancellationToken ct = default)
    {
        var days = await GetSlotsByDayAsync(tenantId, serviceId, from, to, preferredResourceId, firstOnly: true, ct);
        return days?.Where(kv => kv.Value.Count > 0).Select(kv => kv.Key).OrderBy(d => d).ToList();
    }

    /// <summary>
    /// REZ-11: aralıktaki "dolu" günler: çalışma saatleri ve kurallar (K8–K11, özel günler) açısından boş saat olabilirdi
    /// ama rezervasyonlar yüzünden kalmadı. Kapalı günler (çalışma saati yok, tatil) dahil değildir.
    /// </summary>
    public async Task<List<DateOnly>?> GetFullDaysAsync(int tenantId, int serviceId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var service = await LoadServiceAsync(tenantId, serviceId, ct);
        if (service is null) return null;
        var candidateIds = await GetCandidateResourceIdsAsync(tenantId, service, null, ct);
        if (candidateIds.Count == 0 || to < from) return [];

        var ctx = await LoadContextAsync(tenantId, candidateIds, from.ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue), ct);
        var empty = new EngineContext
        {
            Resources = ctx.Resources,
            Usage = Array.Empty<(int, (DateTime, DateTime, int))>().ToLookup(x => x.Item1, x => x.Item2),
            TimeOffs = ctx.TimeOffs,
            SpecialHours = ctx.SpecialHours
        };
        var now = await NowAsync(tenantId, ct);
        var full = new List<DateOnly>();
        for (var date = from; date <= to; date = date.AddDays(1))
            if (SlotsForDay(service, ctx, date, now, firstOnly: true).Count == 0
                && SlotsForDay(service, empty, date, now, firstOnly: true).Count > 0)
                full.Add(date);
        return full;
    }

    private async Task<Dictionary<DateOnly, List<SlotDto>>?> GetSlotsByDayAsync(int tenantId, int serviceId,
        DateOnly from, DateOnly to, int? preferredResourceId, bool firstOnly, CancellationToken ct)
    {
        var service = await LoadServiceAsync(tenantId, serviceId, ct);
        if (service is null) return null;

        var result = new Dictionary<DateOnly, List<SlotDto>>();
        var preferred = preferredResourceId is { } p ? new List<int> { p } : null;
        var candidateIds = await GetCandidateResourceIdsAsync(tenantId, service, preferred, ct);
        if (candidateIds.Count == 0 || to < from) return result;

        var rangeStart = from.ToDateTime(TimeOnly.MinValue);
        var ctx = await LoadContextAsync(tenantId, candidateIds, rangeStart, to.AddDays(1).ToDateTime(TimeOnly.MinValue), ct);
        var now = await NowAsync(tenantId, ct);

        for (var date = from; date <= to; date = date.AddDays(1))
            result[date] = SlotsForDay(service, ctx, date, now, firstOnly);
        return result;
    }

    /// <summary>Bir günün boş başlangıç saatleri. Rezervasyon oluştururken kullanılan TryAssign ile aynı kural.</summary>
    private static List<SlotDto> SlotsForDay(Service service, EngineContext ctx, DateOnly date, DateTime now, bool firstOnly)
    {
        var slots = new List<SlotDto>();
        var todays = ctx.Resources.Values
            .SelectMany(r => HoursOn(ctx, r, date)) // ÇAL-05: özel günler dahil
            .ToList();
        if (todays.Count == 0) return slots;

        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var from = dayStart + todays.Min(w => w.Start).ToTimeSpan();
        var to = dayStart + todays.Max(w => w.End).ToTimeSpan();

        for (var s = from; s.AddMinutes(service.DurationMinutes) <= to; s = s.AddMinutes(service.SlotStepMinutes))
        {
            if (CheckTiming(service, s, now).Error != BookingError.None) continue; // K8, K9
            var e = s.AddMinutes(service.DurationMinutes);
            if (TryAssign(service, s, e, ctx) is not null)
            {
                slots.Add(new SlotDto(s, e));
                if (firstOnly) break;
            }
        }
        return slots;
    }

    // ---------------------------------------------------------------------------------
    // REZ-13: bekleme listesinde süreli yer ayırma
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Bekleme kaydı için o günün ilk boş saatini <paramref name="holdFor"/> süreyle ayırır. Rezervasyonla aynı kilit
    /// ve kural kullanılır; ayrılan saat başkasına (widget dahil) dolu görünür. Kayıt hâlâ "Bekliyor" değilse ya da
    /// boş saat yoksa null döner. Son onay anı saatin başlangıcını geçmez. SaveChanges'ı çağıran yapar (bildirimle birlikte).
    /// </summary>
    public async Task<WaitlistHold?> TryHoldForWaitlistAsync(WaitlistEntry entry, TimeSpan holdFor, CancellationToken ct = default)
    {
        var service = await LoadServiceAsync(entry.TenantId, entry.ServiceId, ct);
        if (service is null || service.Requirements.Count == 0) return null;
        var rules = await RulesAsync(entry.TenantId, ct);
        if (rules.Suspended) return null;

        var candidateIds = await GetCandidateResourceIdsAsync(entry.TenantId, service, null, ct);
        if (candidateIds.Count == 0) return null;
        await LockResourcesAsync(candidateIds, ct);

        var dayStart = entry.Date.ToDateTime(TimeOnly.MinValue);
        var ctx = await LoadContextAsync(entry.TenantId, candidateIds, dayStart, dayStart.AddDays(1), ct);
        var slot = SlotsForDay(service, ctx, entry.Date, rules.Now, firstOnly: true).FirstOrDefault();
        if (slot is null) return null;
        var assignment = TryAssign(service, slot.Start, slot.End, ctx);
        if (assignment is null) return null;

        var tz = await db.Tenants.AsNoTracking().Where(t => t.Id == entry.TenantId).Select(t => t.TimeZone).FirstAsync(ct);
        var zone = TenantTime.Find(tz) ?? TimeZoneInfo.Utc;
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(slot.Start, DateTimeKind.Unspecified), zone);
        var until = nowUtc + holdFor < startUtc ? nowUtc + holdFor : startUtc;
        var token = Signup.SignupTokens.NewShortToken();

        var claimed = await db.WaitlistEntries
            .Where(w => w.Id == entry.Id && w.Status == WaitlistStatus.Waiting)
            .ExecuteUpdateAsync(u => u
                .SetProperty(w => w.Status, WaitlistStatus.Offered)
                .SetProperty(w => w.NotifiedAt, nowUtc)
                .SetProperty(w => w.HoldStart, slot.Start)
                .SetProperty(w => w.HoldEnd, slot.End)
                .SetProperty(w => w.HoldUntil, until)
                .SetProperty(w => w.HoldResources, FormatHoldResources(assignment))
                .SetProperty(w => w.HoldToken, token), ct);
        return claimed == 1 ? new WaitlistHold(slot.Start, slot.End, until, token) : null;
    }

    public static string FormatHoldResources(IEnumerable<Assignment> assignment) =>
        string.Join(",", assignment.Select(a => $"{a.ResourceId}:{a.Quantity}"));

    public static IEnumerable<(int ResourceId, int Quantity)> ParseHoldResources(string? value)
    {
        if (string.IsNullOrEmpty(value)) yield break;
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var bits = part.Split(':');
            if (bits.Length == 2 && int.TryParse(bits[0], out var id) && int.TryParse(bits[1], out var q) && q > 0)
                yield return (id, q);
        }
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
        /// <summary>K11: kapalı dönemler. ResourceId null ise işletmenin tüm kaynakları kapalıdır.</summary>
        public IReadOnlyList<(int? ResourceId, DateTime Start, DateTime End)> TimeOffs { get; init; } = [];
        /// <summary>ÇAL-05: belirli tarihlerdeki özel çalışma saatleri (bkz. <see cref="WorkingDay"/>).</summary>
        public IReadOnlyList<SpecialHourSlot> SpecialHours { get; init; } = [];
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
                .FirstOrDefault(r => IsWithinWorkingHours(ctx, r, start, end)
                                     && !IsClosed(ctx, r, start, end)
                                     && UsedCapacity(ctx, r, start, end) + reqmt.Quantity <= r.Capacity);

            if (chosen is null) return null;
            used.Add(chosen.Id);
            result.Add(new Assignment(chosen.Id, reqmt.Quantity));
        }
        return result;
    }

    public static bool IsWithinWorkingHours(Resource r, DateTime start, DateTime end) =>
        IsWithinWorkingHours(new EngineContext { Resources = [], Usage = Array.Empty<(int, (DateTime, DateTime, int))>().ToLookup(x => x.Item1, x => x.Item2) }, r, start, end);

    /// <summary>K4 + ÇAL-05: rezervasyonun tamamı kaynağın o günkü (özel gün dahil) çalışma aralıklarından birinde mi?</summary>
    public static bool IsWithinWorkingHours(EngineContext ctx, Resource r, DateTime start, DateTime end)
    {
        if (start.Date != end.Date && end.TimeOfDay != TimeSpan.Zero) return false; // gece yarısını aşan rezervasyon (MVP dışı)
        var s = TimeOnly.FromDateTime(start);
        var e = end.TimeOfDay == TimeSpan.Zero && end > start ? TimeOnly.MaxValue : TimeOnly.FromDateTime(end);
        return HoursOn(ctx, r, DateOnly.FromDateTime(start)).Any(w => w.Start <= s && e <= w.End);
    }

    public static IReadOnlyList<(TimeOnly Start, TimeOnly End)> HoursOn(EngineContext ctx, Resource r, DateOnly date) =>
        WorkingDay.Intervals(r.Id, r.WorkingHours.Select(w => (w.DayOfWeek, w.StartTime, w.EndTime)), date, ctx.SpecialHours);

    /// <summary>K11: kaynak (veya tüm işletme) bu aralıkla kesişen bir kapalı dönemde mi? Bitiş anı dahil değil (K1).</summary>
    public static bool IsClosed(EngineContext ctx, Resource r, DateTime start, DateTime end) =>
        ctx.TimeOffs.Any(t => (t.ResourceId is null || t.ResourceId == r.Id) && t.Start < end && t.End > start);

    /// <summary>
    /// K8 + K9: başlangıç zamanı geçmişte mi, minimum önceden rezervasyon süresinden yakın mı,
    /// maksimum ileri tarihten sonra mı? MaxAdvanceDays = 30 ise bugünden 30 gün sonrasının sonuna kadar alınabilir.
    /// </summary>
    public static (BookingError Error, string? Message) CheckTiming(Service s, DateTime start, DateTime now)
    {
        if (start < now)
            return (BookingError.InPast, "Geçmiş bir saate rezervasyon yapılamaz.");
        if (s.MinNoticeMinutes > 0 && start < now.AddMinutes(s.MinNoticeMinutes))
            return (BookingError.TooSoon, $"Bu hizmet için en az {FormatMinutes(s.MinNoticeMinutes)} önceden rezervasyon yapılmalı.");
        if (s.MaxAdvanceDays is int days && start >= now.Date.AddDays(days + 1))
            return (BookingError.TooFar, $"En fazla {days} gün sonrasına rezervasyon yapılabilir.");
        return (BookingError.None, null);
    }

    /// <summary>K10: müşteri, başlangıca en az CancelNoticeMinutes kalana kadar iptal edebilir.</summary>
    public static bool CanCustomerCancel(Service s, DateTime bookingStart, DateTime now) =>
        bookingStart > now && bookingStart - now >= TimeSpan.FromMinutes(s.CancelNoticeMinutes);

    private static string FormatMinutes(int m) => m % 60 == 0 ? $"{m / 60} saat" : $"{m} dakika";

    /// <summary>
    /// [start, end + tampon) aralığında, kaynağın <b>aynı anda</b> kullanılan en yüksek birim sayısı (sweep line).
    /// Mevcut her rezervasyon tampon süresi kadar uzatılmış kabul edilir (K2). Aralığa değen ama birbiriyle
    /// kesişmeyen rezervasyonlar toplanmaz: 20 kişilik salonda 09:00–10:00'da 15, 10:00–11:00'de 15 kişi varken
    /// 09:30–10:30 için kullanılan en çok 15'tir (eski temkinli hesap 30 der ve gereksiz reddederdi).
    /// Kapasitesi 1 olan kaynakta sonuç değişmez: kesişen herhangi bir rezervasyon varsa doludur.
    /// </summary>
    public static int UsedCapacity(EngineContext ctx, Resource r, DateTime start, DateTime end)
    {
        var buffer = TimeSpan.FromMinutes(r.BufferMinutes);
        return PeakUsage(ctx.Usage[r.Id].Select(u => (u.Start, u.End + buffer, u.Quantity)), start, end + buffer);
    }

    /// <summary>
    /// Sweep line: aralıkları [from, to) penceresine kırpar, her başlangıçta +miktar, her bitişte −miktar olay üretir,
    /// zamana göre sıralayıp (aynı anda biten önce: aralıklar yarı açık, K1) akan toplamın en yüksek değerini döner.
    /// O(n log n). Saf fonksiyon.
    /// </summary>
    public static int PeakUsage(IEnumerable<(DateTime Start, DateTime End, int Quantity)> intervals, DateTime from, DateTime to)
    {
        var events = new List<(DateTime At, int Delta)>();
        foreach (var (s, e, q) in intervals)
        {
            var cs = s > from ? s : from;
            var ce = e < to ? e : to;
            if (cs >= ce || q <= 0) continue; // pencereyle kesişmiyor
            events.Add((cs, q));
            events.Add((ce, -q));
        }
        events.Sort((a, b) => a.At != b.At ? a.At.CompareTo(b.At) : a.Delta.CompareTo(b.Delta));

        int current = 0, peak = 0;
        foreach (var (_, delta) in events)
        {
            current += delta;
            if (current > peak) peak = current;
        }
        return peak;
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
        // Ücretsiz pakette her türün yalnızca ilk aktif kaynağı yeni randevu alır.
        var locked = await Plans.PlanAccess.LockedResourcesAsync(db, clock, tenantId, ct);
        candidates.RemoveAll(c => locked.Contains(c.Id));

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
    /// <summary>
    /// PKT-01: müşterinin bu hizmette kullanılabilir hakkı kalan paketi (yoksa null). Önce hizmete özel paket, sonra
    /// süresi en erken dolan. Aynı müşterinin eşzamanlı iki rezervasyonu son hakkı iki kez düşmesin diye paket satırı kilitlenir.
    /// </summary>
    private async Task<int?> PickPackageAsync(int tenantId, Customer customer, int serviceId, DateTime start, bool useLocking, CancellationToken ct)
    {
        if (customer.Id == 0) return null;
        var day = DateOnly.FromDateTime(start);
        var candidates = (await db.CustomerPackages.AsNoTracking()
                .Where(p => p.TenantId == tenantId && p.CustomerId == customer.Id && (p.ServiceId == null || p.ServiceId == serviceId)
                            && (p.ExpiresOn == null || p.ExpiresOn >= day))
                .Select(p => new { p.Id, p.ServiceId, p.ExpiresOn }).ToListAsync(ct))
            .OrderBy(p => p.ServiceId is null).ThenBy(p => p.ExpiresOn ?? DateOnly.MaxValue).ThenBy(p => p.Id);
        foreach (var p in candidates)
        {
            if (useLocking)
                await db.Database.SqlQueryRaw<int>(
                    "SELECT [Id] AS [Value] FROM [CustomerPackages] WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE [Id] = @p0",
                    new SqlParameter("@p0", p.Id)).ToListAsync(ct);
            var left = await db.CustomerPackages.Where(x => x.Id == p.Id)
                .Select(x => x.Sessions - x.Bookings.Count(b => b.Status != BookingStatus.Cancelled)).FirstAsync(ct);
            if (left > 0) return p.Id;
        }
        return null;
    }

    private async Task LockResourcesAsync(List<int> resourceIds, CancellationToken ct)
    {
        var parameters = resourceIds.Select((id, i) => new SqlParameter($"@p{i}", id)).ToArray<object>();
        var inList = string.Join(", ", resourceIds.Select((_, i) => $"@p{i}"));
        var sql = $"SELECT [Id] AS [Value] FROM [Resources] WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE [Id] IN ({inList}) ORDER BY [Id]";
        await db.Database.SqlQueryRaw<int>(sql, parameters).ToListAsync(ct);
    }

    private async Task<EngineContext> LoadContextAsync(int tenantId, List<int> resourceIds, DateTime from, DateTime to, CancellationToken ct,
        int? excludeBookingId = null, HoldExemption? exempt = null)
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
                         && (br.Booking!.Status == BookingStatus.Confirmed || br.Booking.Status == BookingStatus.Pending)
                         && (excludeBookingId == null || br.BookingId != excludeBookingId)
                         && br.Booking.Start < windowTo
                         && br.Booking.End > windowFrom)
            .Select(br => new { br.ResourceId, br.Booking!.Start, br.Booking.End, br.Quantity })
            .ToListAsync(ct);
        var used = usage.Select(u => (u.ResourceId, u.Start, u.End, u.Quantity)).ToList();

        // REZ-13: bekleme listesinde süreli ayrılmış saatler de kapasite tutar (süresi dolmamışsa).
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var holds = await db.WaitlistEntries.AsNoTracking()
            .Where(w => w.TenantId == tenantId && w.Status == WaitlistStatus.Offered && w.HoldUntil > nowUtc
                        && w.HoldStart < windowTo && w.HoldEnd > windowFrom)
            .Select(w => new { w.PhoneKey, w.ServiceId, w.HoldStart, w.HoldEnd, w.HoldResources })
            .ToListAsync(ct);
        foreach (var h in holds)
        {
            if (exempt is not null && h.PhoneKey == exempt.PhoneKey && h.ServiceId == exempt.ServiceId) continue;
            foreach (var (rid, qty) in ParseHoldResources(h.HoldResources))
                if (resourceIds.Contains(rid)) used.Add((rid, h.HoldStart!.Value, h.HoldEnd!.Value, qty));
        }

        var timeOffs = await db.TimeOffs.AsNoTracking()
            .Where(t => t.TenantId == tenantId
                        && (t.ResourceId == null || resourceIds.Contains(t.ResourceId.Value))
                        && t.Start < to && t.End > from)
            .Select(t => new { t.ResourceId, t.Start, t.End })
            .ToListAsync(ct);

        var fromDay = DateOnly.FromDateTime(from);
        var toDay = DateOnly.FromDateTime(to);
        var special = await db.SpecialHours.AsNoTracking()
            .Where(x => x.TenantId == tenantId && (x.ResourceId == null || resourceIds.Contains(x.ResourceId.Value))
                        && x.Date >= fromDay && x.Date <= toDay)
            .Select(x => new SpecialHourSlot(x.ResourceId, x.Date, x.StartTime, x.EndTime))
            .ToListAsync(ct);

        return new EngineContext
        {
            Resources = resources,
            Usage = used.ToLookup(u => u.ResourceId, u => (u.Start, u.End, u.Quantity)),
            TimeOffs = timeOffs.Select(t => (t.ResourceId, t.Start, t.End)).ToList(),
            SpecialHours = special
        };
    }

    private static bool IsDeadlock(Exception ex) =>
        ex is SqlException { Number: 1205 } || ex.InnerException is SqlException { Number: 1205 };

    /// <summary>2601/2627: benzersiz index ihlali.</summary>
    private static bool IsUniqueViolation(Exception ex) =>
        (ex as SqlException ?? ex.InnerException as SqlException) is { Number: 2601 or 2627 };
}
