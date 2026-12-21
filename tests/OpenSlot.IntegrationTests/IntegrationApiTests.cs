using OpenSlot.Api.Integrations;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpenSlot.IntegrationTests;

/// <summary>Testte webhook isteklerini karşılayan yerel alıcı. İstenirse belirli bir durum koduyla yanıt verir.</summary>
public sealed class WebhookReceiver : IDisposable
{
    private readonly HttpListener _listener = new();
    public ConcurrentQueue<(string Event, JsonElement Body)> Received { get; } = new();
    /// <summary>ENT-03: ham gövde ve imza başlığı (imza ham gövde üzerinden doğrulanır).</summary>
    public ConcurrentQueue<(string Raw, string? Signature)> Raw { get; } = new();
    public string Url { get; }
    public int StatusCode { get; set; } = 200;

    public WebhookReceiver()
    {
        Url = $"http://127.0.0.1:{ApiFixture.FreePort()}/hook/";
        _listener.Prefixes.Add(Url);
        _listener.Start();
        _ = Task.Run(async () =>
        {
            while (_listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); } catch { return; }
                using var reader = new StreamReader(ctx.Request.InputStream);
                var raw = await reader.ReadToEndAsync();
                Raw.Enqueue((raw, ctx.Request.Headers["X-OpenSlot-Signature"]));
                var body = JsonDocument.Parse(raw).RootElement.Clone();
                Received.Enqueue((ctx.Request.Headers["X-OpenSlot-Event"] ?? "", body));
                ctx.Response.StatusCode = StatusCode;
                ctx.Response.Close();
            }
        });
    }

    public async Task<JsonElement> WaitForAsync(string evt, Func<JsonElement, bool>? match = null)
    {
        for (var i = 0; i < 60; i++)
        {
            var hit = Received.FirstOrDefault(r => r.Event == evt && (match?.Invoke(r.Body) ?? true));
            if (hit.Event is not null) return hit.Body;
            await Task.Delay(250);
        }
        throw new TimeoutException($"'{evt}' webhook'u gelmedi. Gelenler: {string.Join(", ", Received.Select(r => r.Event))}");
    }

    public void Dispose() => _listener.Close();
}

/// <summary>ENT-01 (API anahtarı) ve ENT-02 (webhook) uçtan uca.</summary>
[Collection(ApiCollection.Name)]
public class IntegrationApiTests(ApiFixture fx)
{
    private static async Task<JsonElement> Body(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string> CreateKeyAsync(TestTenant t, params string[] scopes)
    {
        var res = await t.Owner.PostAsJsonAsync(t.Path("/api-keys"), new { name = "Test sistemi", scopes });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await Body(res)).GetProperty("key").GetString()!;
    }

    private HttpClient WithKey(string key)
    {
        var c = fx.Anonymous();
        c.DefaultRequestHeaders.Add("X-Api-Key", key);
        return c;
    }

    [Fact]
    public async Task Api_anahtari_yalnizca_yetkisi_kadar_erisir()
    {
        var t = await fx.CreateTenantAsync("berber");
        var key = await CreateKeyAsync(t, "bookings:read");
        var client = WithKey(key);

        // Anahtar listede bir daha görünmez; yalnızca ön eki.
        var list = await t.GetAsync(t.Owner, "/api-keys");
        var row = list.EnumerateArray().Single();
        Assert.False(row.TryGetProperty("key", out _));
        Assert.StartsWith(row.GetProperty("prefix").GetString()!, key);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(t.Path("/bookings?date=2026-12-08"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(t.Path("/customers"))).StatusCode);    // yetki yok
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(t.Path("/settings"))).StatusCode);     // panel ayarı
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(t.Path("/api-keys"))).StatusCode);     // anahtar yönetimi
        var service = await t.ServiceIdAsync("Saç kesimi");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Thursday))).First();
        var write = await client.PostAsJsonAsync(t.Path("/bookings"), new { serviceId = service, start = slot, customerName = "A B", customerPhone = "0555 000 11 22" });
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode); // müşteri gibi (rızayla) devam etmez

        // Başka işletmede geçmez.
        var other = await fx.CreateTenantAsync("berber");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(other.Path("/bookings"))).StatusCode);

        // Bozuk anahtar ve iptal edilen anahtar: 401.
        Assert.Equal(HttpStatusCode.Unauthorized, (await WithKey(key[..^1] + (key[^1] == 'z' ? "y" : "z")).GetAsync(t.Path("/bookings"))).StatusCode); // son karakter her zaman değişir
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/api-keys/{row.GetProperty("id").GetInt32()}/revoke"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(t.Path("/bookings"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(t.Path("/bookings"),
            new { serviceId = service, start = slot, customerName = "A B", customerPhone = "0555 000 11 22", consentVersion = 1 })).StatusCode);
    }

    [Fact]
    public async Task Yazma_yetkili_anahtar_rizasiz_rezervasyon_acar_ve_iptal_eder()
    {
        var t = await fx.CreateTenantAsync("klinik");
        var client = WithKey(await CreateKeyAsync(t, "bookings:read", "bookings:write"));
        var service = await t.ServiceIdAsync("Muayene");
        var slot = (await t.SlotsAsync(service, ApiFixture.Next(DayOfWeek.Tuesday))).First();

        var res = await client.PostAsJsonAsync(t.Path("/bookings"), new { serviceId = service, start = slot, customerName = "Hasta Bir", customerPhone = "0555 123 00 00" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var id = (await Body(res)).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(t.Path($"/bookings/{id}/cancel"), null)).StatusCode);

        var lastUsed = (await t.GetAsync(t.Owner, "/api-keys")).EnumerateArray().Single().GetProperty("lastUsedAt");
        Assert.Equal(JsonValueKind.String, lastUsed.ValueKind);
    }

    [Fact]
    public async Task Webhook_rezervasyon_olaylarini_gonderir()
    {
        using var receiver = new WebhookReceiver();
        var t = await fx.CreateTenantAsync("berber");
        var add = await t.Owner.PostAsJsonAsync(t.Path("/webhooks"), new { url = receiver.Url, events = new[] { "booking.created", "booking.cancelled" } });
        Assert.Equal(HttpStatusCode.Created, add.StatusCode);

        var service = await t.ServiceIdAsync("Saç kesimi");
        var date = ApiFixture.Next(DayOfWeek.Wednesday);
        var slots = await t.SlotsAsync(service, date);
        var booked = await Body(await t.BookPublicAsync(service, slots[0], phone: "0555 600 00 01"));
        var code = booked.GetProperty("code").GetString();

        var created = await receiver.WaitForAsync("booking.created");
        Assert.Equal(t.Slug, created.GetProperty("tenant").GetString());
        var data = created.GetProperty("data");
        Assert.Equal(code, data.GetProperty("code").GetString());
        Assert.Equal(booked.GetProperty("id").GetInt32(), data.GetProperty("id").GetInt32());
        Assert.Equal("Ayşe Kaya", data.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal(slots[0], data.GetProperty("start").GetDateTime());

        // Saat değişikliğine abone değil: gönderilmez. İptal gönderilir.
        var id = booked.GetProperty("id").GetInt32();
        await t.Owner.PostAsJsonAsync(t.Path($"/bookings/{id}/reschedule"), new { start = slots[3] });
        await t.Owner.PostAsync(t.Path($"/bookings/{id}/cancel"), null);
        var cancelled = await receiver.WaitForAsync("booking.cancelled");
        Assert.Equal("Cancelled", cancelled.GetProperty("data").GetProperty("status").GetString());
        Assert.DoesNotContain(receiver.Received, r => r.Event == "booking.rescheduled");

        var log = (await t.GetAsync(t.Owner, "/webhooks/deliveries")).EnumerateArray().ToList();
        Assert.Equal(2, log.Count);
        Assert.All(log, d =>
        {
            Assert.Equal("Sent", d.GetProperty("status").GetString());
            Assert.Equal(200, d.GetProperty("responseStatus").GetInt32());
        });
    }

    [Fact]
    public async Task Gecici_hatada_otomatik_yeniden_denenir_ve_imza_dogrulanir()
    {
        using var receiver = new WebhookReceiver { StatusCode = 503 };
        var t = await fx.CreateTenantAsync("berber");
        var created = await Body(await t.Owner.PostAsJsonAsync(t.Path("/webhooks"), new { url = receiver.Url, events = new[] { "booking.created" } }));
        var hookId = created.GetProperty("id").GetInt32();
        var secret = created.GetProperty("secret").GetString()!;
        Assert.StartsWith("whsec_", secret);
        Assert.DoesNotContain("whsec_", (await t.GetAsync(t.Owner, "/webhooks")).ToString()); // listede gösterilmez

        Assert.Equal(HttpStatusCode.Accepted, (await t.Owner.PostAsync(t.Path($"/webhooks/{hookId}/test"), null)).StatusCode);
        await receiver.WaitForAsync("ping");
        var waiting = await WaitForStatusAsync(t, "Pending", d => d.GetProperty("attempts").GetInt32() == 1);
        Assert.Equal(503, waiting.GetProperty("responseStatus").GetInt32());

        receiver.StatusCode = 200; // alıcı düzeldi: elle müdahale olmadan gönderilir
        var sent = await WaitForStatusAsync(t, "Sent");
        Assert.Equal(2, sent.GetProperty("attempts").GetInt32());

        // Her istek imzalı ve imza ham gövdeyle doğrulanır; yenilenen anahtarla eski imza geçmez.
        Assert.All(receiver.Raw, r => Assert.True(WebhookSignature.Verify(secret, r.Signature, r.Raw, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5))));
        var rotated = (await Body(await t.Owner.PostAsync(t.Path($"/webhooks/{hookId}/rotate-secret"), null))).GetProperty("secret").GetString()!;
        Assert.NotEqual(secret, rotated);
        var first = receiver.Raw.First();
        Assert.False(WebhookSignature.Verify(rotated, first.Signature, first.Raw, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public async Task Kalici_hatada_vazgecilir_ve_elle_yeniden_gonderilir()
    {
        using var receiver = new WebhookReceiver { StatusCode = 404 };
        var t = await fx.CreateTenantAsync("berber");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await t.Owner.PostAsJsonAsync(t.Path("/webhooks"), new { url = "ftp://ornek.com", events = new[] { "booking.created" } })).StatusCode);
        var hookId = (await Body(await t.Owner.PostAsJsonAsync(t.Path("/webhooks"),
            new { url = receiver.Url, events = new[] { "booking.created" } }))).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.Accepted, (await t.Owner.PostAsync(t.Path($"/webhooks/{hookId}/test"), null)).StatusCode);
        await receiver.WaitForAsync("ping");
        var delivery = await WaitForStatusAsync(t, "Failed");
        Assert.Equal(404, delivery.GetProperty("responseStatus").GetInt32());
        Assert.Equal(1, delivery.GetProperty("attempts").GetInt32()); // 404 kalıcı: yeniden denenmez

        receiver.StatusCode = 204;
        var id = delivery.GetProperty("id").GetInt64();
        Assert.Equal(HttpStatusCode.NoContent, (await t.Owner.PostAsync(t.Path($"/webhooks/deliveries/{id}/retry"), null)).StatusCode);
        var again = await WaitForStatusAsync(t, "Sent");
        Assert.Equal(id, again.GetProperty("id").GetInt64());
        Assert.Equal(2, again.GetProperty("attempts").GetInt32());
    }

    private static async Task<JsonElement> WaitForStatusAsync(TestTenant t, string status, Func<JsonElement, bool>? match = null)
    {
        for (var i = 0; i < 60; i++)
        {
            var d = (await t.GetAsync(t.Owner, "/webhooks/deliveries")).EnumerateArray().FirstOrDefault();
            if (d.ValueKind == JsonValueKind.Object && d.GetProperty("status").GetString() == status && (match?.Invoke(d) ?? true)) return d;
            await Task.Delay(250);
        }
        throw new TimeoutException($"Gönderim '{status}' olmadı.");
    }
}
