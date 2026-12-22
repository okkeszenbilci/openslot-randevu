using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Hosting;

namespace OpenSlot.Api.Telegram;

/// <summary>
/// Bekleyen Telegram mesajlarını sırayla gönderir. Başarısız mesaj 1 dk, 5 dk, 30 dk ve 2 saat sonra yeniden denenir, sonra silinir;
/// neden konsolda görünür. Ayar: Telegram__WorkerIntervalSeconds (varsayılan 5).
/// </summary>
public sealed class TelegramWorker(IServiceScopeFactory scopes, IConfiguration config, TelegramClient client, TelegramAlerts alerts,
    TimeProvider clock, ILogger<TelegramWorker> logger) : BackgroundService
{
    private static readonly int[] RetryMinutes = [1, 5, 30, 120];

    /// <summary>Bir sonraki denemeye kadar beklenecek süre; null: vazgeçilir.</summary>
    public static TimeSpan? RetryAfter(int attempts) => attempts <= RetryMinutes.Length ? TimeSpan.FromMinutes(RetryMinutes[attempts - 1]) : null;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, config.GetValue("Telegram:WorkerIntervalSeconds", 5))));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try { await RunOnceAsync(stoppingToken); }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Telegram bildirimleri gönderilirken hata oluştu");
                }
            }
        }
        catch (OperationCanceledException) { /* kapanıyor */ }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
        var now = clock.GetUtcNow().UtcDateTime;
        if (!await db.TelegramMessages.AnyAsync(m => m.NextAttemptAt <= now, ct)) return;
        await using var exclusive = await DistributedLock.TryAcquireAsync(db, DistributedLock.Names.Telegram, ct: ct);
        if (exclusive is null) return;

        var s = await db.TelegramSettings.FirstOrDefaultAsync(ct);
        if (s?.ChatId is null)
        {
            await db.TelegramMessages.ExecuteDeleteAsync(ct); // bağlantı kaldırılmış
            return;
        }
        foreach (var m in await db.TelegramMessages.Where(m => m.NextAttemptAt <= now).OrderBy(m => m.Id).Take(20).ToListAsync(ct))
        {
            TelegramException? error = null;
            try { await client.SendAsync(alerts.Unprotect(s), s.ChatId.Value, m.Text, ct); }
            catch (TelegramException ex) { error = ex; }

            if (error is null)
            {
                s.LastSentAt = clock.GetUtcNow().UtcDateTime;
                s.LastError = null;
                db.TelegramMessages.Remove(m);
            }
            else
            {
                if (error.MigratedTo is { } id) s.ChatId = id; // grup süper gruba dönüştü; sonraki deneme yeni kimliğe gider
                else s.LastError = error.Message;
                m.Attempts++;
                var wait = error.MigratedTo is not null && m.Attempts == 1 ? TimeSpan.Zero : RetryAfter(m.Attempts);
                if (wait is { } w)
                    m.NextAttemptAt = clock.GetUtcNow().UtcDateTime + (error.RetryAfter is { } r && r > w.TotalSeconds ? TimeSpan.FromSeconds(r) : w);
                else db.TelegramMessages.Remove(m);
                logger.LogWarning("Telegram bildirimi gönderilemedi (deneme {Attempt}): {Error}", m.Attempts, error.Message);
            }
            await db.SaveChangesAsync(ct);
            if (error is not null) break; // aynı sorun sıradakini de etkiler; sonraki turda sürer
        }
    }
}
