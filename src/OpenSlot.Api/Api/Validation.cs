using System.Text.RegularExpressions;
using OpenSlot.Api.Domain;

namespace OpenSlot.Api.Api;

/// <summary>
/// Kaynak ve hizmet girdilerinin doğrulaması. Oluşturma ve düzenleme uç noktaları aynı kuralları
/// kullanır. Veritabanına gitmediği için doğrudan birim testi yazılabilir.
/// Hata yoksa null, varsa kullanıcıya gösterilecek mesaj döner.
/// </summary>
public static class Validation
{
    public static string? ValidateResource(string? name, int capacity, int bufferMinutes, IReadOnlyList<WorkingHourDto>? workingHours)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Kaynak adı zorunlu.";
        if (name.Trim().Length > 200)
            return "Kaynak adı en fazla 200 karakter olabilir.";
        if (capacity < 1)
            return "Kapasite en az 1 olmalı.";
        if (bufferMinutes < 0)
            return "Tampon süre negatif olamaz.";
        return ValidateWorkingHours(workingHours);
    }

    public static string? ValidateWorkingHours(IReadOnlyList<WorkingHourDto>? workingHours)
    {
        if (workingHours is null) return null;

        if (workingHours.Any(w => !Enum.IsDefined(w.DayOfWeek)))
            return "Geçersiz gün.";
        if (workingHours.Any(w => w.EndTime <= w.StartTime))
            return "Çalışma saati bitişi başlangıçtan sonra olmalı.";

        // Aynı gün içinde iç içe geçen aralıklar kafa karıştırır (öğle arası gibi boşluklar ayrı aralık olmalı).
        foreach (var day in workingHours.GroupBy(w => w.DayOfWeek))
        {
            var ordered = day.OrderBy(w => w.StartTime).ToList();
            for (var i = 1; i < ordered.Count; i++)
                if (ordered[i].StartTime < ordered[i - 1].EndTime)
                    return $"{day.Key} günü için çalışma aralıkları çakışıyor.";
        }
        return null;
    }

    public static string? ValidateService(string? name, int durationMinutes, int slotStepMinutes, IReadOnlyList<RequirementDto>? requirements,
        int minNoticeMinutes = 0, int? maxAdvanceDays = null, int cancelNoticeMinutes = 0)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Hizmet adı zorunlu.";
        if (name.Trim().Length > 200)
            return "Hizmet adı en fazla 200 karakter olabilir.";
        if (durationMinutes <= 0 || slotStepMinutes <= 0)
            return "Süre ve adım pozitif olmalı.";
        if (requirements is not { Count: > 0 })
            return "En az bir kaynak gereksinimi gerekli.";
        if (requirements.Any(r => r.Quantity < 1))
            return "Gereksinim miktarı en az 1 olmalı.";
        if (minNoticeMinutes < 0 || cancelNoticeMinutes < 0)
            return "Önceden rezervasyon ve iptal süreleri negatif olamaz.";
        if (maxAdvanceDays is < 1)
            return "Maksimum ileri tarih en az 1 gün olmalı.";
        return null;
    }

    public static string? ValidateTimeOff(DateTime start, DateTime end, string? reason)
    {
        if (end <= start)
            return "Kapalı dönemin bitişi başlangıçtan sonra olmalı.";
        if (reason?.Trim().Length > 200)
            return "Açıklama en fazla 200 karakter olabilir.";
        return null;
    }

    // ------------------------------------------------------------------ Kullanıcı ve işletme

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    private static readonly Regex SlugPattern = new(@"^[a-z0-9]+(-[a-z0-9]+)*$");

    public static string NormalizeEmail(string? email) => (email ?? "").Trim().ToLowerInvariant();

    public static string? ValidateEmail(string? email)
    {
        var e = NormalizeEmail(email);
        if (e.Length is 0 or > 256 || !EmailPattern.IsMatch(e))
            return "Geçerli bir e-posta adresi girin.";
        return null;
    }

    /// <summary>En az 8 karakter, en az bir harf ve bir rakam.</summary>
    public static string? ValidatePassword(string? password)
    {
        if (password is null || password.Length < 8)
            return "Şifre en az 8 karakter olmalı.";
        if (password.Length > 128)
            return "Şifre en fazla 128 karakter olabilir.";
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            return "Şifre en az bir harf ve bir rakam içermeli.";
        return null;
    }

    public static string? ValidateSlug(string? slug)
    {
        var s = (slug ?? "").Trim().ToLowerInvariant();
        if (s.Length is < 2 or > 100 || !SlugPattern.IsMatch(s))
            return "Kısa ad 2-100 karakter olmalı; yalnızca küçük harf, rakam ve tire içerebilir (ör. sehir-poliklinigi).";
        return null;
    }

    /// <summary>İşletme kullanıcısı: platform yöneticisi rolü işletme içinden verilemez.</summary>
    public static string? ValidateTenantUser(string? name, UserRole role)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Ad zorunlu.";
        if (name.Trim().Length > 200)
            return "Ad en fazla 200 karakter olabilir.";
        if (role is not (UserRole.Owner or UserRole.Staff))
            return "Rol 'Owner' veya 'Staff' olmalı.";
        return null;
    }
}
