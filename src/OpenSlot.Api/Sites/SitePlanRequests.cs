using Microsoft.Extensions.Options;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;
using OpenSlot.Api.Signup;

namespace OpenSlot.Api.Sites;

/// <summary>
/// İşletmenin web sitesi paketi talebi: kayıtta (Ücretsiz / Temel / Profesyonel) ya da sonradan panelin "Web sitem"
/// sekmesinden seçilir. Ödeme sistemde alınmaz; platform yöneticisi talebi konsolda görür, işletmeyle iletişime geçer ve
/// ödeme alınınca paketi açar (talep o anda kapanır). Satış e-postası ayarlıysa her talep oraya da bildirilir.
/// </summary>
public static class SitePlanRequests
{
    /// <summary>
    /// "none" / "free" / boş → talep yok (yalnızca randevu sistemi); "basic" / "professional" → o paket.
    /// Geçersiz değerde false.
    /// </summary>
    public static bool TryParse(string? value, out SitePlan? plan)
    {
        plan = null;
        switch ((value ?? "").Trim().ToLowerInvariant())
        {
            case "" or "none" or "free": return true;
            case "basic": plan = SitePlan.Basic; return true;
            case "professional": plan = SitePlan.Professional; return true;
            default: return false;
        }
    }

    public const string InvalidMessage = "Paket none, basic ya da professional olmalı.";

    public static string Label(SitePlan plan) => plan == SitePlan.Professional ? "Profesyonel" : "Temel";

    /// <summary>Talep satış e-postasına bildirilir (ayarlı değilse ya da e-posta gönderilemezse sessizce geçilir).</summary>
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

    public static async Task NotifyAsync(IServiceProvider services, Tenant tenant, string ownerName, string ownerEmail, string? ownerPhone,
        SitePlan plan, bool atSignup, CancellationToken ct)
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
                .LogWarning(ex, "Site paketi talebi satış e-postasına bildirilemedi.");
        }
    }
}
