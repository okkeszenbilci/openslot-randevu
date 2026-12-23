using OpenSlot.Api.Api;
using OpenSlot.Api.Domain;
using OpenSlot.Api.Engine;
using OpenSlot.Api.Notifications;

namespace OpenSlot.Tests;

/// <summary>Hafta 6: bildirim şablonları, hatırlatma/yeniden deneme kuralları ve müşteri eşleştirme.</summary>
public class NotificationTests
{
    private static readonly DateTime Start = new(2026, 12, 8, 14, 30, 0);

    private static NotificationData Data(IReadOnlyList<string>? resources = null) => new(
        "Şehir Polikliniği", "Ayşe Kaya", "Genel Muayene", Start, Start.AddMinutes(30), "AB12CD34",
        resources ?? ["Dr. Ahmet"], "0212 555 00 00", "Bağdat Cd. 1");

    // ------------------------------------------------------------------ İşletmenin şablonu (BİL-04)

    [Fact]
    public void Isletme_sablonu_varsayilanin_yerine_gecer()
    {
        var (subject, body) = NotificationTemplates.Render(NotificationKind.BookingCreated, NotificationChannelKind.Email, Data(),
            ("Randevunuz: {tarih}", "Sevgili {ad}, kodunuz {kod}."));
        Assert.Equal("Randevunuz: 8 Aralık 2026 Salı", subject);
        Assert.Equal("Sevgili Ayşe Kaya, kodunuz AB12CD34.", body);
    }

    [Fact]
    public void Sms_sablonunda_konu_kullanilmaz() =>
        Assert.Null(NotificationTemplates.Render(NotificationKind.Reminder, NotificationChannelKind.Sms, Data(), ("Konu", "{kod}")).Subject);

    [Fact]
    public void Konuya_degerden_satir_sonu_giremez()
    {
        var d = Data() with { CustomerName = "Ayşe\r\nBcc: kotu@ornek.test" };
        var (subject, _) = NotificationTemplates.Render(NotificationKind.BookingCreated, NotificationChannelKind.Email, d, ("Merhaba {ad}", "x"));
        Assert.NotNull(subject);
        Assert.DoesNotContain('\n', subject);
        Assert.DoesNotContain('\r', subject);
    }

    [Theory]
    [InlineData(NotificationChannelKind.Sms, null, "Kod: {kod}", true)]
    [InlineData(NotificationChannelKind.Sms, null, "", false)]
    [InlineData(NotificationChannelKind.Sms, null, "Merhaba {isim}", false)]
    [InlineData(NotificationChannelKind.Email, "", "Kod: {kod}", false)]
    [InlineData(NotificationChannelKind.Email, "İki\nsatır", "Kod: {kod}", false)]
    [InlineData(NotificationChannelKind.Email, "Randevu {tarih}", "Merhaba {ad}, {saat} {kaynak}{iletisim}", true)]
    public void Sablon_dogrulamasi(NotificationChannelKind channel, string? subject, string body, bool valid) =>
        Assert.Equal(valid, NotificationTemplates.Validate(channel, subject, body) is null);

    [Fact]
    public void Sms_sablonu_uzunluk_siniri() =>
        Assert.NotNull(NotificationTemplates.Validate(NotificationChannelKind.Sms, null, new string('a', NotificationTemplates.MaxSmsBodyLength + 1)));

    [Fact]
    public void Varsayilan_sablonlar_kendi_dogrulamasindan_gecer()
    {
        foreach (var kind in Enum.GetValues<NotificationKind>())
        foreach (var channel in new[] { NotificationChannelKind.Email, NotificationChannelKind.Sms })
        {
            var (subject, body) = NotificationTemplates.Default(kind, channel);
            Assert.Null(NotificationTemplates.Validate(channel, subject, body));
        }
    }

    // ------------------------------------------------------------------ Şablonlar (BİL-01/02)

    [Theory]
    [InlineData(NotificationKind.BookingCreated, NotificationChannelKind.Email)]
    [InlineData(NotificationKind.BookingCreated, NotificationChannelKind.Sms)]
    [InlineData(NotificationKind.BookingCancelled, NotificationChannelKind.Email)]
    [InlineData(NotificationKind.BookingCancelled, NotificationChannelKind.Sms)]
    [InlineData(NotificationKind.Reminder, NotificationChannelKind.Email)]
    [InlineData(NotificationKind.Reminder, NotificationChannelKind.Sms)]
    [InlineData(NotificationKind.BookingRescheduled, NotificationChannelKind.Email)]
    [InlineData(NotificationKind.BookingRescheduled, NotificationChannelKind.Sms)]
    public void Sablon_tum_yer_tutuculari_doldurur(NotificationKind kind, NotificationChannelKind channel)
    {
        var (subject, body) = NotificationTemplates.Render(kind, channel, Data());

        Assert.DoesNotContain("{", body);
        Assert.DoesNotContain("}", body);
        Assert.Contains("AB12CD34", body);
        Assert.Contains("14:30", body);
        Assert.Contains("Şehir Polikliniği", body);
        if (channel == NotificationChannelKind.Email)
        {
            Assert.False(string.IsNullOrWhiteSpace(subject));
            Assert.DoesNotContain("{", subject);
            Assert.Contains("Ayşe Kaya", body);
        }
        else
        {
            Assert.Null(subject);
        }
    }

    [Fact]
    public void Tarih_turkce_yazilir()
    {
        Assert.Equal("8 Aralık 2026 Salı", NotificationTemplates.FormatDate(Start));
    }

    [Fact]
    public void Kaynak_adi_yoksa_sablon_bozulmaz()
    {
        var (_, body) = NotificationTemplates.Render(NotificationKind.BookingCreated, NotificationChannelKind.Email, Data([]));
        Assert.DoesNotContain("{", body);
        Assert.Contains("Genel Muayene", body);
    }

    // ------------------------------------------------------------------ Yeniden deneme (BİL-05)

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(3, 15)]
    [InlineData(4, 60)]
    [InlineData(9, 60)]
    public void Yeniden_deneme_araligi_artar(int failedAttempts, int minutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(minutes), NotificationRules.RetryDelay(failedAttempts));
    }

    [Fact]
    public void En_fazla_bes_deneme_yapilir()
    {
        Assert.Equal(5, NotificationRules.MaxAttempts);
    }

    // ------------------------------------------------------------------ Hatırlatma zamanı (BİL-02)

    [Fact]
    public void Pencere_acildiginda_hatirlatma_gider()
    {
        // 24 saat önce: pencere 7 Aralık 14:30'da açılır.
        var created = Start.AddDays(-5);
        Assert.True(NotificationRules.ShouldRemind(Start, created, Start.AddHours(-24), 24));
        Assert.True(NotificationRules.ShouldRemind(Start, created, Start.AddHours(-2), 24));
    }

    [Fact]
    public void Pencere_acilmadan_hatirlatma_gitmez()
    {
        Assert.False(NotificationRules.ShouldRemind(Start, Start.AddDays(-5), Start.AddHours(-25), 24));
    }

    [Fact]
    public void Baslamis_rezervasyona_hatirlatma_gitmez()
    {
        Assert.False(NotificationRules.ShouldRemind(Start, Start.AddDays(-5), Start, 24));
        Assert.False(NotificationRules.ShouldRemind(Start, Start.AddDays(-5), Start.AddMinutes(10), 24));
    }

    [Fact]
    public void Pencere_icinde_alinan_rezervasyona_hatirlatma_gitmez()
    {
        // 3 saat önce alındı; müşteri zaten onay mesajını aldı.
        Assert.False(NotificationRules.ShouldRemind(Start, Start.AddHours(-3), Start.AddHours(-1), 24));
    }

    [Fact]
    public void Hatirlatma_kapaliysa_gitmez()
    {
        Assert.False(NotificationRules.ShouldRemind(Start, Start.AddDays(-5), Start.AddHours(-1), 0));
    }

    // ------------------------------------------------------------------ Müşteri eşleştirme (MÜŞ-01)

    [Theory]
    [InlineData("0555 111 22 33")]
    [InlineData("+90 (555) 111-22-33")]
    [InlineData("5551112233")]
    [InlineData("905551112233")]
    public void Telefon_bicimden_bagimsiz_eslesir(string phone)
    {
        Assert.Equal("5551112233", BookingEngine.PhoneKey(phone));
    }

    [Fact]
    public void Farkli_telefonlar_eslesmez()
    {
        Assert.NotEqual(BookingEngine.PhoneKey("0555 111 22 33"), BookingEngine.PhoneKey("0555 111 22 34"));
    }

    // ------------------------------------------------------------------ Doğrulama

    [Fact]
    public void E_posta_istege_baglidir()
    {
        Assert.Null(Validation.ValidateCustomer("Ayşe Kaya", "0555 111 22 33", null, null));
        Assert.Null(Validation.ValidateCustomer("Ayşe Kaya", "0555 111 22 33", null, "  "));
        Assert.Null(Validation.ValidateCustomer("Ayşe Kaya", "0555 111 22 33", null, "ayse@ornek.com"));
    }

    [Theory]
    [InlineData("ayse")]
    [InlineData("ayse@")]
    [InlineData("@ornek.com")]
    [InlineData("ayse kaya@ornek.com")]
    public void Gecersiz_e_posta_reddedilir(string email)
    {
        Assert.NotNull(Validation.ValidateCustomer("Ayşe Kaya", "0555 111 22 33", null, email));
        Assert.NotNull(Validation.ValidateCustomerCard("Ayşe Kaya", email));
    }

    [Fact]
    public void Musteri_karti_adi_zorunludur()
    {
        Assert.Null(Validation.ValidateCustomerCard("Ayşe Kaya", null));
        Assert.NotNull(Validation.ValidateCustomerCard(" ", null));
        Assert.NotNull(Validation.ValidateCustomerCard(new string('a', 201), null));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(24, true)]
    [InlineData(168, true)]
    [InlineData(-1, false)]
    [InlineData(169, false)]
    public void Hatirlatma_suresi_sinirlari(int hours, bool valid)
    {
        Assert.Equal(valid, Validation.ValidateReminderHours(hours) is null);
    }

    [Fact]
    public void Her_tur_ve_kanal_icin_varsayilan_sablon_var()
    {
        foreach (var kind in Enum.GetValues<NotificationKind>())
        foreach (var channel in new[] { NotificationChannelKind.Email, NotificationChannelKind.Sms })
            Assert.False(string.IsNullOrWhiteSpace(NotificationTemplates.Render(kind, channel, Data()).Body));
    }

    [Fact]
    public void Onay_bekleyen_ve_bekleme_listesi_mesajlari()
    {
        var (_, pending) = NotificationTemplates.Render(NotificationKind.BookingPending, NotificationChannelKind.Sms, Data());
        Assert.Contains("onay bekleniyor", pending);
        var waitlist = Data() with { Code = "", Resources = [] };
        var (subject, body) = NotificationTemplates.Render(NotificationKind.WaitlistSlotOpened, NotificationChannelKind.Email, waitlist);
        Assert.Contains("yer açıldı", subject);
        Assert.Contains("ilk rezervasyon yapan alır", body);
    }
}
