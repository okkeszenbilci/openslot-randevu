using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Notifications;

/// <summary>Data Protection anahtar deposu: anahtarlar veritabanında durur (konteyner yeniden kurulunca kaybolmaz).</summary>
public class DbXmlRepository(IServiceScopeFactory scopes) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
        return db.DataProtectionKeys.AsNoTracking().Select(k => k.Xml).ToList().Select(XElement.Parse).ToList();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OpenSlotDbContext>();
        db.DataProtectionKeys.Add(new DataProtectionKey { FriendlyName = friendlyName, Xml = element.ToString(SaveOptions.DisableFormatting) });
        db.SaveChanges();
    }
}

public static class SmsAccountsServiceCollection
{
    /// <summary>
    /// İşletme SMS hesapları, Netgsm istemcisi ve şifreleme (Data Protection; anahtarlar veritabanında, uygulama adı
    /// "OpenSlot" — yeni sürüm ya da başka sunucu aynı anahtarlarla eski şifreleri çözer).
    /// </summary>
    public static IServiceCollection AddSmsAccounts(this IServiceCollection services)
    {
        services.AddHttpClient(nameof(NetgsmClient), c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddSingleton<NetgsmClient>();
        services.AddScoped<SmsAccounts>();
        services.AddSingleton<DbXmlRepository>();
        services.AddDataProtection().SetApplicationName("OpenSlot");
        services.AddOptions<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>()
            .Configure<DbXmlRepository>((o, repo) => o.XmlRepository = repo);
        return services;
    }
}

public record NetgsmCredentials(string UserCode, string Password, string Header);

/// <summary>İşletmelerin SMS hesapları: şifreyi şifreler/çözer, gönderim için kimlik bilgisini verir.</summary>
public class SmsAccounts(OpenSlotDbContext db, IDataProtectionProvider protection, Microsoft.Extensions.Options.IOptions<NotificationOptions> options,
    TimeProvider clock)
{
    private IDataProtector Protector => protection.CreateProtector("OpenSlot.SmsPassword.v1");

    public string Protect(string password) => Protector.Protect(password);

    /// <summary>Geliştirme ve testlerde tüm işletmeler için açık olan sahte SMS (uygulama logu).</summary>
    public bool LogProviderEnabled => string.Equals(options.Value.Sms.Provider, "log", StringComparison.OrdinalIgnoreCase);

    /// <summary>İşletmenin açık Netgsm hesabı; yoksa ya da kapalıysa (deneme için <paramref name="includeDisabled"/>) null.</summary>
    public async Task<NetgsmCredentials?> ForTenantAsync(int tenantId, CancellationToken ct = default, bool includeDisabled = false)
    {
        var a = await db.TenantSmsAccounts.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && (includeDisabled || x.Enabled), ct);
        return a is null ? null : new NetgsmCredentials(a.UserCode, Protector.Unprotect(a.ProtectedPassword), a.Header);
    }

    /// <summary>Bu işletmenin müşterilerine SMS gidebilir mi (paketi Pro ve kendi hesabı ya da sahte sağlayıcı açık).</summary>
    public async Task<bool> SmsAvailableAsync(int tenantId, CancellationToken ct = default) =>
        (LogProviderEnabled || await db.TenantSmsAccounts.AnyAsync(x => x.TenantId == tenantId && x.Enabled, ct))
        && await Plans.PlanAccess.IsProAsync(db, clock, tenantId, ct);
}
