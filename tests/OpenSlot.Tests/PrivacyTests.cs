using OpenSlot.Api.Api;
using OpenSlot.Api.Privacy;

namespace OpenSlot.Tests;

/// <summary>KVK-04 saklama süresi ve KVK-05 denetim kaydı etiketleri.</summary>
public class PrivacyTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(6, true)]
    [InlineData(120, true)]
    [InlineData(3, false)]
    [InlineData(121, false)]
    [InlineData(-1, false)]
    public void Saklama_suresi_sinirlari(int months, bool valid) =>
        Assert.Equal(valid, Validation.ValidateRetentionMonths(months) is null);

    [Fact]
    public void Esik_tarihi_ay_olarak_geriye_gider()
    {
        Assert.Equal(new DateTime(2025, 12, 7, 10, 0, 0), CustomerPrivacy.Cutoff(new DateTime(2026, 12, 7, 10, 0, 0), 12));
        Assert.Equal(new DateTime(2026, 2, 28), CustomerPrivacy.Cutoff(new DateTime(2026, 8, 31), 6)); // ay sonu taşmaz
    }

    [Theory]
    [InlineData("POST /api/t/{slug}/bookings/{id}/cancel", 204, "Rezervasyon iptal edildi")]
    [InlineData("PUT /api/t/{slug}/settings", 403, "Yetkisiz deneme: İşletme ayarları değiştirildi")]
    [InlineData("POST /api/auth/login", 200, "Giriş yapıldı")]
    [InlineData("POST /api/auth/login", 401, "Hatalı giriş denemesi")]
    [InlineData("POST /api/auth/login", 423, "Hesap kilitlendi (çok sayıda hatalı şifre)")]
    [InlineData("DELETE /api/tenants/{id}", 204, "İşletme silindi")]
    [InlineData("POST /api/t/{slug}/bilinmeyen", 200, "POST /api/t/{slug}/bilinmeyen")]
    public void Denetim_etiketleri(string action, int status, string expected) =>
        Assert.Equal(expected, Audit.Describe(action, status));
}
