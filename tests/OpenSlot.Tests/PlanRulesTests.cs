using OpenSlot.Api.Api;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Plans;
using OpenSlot.Api.Sites;

namespace OpenSlot.Tests;

public class PlanRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    [Theory]
    [InlineData(TenantPlan.Free, null, false)]
    [InlineData(TenantPlan.Trial, 1, true)]
    [InlineData(TenantPlan.Trial, 0, true)]   // son gün dahil
    [InlineData(TenantPlan.Trial, -1, false)] // yalnızca deneme kendiliğinden biter
    [InlineData(TenantPlan.Pro, null, true)]
    [InlineData(TenantPlan.Legacy, 100, true)]
    [InlineData(TenantPlan.Legacy, -100, true)]
    public void Pro_ozellikleri(TenantPlan plan, int? days, bool expected) =>
        Assert.Equal(expected, PlanRules.IsPro(plan, days is { } d ? Today.AddDays(d) : null, Today));

    [Fact]
    public void Ucretsizde_her_turun_ilk_kaynagi_acik_kalir()
    {
        var open = PlanRules.OpenOnFree([(5, 1, 2), (6, 1, 1), (7, 1, 1), (8, 2, 9)]);
        Assert.Equal([6, 8], open.Order());
        Assert.Empty(PlanRules.OpenOnFree([]));
    }

    [Theory]
    [InlineData(TenantPlan.Trial, 4, PlanNotices.None, null)]
    [InlineData(TenantPlan.Trial, 3, PlanNotices.None, PlanNotices.TrialEnding)]
    [InlineData(TenantPlan.Trial, 0, PlanNotices.TrialEnding, null)]
    [InlineData(TenantPlan.Trial, -1, PlanNotices.TrialEnding, PlanNotices.TrialEnded)]
    [InlineData(TenantPlan.Trial, -1, PlanNotices.TrialEnding | PlanNotices.TrialEnded, null)]
    [InlineData(TenantPlan.Legacy, 31, PlanNotices.None, null)]
    [InlineData(TenantPlan.Legacy, 30, PlanNotices.None, PlanNotices.LegacyEnding)]
    [InlineData(TenantPlan.Legacy, 5, PlanNotices.LegacyEnding, null)]
    [InlineData(TenantPlan.Pro, null, PlanNotices.None, null)]
    [InlineData(TenantPlan.Free, null, PlanNotices.None, null)]
    public void Bilgi_epostasi_zamani(TenantPlan plan, int? days, PlanNotices sent, PlanNotices? expected) =>
        Assert.Equal(expected, PlanRules.DueNotice(plan, days is { } d ? Today.AddDays(d) : null, sent, Today));

    [Fact]
    public void Ay_isletmenin_saatiyle_baslar()
    {
        var istanbul = TimeZoneInfo.FindSystemTimeZoneById(Tenant.DefaultTimeZone);
        // UTC'de 31 Aralık 22:30, Türkiye'de 1 Ocak 01:30.
        Assert.Equal(new DateTime(2026, 12, 31, 21, 0, 0), PlanRules.MonthStartUtc(new(2026, 12, 31, 22, 30, 0, TimeSpan.Zero), istanbul));
    }

    [Theory]
    [InlineData(TenantPlan.Pro, SitePlan.None, "pro", "unrecorded")]
    [InlineData(TenantPlan.Pro, SitePlan.Professional, "prosite", "unrecorded")]
    [InlineData(TenantPlan.Legacy, SitePlan.Professional, "professional", "unrecorded")]
    [InlineData(TenantPlan.Legacy, SitePlan.Basic, "basic", "unrecorded")]
    [InlineData(TenantPlan.Legacy, SitePlan.None, "none", "none")]
    [InlineData(TenantPlan.Trial, SitePlan.None, "none", "none")]
    public void Odenecek_paket(TenantPlan plan, SitePlan site, string name, string status)
    {
        Assert.Equal(name, SitePaymentEndpoints.PackageName(plan, site));
        Assert.Equal(status, SitePaymentEndpoints.Status(plan, site, null, Today));
    }

    [Theory]
    [InlineData("pro", false, true)]
    [InlineData("prosite", true, true)]
    [InlineData("basic", false, false)]
    [InlineData("professional", false, false)]
    [InlineData("basic", true, true)]
    [InlineData("none", false, true)]
    [InlineData("3", false, false)]
    public void Eski_site_paketleri_yalnizca_eski_kosullarda_istenir(string value, bool legacy, bool ok) =>
        Assert.Equal(ok, SitePlanRequests.TryParse(value, legacy, out _));
}
