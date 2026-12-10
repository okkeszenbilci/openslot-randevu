using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;

namespace OpenSlot.Api.Data;

/// <summary>
/// Demo işletmeler için gerçekçi rezervasyon geçmişi ve ileri tarihli rezervasyonlar üretir.
/// Her rezervasyon motorun kurallarına uyar: çalışma saati, kapasite, tampon süre ve kapalı dönemler
/// (aynı yardımcı fonksiyonlar kullanılır), yani hiçbir kaynak aşırı rezerve edilmez.
/// Sabit tohumlu Random: aynı gün çalıştırıldığında aynı veri oluşur.
/// </summary>
public sealed class DemoBookingGenerator
{
    private readonly Random rnd;
    private readonly Tenant tenant;
    private readonly DateTime now;           // işletmenin yerel saati
    private readonly DateTime utcNow;
    private readonly TimeZoneInfo zone;
    private readonly List<Resource> resources;
    private readonly List<(int? ResourceId, DateTime Start, DateTime End)> timeOffs;
    private readonly Dictionary<int, List<(DateTime Start, DateTime End, int Quantity)>> usage = new();
    private readonly HashSet<string> codes = new();
    private readonly List<Customer> customers;
    private readonly string[] notes;

    public List<Booking> Bookings { get; } = new();
    public List<Consent> Consents { get; } = new();

    public DemoBookingGenerator(Tenant tenant, IEnumerable<Resource> resources, IEnumerable<TimeOff> timeOffs,
        DateTime utcNow, int seed, int customerCount, string[] notes)
    {
        rnd = new Random(seed);
        this.tenant = tenant;
        this.utcNow = utcNow;
        zone = TenantTime.Find(tenant.TimeZone) ?? TimeZoneInfo.Utc;
        now = TenantTime.LocalNow(new DateTimeOffset(utcNow, TimeSpan.Zero), tenant.TimeZone);
        this.resources = resources.ToList();
        this.timeOffs = timeOffs.Select(t => (t.Resource?.Id ?? t.ResourceId, t.Start, t.End)).ToList();
        this.notes = notes;
        // MÜŞ-01: müşteri kartları telefonla tekilleşir; yaklaşık yarısının e-postası vardır (bildirim gönderilir).
        customers = Enumerable.Range(0, customerCount)
            .Select(_ => (Name: RandomName(), Phone: RandomPhone()))
            .DistinctBy(c => BookingEngine.PhoneKey(c.Phone))
            .Select(c => new Customer
            {
                TenantId = tenant.Id, Name = c.Name, Phone = c.Phone, PhoneKey = BookingEngine.PhoneKey(c.Phone),
                Email = rnd.NextDouble() < 0.45 ? EmailFor(c.Name) : null,
                CreatedAt = utcNow.AddDays(-rnd.Next(60, 400))
            })
            .ToList();
    }

    public DateTime Today => now.Date;

    /// <summary>
    /// Verilen başlangıçta hizmet için kaynak atamaya çalışır; başarılıysa rezervasyon ekler.
    /// <paramref name="preferred"/> verilirse o türdeki kaynaklardan yalnızca o kaynak denenir.
    /// </summary>
    public bool TryBook(Service service, DateTime start, Resource? preferred = null, Customer? customer = null)
    {
        var end = start.AddMinutes(service.DurationMinutes);
        var status = PickStatus(start, end);
        var active = status != BookingStatus.Cancelled;

        var assigned = new List<(Resource Resource, int Quantity)>();
        foreach (var req in service.Requirements)
        {
            var typeId = req.ResourceType!.Id;
            var candidates = resources.Where(r => r.ResourceType!.Id == typeId && r.IsActive && !assigned.Any(a => a.Resource == r))
                .OrderBy(_ => rnd.Next()).ToList();
            if (preferred is not null && preferred.ResourceType!.Id == typeId) candidates = candidates.Where(r => r == preferred).ToList();

            var chosen = candidates.FirstOrDefault(r =>
                BookingEngine.IsWithinWorkingHours(r, start, end)
                && !IsClosed(r, start, end)
                && (!active || Used(r, start, end) + req.Quantity <= r.Capacity));
            if (chosen is null) return false;
            assigned.Add((chosen, req.Quantity));
        }

        var who = customer ?? customers[rnd.Next(customers.Count)];
        var created = CreatedAt(start);
        var booking = new Booking
        {
            TenantId = tenant.Id, Service = service, Start = start, End = end,
            CustomerName = who.Name, CustomerPhone = who.Phone, CustomerEmail = who.Email, Customer = who,
            Note = rnd.NextDouble() < 0.12 ? notes[rnd.Next(notes.Length)] : null,
            Code = NewCode(), Status = status, CreatedAt = created, Price = service.Price
        };
        foreach (var (r, q) in assigned)
        {
            booking.Resources.Add(new BookingResource { Resource = r, Quantity = q });
            if (active) Usage(r).Add((start, end, q));
        }
        Bookings.Add(booking);

        // Widget'tan gelenlerde KVKK onayı vardır; panelden (telefonla) girilenlerde yoktur.
        if (rnd.NextDouble() < 0.7)
            Consents.Add(new Consent { TenantId = tenant.Id, Booking = booking, TextVersion = tenant.PrivacyNoticeVersion, GivenAt = created });
        return true;
    }

    /// <summary>Veritabanında zaten olan bir rezervasyonun kaynak kullanımını hesaba katar (üst üste binmesin).</summary>
    public void Occupy(Resource r, DateTime start, DateTime end, int quantity) => Usage(r).Add((start, end, quantity));

    public double Next() => rnd.NextDouble();
    public int Next(int min, int max) => rnd.Next(min, max);
    public T Pick<T>(IReadOnlyList<T> items) => items[rnd.Next(items.Count)];

    public T Weighted<T>(params (T Item, double Weight)[] items)
    {
        var x = rnd.NextDouble() * items.Sum(i => i.Weight);
        foreach (var (item, w) in items) { if ((x -= w) < 0) return item; }
        return items[^1].Item;
    }

    /// <summary>Doluluk eğrisi: geçmiş günler dolu, ileri tarihler yaklaştıkça dolar.</summary>
    public double Fill(DateTime day, double past)
    {
        var ahead = (day - Today).TotalDays;
        if (ahead <= 0) return past;
        return past * Math.Max(0.15, 1 - ahead / 18.0);
    }

    // ---------------------------------------------------------------- yardımcılar

    private BookingStatus PickStatus(DateTime start, DateTime end)
    {
        var x = rnd.NextDouble();
        if (start > now) return x < 0.07 ? BookingStatus.Cancelled : BookingStatus.Confirmed;
        if (end > now) return BookingStatus.Confirmed;                     // şu an devam ediyor
        if (x < 0.08) return BookingStatus.Cancelled;
        if (x < 0.14) return BookingStatus.NoShow;
        // Bugün biten bazı rezervasyonlar henüz işaretlenmemiştir.
        if (start.Date == Today && x < 0.55) return BookingStatus.Confirmed;
        return BookingStatus.Completed;
    }

    private DateTime CreatedAt(DateTime localStart)
    {
        var local = localStart.AddHours(-rnd.Next(2, 24 * 12));
        var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone);
        if (utc > utcNow) utc = utcNow.AddMinutes(-rnd.Next(5, 600));
        return DateTime.SpecifyKind(utc, DateTimeKind.Utc);
    }

    private bool IsClosed(Resource r, DateTime start, DateTime end) =>
        timeOffs.Any(t => (t.ResourceId is null || t.ResourceId == r.Id) && t.Start < end && t.End > start);

    private List<(DateTime Start, DateTime End, int Quantity)> Usage(Resource r)
    {
        var key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(r);
        if (!usage.TryGetValue(key, out var list)) usage[key] = list = new();
        return list;
    }

    /// <summary>BookingEngine.UsedCapacity ile aynı kural: tampon süre dahil kesişen kullanımların toplamı.</summary>
    private int Used(Resource r, DateTime start, DateTime end)
    {
        var buffer = TimeSpan.FromMinutes(r.BufferMinutes);
        return Usage(r).Where(u => u.Start < end + buffer && u.End + buffer > start).Sum(u => u.Quantity);
    }

    private string NewCode()
    {
        string c;
        do c = BookingCode.New(); while (!codes.Add(c));
        return c;
    }

    private static readonly string[] FirstNames =
    [
        "Ahmet", "Mehmet", "Mustafa", "Ali", "Hüseyin", "Hasan", "İbrahim", "Murat", "Emre", "Burak", "Can", "Cem", "Deniz", "Efe",
        "Kerem", "Oğuz", "Onur", "Serkan", "Tolga", "Uğur", "Yusuf", "Kaan", "Barış", "Eren", "Arda", "Volkan", "Gökhan", "Selim",
        "Ayşe", "Fatma", "Emine", "Hatice", "Zeynep", "Elif", "Merve", "Esra", "Büşra", "Seda", "Derya", "Gamze", "Ebru", "Özlem",
        "Pınar", "Tuğba", "Ceren", "İrem", "Melis", "Nazlı", "Sibel", "Yasemin", "Aslı", "Dilara", "Ece", "Gizem", "Hande", "Sena"
    ];

    private static readonly string[] LastNames =
    [
        "Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Yıldırım", "Öztürk", "Aydın", "Özdemir", "Arslan", "Doğan",
        "Kılıç", "Aslan", "Çetin", "Kara", "Koç", "Kurt", "Özkan", "Şimşek", "Polat", "Korkmaz", "Erdoğan", "Güneş", "Aksoy",
        "Turan", "Bulut", "Keskin", "Ünal", "Tekin", "Avcı", "Taş", "Kaplan", "Bozkurt", "Erdem", "Acar", "Uçar", "Toprak"
    ];

    private string EmailFor(string name)
    {
        var ascii = new string(name.ToLowerInvariant()
            .Select(ch => ch switch { 'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'i' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', ' ' => '.', _ => ch })
            .Where(ch => char.IsAsciiLetterOrDigit(ch) || ch == '.').ToArray());
        return $"{ascii}{rnd.Next(1, 99)}@posta.test";
    }

    private string RandomName() => $"{FirstNames[rnd.Next(FirstNames.Length)]} {LastNames[rnd.Next(LastNames.Length)]}";

    private string RandomPhone()
    {
        string[] prefixes = ["530", "532", "533", "535", "536", "541", "542", "505", "506", "507", "552", "553", "555"];
        return $"0{prefixes[rnd.Next(prefixes.Length)]} {rnd.Next(100, 1000)} {rnd.Next(10, 100)} {rnd.Next(10, 100)}";
    }
}
