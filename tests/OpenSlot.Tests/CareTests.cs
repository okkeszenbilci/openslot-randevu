using System.Text;
using OpenSlot.Api.Api;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Tests;

/// <summary>TAK-01 iCal üretimi ve DEĞ-01 değerlendirme mesajı (saf fonksiyonlar).</summary>
public class CareTests
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    [Fact]
    public void Ics_yerel_saati_utcye_cevirir_ve_metni_kacislar()
    {
        var e = new IcsEvent(42, new DateTime(2026, 12, 15, 10, 0, 0), new DateTime(2026, 12, 15, 11, 0, 0), "Fizik tedavi",
            "Ali; Veli, Can", "0555 111 22 33", "ABCD1234", "Satır 1\nSatır 2", BookingStatus.Pending, ["Oda 1"], DateTime.UtcNow);
        var ics = Ics.Build("Terapist", [e], Istanbul, new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc));

        Assert.Contains("DTSTART:20261215T070000Z\r\n", ics);
        Assert.Contains("DTEND:20261215T080000Z\r\n", ics);
        Assert.Contains("UID:openslot-booking-42\r\n", ics);
        Assert.Contains("STATUS:TENTATIVE\r\n", ics);
        Assert.Contains(@"SUMMARY:[Onay bekliyor] Fizik tedavi · Ali\; Veli\, Can", ics);
        Assert.EndsWith("END:VCALENDAR\r\n", ics);
    }

    [Fact]
    public void Uzun_satir_utf8_karakter_bolunmeden_75_bayta_katlanir()
    {
        var line = "DESCRIPTION:" + string.Concat(Enumerable.Repeat("Çağrı Şükrü Öztürk ", 12));
        var folded = Ics.Fold(line);
        var parts = folded.Split("\r\n");
        Assert.True(parts.Length > 1);
        Assert.All(parts, p => Assert.True(Encoding.UTF8.GetByteCount(p) <= 75));
        Assert.All(parts.Skip(1), p => Assert.StartsWith(" ", p));
        Assert.Equal(line, string.Concat(parts.Select((p, i) => i == 0 ? p : p[1..])));
    }

    [Fact]
    public void Degerlendirme_mesaji_baglantiyi_icerir_ve_degisken_gecerlidir()
    {
        var data = new NotificationData("Hareket Fizyoterapi", "Selin Aksoy", "Fizik tedavi", new DateTime(2026, 12, 15, 10, 0, 0),
            new DateTime(2026, 12, 15, 11, 0, 0), "ABCD1234", [], null, null, "https://ornek.test/degerlendir.html#abc");
        var (subject, body) = NotificationTemplates.Render(NotificationKind.ReviewRequest, NotificationChannelKind.Email, data);
        Assert.Contains("Hareket Fizyoterapi", subject);
        Assert.Contains("https://ornek.test/degerlendir.html#abc", body);
        Assert.Contains("https://ornek.test/degerlendir.html#abc",
            NotificationTemplates.Render(NotificationKind.ReviewRequest, NotificationChannelKind.Sms, data).Body);
        Assert.Null(NotificationTemplates.Validate(NotificationChannelKind.Sms, null, "{isletme}: bizi değerlendirin {baglanti}"));
    }

    [Fact]
    public void Baglanti_adresleri_anahtari_hash_kisminda_tasir()
    {
        Assert.Equal("https://a.test/d#tok", CareEndpoints.ReviewLink("https://a.test/", "tok"));
        Assert.Equal("https://a.test/b#tok", OpenSlot.Api.Engine.WaitlistNotifier.HoldLink("https://a.test", "tok"));
        Assert.Equal("https://a.test/ical/tok.ics", CareEndpoints.CalendarLink("https://a.test", "tok"));
    }
}
