namespace OpenSlot.Api.Engine;

/// <summary>
/// İşletmenin yerel saati. Rezervasyon saatleri işletmenin saat diliminde (dilim bilgisi olmadan)
/// saklandığı için "şu an" da o dilimde hesaplanmalı; aksi halde sunucu başka bir dilimdeyken
/// K9 (en az önceden), K10 (iptal süresi) ve geçmiş saat kontrolleri kayar.
/// </summary>
public static class TenantTime
{
    public static DateTime LocalNow(DateTimeOffset utcNow, string? timeZoneId)
    {
        var zone = Find(timeZoneId) ?? TimeZoneInfo.Local;
        return TimeZoneInfo.ConvertTime(utcNow, zone).DateTime;
    }

    public static TimeZoneInfo? Find(string? timeZoneId) =>
        !string.IsNullOrWhiteSpace(timeZoneId) && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var tz) ? tz : null;
}
