using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Hosting;

namespace OpenSlot.IntegrationTests;

/// <summary>
/// REZ-13 (bekleme listesinde süreli yer ayırma), TAK-02 (dış takvimden meşgul saatler) ve birden fazla sunucu için
/// dağıtık kilit.
/// </summary>
[Collection(ApiCollection.Name)]
public class HoldCalendarLockTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    // ------------------------------------------------------------------ REZ-13

    [Fact]
    public async Task Suresi_dolan_ayirma_siradaki_kisiye_gecer()
    {
        var t = await fx.CreateTenantAsync("halisaha", "bekle");
        var krampon = (await t.GetAsync(t.Owner, "/resource-types")).EnumerateArray().First(x => x.GetProperty("name").GetString() == "Krampon").GetProperty("id").GetInt32();
        var service = (await Body(await t.Owner.PostAsJsonAsync(t.Path("/services"), new
        {
            name = "Turnuva", durationMinutes = 60, slotStepMinutes = 60, requirements = new[] { new { resourceTypeId = krampon, quantity = 20 } }
        }))).GetProperty("id").GetInt32();
        var day = ApiFixture.Next(DayOfWeek.Sunday);
        await t.Owner.PutAsJsonAsync(t.Path("/special-hours"), new { date = day, intervals = new[] { new { start = "10:00:00", end = "11:00:00" } } });
        var slot = Assert.Single(await t.SlotsAsync(service, day));
        var booking = await Body(await t.BookPublicAsync(service, slot, phone: "0555 802 00 01"));

        var anon = fx.Anonymous();
        var version = (await t.GetAsync(anon, "/widget")).GetProperty("privacyNoticeVersion").GetInt32();
        foreach (var (name, phone) in new[] { ("Birinci Bekleyen", "0555 802 00 02"), ("İkinci Bekleyen", "0555 802 00 03") })
            Assert.Equal(HttpStatusCode.OK, (await anon.PostAsJsonAsync(t.Path("/waitlist"), new
            {
                serviceId = service, date = day, customerName = name, customerPhone = phone, consentVersion = version
            })).StatusCode);

        // İptal: yalnızca sıradaki (ilk yazılan) kişiye ayrılır; ikincisi beklemeye devam eder.
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/bookings/{booking.GetProperty("id").GetInt32()}/cancel"), null)).StatusCode);
        var list = (await t.GetAsync(t.Owner, "/waitlist")).EnumerateArray().ToList();
        Assert.Equal("Offered", list.Single(w => w.GetProperty("customerName").GetString() == "Birinci Bekleyen").GetProperty("status").GetString());
        Assert.Equal("Waiting", list.Single(w => w.GetProperty("customerName").GetString() == "İkinci Bekleyen").GetProperty("status").GetString());
        var first = ApiTests.HoldToken(Messages(await t.GetAsync(t.Owner, "/notifications")).Single());

        // Süre dolar (test: son onay anı geçmişe çekilir); bir sonraki kontrol yeri ikinci kişiye ayırır.
        await fx.ExecuteSqlAsync("UPDATE WaitlistEntries SET HoldUntil = DATEADD(minute, -1, SYSUTCDATETIME()) WHERE HoldToken = @t", ("@t", first));
        await TriggerWaitlistCheckAsync(t);
        list = (await t.GetAsync(t.Owner, "/waitlist")).EnumerateArray().ToList();
        Assert.Equal("Expired", list.Single(w => w.GetProperty("customerName").GetString() == "Birinci Bekleyen").GetProperty("status").GetString());
        Assert.Equal("Offered", list.Single(w => w.GetProperty("customerName").GetString() == "İkinci Bekleyen").GetProperty("status").GetString());

        // Süresi dolan bağlantı artık çalışmaz; ikinci kişininki çalışır.
        Assert.Equal("expired", (await Body(await anon.GetAsync($"/api/waitlist-holds/{first}"))).GetProperty("status").GetString());
        var late = await anon.PostAsync($"/api/waitlist-holds/{first}", null);
        Assert.Equal(HttpStatusCode.Gone, late.StatusCode);
        var second = ApiTests.HoldToken(Messages(await t.GetAsync(t.Owner, "/notifications")).First(m => !m.Contains(first)));
        Assert.NotEqual(first, second);
        var claim = await anon.PostAsync($"/api/waitlist-holds/{second}", null);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        Assert.Equal(slot, (await Body(claim)).GetProperty("start").GetDateTime());
        Assert.Empty(await t.SlotsAsync(service, day));
    }

    private static List<string> Messages(JsonElement notifications) =>
        notifications.GetProperty("items").EnumerateArray()
            .Where(n => n.GetProperty("kind").GetString() == "WaitlistHoldOffered")
            .Select(n => n.GetProperty("body").GetString()!).ToList();

    /// <summary>Bekleme listesi kontrolünü tetikleyen bir işlem: kapalı dönem ekleyip silmek (yer açabilecek işlem).</summary>
    private static async Task TriggerWaitlistCheckAsync(TestTenant t)
    {
        var start = DateTime.Today.AddYears(1);
        var off = await Body(await t.Owner.PostAsJsonAsync(t.Path("/time-offs"), new { resourceId = (int?)null, start, end = start.AddHours(1), reason = "test" }));
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path($"/time-offs/{off.GetProperty("id").GetInt32()}"))).StatusCode);
    }

    // ------------------------------------------------------------------ TAK-02

    [Fact]
    public async Task Dis_takvimdeki_etkinlik_kaynagin_saatlerini_doldurur()
    {
        var t = await fx.CreateTenantAsync("klinik", "takvim");
        var service = await t.ServiceIdAsync("Muayene");
        var doctor = (await t.GetAsync(t.Owner, "/resources")).EnumerateArray().First(r => r.GetProperty("type").GetString() == "Doktor");
        var doctorId = doctor.GetProperty("id").GetInt32();
        var day = ApiFixture.Next(DayOfWeek.Wednesday);
        string Slots(JsonElement e) => string.Join(",", e.EnumerateArray().Select(s => s.GetProperty("start").GetDateTime().ToString("HH:mm")));
        var before = Slots(await t.GetAsync(t.Owner, $"/services/{service}/availability?date={day:yyyy-MM-dd}&resourceId={doctorId}"));
        Assert.Contains("10:10", before); // odalar arası 10 dk temizlik saatleri kaydırır

        // Dış takvim: o gün İstanbul saatiyle 10:00–12:00 toplantı (TZID), ayrıca iptal edilmiş ve "serbest" etkinlikler.
        var d = day.ToString("yyyyMMdd");
        var ics = string.Join("\r\n",
            "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Test//TR",
            "BEGIN:VEVENT", "UID:toplanti-1", $"DTSTART;TZID=Europe/Istanbul:{d}T100000", $"DTEND;TZID=Europe/Istanbul:{d}T120000", "SUMMARY:Gizli toplantı", "END:VEVENT",
            "BEGIN:VEVENT", "UID:iptal-1", $"DTSTART;TZID=Europe/Istanbul:{d}T140000", $"DTEND;TZID=Europe/Istanbul:{d}T150000", "STATUS:CANCELLED", "END:VEVENT",
            "BEGIN:VEVENT", "UID:serbest-1", $"DTSTART;TZID=Europe/Istanbul:{d}T150000", $"DTEND;TZID=Europe/Istanbul:{d}T160000", "TRANSP:TRANSPARENT", "END:VEVENT",
            "END:VCALENDAR", "");
        await using var server = IcsServer.Start(ics);

        var put = await t.Owner.PutAsJsonAsync(t.Path($"/resources/{doctorId}/external-calendar"), new { url = server.Url });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var state = await Body(put);
        Assert.True(state.GetProperty("connected").GetBoolean());
        Assert.Equal(1, state.GetProperty("busy").GetInt32());
        Assert.Equal(JsonValueKind.Null, state.GetProperty("error").ValueKind);
        Assert.DoesNotContain(server.Url, state.GetProperty("url").GetString()); // gizli adres tam gösterilmez

        var after = Slots(await t.GetAsync(t.Owner, $"/services/{service}/availability?date={day:yyyy-MM-dd}&resourceId={doctorId}"));
        Assert.DoesNotContain("10:10", after);
        Assert.DoesNotContain("11:30", after);
        Assert.Contains("09:30", after);
        Assert.Contains("14:10", after); // iptal edilen etkinlik saati doldurmaz
        Assert.Contains("15:10", after); // "serbest" etkinlik saati doldurmaz

        // Dış aralık takvimde görünür, kapalı dönem listesinde gizlenebilir ve panelden silinemez; başlığı saklanmaz.
        var offs = (await t.GetAsync(t.Owner, $"/time-offs?resourceId={doctorId}")).EnumerateArray().Where(o => o.GetProperty("isExternal").GetBoolean()).ToList();
        var external = Assert.Single(offs);
        Assert.DoesNotContain("Gizli", external.GetProperty("reason").GetString());
        Assert.Empty((await t.GetAsync(t.Owner, $"/time-offs?resourceId={doctorId}&includeExternal=false")).EnumerateArray()
            .Where(o => o.GetProperty("isExternal").GetBoolean()));
        var del = await t.Owner.DeleteAsync(t.Path($"/time-offs/{external.GetProperty("id").GetInt32()}"));
        Assert.Equal(HttpStatusCode.Conflict, del.StatusCode);

        // Dış takvimde etkinlik silinince bir sonraki eşitlemede saat yeniden açılır.
        server.Content = string.Join("\r\n", "BEGIN:VCALENDAR", "VERSION:2.0", "END:VCALENDAR", "");
        var sync = await Body(await t.Owner.PostAsync(t.Path($"/resources/{doctorId}/external-calendar/sync"), null));
        Assert.Equal(0, sync.GetProperty("busy").GetInt32());
        Assert.Contains("10:10", Slots(await t.GetAsync(t.Owner, $"/services/{service}/availability?date={day:yyyy-MM-dd}&resourceId={doctorId}")));

        // Okunamayan adres hatayı kaydeder, var olan veriyi bozmaz; bağlantı kaldırılınca dış aralıklar silinir.
        server.Status = 404;
        var failed = await Body(await t.Owner.PostAsync(t.Path($"/resources/{doctorId}/external-calendar/sync"), null));
        Assert.Contains("404", failed.GetProperty("error").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.DeleteAsync(t.Path($"/resources/{doctorId}/external-calendar"))).StatusCode);
        Assert.False((await t.GetAsync(t.Owner, $"/resources/{doctorId}/external-calendar")).GetProperty("connected").GetBoolean());

        // Geçersiz adres reddedilir.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await t.Owner.PutAsJsonAsync(t.Path($"/resources/{doctorId}/external-calendar"), new { url = "ftp://ornek.test/takvim.ics" })).StatusCode);
    }

    /// <summary>Testte dış takvimi sunan küçük HTTP sunucusu.</summary>
    private sealed class IcsServer : IAsyncDisposable
    {
        private readonly HttpListener listener = new();
        private readonly CancellationTokenSource stop = new();
        public string Url { get; }
        public string Content { get; set; } = "";
        public int Status { get; set; } = 200;

        private IcsServer(string content)
        {
            Content = content;
            var port = ApiFixture.FreePort();
            Url = $"http://127.0.0.1:{port}/takvim/{Guid.NewGuid():N}.ics";
            listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            listener.Start();
            _ = Task.Run(LoopAsync);
        }

        public static IcsServer Start(string content) => new(content);

        private async Task LoopAsync()
        {
            while (!stop.IsCancellationRequested)
            {
                HttpListenerContext ctx;
                try { ctx = await listener.GetContextAsync(); } catch { return; }
                ctx.Response.StatusCode = Status;
                ctx.Response.ContentType = "text/calendar; charset=utf-8";
                var bytes = Encoding.UTF8.GetBytes(Status == 200 ? Content : "yok");
                await ctx.Response.OutputStream.WriteAsync(bytes);
                ctx.Response.Close();
            }
        }

        public ValueTask DisposeAsync()
        {
            stop.Cancel();
            listener.Stop();
            listener.Close();
            return ValueTask.CompletedTask;
        }
    }

    // ------------------------------------------------------------------ Birden fazla sunucu

    [Fact]
    public async Task Dagitik_kilit_ayni_anda_tek_sahibe_verilir_ve_birakilinca_alinabilir()
    {
        OpenSlotDbContext New() => new(new DbContextOptionsBuilder<OpenSlotDbContext>().UseSqlServer(fx.ConnectionString).Options);
        await using var a = New();
        await using var b = New();
        var name = $"openslot:test:{Guid.NewGuid():N}";

        var first = await DistributedLock.TryAcquireAsync(a, name);
        Assert.NotNull(first);
        Assert.Null(await DistributedLock.TryAcquireAsync(b, name)); // ikinci "sunucu" beklemeden vazgeçer
        Assert.False(await DistributedLock.RunExclusiveAsync(b, name, () => throw new InvalidOperationException("çalışmamalı")));

        await first!.DisposeAsync();
        var ran = false;
        Assert.True(await DistributedLock.RunExclusiveAsync(b, name, () => { ran = true; return Task.CompletedTask; }));
        Assert.True(ran);

        // Bağlantı kapanınca (sunucu çöktü) kilit kendiliğinden bırakılır.
        await using (var c = New())
        {
            Assert.NotNull(await DistributedLock.TryAcquireAsync(c, name));
        }
        Microsoft.Data.SqlClient.SqlConnection.ClearAllPools();
        Assert.NotNull(await DistributedLock.TryAcquireAsync(a, name, TimeSpan.FromSeconds(5)));
    }
}
