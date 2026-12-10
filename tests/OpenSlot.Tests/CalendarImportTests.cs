using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Integrations;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Tests;

/// <summary>TAK-02: dış takvim (iCal) okuma; REZ-13: yer ayırma yardımcıları.</summary>
public class CalendarImportTests
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    private static readonly DateTime From = new(2027, 3, 1);
    private static readonly DateTime To = new(2027, 4, 30);

    private static List<IcsImport.Busy> Parse(params string[] eventLines) =>
        IcsImport.Parse(string.Join("\r\n", new[] { "BEGIN:VCALENDAR", "VERSION:2.0" }.Concat(eventLines).Append("END:VCALENDAR")), Istanbul, From, To);

    private static string[] Ev(params string[] props) => ["BEGIN:VEVENT", .. props, "END:VEVENT"];

    [Fact]
    public void Utc_tzid_ve_yuzen_saat_isletme_saatine_cevrilir()
    {
        var busy = Parse([
            .. Ev("UID:a", "DTSTART:20270310T070000Z", "DTEND:20270310T080000Z"),              // UTC → İstanbul +3
            .. Ev("UID:b", "DTSTART;TZID=Europe/Berlin:20270311T090000", "DTEND;TZID=Europe/Berlin:20270311T100000"), // CET +1 → +3
            .. Ev("UID:c", "DTSTART:20270312T140000", "DTEND:20270312T150000")]);              // yüzen: olduğu gibi
        Assert.Equal([new(new(2027, 3, 10, 10, 0, 0), new(2027, 3, 10, 11, 0, 0)),
                      new(new(2027, 3, 11, 11, 0, 0), new(2027, 3, 11, 12, 0, 0)),
                      new(new(2027, 3, 12, 14, 0, 0), new(2027, 3, 12, 15, 0, 0))], busy);
    }

    [Fact]
    public void Tum_gun_sure_ve_satir_katlama_desteklenir()
    {
        var busy = Parse([
            .. Ev("UID:izin", "DTSTART;VALUE=DATE:20270315", "DTEND;VALUE=DATE:20270317"),
            .. Ev("UID:sure", "DTSTART:20270320T090000", "DURATION:PT1H30M"),
            "BEGIN:VEVENT", "UID:katli", "DTSTART;TZID=Europe/Istan", " bul:20270322T100000", "DTEND;TZID=Europe/Istanbul:2027032", "\t2T110000", "END:VEVENT"]);
        Assert.Equal(new IcsImport.Busy(new(2027, 3, 15), new(2027, 3, 17)), busy[0]);
        Assert.Equal(new IcsImport.Busy(new(2027, 3, 20, 9, 0, 0), new(2027, 3, 20, 10, 30, 0)), busy[1]);
        Assert.Equal(new IcsImport.Busy(new(2027, 3, 22, 10, 0, 0), new(2027, 3, 22, 11, 0, 0)), busy[2]);
    }

    [Fact]
    public void Iptal_serbest_alarm_ve_sifir_sureli_etkinlik_atlanir()
    {
        var busy = Parse([
            .. Ev("UID:1", "DTSTART:20270310T090000", "DTEND:20270310T100000", "STATUS:CANCELLED"),
            .. Ev("UID:2", "DTSTART:20270310T110000", "DTEND:20270310T120000", "TRANSP:TRANSPARENT"),
            .. Ev("UID:3", "DTSTART:20270310T130000"),
            "BEGIN:VEVENT", "UID:4", "DTSTART:20270310T140000", "DTEND:20270310T150000",
            "BEGIN:VALARM", "TRIGGER:-PT15M", "DTSTART:20200101T000000", "END:VALARM", "END:VEVENT"]);
        Assert.Equal([new IcsImport.Busy(new(2027, 3, 10, 14, 0, 0), new(2027, 3, 10, 15, 0, 0))], busy);
    }

    [Fact]
    public void Haftalik_tekrar_BYDAY_COUNT_EXDATE_ve_degistirilen_tekrar()
    {
        // 1 Mart 2027 Pazartesi: Pzt ve Çar 09:00–10:00, 6 tekrar; 3 Mart iptal (EXDATE), 8 Mart 11:00'e alınmış.
        var busy = Parse([
            .. Ev("UID:seri", "DTSTART;TZID=Europe/Istanbul:20270301T090000", "DTEND;TZID=Europe/Istanbul:20270301T100000",
                "RRULE:FREQ=WEEKLY;BYDAY=MO,WE;COUNT=6", "EXDATE;TZID=Europe/Istanbul:20270303T090000"),
            .. Ev("UID:seri", "RECURRENCE-ID;TZID=Europe/Istanbul:20270308T090000",
                "DTSTART;TZID=Europe/Istanbul:20270308T110000", "DTEND;TZID=Europe/Istanbul:20270308T120000")]);
        Assert.Equal(new[] { "01 09", "08 11", "10 09", "15 09", "17 09" }, busy.Select(b => b.Start.ToString("dd HH")).ToArray());
    }

    [Fact]
    public void Gunluk_UNTIL_ve_aylik_tekrar_pencereyle_sinirlanir()
    {
        var daily = Parse(Ev("UID:d", "DTSTART:20270225T080000", "DTEND:20270225T083000", "RRULE:FREQ=DAILY;INTERVAL=2;UNTIL=20270307T235959Z"));
        Assert.Equal(new[] { "01", "03", "05", "07" }, daily.Select(b => b.Start.ToString("dd")).ToArray()); // 25, 27 Şubat pencere dışı
        var monthly = Parse(Ev("UID:m", "DTSTART:20270115T090000", "DTEND:20270115T100000", "RRULE:FREQ=MONTHLY"));
        Assert.Equal(new[] { "03-15", "04-15" }, monthly.Select(b => b.Start.ToString("MM-dd")).ToArray());
    }

    [Fact]
    public void Ust_uste_binen_araliklar_birlestirilir()
    {
        var busy = Parse([
            .. Ev("UID:1", "DTSTART:20270310T090000", "DTEND:20270310T110000"),
            .. Ev("UID:2", "DTSTART:20270310T100000", "DTEND:20270310T120000"),
            .. Ev("UID:3", "DTSTART:20270310T120000", "DTEND:20270310T123000")]);
        Assert.Equal([new IcsImport.Busy(new(2027, 3, 10, 9, 0, 0), new(2027, 3, 10, 12, 30, 0))], busy);
    }

    [Theory]
    [InlineData("PT1H30M", 90)]
    [InlineData("P1D", 1440)]
    [InlineData("P1W", 10080)]
    [InlineData("P1DT2H", 1560)]
    public void Sure_okunur(string value, int minutes) => Assert.Equal(TimeSpan.FromMinutes(minutes), IcsImport.ParseDuration(value));

    [Theory]
    [InlineData("-PT15M")]
    [InlineData("1H")]
    [InlineData("PT")]
    public void Gecersiz_sure_null(string value)
    {
        var d = IcsImport.ParseDuration(value);
        Assert.True(d is null || d == TimeSpan.Zero);
    }

    [Theory]
    [InlineData("webcal://calendar.google.com/x/basic.ics", "https://calendar.google.com/x/basic.ics", null)]
    [InlineData("https://outlook.office365.com/owa/calendar/a/b/calendar.ics", "https://outlook.office365.com/owa/calendar/a/b/calendar.ics", null)]
    [InlineData("http://ornek.test/a.ics", null, "https://")]
    [InlineData("https://kullanici:sifre@ornek.test/a.ics", null, "şifre")]
    [InlineData("", null, "zorunlu")]
    public void Takvim_adresi_dogrulanir(string input, string? url, string? error)
    {
        var (u, e) = CalendarSyncService.NormalizeUrl(input);
        Assert.Equal(url, u);
        if (error is null) Assert.Null(e); else Assert.Contains(error, e);
    }

    [Fact]
    public void Ayrilan_kaynaklar_yazilip_okunur()
    {
        var text = BookingEngine.FormatHoldResources([new BookingEngine.Assignment(12, 1), new BookingEngine.Assignment(30, 4)]);
        Assert.Equal("12:1,30:4", text);
        Assert.Equal([(12, 1), (30, 4)], BookingEngine.ParseHoldResources(text).ToList());
        Assert.Empty(BookingEngine.ParseHoldResources("bozuk,5:0,:3"));
    }

    [Fact]
    public void Yer_ayirma_mesaji_baglanti_ve_son_saati_icerir()
    {
        var data = new NotificationData("Yıldız Halı Saha", "Ali Kaya", "Maç (60 dk)", new(2026, 12, 12, 20, 0, 0), new(2026, 12, 12, 21, 0, 0),
            "", [], null, null, "https://ornek.test/bekleme.html#abc", new DateTime(2026, 12, 12, 14, 30, 0));
        var (_, sms) = NotificationTemplates.Render(NotificationKind.WaitlistHoldOffered, NotificationChannelKind.Sms, data, null);
        Assert.Equal("Yıldız Halı Saha: 12 Aralık 2026 Cumartesi 20:00 Maç (60 dk) sizin için 14:30 saatine kadar ayrıldı. Onaylamak için: https://ornek.test/bekleme.html#abc", sms);
        var (subject, mail) = NotificationTemplates.Render(NotificationKind.WaitlistHoldOffered, NotificationChannelKind.Email, data, null);
        Assert.Contains("20:00", subject);
        Assert.Contains("14:30 saatine kadar", mail);
        // Son onay başka bir güne düşerse tarih de yazılır.
        var (_, other) = NotificationTemplates.Render(NotificationKind.WaitlistHoldOffered, NotificationChannelKind.Sms,
            data with { Deadline = new DateTime(2026, 12, 11, 22, 0, 0) }, null);
        Assert.Contains("11 Aralık 2026 Cuma 22:00 saatine kadar", other);
    }
}
