using OpenSlot.Api.Integrations;

namespace OpenSlot.Tests;

/// <summary>ENT-03: webhook HMAC imzası ve yeniden deneme kuralları.</summary>
public class WebhookSignatureTests
{
    private const string Secret = "whsec_0123456789abcdef";
    private const string Payload = "{\"event\":\"booking.created\",\"data\":{\"id\":42}}";
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly long Ts = Now.ToUnixTimeSeconds();
    private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);

    [Fact]
    public void Anahtar_bicimi_ve_benzersizlik()
    {
        var a = WebhookSignature.NewSecret();
        Assert.Matches("^whsec_[0-9a-f]{64}$", a);
        Assert.NotEqual(a, WebhookSignature.NewSecret());
    }

    [Fact]
    public void Imza_bilinen_hmac_degeriyle_ayni()
    {
        // Bağımsız hesap: HMAC-SHA256(secret, "{t}.{payload}") — alıcılar aynı formülü kullanır.
        using var h = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(Secret));
        var expected = Convert.ToHexString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes($"{Ts}.{Payload}"))).ToLowerInvariant();
        Assert.Equal($"t={Ts},v1={expected}", WebhookSignature.HeaderValue(Secret, Ts, Payload));
    }

    [Fact]
    public void Dogru_imza_dogrulanir() =>
        Assert.True(WebhookSignature.Verify(Secret, WebhookSignature.HeaderValue(Secret, Ts, Payload), Payload, Now, Tolerance));

    [Fact]
    public void Degistirilmis_govde_reddedilir() =>
        Assert.False(WebhookSignature.Verify(Secret, WebhookSignature.HeaderValue(Secret, Ts, Payload), Payload.Replace("42", "43"), Now, Tolerance));

    [Fact]
    public void Baska_anahtarla_imza_reddedilir() =>
        Assert.False(WebhookSignature.Verify(Secret, WebhookSignature.HeaderValue("whsec_baska", Ts, Payload), Payload, Now, Tolerance));

    [Fact]
    public void Eski_zaman_damgasi_reddedilir() =>
        Assert.False(WebhookSignature.Verify(Secret, WebhookSignature.HeaderValue(Secret, Ts - 600, Payload), Payload, Now, Tolerance));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1=abc")]
    [InlineData("t=abc,v1=abc")]
    public void Bozuk_baslik_reddedilir(string? header) =>
        Assert.False(WebhookSignature.Verify(Secret, header, Payload, Now, Tolerance));

    private static readonly TimeSpan[] Schedule = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30)];

    [Theory]
    [InlineData(null, 1, 1.0)]   // ağ hatası / zaman aşımı
    [InlineData(500, 1, 1.0)]
    [InlineData(503, 2, 5.0)]    // artan aralık
    [InlineData(429, 3, 30.0)]
    [InlineData(408, 1, 1.0)]
    public void Gecici_hata_artan_aralikla_yeniden_denenir(int? status, int attempts, double minutes) =>
        Assert.Equal(TimeSpan.FromMinutes(minutes), WebhookRules.NextRetry(status, attempts, Schedule));

    [Theory]
    [InlineData(400)]
    [InlineData(404)]
    [InlineData(410)]
    public void Kalici_hata_yeniden_denenmez(int status) => Assert.Null(WebhookRules.NextRetry(status, 1, Schedule));

    [Fact]
    public void Deneme_hakki_bitince_vazgecilir() => Assert.Null(WebhookRules.NextRetry(500, Schedule.Length + 1, Schedule));

    [Fact]
    public void Yeniden_deneme_plani_ayarlardan_okunur()
    {
        Assert.Equal(5, new WebhookOptions().RetryDelays().Length);
        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10)], new WebhookOptions { RetrySchedule = "2, 10, x, -5" }.RetryDelays());
    }
}
