using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using OpenSlot.Api.Data;

namespace OpenSlot.Api.Hosting;

/// <summary>
/// Birden fazla API sunucusu aynı veritabanına bağlıyken bir işin aynı anda yalnızca tek sunucuda çalışmasını sağlar.
/// SQL Server'ın uygulama kilidi (<c>sp_getapplock</c>) kullanılır: kilit veritabanı oturumuna bağlıdır, sunucu çökerse
/// bağlantı kapanınca kendiliğinden bırakılır (takılı kalan kilit olmaz). Kilidi alamayan sunucu o turu atlar.
/// </summary>
public sealed class DistributedLock : IAsyncDisposable
{
    /// <summary>Kilit adları; her iş kendi adını kullanır.</summary>
    public static class Names
    {
        public const string Startup = "openslot:startup";
        public const string NotificationScheduling = "openslot:notifications:schedule";
        public const string Retention = "openslot:retention";
        public const string PendingExpiry = "openslot:pending-expiry";
        public const string CalendarSync = "openslot:calendar-sync";
        public const string Push = "openslot:push";
        public const string Plans = "openslot:plans";
        public const string Telegram = "openslot:telegram";
    }

    private readonly OpenSlotDbContext db;
    private readonly string name;

    private DistributedLock(OpenSlotDbContext db, string name)
    {
        this.db = db;
        this.name = name;
    }

    /// <summary>
    /// İlk kurulumda veritabanı yoksa boş olarak oluşturur (tablolar sonra migration'la gelir). İki sunucu aynı anda
    /// oluşturmaya çalışırsa ikincisinin hatası yok sayılır.
    /// </summary>
    public static async Task EnsureDatabaseAsync(OpenSlotDbContext db, CancellationToken ct = default)
    {
        var creator = db.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>();
        if (await creator.ExistsAsync(ct)) return;
        try
        {
            await creator.CreateAsync(ct);
        }
        catch (SqlException)
        {
            // Başka bir sunucu az önce oluşturduysa sorun yok; oluşmadıysa hata gerçektir.
            if (!await creator.ExistsAsync(ct)) throw;
        }
    }

    /// <summary>
    /// Kilidi almayı dener. <paramref name="wait"/> kadar bekler (varsayılan: hiç beklemez). Alınamazsa null döner.
    /// Kilit, dönen nesne dispose edilene kadar (ya da bağlantı kapanana kadar) tutulur.
    /// </summary>
    public static async Task<DistributedLock?> TryAcquireAsync(OpenSlotDbContext db, string name, TimeSpan? wait = null,
        CancellationToken ct = default)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = "DECLARE @r int; EXEC @r = sp_getapplock @Resource = @name, @LockMode = 'Exclusive', " +
                              "@LockOwner = 'Session', @LockTimeout = @timeout; SELECT @r;";
            cmd.Parameters.Add(new SqlParameter("@name", SqlDbType.NVarChar, 255) { Value = name });
            cmd.Parameters.Add(new SqlParameter("@timeout", SqlDbType.Int) { Value = (int)(wait ?? TimeSpan.Zero).TotalMilliseconds });
            if (wait is { } w && w > TimeSpan.FromSeconds(25)) cmd.CommandTimeout = (int)w.TotalSeconds + 5;
            var result = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
            // 0: hemen alındı, 1: bekleyip alındı; negatif: zaman aşımı / iptal / hata.
            if (result >= 0) return new DistributedLock(db, name);
        }
        catch
        {
            await db.Database.CloseConnectionAsync();
            throw;
        }
        await db.Database.CloseConnectionAsync();
        return null;
    }

    /// <summary>
    /// Kilidi alabilirse işi çalıştırır ve true döner; başka bir sunucu çalıştırıyorsa hiçbir şey yapmadan false döner.
    /// </summary>
    public static async Task<bool> RunExclusiveAsync(OpenSlotDbContext db, string name, Func<Task> work, CancellationToken ct = default)
    {
        await using var handle = await TryAcquireAsync(db, name, ct: ct);
        if (handle is null) return false;
        await work();
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = "EXEC sp_releaseapplock @Resource = @name, @LockOwner = 'Session';";
            cmd.Parameters.Add(new SqlParameter("@name", SqlDbType.NVarChar, 255) { Value = name });
            await cmd.ExecuteNonQueryAsync();
        }
        catch
        {
            // Bağlantı zaten kopmuşsa kilit de bırakılmıştır.
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
