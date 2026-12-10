// OpenSlot eşzamanlılık testi
// Aynı saate, aynı anda N rezervasyon isteği gönderir. Önce KİLİTSİZ (naive) yöntemi,
// sonra OpenSlot'un kilitli yöntemini dener ve sonuçları karşılaştırır.
//
// Kullanım:
//   dotnet run -- [baseUrl] [tenantSlug] [serviceId] [başlangıç] [istekSayısı]
//   dotnet run -- http://localhost:5080 yildiz-halisaha 2            (tarih: 40 gün sonra 20:00)

using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.ElementAtOrDefault(0) ?? "http://localhost:5080";
var tenant = args.ElementAtOrDefault(1) ?? "yildiz-halisaha";
var serviceId = int.Parse(args.ElementAtOrDefault(2) ?? "0");
// Varsayılan tarih demo verisinin (önümüzdeki 3 hafta) ötesindedir; böylece saat başlangıçta boştur.
var start = DateTime.Parse(args.ElementAtOrDefault(3) ?? DateTime.Today.AddDays(40).AddHours(20).ToString("s"));
var count = int.Parse(args.ElementAtOrDefault(4) ?? "50");

using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = 500 })
{
    BaseAddress = new Uri(baseUrl),
    Timeout = TimeSpan.FromSeconds(60)
};

if (serviceId == 0)
{
    // Varsayılan: tenant'ın ilk hizmeti
    var services = await http.GetFromJsonAsync<JsonElement>($"/api/t/{tenant}/services");
    serviceId = services[0].GetProperty("id").GetInt32();
}

// KVK-01: girişsiz rezervasyon, işletmenin güncel aydınlatma metni sürümünün onaylanmasını ister.
var widget = await http.GetFromJsonAsync<JsonElement>($"/api/t/{tenant}/widget");
var consentVersion = widget.GetProperty("privacyNoticeVersion").GetInt32();

Console.WriteLine($"""

    ╔══════════════════════════════════════════════════════════╗
      OpenSlot eşzamanlılık testi
      İşletme : {tenant}
      Hizmet  : #{serviceId}
      İstek   : {count} kişi aynı anda aynı saati istiyor
    ╚══════════════════════════════════════════════════════════╝
    """);

var naive = await RunAsync("KİLİTSİZ (klasik yöntem)", "bookings/naive", start);
var safe = await RunAsync("OpenSlot (kilitli)", "bookings", start.AddHours(1));

var conflicts = await http.GetFromJsonAsync<JsonElement>($"/api/t/{tenant}/diagnostics/conflicts");
var conflictCount = conflicts.GetProperty("conflictCount").GetInt32();

Console.WriteLine();
Console.WriteLine("──────────────────────────── SONUÇ ────────────────────────────");
Console.WriteLine($"  Kilitsiz yöntem : {naive.Created,3} rezervasyon kabul edildi  ({naive.Elapsed} ms)");
Console.WriteLine($"  OpenSlot        : {safe.Created,3} rezervasyon kabul edildi  ({safe.Elapsed} ms)");
Console.WriteLine($"  Kapasitesi aşılmış kaynak (tüm işletme) : {conflictCount}");
if (naive.Created > safe.Created)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"  ⚠ Kilitsiz yöntem kapasitenin {naive.Created - safe.Created} fazlasını sattı → ÇİFT REZERVASYON");
    Console.ResetColor();
}
// İstekler 201/409 dışında bir şey döndüyse (yanlış hizmet no, KVKK, hız sınırı…) test geçmiş sayılmaz.
if (safe.Errors > 0 || safe.Created == 0)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"  ✗ OpenSlot isteklerinin {safe.Errors} tanesi hata verdi; hizmet numarasını ve sunucu loglarını kontrol edin.");
    Console.ResetColor();
    return 1;
}
Console.ForegroundColor = ConsoleColor.Green;
Console.WriteLine($"  ✓ OpenSlot tam kapasite kadar ({safe.Created}) rezervasyon kabul etti, gerisini reddetti.");
Console.ResetColor();
return 0;

async Task<(int Created, int Rejected, int Errors, long Elapsed)> RunAsync(string title, string path, DateTime slot)
{
    Console.WriteLine($"\n▶ {title} — {slot:dd.MM.yyyy HH:mm}");

    // Tüm istekleri hazırlayıp aynı anda bırakmak için kapı.
    var gate = new TaskCompletionSource();
    var tasks = Enumerable.Range(1, count).Select(async i =>
    {
        await gate.Task;
        var resp = await http.PostAsJsonAsync($"/api/t/{tenant}/{path}", new
        {
            serviceId,
            start = slot.ToString("s"),
            customerName = $"Test Müşteri {i}",
            customerPhone = $"555{i:0000000}",
            consentVersion
        });
        return resp.StatusCode;
    }).ToList();

    var sw = Stopwatch.StartNew();
    gate.SetResult();
    var results = await Task.WhenAll(tasks);
    sw.Stop();

    var created = results.Count(s => s == HttpStatusCode.Created);
    var rejected = results.Count(s => s == HttpStatusCode.Conflict);
    var errors = results.Length - created - rejected;
    Console.WriteLine($"  Kabul: {created}   Reddedildi (dolu): {rejected}   Hata: {errors}");
    return (created, rejected, errors, sw.ElapsedMilliseconds);
}
