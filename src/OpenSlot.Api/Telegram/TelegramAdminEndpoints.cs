using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Auth;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Telegram;

public record TelegramTokenDto(string? Token);
public record TelegramChatDto(long ChatId);
public record TelegramEventsDto(bool Signup, bool Support, bool PlanRequest);

/// <summary>Platform konsolu → Bildirimler: Telegram botunu bağlar, sohbeti seçer, olayları açıp kapatır, deneme gönderir.</summary>
public static class TelegramAdminEndpoints
{
    public static void MapTelegramAdmin(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin/telegram").WithTags("Admin").RequireAuthorization();

        g.MapGet("", async (OpenSlotDbContext db, CancellationToken ct) =>
            Results.Ok(View(await db.TelegramSettings.AsNoTracking().FirstOrDefaultAsync(ct)))).RequireRole(UserRole.PlatformAdmin);

        g.MapPut("/token", (TelegramTokenDto dto, OpenSlotDbContext db, TelegramClient client, TelegramAlerts alerts, CancellationToken ct) => Guard(async () =>
        {
            var token = dto.Token?.Trim();
            if (!TelegramClient.LooksLikeToken(token))
                return Error("Bu bir bot anahtarına benzemiyor. @BotFather'ın verdiği \"123456789:AA…\" biçimindeki anahtarı eksiksiz yapıştırın.");
            var bot = await client.GetBotNameAsync(token!, ct);
            var s = await db.TelegramSettings.FirstOrDefaultAsync(ct);
            if (s is null) db.TelegramSettings.Add(s = new TelegramSettings());
            if (s.BotName != bot) (s.ChatId, s.ChatName, s.LastSentAt) = (null, null, null); // başka bot: sohbet yeniden seçilir
            s.ProtectedToken = alerts.Protect(token!);
            s.BotName = bot;
            s.LastError = null;
            await db.SaveChangesAsync(ct);
            return Results.Ok(View(s));
        })).RequireRole(UserRole.PlatformAdmin);

        g.MapGet("/chats", (OpenSlotDbContext db, TelegramClient client, TelegramAlerts alerts, CancellationToken ct) => Guard(async () =>
        {
            if (await db.TelegramSettings.AsNoTracking().FirstOrDefaultAsync(ct) is not { } s) return NotConnected();
            return Results.Ok(await client.GetChatsAsync(alerts.Unprotect(s), ct));
        })).RequireRole(UserRole.PlatformAdmin);

        g.MapPut("/chat", (TelegramChatDto dto, OpenSlotDbContext db, TelegramClient client, TelegramAlerts alerts, CancellationToken ct) => Guard(async () =>
        {
            if (await db.TelegramSettings.FirstOrDefaultAsync(ct) is not { } s) return NotConnected();
            // Yalnızca bota gerçekten yazmış bir sohbet seçilebilir.
            var chat = (await client.GetChatsAsync(alerts.Unprotect(s), ct)).FirstOrDefault(c => c.Id == dto.ChatId);
            if (chat is null) return Error("Bu sohbet artık görünmüyor. Botunuza yeniden yazıp sohbeti tekrar arayın.");
            s.ChatId = chat.Id;
            s.ChatName = chat.Name.Length <= 200 ? chat.Name : chat.Name[..200];
            s.LastError = null;
            await db.SaveChangesAsync(ct);
            return Results.Ok(View(s));
        })).RequireRole(UserRole.PlatformAdmin);

        g.MapPut("/events", async (TelegramEventsDto dto, OpenSlotDbContext db, CancellationToken ct) =>
        {
            if (await db.TelegramSettings.FirstOrDefaultAsync(ct) is not { } s) return NotConnected();
            (s.OnSignup, s.OnSupport, s.OnPlanRequest) = (dto.Signup, dto.Support, dto.PlanRequest);
            await db.SaveChangesAsync(ct);
            return Results.Ok(View(s));
        }).RequireRole(UserRole.PlatformAdmin);

        g.MapPost("/test", (OpenSlotDbContext db, TelegramClient client, TelegramAlerts alerts, TimeProvider clock, CancellationToken ct) => Guard(async () =>
        {
            var s = await db.TelegramSettings.FirstOrDefaultAsync(ct);
            if (s?.ChatId is not { } chatId) return NotConnected();
            const string text = "✅ OpenSlot bildirimleri bu sohbete gelecek.";
            try { await client.SendAsync(alerts.Unprotect(s), chatId, text, ct); }
            catch (TelegramException ex) when (ex.MigratedTo is { } id)
            {
                s.ChatId = id;
                await client.SendAsync(alerts.Unprotect(s), id, text, ct);
            }
            s.LastSentAt = clock.GetUtcNow().UtcDateTime;
            s.LastError = null;
            await db.SaveChangesAsync(ct);
            return Results.Ok(View(s));
        })).RequireRole(UserRole.PlatformAdmin);

        g.MapDelete("", async (OpenSlotDbContext db, CancellationToken ct) =>
        {
            await db.TelegramMessages.ExecuteDeleteAsync(ct);
            await db.TelegramSettings.ExecuteDeleteAsync(ct);
            return Results.NoContent();
        }).RequireRole(UserRole.PlatformAdmin);
    }

    private static object View(TelegramSettings? s) => new
    {
        hasToken = s is not null, botName = s?.BotName, connected = s?.ChatId is not null, chatName = s?.ChatName,
        signup = s?.OnSignup ?? true, support = s?.OnSupport ?? true, planRequest = s?.OnPlanRequest ?? true,
        lastSentAt = s?.LastSentAt, lastError = s?.LastError
    };

    private static IResult Error(string message) => Results.BadRequest(new { error = message });
    private static IResult NotConnected() => Error("Önce Telegram botunuzu bağlayın.");

    private static async Task<IResult> Guard(Func<Task<IResult>> work)
    {
        try { return await work(); }
        catch (TelegramException ex) { return Error(ex.Message); }
    }
}
