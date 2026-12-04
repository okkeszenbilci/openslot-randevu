using System.Security.Cryptography;

namespace OpenSlot.Api.Engine;

/// <summary>
/// REZ-09: müşteriye verilen rezervasyon kodu. Kriptografik rastgele, 8 karakter; karıştırılan
/// karakterler (0/O, 1/I/L) alfabede yok. 31^8 ≈ 8,5 × 10^11 olasılık; ayrıca telefon da eşleşmeli
/// ve uç nokta hız sınırına tabi, bu yüzden tahmin edilerek başkasının rezervasyonuna ulaşılamaz.
/// </summary>
public static class BookingCode
{
    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    public const int Length = 8;

    public static string New() =>
        string.Create(Length, 0, (span, _) =>
        {
            for (var i = 0; i < span.Length; i++)
                span[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        });

    /// <summary>Kullanıcının yazdığı kodu karşılaştırmaya hazırlar: boşluk/tire atılır, büyük harfe çevrilir.</summary>
    public static string Normalize(string? code) =>
        new string((code ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
}

/// <summary>KVK-02: rezervasyonla birlikte saklanacak açık rıza bilgisi.</summary>
public record ConsentInfo(int TextVersion, string? IpAddress);
