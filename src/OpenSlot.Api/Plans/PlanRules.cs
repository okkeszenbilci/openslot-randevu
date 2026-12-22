using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Plans;

/// <summary>Randevu sistemi paketlerinin kuralları (saf fonksiyonlar; birim testli).</summary>
public static class PlanRules
{
    /// <summary>Ücretsiz pakette bir takvim ayında beklenen en fazla randevu. Aşılınca hiçbir şey durmaz, yalnızca haber verilir.</summary>
    public const int FreeMonthlyBookings = 30;
    /// <summary>Yeni kaydın kartsız Pro denemesi (gün).</summary>
    public const int TrialDays = 14;
    /// <summary>Denemenin bitmesine bu kadar gün kala e-posta gider.</summary>
    public const int TrialNoticeDays = 3;
    /// <summary>Eski koşullardaki işletmeye bitişe bu kadar gün kala e-posta gider.</summary>
    public const int LegacyNoticeDays = 30;

    /// <summary>
    /// Pro özellikleri açık mı? Yalnızca deneme kendiliğinden biter (son günü dahil). Ücretli Pro ve eski koşullar
    /// süresi geçse de açık kalır; kapatmaya platform yöneticisi karar verir.
    /// </summary>
    public static bool IsPro(TenantPlan plan, DateOnly? until, DateOnly today) => plan switch
    {
        TenantPlan.Pro or TenantPlan.Legacy => true,
        TenantPlan.Trial => until is not { } u || u >= today,
        _ => false
    };

    /// <summary>API'deki paket adı.</summary>
    public static string Name(TenantPlan plan) => plan switch
    {
        TenantPlan.Trial => "trial",
        TenantPlan.Pro => "pro",
        TenantPlan.Legacy => "legacy",
        _ => "free"
    };

    /// <summary>Ücretsiz pakette yeni randevu alan kaynaklar: her türün sırada ilk aktif kaynağı.</summary>
    public static HashSet<int> OpenOnFree(IEnumerable<(int Id, int TypeId, int SortOrder)> active) =>
        active.GroupBy(r => r.TypeId).Select(g => g.OrderBy(r => r.SortOrder).ThenBy(r => r.Id).First().Id).ToHashSet();

    /// <summary>İşletmenin saatine göre bu ayın başı (UTC): aylık randevu sayımı buradan başlar.</summary>
    public static DateTime MonthStartUtc(DateTimeOffset now, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTime(now, zone);
        return TimeZoneInfo.ConvertTimeToUtc(new DateTime(local.Year, local.Month, 1, 0, 0, 0, DateTimeKind.Unspecified), zone);
    }

    /// <summary>Bugün gönderilmesi gereken bilgi e-postası; yoksa ya da zaten gönderildiyse null.</summary>
    public static PlanNotices? DueNotice(TenantPlan plan, DateOnly? until, PlanNotices sent, DateOnly today)
    {
        if (until is not { } u) return null;
        PlanNotices? due = plan switch
        {
            TenantPlan.Trial when u < today => PlanNotices.TrialEnded,
            TenantPlan.Trial when u <= today.AddDays(TrialNoticeDays) => PlanNotices.TrialEnding,
            TenantPlan.Legacy when u <= today.AddDays(LegacyNoticeDays) => PlanNotices.LegacyEnding,
            _ => null
        };
        return due is { } d && !sent.HasFlag(d) ? d : null;
    }
}
