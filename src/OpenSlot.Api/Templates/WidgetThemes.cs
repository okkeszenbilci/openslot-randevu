namespace OpenSlot.Api.Templates;

/// <summary>
/// Widget tasarımı: renk paletinin ötesinde yazı tipi, köşe biçimi, başlık süslemesi ve saat/gün düğmelerinin
/// görünümünü belirler. Görünümün kendisi widget'ın CSS'inde (<c>.t-{Key}</c>) tanımlıdır; burada yalnızca
/// geçerli anahtarlar ve paneldeki seçici için tanıtım bilgileri tutulur.
/// </summary>
/// <param name="Color">Temanın önerdiği ana renk (işletme değiştirebilir).</param>
/// <param name="Swatch">Paneldeki küçük önizleme: zemin, başlık, vurgu renkleri.</param>
public record WidgetTheme(string Key, string Name, string Description, string Color, string[] Swatch, bool Dark = false);

public static class WidgetThemes
{
    public const string Default = "modern";

    public static readonly IReadOnlyList<WidgetTheme> All =
    [
        new("modern", "Modern", "Canlı degrade başlık ve yumuşak köşeler. Her işletmeye uyan genel tasarım.",
            "#7C3AED", ["#FFFFFF", "#7C3AED", "#DB2777"]),
        new("klinik", "Klinik", "Beyaz, ferah ve sade. Tıbbi artı simgesi, ince çizgiler, köşeli düğmeler.",
            "#0E7490", ["#FFFFFF", "#FFFFFF", "#0E7490"]),
        new("dis", "Diş kliniği", "Nane yeşili, kabarcık gibi yuvarlak hatlar ve dalgalı başlık; yuvarlak gün düğmeleri.",
            "#0F766E", ["#F0FDFA", "#0F766E", "#5EEAD4"]),
        new("veteriner", "Veteriner", "Sıcak krem zemin, pati izleri, tombul düğmeler ve kesikli çerçeveli kartlar.",
            "#C2410C", ["#FFFAF3", "#C2410C", "#FDBA74"]),
        new("danisman", "Danışmanlık / terapi", "Sakin kum tonları, serif yazı, gölgesiz ve bol boşluklu sade düzen.",
            "#4D7C5A", ["#FBFAF7", "#FBFAF7", "#4D7C5A"]),
        new("hukuk", "Avukat / hukuk bürosu", "Lacivert başlık, pirinç renkli ince çizgi, serif yazı ve ölçülü, sade düzen.",
            "#1E3A5F", ["#FCFBF8", "#1E3A5F", "#A98549"]),
        new("musavir", "Mali müşavir", "Koyu yeşil başlık, muhasebe defteri satırları, düzenli ve net kartlar.",
            "#1F6650", ["#FAFCFB", "#1F6650", "#9CC7B6"]),
        new("diyetisyen", "Diyetisyen", "Taze yeşil ve limon tonları, yaprak motifi, yuvarlak ve ferah kartlar.",
            "#4D7C0F", ["#FBFDF6", "#4D7C0F", "#FACC15"]),
        new("fizyoterapi", "Fizyoterapi", "Açık mavi ve beyaz, hareket çizgileri, ilerleme hissi veren düzenli kartlar.",
            "#0369A1", ["#F5FAFD", "#0369A1", "#38BDF8"]),
        new("berber", "Berber", "Kömür rengi başlıkta berber direği şeridi, eski usul büyük harfler, keskin köşeli kartlar.",
            "#9F1239", ["#F7F1E6", "#1C1917", "#9F1239"]),
        new("kuafor", "Kadın kuaförü", "Sıcak fildişi zemin, bakır tonlar, saç teli gibi akan çizgiler ve yumuşak köşeler.",
            "#9A4A34", ["#FDF9F5", "#9A4A34", "#E3B79B"]),
        new("guzellik", "Güzellik merkezi", "Pudra pembesi, ince altın çizgiler, zarif italik başlık ve yuvarlak saatler.",
            "#BE185D", ["#FFFAFB", "#FBE4EE", "#B08D57"]),
        new("spa", "Spa & masaj", "Toprak tonları, yaprak motifi, çakıl taşı gibi organik köşeler.",
            "#5F6F32", ["#F6F3EC", "#5F6F32", "#C2A878"]),
        new("spor", "Spor salonu", "Koyu tema, neon vurgu, eğik düğmeler ve kalın büyük harfler.",
            "#84CC16", ["#0B0B0F", "#0B0B0F", "#84CC16"], Dark: true),
        new("halisaha", "Halı saha", "Saha çizgili yeşil başlık, skorbord gibi saat düğmeleri.",
            "#15803D", ["#F7FAF5", "#15803D", "#0B1F12"]),
        new("kort", "Tenis / padel kortu", "Mavi kort zemini ve beyaz çizgiler, tenis topu sarısı vurgular.",
            "#1D4ED8", ["#F8FAFC", "#1D4ED8", "#D4FF3A"]),
        new("dovme", "Dövme stüdyosu", "Siyah mürekkep zemin, gotik başlık, çift çerçeveli kartlar ve damga gibi saatler.",
            "#B91C1C", ["#121010", "#121010", "#B91C1C"], Dark: true),
        new("foto", "Fotoğraf stüdyosu", "Film şeridi başlık, polaroid kartlar, daktilo yazısı.",
            "#F59E0B", ["#F4F4F5", "#111111", "#F59E0B"]),
        new("oto", "Oto servis / yıkama", "Çelik gri, sarı-siyah ikaz şeridi, plaka gibi saat düğmeleri.",
            "#CA8A04", ["#F3F4F6", "#1F2937", "#FACC15"]),
        new("egitim", "Eğitim / özel ders", "Kara tahta başlık, çizgili defter zemini, yapışkan not kartları.",
            "#2563EB", ["#FFFEF8", "#1F3B2C", "#2563EB"]),
        new("ofis", "Ofis / toplantı odası", "Mavi kopya ızgara zemin, düz kurumsal görünüm, bölmeli ilerleme çubuğu.",
            "#4F46E5", ["#FFFFFF", "#4F46E5", "#A5B4FC"])
    ];

    public static WidgetTheme? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : All.FirstOrDefault(t => t.Key == key.Trim().ToLowerInvariant());
}
