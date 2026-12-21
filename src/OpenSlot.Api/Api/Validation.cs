using OpenSlot.Api.Sites;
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
                    return $"{DayNames[(int)day.Key]} günü için çalışma aralıkları çakışıyor.";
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
        if (requirements.Select(r => r.ResourceTypeId).Distinct().Count() != requirements.Count)
            return "Aynı kaynak türü gereksinimlerde bir kez yer alabilir; miktarı artırın.";
        if (minNoticeMinutes < 0 || cancelNoticeMinutes < 0)
            return "Önceden rezervasyon ve iptal süreleri negatif olamaz.";
        if (maxAdvanceDays is < 1)
            return "Maksimum ileri tarih en az 1 gün olmalı.";
        return null;
    }

    public static string? ValidateResourceType(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Kaynak türü adı zorunlu.";
        if (name.Trim().Length > 100)
            return "Kaynak türü adı en fazla 100 karakter olabilir.";
        return null;
    }

    private static readonly string[] DayNames = ["Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi"];

    /// <summary>KAY-05 / İŞL-03: görsel adresi isteğe bağlı; verilirse https ve en fazla 500 karakter.</summary>
    public static string? ValidateImageUrl(string? url, string label)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var u = url.Trim();
        // Panelden yüklenen görsel ("/api/images/{guid}") ya da başka bir yerdeki https görseli.
        if (ImageEndpoints.IsLocalImagePath(u)) return null;
        return u.Length > 500 || !Uri.TryCreate(u, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            ? $"{label} https:// ile başlayan geçerli bir adres olmalı (en fazla 500 karakter)."
            : null;
    }

    public static string? ValidateDescription(string? description) =>
        description?.Trim().Length > 1000 ? "Açıklama en fazla 1000 karakter olabilir." : null;

    /// <summary>HİZ-04: fiyat isteğe bağlı; verilirse negatif olamaz, en fazla 2 ondalık basamak.</summary>
    public static string? ValidatePrice(decimal? price)
    {
        if (price is null) return null;
        if (price < 0) return "Fiyat negatif olamaz.";
        if (price > 99_999_999.99m) return "Fiyat çok büyük.";
        if (decimal.Round(price.Value, 2) != price) return "Fiyat en fazla 2 ondalık basamak içerebilir.";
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

    /// <summary>ÇAL-05: özel gün aralıkları — en az bir aralık, her biri geçerli, birbiriyle çakışmayan.</summary>
    public static string? ValidateSpecialHours(IReadOnlyList<TimeRangeDto>? intervals, string? note)
    {
        if (intervals is null || intervals.Count == 0)
            return "En az bir çalışma aralığı girin. Günü tamamen kapatmak için kapalı dönem ekleyin.";
        if (intervals.Count > 6)
            return "Bir gün için en fazla 6 aralık girilebilir.";
        if (intervals.Any(i => i.End <= i.Start))
            return "Aralığın bitişi başlangıçtan sonra olmalı.";
        var ordered = intervals.OrderBy(i => i.Start).ToList();
        for (var i = 1; i < ordered.Count; i++)
            if (ordered[i].Start < ordered[i - 1].End)
                return "Aralıklar çakışıyor.";
        if (note?.Trim().Length > 200)
            return "Açıklama en fazla 200 karakter olabilir.";
        return null;
    }

    // ------------------------------------------------------------------ Kullanıcı ve işletme

    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    private static readonly Regex SlugPattern = new(@"^[a-z0-9]+(-[a-z0-9]+)*$");
    private static readonly Regex CurrencyPattern = new(@"^[A-Z]{3}$");
    private static readonly Regex ColorPattern = new(@"^#[0-9A-Fa-f]{6}$");
    private static readonly Regex PhonePattern = new(@"^[0-9+()\-\s]{7,30}$");

    public static string NormalizeEmail(string? email) => (email ?? "").Trim().ToLowerInvariant();

    public const string OwnerPhoneError = "Size ulaşabilmemiz için geçerli bir telefon numarası yazın.";

    /// <summary>Kayıtta sahibin iletişim telefonu: zorunlu, en az 10 rakam.</summary>
    public static string? ValidateOwnerPhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) || !PhonePattern.IsMatch(phone.Trim()) || phone.Count(char.IsDigit) < 10 ? OwnerPhoneError : null;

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
        if (ReservedSlugs.Contains(s))
            return "Bu kısa ad sistem tarafından kullanılıyor; başka bir ad seçin.";
        return null;
    }

    /// <summary>
    /// İşletmelere verilemeyen kısa adlar: işletme siteleri {kısa-ad}.{site alan adı} adresinde açıldığından bu adlar
    /// sistemin kendi adresleridir ya da olabilir: onizleme (canlı site önizlemesi), siteler (deploy/kurulum.sh'ın
    /// müşterilere verdiği CNAME hedefi), www, ve ileride sistemin kullanabileceği birkaç ad.
    /// </summary>
    public static readonly IReadOnlySet<string> ReservedSlugs = new HashSet<string>(StringComparer.Ordinal)
        { SiteOptions.PreviewLabel, "www", "siteler", "api", "panel", "admin", "mail" };

    /// <summary>
    /// İŞL-03: işletme ayarları. Saat dilimi IANA adıdır (ör. Europe/Istanbul). Logo yalnızca https
    /// adresi olabilir: panel ve widget onu görüntülediği için javascript:/data: gibi şemalar reddedilir.
    /// </summary>
    public static string? ValidateTenantSettings(TenantSettingsDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Trim().Length > 200)
            return "İşletme adı zorunlu (en fazla 200 karakter).";
        if (string.IsNullOrWhiteSpace(dto.TimeZone) || dto.TimeZone.Length > 64
            || !TimeZoneInfo.TryFindSystemTimeZoneById(dto.TimeZone.Trim(), out _))
            return "Geçerli bir saat dilimi seçin (ör. Europe/Istanbul).";
        if (dto.Currency is null || !CurrencyPattern.IsMatch(dto.Currency.Trim().ToUpperInvariant()))
            return "Para birimi 3 harfli ISO kodu olmalı (ör. TRY, EUR).";
        if (dto.PrimaryColor is null || !ColorPattern.IsMatch(dto.PrimaryColor.Trim()))
            return "Ana renk #RRGGBB biçiminde olmalı.";
        if (dto.Theme is not null && Templates.WidgetThemes.Find(dto.Theme) is null)
            return "Bilinmeyen widget tasarımı.";
        if (ValidateImageUrl(dto.LogoUrl, "Logo adresi") is { } logoError)
            return logoError;
        if (!string.IsNullOrWhiteSpace(dto.ContactPhone) && !PhonePattern.IsMatch(dto.ContactPhone.Trim()))
            return "İletişim telefonu geçersiz.";
        if (!string.IsNullOrWhiteSpace(dto.ContactEmail) && ValidateEmail(dto.ContactEmail) is not null)
            return "İletişim e-postası geçersiz.";
        if (dto.Address?.Trim().Length > 500)
            return "Adres en fazla 500 karakter olabilir.";
        if (dto.ReminderHours is { } hours && ValidateReminderHours(hours) is { } reminderError)
            return reminderError;
        if (dto.MaxBookingsPerPhonePerDay is { } max && ValidateDailyLimit(max) is { } limitError)
            return limitError;
        if (dto.DataRetentionMonths is { } months && ValidateRetentionMonths(months) is { } retentionError)
            return retentionError;
        return ValidatePrivacyNotice(dto.PrivacyNotice);
    }

    /// <summary>Rezervasyondaki müşteri bilgileri (veritabanı sınırlarıyla aynı).</summary>
    public static string? ValidateCustomer(string? name, string? phone, string? note, string? email = null)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone))
            return "Müşteri adı ve telefonu zorunlu.";
        if (name.Trim().Length > 200)
            return "Ad en fazla 200 karakter olabilir.";
        if (!PhonePattern.IsMatch(phone.Trim()) || phone.Count(char.IsDigit) < 7)
            return "Geçerli bir telefon numarası girin.";
        if (note?.Trim().Length > 1000)
            return "Not en fazla 1000 karakter olabilir.";
        if (!string.IsNullOrWhiteSpace(email) && ValidateEmail(email) is not null)
            return "Geçerli bir e-posta adresi girin.";
        return null;
    }

    /// <summary>Müşteri kartında ad / e-posta düzenleme.</summary>
    public static string? ValidateCustomerCard(string? name, string? email)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Ad zorunlu.";
        if (name.Trim().Length > 200) return "Ad en fazla 200 karakter olabilir.";
        if (!string.IsNullOrWhiteSpace(email) && ValidateEmail(email) is not null) return "Geçerli bir e-posta adresi girin.";
        return null;
    }

    /// <summary>REZ-10: 0 = sınırsız.</summary>
    public static string? ValidateDailyLimit(int max) =>
        max is < 0 or > 50 ? "Günlük rezervasyon sınırı 0–50 arasında olmalı (0 = sınırsız)." : null;

    /// <summary>KVK-04: 0 (kapalı) veya 6–120 ay. Çok kısa süre, ileri tarihli işlemleri ve muhasebeyi zorlaştırır.</summary>
    public static string? ValidateRetentionMonths(int months) =>
        months is 0 or (>= 6 and <= 120) ? null : "Saklama süresi 6–120 ay olmalı (0 = otomatik silme kapalı).";

    /// <summary>BİL-02: hatırlatma en fazla 7 gün önce; 0 = kapalı.</summary>
    public static string? ValidateReminderHours(int hours) =>
        hours is < 0 or > 168 ? "Hatırlatma süresi 0–168 saat arasında olmalı (0 = hatırlatma yok)." : null;

    public static string? ValidatePrivacyNotice(string? text) =>
        text?.Trim().Length > 8000 ? "Aydınlatma metni en fazla 8000 karakter olabilir." : null;

    /// <summary>Boş metni null'a çevirir; diğerlerini kırpar.</summary>
    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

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
