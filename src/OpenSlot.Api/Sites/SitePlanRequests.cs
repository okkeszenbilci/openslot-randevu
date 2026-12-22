using Microsoft.Extensions.Options;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Sites;

/// <summary>
/// İşletmenin paket talebi: kayıtta (Ücretsiz / Pro / Pro + Site) ya da sonradan panelden seçilir. Temel ve Profesyonel
/// site paketlerini yalnızca eski koşullardaki işletmeler isteyebilir. Ödeme sistemde alınmaz; platform yöneticisi talebi konsolda görür, işletmeyle iletişime geçer ve
/// ödeme alınınca paketi açar (talep o anda kapanır). Satış e-postası ayarlıysa her talep oraya da bildirilir.
/// </summary>
public static class SitePlanRequests
{
    /// <summary>
    /// "none" / "free" / boş → talep yok; "pro" / "prosite" → o paket. "basic" / "professional" yalnızca
    /// <paramref name="legacy"/> işletmede geçerlidir. Geçersiz değerde false.
    /// </summary>
    public static bool TryParse(string? value, bool legacy, out PlanRequest? plan)
    {
        plan = null;
        switch ((value ?? "").Trim().ToLowerInvariant())
        {
            case "" or "none" or "free": return true;
            case "pro": plan = PlanRequest.Pro; return true;
            case "prosite": plan = PlanRequest.ProSite; return true;
            case "basic" when legacy: plan = PlanRequest.Basic; return true;
            case "professional" when legacy: plan = PlanRequest.Professional; return true;
            default: return false;
        }
    }

    public const string InvalidMessage = "Bilinmeyen paket. Pro ya da Pro + Site seçin.";

    public static string Label(PlanRequest plan) => plan switch
    {
        PlanRequest.Pro => "Pro",
        PlanRequest.ProSite => "Pro + Site",
        PlanRequest.Professional => "Profesyonel",
        _ => "Temel"
    };

    /// <summary>API'deki talep adı.</summary>
    public static string Name(PlanRequest plan) => plan.ToString().ToLowerInvariant();

    /// <summary>İşletme istediği pakette mi zaten?</summary>
    public static bool IsCurrent(PlanRequest wanted, TenantPlan plan, SitePlan site) => wanted switch
    {
        PlanRequest.Pro => plan == TenantPlan.Pro && site == SitePlan.None,
        PlanRequest.ProSite => plan == TenantPlan.Pro && site == SitePlan.Professional,
        PlanRequest.Professional => site == SitePlan.Professional,
        _ => site == SitePlan.Basic
    };

    /// <summary>Satış e-postasındaki alan adı satırı.</summary>
    public static string DomainLine(string? domain, DomainRegistration? status)
    {
        if (string.IsNullOrWhiteSpace(domain)) return "belirtilmedi";
        var name = DomainNames.Display(domain);
        return status switch
        {
            DomainRegistration.Available => $"{name} (henüz alınmamış, satın alınması gerekiyor)",
            DomainRegistration.Registered => $"{name} (kayıtlı)",
            _ => $"{name} (otomatik kontrol edilemedi)"
        };
    }

    /// <summary>Talep satış e-postasına bildirilir (ayarlı değilse ya da e-posta gönderilemezse sessizce geçilir).</summary>
    public static async Task NotifyAsync(IServiceProvider services, Tenant tenant, string ownerName, string ownerEmail, string? ownerPhone,
        PlanRequest plan, bool atSignup, CancellationToken ct)
    {
        var to = services.GetRequiredService<IOptionsMonitor<PricingOptions>>().CurrentValue.ContactEmail?.Trim();
        if (string.IsNullOrEmpty(to)) return;
        var publicBase = services.GetRequiredService<IOptions<SignupOptions>>().Value.PublicBaseUrl?.TrimEnd('/');
        var mailer = services.GetRequiredService<SignupMailer>();
        try
        {
            var db = services.GetRequiredService<OpenSlot.Api.Data.OpenSlotDbContext>();
            var message = await PlatformEmails.RenderAsync(db, PlatformEmailKind.SitePlanRequest, to, new Dictionary<string, string>
            {
                ["{durum}"] = atSignup ? "Yeni kayıt olan" : "Kayıtlı", ["{isletme}"] = tenant.Name, ["{kisa_ad}"] = tenant.Slug,
                ["{paket}"] = Label(plan), ["{sahip}"] = ownerName, ["{eposta}"] = ownerEmail,
                ["{telefon}"] = string.IsNullOrWhiteSpace(ownerPhone) ? "belirtilmedi" : ownerPhone,
                ["{alan_adi}"] = DomainLine(tenant.RequestedDomain, tenant.RequestedDomainStatus),
                ["{baglanti}"] = publicBase is null ? "" : $"{publicBase}/panel/#/admin/isletme/{tenant.Id}"
            }, ct);
            await mailer.SendAsync(message, ct);
        }
        catch (Exception ex)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SitePlanRequests))
                .LogWarning(ex, "Paket talebi satış e-postasına bildirilemedi.");
        }
    }
}
