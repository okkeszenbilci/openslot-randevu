using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenSlot.Api.Data;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Telegram;

/// <summary>Platform yöneticisinin Telegram bağlantısı (tek satır). Anahtar Data Protection ile şifreli durur, API'den geri dönmez.</summary>
public sealed class TelegramSettings
{
    /// <summary>Tek satır: her zaman 1.</summary>
    public int Id { get; set; } = 1;
    public string ProtectedToken { get; set; } = "";
    public string BotName { get; set; } = "";
    public long? ChatId { get; set; }
    public string? ChatName { get; set; }
    public bool OnSignup { get; set; } = true;
    public bool OnSupport { get; set; } = true;
    public bool OnPlanRequest { get; set; } = true;
    public DateTime? LastSentAt { get; set; }
    /// <summary>Son gönderim başarısızsa nedeni; başarılı gönderimde temizlenir.</summary>
    public string? LastError { get; set; }
}

/// <summary>Gönderilmeyi bekleyen Telegram mesajı; gidince ya da denemeler bitince silinir.</summary>
public sealed class TelegramMessage
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
}

public enum TelegramEvent { Signup, Support, PlanRequest }

public static class TelegramServices
{
    public static IServiceCollection AddTelegram(this IServiceCollection services)
    {
        // Anahtar istek adresinde olduğundan HttpClient'ın adres yazan logları kaldırılır.
        services.AddHttpClient(nameof(TelegramClient), c => c.Timeout = TimeSpan.FromSeconds(10)).RemoveAllLoggers();
        services.AddSingleton<TelegramClient>();
        services.AddSingleton<TelegramAlerts>();
        services.AddHostedService<TelegramWorker>();
        return services;
    }
}

/// <summary>
/// Platform bildirimlerini kuyruğa yazar. Mesajda yalnızca işletme adı, sektör, paket ve destek başlığı bulunur: kişi adı,
/// telefon, e-posta ve destek mesajının içeriği Telegram'a gönderilmez (ayrıntı konsoldaki bağlantıda).
/// </summary>
public sealed class TelegramAlerts(IServiceScopeFactory scopes, IDataProtectionProvider protection, IOptions<SignupOptions> signup,
    TimeProvider clock, ILogger<TelegramAlerts> logger)
{
    private IDataProtector Protector => protection.CreateProtector("OpenSlot.TelegramToken.v1");
    public string Protect(string token) => Protector.Protect(token);

    /// <summary>Kayıtlı anahtar; çözülemiyorsa (şifreleme anahtarları kaybolmuşsa) anlaşılır hata.</summary>
    public string Unprotect(TelegramSettings s)
    {
        try { return Protector.Unprotect(s.ProtectedToken); }
        catch (CryptographicException) { throw new TelegramException("Kayıtlı bot anahtarı okunamadı. Anahtarı yeniden girin."); }
    }

    public Task SignupAsync(int tenantId, string name, string? sector, string? wantedPlan) => EnqueueAsync(TelegramEvent.Signup,
        SignupText(name, sector, wantedPlan), $"admin/isletme/{tenantId}");

    public Task PlanRequestAsync(int tenantId, string name, string plan) => EnqueueAsync(TelegramEvent.PlanRequest,
        $"⭐ {Short(name)}, {plan} paketini istiyor", $"admin/isletme/{tenantId}");

    public Task SupportAsync(int ticketId, string name, string subject, bool isNew) => EnqueueAsync(TelegramEvent.Support,
        $"💬 {(isNew ? "Yeni destek talebi" : "Destek talebine yeni mesaj")}: {Short(name)} · \"{Short(subject)}\"", $"admin/destek/{ticketId}");

    public static string SignupText(string name, string? sector, string? wantedPlan) =>
        "🎉 " + string.Join(" · ", new[] { $"Yeni işletme: {Short(name)}", sector, wantedPlan is null ? null : $"{wantedPlan} istiyor" }
            .Where(x => !string.IsNullOrWhiteSpace(x)));

    /// <summary>Tek satır ve en fazla 120 karakter.</summary>
    public static string Short(string text)
    {
        var line = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= 120 ? line : line[..119].TrimEnd() + "…";
    }

    /// <summary>Kendi bağlantısıyla yazar ve hiç hata fırlatmaz: bildirim, onu doğuran işlemi asla bozmaz.</summary>
    private async Task EnqueueAsync(TelegramEvent kind, string text, string page)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
            var s = await db.TelegramSettings.AsNoTracking().FirstOrDefaultAsync();
            if (s?.ChatId is null || !(kind switch
                {
                    TelegramEvent.Signup => s.OnSignup, TelegramEvent.Support => s.OnSupport, _ => s.OnPlanRequest
                })) return;
            var baseUrl = signup.Value.PublicBaseUrl?.TrimEnd('/');
            db.TelegramMessages.Add(new TelegramMessage
            {
                Text = string.IsNullOrEmpty(baseUrl) ? text : $"{text}\n{baseUrl}/panel/#/{page}",
                NextAttemptAt = clock.GetUtcNow().UtcDateTime
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex) { logger.LogWarning(ex, "Telegram bildirimi kuyruğa yazılamadı"); }
    }
}
