namespace OpenSlot.Api.Legal;

/// <summary>
/// Yasal metinlerde görünen hizmet sağlayıcı (satıcı) bilgileri. Canlıda .env'den gelir (LEGAL_*). Boş alan
/// metinde "girilmedi" olarak görünür ve platform konsolunda uyarı çıkar: satıştan önce doldurulmalıdır.
/// </summary>
public sealed class LegalOptions
{
    public string? CompanyName { get; set; }
    public string? Address { get; set; }
    public string? TaxOffice { get; set; }
    public string? TaxNumber { get; set; }
    public string? Mersis { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Kep { get; set; }
    /// <summary>Uyuşmazlıklarda yetkili mahkeme ve icra dairelerinin bulunduğu yer (ör. "İstanbul (Çağlayan)").</summary>
    public string? Court { get; set; }

    /// <summary>Satışa başlamadan önce mutlaka dolu olması gerekenler.</summary>
    public IReadOnlyList<string> Missing()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(CompanyName)) missing.Add("unvan");
        if (string.IsNullOrWhiteSpace(Address)) missing.Add("adres");
        if (string.IsNullOrWhiteSpace(TaxNumber)) missing.Add("vergi numarası");
        if (string.IsNullOrWhiteSpace(Email)) missing.Add("e-posta");
        return missing;
    }
}
