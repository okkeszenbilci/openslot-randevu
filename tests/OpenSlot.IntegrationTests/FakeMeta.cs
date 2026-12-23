using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.WhatsApp;

namespace OpenSlot.IntegrationTests;

/// <summary>
/// Yerel sahte Meta Cloud API: numara, şablon ve mesaj uçları. 905550000026 WhatsApp kullanmayan numara,
/// 905550000500 geçici arıza gibi davranır.
/// </summary>
public sealed class FakeMeta : IDisposable
{
    public const string Token = "EAAFakeTokenForIntegrationTests0123456789";
    public const string Secret = "0123456789abcdef0123456789abcdef";
    public const string PhoneId = "106540352242922", AccountId = "102290129340398";
    private readonly System.Net.HttpListener _listener = new();
    private readonly List<(string Id, JsonElement Body)> _sent = [];
    private readonly Dictionary<string, JsonElement> _templates = [];
    private bool _registered;
    public string BaseUrl { get; }
    public string TemplateStatus { get; set; } = "PENDING";

    public FakeMeta()
    {
        BaseUrl = $"http://127.0.0.1:{ApiFixture.FreePort()}";
        _listener.Prefixes.Add(BaseUrl + "/");
        _listener.Start();
        _ = Task.Run(async () =>
        {
            while (_listener.IsListening)
            {
                System.Net.HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); } catch { return; }
                using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                var (status, body) = Answer(ctx.Request, await reader.ReadToEndAsync());
                ctx.Response.StatusCode = status;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
                ctx.Response.Close();
            }
        });
    }

    private static (int, string) Fail(int code, int status = 400) => (status, $$$"""{"error":{"message":"(#{{{code}}}) test","code":{{{code}}}}}""");

    private (int, string) Answer(System.Net.HttpListenerRequest req, string body)
    {
        if (req.Headers["Authorization"] != $"Bearer {Token}") return Fail(190, 401);
        var path = req.Url!.AbsolutePath;
        if (!path.StartsWith("/v27.0/")) return Fail(100);
        lock (_sent)
            switch ($"{req.HttpMethod} {path[7..]}")
            {
                case $"GET {AccountId}/phone_numbers":
                    return (200, $$"""{"data":[{"id":"{{PhoneId}}","display_phone_number":"+90 850 000 00 00","verified_name":"OpenSlot","status":"{{(_registered ? "CONNECTED" : "PENDING")}}"}]}""");
                case $"POST {AccountId}/subscribed_apps": return (200, """{"success":true}""");
                case $"POST {PhoneId}/register":
                    if (JsonDocument.Parse(body).RootElement.GetProperty("pin").GetString() != "123456") return Fail(133005);
                    _registered = true;
                    return (200, """{"success":true}""");
                case $"GET {AccountId}/message_templates":
                    return (200, JsonSerializer.Serialize(new { data = _templates.Values.Select(t => new
                        { name = t.GetProperty("name").GetString(), language = "tr", status = TemplateStatus, category = "UTILITY", rejected_reason = "NONE" }) }));
                case $"POST {AccountId}/message_templates":
                    var template = JsonDocument.Parse(body).RootElement;
                    _templates.Add(template.GetProperty("name").GetString()!, template);
                    return (200, """{"id":"1","status":"PENDING"}""");
                case $"POST {PhoneId}/messages":
                    var json = JsonDocument.Parse(body).RootElement;
                    switch (json.GetProperty("to").GetString())
                    {
                        case "905550000026": return Fail(131026);
                        case "905550000500": return Fail(131016, 500);
                    }
                    var id = $"wamid.{Guid.NewGuid():N}";
                    _sent.Add((id, json));
                    return (200, $$"""{"messages":[{"id":"{{id}}"}]}""");
                default: return Fail(100, 404);
            }
    }

    public List<JsonElement> Templates { get { lock (_sent) return [.. _templates.Values]; } }
    public List<(string Id, JsonElement Body)> SentTo(string phone) { lock (_sent) return _sent.Where(x => x.Body.GetProperty("to").GetString() == phone).ToList(); }

    /// <summary>Meta gibi imzalanmış bildirim isteği.</summary>
    public static HttpRequestMessage Webhook(string field, object value, string secret = Secret, string account = AccountId)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { @object = "whatsapp_business_account", entry = new[] { new { id = account, changes = new[] { new { field, value } } } } });
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/whatsapp/webhook") { Content = new ByteArrayContent(bytes) };
        req.Content.Headers.ContentType = new("application/json");
        req.Headers.Add("X-Hub-Signature-256", "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), bytes)).ToLowerInvariant());
        return req;
    }

    public void Dispose() { try { _listener.Stop(); _listener.Close(); } catch { } }
}

public static class WhatsAppTestServices
{
    /// <summary>Testte ayrıca kurulan gönderim görevinin WhatsApp parçaları (sahte Meta adresiyle).</summary>
    public static IServiceCollection AddWhatsAppForTests(this IServiceCollection s, ApiFixture fx)
    {
        s.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["WhatsApp:BaseUrl"] = fx.Meta.BaseUrl }).Build());
        s.AddWhatsApp();
        s.AddScoped<NotificationOutbox>();
        return s;
    }
}
