using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenSlot.Api.Data;
using OpenSlot.Api.Notifications;

namespace OpenSlot.IntegrationTests;

/// <summary>Tek OpenSlot numarasından WhatsApp: konsoldan bağlama, izin, gönderim, Meta bildirimleri, SMS'e dönüş (sahte Meta).</summary>
[Collection(ApiCollection.Name)]
public class WhatsAppNotificationTests(ApiFixture fx)
{
    private const string Admin = "/api/admin/whatsapp";
    private static async Task<JsonElement> Body(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private OpenSlotDbContext Db() => new(new DbContextOptionsBuilder<OpenSlotDbContext>().UseSqlServer(fx.ConnectionString).Options);

    private async Task SendDueAsync(int tenantId)
    {
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddDbContext<OpenSlotDbContext>(o => o.UseSqlServer(fx.ConnectionString));
        s.AddSingleton(TimeProvider.System);
        s.Configure<NotificationOptions>(o => o.Sms.Provider = "log");
        s.AddSingleton<INotificationChannel, LogSmsChannel>();
        s.AddSmsAccounts();
        s.AddWhatsAppForTests(fx);
        s.AddSingleton<NotificationWorker>();
        await using var sp = s.BuildServiceProvider();
        using var scope = sp.CreateScope();
        await sp.GetRequiredService<NotificationWorker>().SendDueAsync(scope.ServiceProvider, default, tenantId);
    }

    private static async Task<List<JsonElement>> LogsAsync(TestTenant t, string code) =>
        (await t.GetAsync(t.Owner, "/notifications?limit=500")).GetProperty("items").EnumerateArray()
            .Where(n => n.GetProperty("bookingCode").GetString() == code).ToList();

    private static string Channels(IEnumerable<JsonElement> logs, string kind = "BookingCreated") =>
        string.Join(",", logs.Where(l => l.GetProperty("kind").GetString() == kind).Select(l => l.GetProperty("channel").GetString()).Order());

    private async Task<HttpStatusCode> WebhookAsync(string field, object value, string secret = FakeMeta.Secret, string account = FakeMeta.AccountId) =>
        (await fx.Anonymous().SendAsync(FakeMeta.Webhook(field, value, secret, account))).StatusCode;

    private static object Messages(string key, object item) =>
        new Dictionary<string, object> { ["metadata"] = new { phone_number_id = FakeMeta.PhoneId }, [key] = new[] { item } };

    private Task<HttpStatusCode> WriteAsync(string from, string text) =>
        WebhookAsync("messages", Messages("messages", new { from, id = "wamid.in", type = "text", text = new { body = text } }));

    [Fact]
    public async Task Bastan_sona_whatsapp()
    {
        var t = await fx.CreateTenantAsync("berber", "wa");
        var tenantId = (await Body(await t.Owner.GetAsync("/api/auth/me"))).GetProperty("tenant").GetProperty("id").GetInt32();
        var admin = await fx.AdminAsync();
        var service = await t.ServiceIdAsync("Sakal tıraşı");
        var slots = new Queue<DateTime>(await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Saturday)));
        async Task<JsonElement> Book(string phone, bool consent)
        {
            var r = await t.BookPublicAsync(service, slots.Dequeue(), phone: phone, whatsAppConsent: consent);
            Assert.Equal(HttpStatusCode.Created, r.StatusCode);
            return await Body(r);
        }
        static string Code(JsonElement b) => b.GetProperty("code").GetString()!;
        object connection = new { phoneNumberId = FakeMeta.PhoneId, businessAccountId = FakeMeta.AccountId, accessToken = FakeMeta.Token, appSecret = FakeMeta.Secret };
        try
        {
            // Yetki ve bağlanmadan önceki durum.
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.GetAsync(Admin)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous().GetAsync(Admin)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, await WriteAsync("905551110000", "x"));
            Assert.False((await t.GetAsync(t.Owner, "/whatsapp")).GetProperty("available").GetBoolean());
            Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path("/whatsapp"), new { enabled = true })).StatusCode);

            // Hatalı anahtar ve başka hesabın numarası kaydedilmez.
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Admin}/connection", new { phoneNumberId = FakeMeta.PhoneId, businessAccountId = FakeMeta.AccountId, accessToken = "yanlis", appSecret = FakeMeta.Secret })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Admin}/connection", new { phoneNumberId = "999999", businessAccountId = FakeMeta.AccountId, accessToken = FakeMeta.Token, appSecret = FakeMeta.Secret })).StatusCode);
            Assert.False((await Body(await admin.GetAsync(Admin))).GetProperty("connected").GetBoolean());

            var saved = await admin.PutAsJsonAsync($"{Admin}/connection", connection);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            var raw = await saved.Content.ReadAsStringAsync();
            Assert.DoesNotContain(FakeMeta.Token, raw);
            Assert.DoesNotContain(FakeMeta.Secret, raw);
            var view = await Body(saved);
            Assert.False(view.GetProperty("registered").GetBoolean());
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"{Admin}/register", new { pin = "000000" })).StatusCode);
            Assert.True((await Body(await admin.PostAsJsonAsync($"{Admin}/register", new { pin = "123456" }))).GetProperty("registered").GetBoolean());
            // Boş anahtarla yeniden kaydetmek kayıtlı anahtarı korur.
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Admin}/connection", new { phoneNumberId = FakeMeta.PhoneId, businessAccountId = FakeMeta.AccountId })).StatusCode);

            // Şablonlar onaya gider; ikinci istek yinelemez.
            await admin.PostAsync($"{Admin}/templates", null);
            Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Admin}/templates", null)).StatusCode);
            Assert.Equal(4, fx.Meta.Templates.Count);
            Assert.All(fx.Meta.Templates, x => Assert.Equal("UTILITY", x.GetProperty("category").GetString()));
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Admin}/enabled", new { enabled = true })).StatusCode);

            // Bildirim adresinin doğrulanması.
            var verify = view.GetProperty("verifyToken").GetString();
            Assert.Equal(HttpStatusCode.Forbidden, (await fx.Anonymous().GetAsync("/api/whatsapp/webhook?hub.mode=subscribe&hub.verify_token=yanlis&hub.challenge=77")).StatusCode);
            Assert.Equal("77", await fx.Anonymous().GetStringAsync($"/api/whatsapp/webhook?hub.mode=subscribe&hub.verify_token={verify}&hub.challenge=77"));

            // Yanlış imza ve başka hesap yok sayılır; doğru bildirim şablonu onaylar.
            object approval(string name) => new { @event = "APPROVED", message_template_name = name, message_template_language = "tr", reason = "NONE" };
            Assert.Equal(HttpStatusCode.Unauthorized, await WebhookAsync("message_template_status_update", approval("openslot_randevu_onay_v1"), secret: "baska"));
            Assert.Equal(HttpStatusCode.OK, await WebhookAsync("message_template_status_update", approval("openslot_randevu_onay_v1"), account: "1"));
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Admin}/enabled", new { enabled = true })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, await WebhookAsync("message_template_status_update", approval("openslot_randevu_onay_v1")));
            Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{Admin}/enabled", new { enabled = true })).StatusCode);

            // İşletme: önce telefon, sonra açma. Açılmadan izin kutusu görünmez, izinli randevu SMS alır.
            var closed = await Book("0555 000 10 01", consent: true);
            Assert.Equal("Sms", Channels(await LogsAsync(t, Code(closed))));
            await using (var db = Db()) await db.Tenants.Where(x => x.Id == tenantId).ExecuteUpdateAsync(u => u.SetProperty(x => x.ContactPhone, (string?)null));
            Assert.Equal(HttpStatusCode.BadRequest, (await t.Owner.PutAsJsonAsync(t.Path("/whatsapp"), new { enabled = true })).StatusCode);
            await using (var db = Db()) await db.Tenants.Where(x => x.Id == tenantId).ExecuteUpdateAsync(u => u.SetProperty(x => x.ContactPhone, "0212 555 00 11"));
            Assert.False((await t.GetAsync(fx.Anonymous(), "/widget")).GetProperty("whatsAppNotifications").GetBoolean());
            Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/whatsapp"), new { enabled = true })).StatusCode);
            Assert.True((await t.GetAsync(fx.Anonymous(), "/widget")).GetProperty("whatsAppNotifications").GetBoolean());

            // İzinsiz: SMS. İzinli: yalnızca WhatsApp, onaylı şablon ve doğru değişkenlerle.
            Assert.Equal("Sms", Channels(await LogsAsync(t, Code(await Book("0555 000 10 02", consent: false)))));
            var booked = await Book("0555 000 10 03", consent: true);
            Assert.Equal("WhatsApp", Channels(await LogsAsync(t, Code(booked))));
            await SendDueAsync(tenantId);
            var sent = Assert.Single(fx.Meta.SentTo("905550001003"));
            var template = sent.Body.GetProperty("template");
            Assert.Equal("openslot_randevu_onay_v1", template.GetProperty("name").GetString());
            var values = template.GetProperty("components")[0].GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("text").GetString()!).ToList();
            var start = booked.GetProperty("start").GetDateTime();
            Assert.Equal(["Ayşe Kaya", NotificationTemplates.FormatDate(start), start.ToString("HH:mm"), "0212 555 00 11"], [values[0], values[2], values[3], values[4]]);
            Assert.DoesNotContain("Sakal", sent.Body.GetRawText()); // hizmet adı gitmez
            Assert.Equal(1, (await t.GetAsync(t.Owner, "/whatsapp")).GetProperty("used").GetInt32());

            // Onaylanmamış şablon (iptal): WhatsApp yerine SMS.
            Assert.True((await t.Owner.PostAsJsonAsync(t.Path($"/bookings/{booked.GetProperty("id").GetInt32()}/cancel"), new { })).IsSuccessStatusCode);
            Assert.Equal("Sms", Channels(await LogsAsync(t, Code(booked)), "BookingCancelled"));

            // WhatsApp kullanmayan numara: hemen başarısız, bir kez SMS'e döner; yeniden denenemez.
            var noWa = await Book("0555 000 00 26", consent: true);
            await SendDueAsync(tenantId);
            var logs = await LogsAsync(t, Code(noWa));
            Assert.Equal("Sms,WhatsApp", Channels(logs));
            var failed = logs.Single(l => l.GetProperty("channel").GetString() == "WhatsApp");
            Assert.Equal("Failed", failed.GetProperty("status").GetString());
            Assert.Equal(HttpStatusCode.NotFound, (await t.Owner.PostAsync(t.Path($"/notifications/{failed.GetProperty("id").GetInt32()}/retry"), null)).StatusCode);

            // Geçici arıza: beklemede kalır, SMS'e dönülmez.
            var flaky = await Book("0555 000 05 00", consent: true);
            await SendDueAsync(tenantId);
            var pending = Assert.Single(await LogsAsync(t, Code(flaky)));
            Assert.Equal("Pending", pending.GetProperty("status").GetString());

            // Beklerken randevunun saati değiştiyse eski saat ne WhatsApp ne SMS ile gider.
            var flakyId = flaky.GetProperty("id").GetInt32();
            await using (var db = Db())
            {
                await db.NotificationLogs.Where(l => l.BookingId == flakyId).ExecuteUpdateAsync(u => u.SetProperty(l => l.NextAttemptAt, DateTime.UtcNow.AddMinutes(-1)));
                await db.Bookings.Where(b => b.Id == flakyId).ExecuteUpdateAsync(u => u.SetProperty(b => b.Start, b => b.Start.AddMinutes(1)));
            }
            await SendDueAsync(tenantId);
            var stale = Assert.Single(await LogsAsync(t, Code(flaky)));
            Assert.Equal("Failed", stale.GetProperty("status").GetString());
            Assert.Contains("saati değiştiği", stale.GetProperty("lastError").GetString());

            // Meta sonradan "iletilemedi" derse kayıt başarısız olur ve tek SMS eklenir (bildirim iki kez gelse de).
            var late = await Book("0555 000 10 04", consent: true);
            await SendDueAsync(tenantId);
            var status = Messages("statuses", new { id = fx.Meta.SentTo("905550001004").Single().Id, status = "failed", errors = new[] { new { code = 131026, title = "Message undeliverable" } } });
            Assert.Equal(HttpStatusCode.OK, await WebhookAsync("messages", status));
            Assert.Equal(HttpStatusCode.OK, await WebhookAsync("messages", status));
            Assert.Equal("Sms,WhatsApp", Channels(await LogsAsync(t, Code(late))));

            // Yanıt: günde bir kez, son randevunun işletme telefonuyla. DUR: bir onay, sonra WhatsApp gitmez.
            await WriteAsync("905550001003", "Yarın gelemiyorum, gizli not");
            await WriteAsync("905550001003", "Orada mısınız?");
            var replies = fx.Meta.SentTo("905550001003").Where(x => x.Body.GetProperty("type").GetString() == "text").ToList();
            Assert.Contains("0212 555 00 11", Assert.Single(replies).Body.GetProperty("text").GetProperty("body").GetString());
            await WriteAsync("905550001003", "dur.");
            await WriteAsync("905550001003", "DUR");
            Assert.Equal(3, fx.Meta.SentTo("905550001003").Count);
            Assert.Equal("Sms", Channels(await LogsAsync(t, Code(await Book("0555 000 10 03", consent: true)))));

            // Aylık sınır dolunca SMS.
            await using (var db = Db())
                await db.Database.ExecuteSqlAsync($"""
                    INSERT INTO NotificationLogs (TenantId, BookingId, Kind, Channel, Recipient, Body, Status, Attempts, NextAttemptAt, CreatedAt)
                    SELECT TOP 1000 {tenantId}, {late.GetProperty("id").GetInt32()}, 4, 3, 'x', 'x', 2, 1, SYSUTCDATETIME(), SYSUTCDATETIME() FROM sys.all_objects
                    """);
            Assert.Equal("Sms", Channels(await LogsAsync(t, Code(await Book("0555 000 10 05", consent: true)))));
            await using (var db = Db()) await db.NotificationLogs.Where(l => l.Recipient == "x").ExecuteDeleteAsync();

            // Ücretsiz paket: kutu kalkar, açılamaz, kapatılabilir.
            await using (var db = Db()) await db.Database.ExecuteSqlAsync($"UPDATE Tenants SET [Plan] = 0, PlanUntil = NULL WHERE Id = {tenantId}");
            Assert.False((await t.GetAsync(fx.Anonymous(), "/widget")).GetProperty("whatsAppNotifications").GetBoolean());
            Assert.Equal(HttpStatusCode.Forbidden, (await t.Owner.PutAsJsonAsync(t.Path("/whatsapp"), new { enabled = true })).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PutAsJsonAsync(t.Path("/whatsapp"), new { enabled = false })).StatusCode);

            // Anahtarlar ve gelen mesajın metni sunucu loguna düşmez.
            foreach (var secret in new[] { FakeMeta.Token, FakeMeta.Secret, "gizli not" }) Assert.DoesNotContain(secret, fx.ServerLog);
        }
        finally
        {
            Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Admin)).StatusCode);
        }
        Assert.False((await Body(await admin.GetAsync(Admin))).GetProperty("connected").GetBoolean());
        await using var check = Db();
        Assert.True(await check.WhatsAppContacts.AnyAsync(c => c.Phone == "905550001003" && c.OptedOutAt != null)); // DUR kalıcıdır
    }
}
