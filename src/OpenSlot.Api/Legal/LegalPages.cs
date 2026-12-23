using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OpenSlot.Api.Data;

namespace OpenSlot.Api.Legal;

/// <summary>
/// Platformun yasal metinleri: kullanım koşulları, gizlilik politikası (KVKK aydınlatma metni), ön bilgilendirme ve
/// mesafeli satış sözleşmesi. Sunucuda çizilir; satıcı bilgileri veritabanından (<see cref="LegalInfo"/>, konsoldan düzenlenir) gelir.
///
/// Metinler taslaktır ve yürürlüğe girmeden önce bir hukukçu tarafından gözden geçirilmelidir. Metin değiştiğinde
/// <see cref="Version"/> artırılır; kayıtta hangi sürümün onaylandığı işletmeyle birlikte saklanır.
/// </summary>
public static class LegalPages
{
    public const string Version = "2026-12-23";
    private const string Updated = "15 Aralık 2026";

    private static readonly (string Slug, string Title)[] Docs =
    [
        ("kullanim-kosullari", "Kullanım koşulları"),
        ("gizlilik", "Gizlilik ve kişisel veriler"),
        ("mesafeli-satis", "Ön bilgilendirme ve mesafeli satış sözleşmesi"),
    ];

    public static void MapLegal(this WebApplication app)
    {
        foreach (var (slug, title) in Docs)
        {
            app.MapGet("/yasal/" + slug, async (OpenSlotDbContext db) =>
                    Results.Content(Page(slug, title, await LoadAsync(db)), "text/html; charset=utf-8"))
                .ExcludeFromDescription();
        }
        app.MapGet("/yasal", () => Results.Redirect("/yasal/kullanim-kosullari")).ExcludeFromDescription();
    }

    /// <summary>Kayıtlı satıcı bilgileri; hiç girilmediyse boş.</summary>
    public static async Task<LegalInfo> LoadAsync(OpenSlotDbContext db) =>
        await db.LegalInfo.AsNoTracking().FirstOrDefaultAsync() ?? new LegalInfo();

    private static string Page(string slug, string title, LegalInfo o)
    {
        var body = slug switch
        {
            "kullanim-kosullari" => Terms(o),
            "gizlilik" => Privacy(o),
            _ => DistanceSale(o)
        };
        var nav = new StringBuilder();
        foreach (var (s, t) in Docs)
            nav.Append($"<a href=\"/yasal/{s}\"{(s == slug ? " aria-current=\"page\"" : "")}>{E(t)}</a>");
        return $$"""
            <!doctype html>
            <html lang="tr">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>{{E(title)}} · OpenSlot</title>
              <link rel="icon" href="/favicon.svg" type="image/svg+xml">
              <link rel="stylesheet" href="/site/legal.css">
            </head>
            <body>
              <header class="lg-head"><a class="lg-brand" href="/">OpenSlot</a><nav aria-label="Yasal metinler">{{nav}}</nav></header>
              <main class="lg">
                <h1>{{E(title)}}</h1>
                <p class="lg-meta">Son güncelleme: {{Updated}} · Sürüm {{Version}}</p>
                {{body}}
                {{Seller(o)}}
              </main>
              <footer class="lg-foot"><a href="/">Ana sayfa</a><a href="/panel/#/kayit">Hesap açın</a></footer>
            </body>
            </html>
            """;
    }

    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
    private static string F(string? v, string what) =>
        string.IsNullOrWhiteSpace(v) ? $"<span class=\"lg-missing\">[{E(what)} girilmedi]</span>" : E(v.Trim());

    private static string Seller(LegalInfo o) => $"""
        <section class="lg-seller" aria-labelledby="satici">
          <h2 id="satici">Hizmet sağlayıcı</h2>
          <dl>
            <div><dt>Unvan</dt><dd>{F(o.CompanyName, "unvan")}</dd></div>
            <div><dt>Adres</dt><dd>{F(o.Address, "adres")}</dd></div>
            <div><dt>Vergi dairesi / no</dt><dd>{F(o.TaxOffice, "vergi dairesi")} / {F(o.TaxNumber, "vergi numarası")}</dd></div>
            {(string.IsNullOrWhiteSpace(o.Mersis) ? "" : $"<div><dt>MERSİS no</dt><dd>{E(o.Mersis)}</dd></div>")}
            <div><dt>E-posta</dt><dd>{F(o.Email, "e-posta")}</dd></div>
            {(string.IsNullOrWhiteSpace(o.Phone) ? "" : $"<div><dt>Telefon</dt><dd>{E(o.Phone)}</dd></div>")}
            {(string.IsNullOrWhiteSpace(o.Kep) ? "" : $"<div><dt>KEP adresi</dt><dd>{E(o.Kep)}</dd></div>")}
          </dl>
        </section>
        """;

    private static string Terms(LegalInfo o) => $"""
        <p>Bu koşullar, {F(o.CompanyName, "unvan")} ("OpenSlot", "biz") tarafından sunulan OpenSlot online randevu ve
          işletme sitesi hizmetinin ("Hizmet") kullanımını düzenler. Hesap açan işletme ("İşletme", "siz") bu koşulları
          kabul etmiş sayılır.</p>

        <h2>1. Hizmetin kapsamı</h2>
        <p>OpenSlot; online randevu formu (widget), yönetim paneli, randevu bildirimleri ve isteğe bağlı olarak işletmeye
          özel web sitesi sunar. Randevu sistemi, sınırları tanıtım sayfasında yazan Ücretsiz paketle ücretsiz,
          aylık ücretli paketlerle (Pro, Pro + Site) sınırsız kullanılabilir. Paketlerin içeriği ve güncel fiyatı tanıtım
          sayfasında yazar.</p>

        <h2>2. Hesap</h2>
        <ul>
          <li>Kayıtta verdiğiniz bilgilerin doğru ve güncel olmasından siz sorumlusunuz.</li>
          <li>Hesabınızın şifresini korumak ve panele eklediğiniz kullanıcıların işlemlerinden siz sorumlusunuz.</li>
          <li>Hesabın yetkisiz kullanıldığını fark ederseniz bize hemen bildirin.</li>
        </ul>

        <h2>3. Müşterilerinizin verileri</h2>
        <p>Randevu alan müşterilerinizin kişisel verileri bakımından <strong>veri sorumlusu sizsiniz</strong>; OpenSlot bu
          verileri yalnızca sizin adınıza ve Hizmet'i sunmak için işleyen <strong>veri işleyendir</strong>. Müşterilerinize
          aydınlatma metni sunmak (panelde Ayarlar bölümünden düzenlenir) ve gerekli rızaları almak sizin
          yükümlülüğünüzdür. Müşteri verilerini kendi amaçlarımız için kullanmayız ve üçüncü kişilere satmayız.</p>

        <h2>4. Ücretli paketler ve ödeme</h2>
        <ul>
          <li>Her yeni hesap, ödeme bilgisi istenmeden 14 günlük Pro denemesiyle başlar. Süre bitince hesap Ücretsiz
            pakette devam eder; kayıtlarınız silinmez, alınmış randevular geçerli kalır, Pro özellikleri kapanır.</li>
          <li>22 Aralık 2026'da yayımlanan paketlerden önce açılmış hesaplar, paketlerin yayına girdiği günden itibaren
            1 yıl boyunca randevu sistemini sınırsız kullanır ve web sitesi paketlerini (Temel, Profesyonel) aynı fiyatla
            almaya devam eder.</li>
          <li>Ücretli paket, ödeme alındıktan sonra açılır. Ödeme şu an online alınmaz; size iletilen yöntemle
            (ör. banka havalesi) yapılır.</li>
          <li>Ücretler, ödediğiniz dönem için peşindir. Dönem bitmeden yenilenmezse hesabınız Ücretsiz
            pakete alınabilir ve web siteniz kapatılabilir; verileriniz silinmez.</li>
          <li>SMS'ler sizin Netgsm hesabınızdan gönderilir ve ücreti o hesaptan ödenir; paket fiyatına dahil değildir.</li>
          <li>Fiyat değişiklikleri, ödenmiş dönemi etkilemez; yeni fiyat bir sonraki dönemde uygulanır ve önceden
            bildirilir.</li>
          <li>Kendi alan adınızın kaydı ve yenilenmesi size aittir; alan adı ücretleri pakete dahil değildir.</li>
        </ul>

        <h2>5. İçerik</h2>
        <p>Panele ve sitenize yüklediğiniz yazı, fotoğraf ve logolar size aittir; bunları yayınlama hakkına sahip
          olduğunuzu kabul edersiniz. Hukuka aykırı, yanıltıcı ya da üçüncü kişilerin haklarını ihlal eden içerikleri
          kaldırma ve gerekirse hesabı askıya alma hakkımız saklıdır. Sitelerdeki hazır tasarımlar ve örnek fotoğraflar
          yalnızca Hizmet içinde kullanılabilir.</p>

        <h2>6. Hizmet sürekliliği</h2>
        <p>Hizmeti kesintisiz ve hatasız sunmak için makul çabayı gösteririz; düzenli yedek alırız. Bakım, güncelleme
          ya da elimizde olmayan nedenlerle (altyapı sağlayıcısı, internet, mücbir sebep) kısa kesintiler olabilir.
          Bildirimlerin (e-posta, SMS, WhatsApp) iletilmesi ilgili sağlayıcılara da bağlıdır.</p>

        <h2>7. Sorumluluğun sınırı</h2>
        <p>Kanunun izin verdiği ölçüde, Hizmet'ten doğan dolaylı zararlardan (kâr kaybı, müşteri kaybı gibi) sorumlu
          değiliz. Doğrudan zararlardan sorumluluğumuz, zararın doğduğu tarihten önceki 12 ayda bize ödediğiniz
          tutarla sınırlıdır. Kast ve ağır kusur hâlleri bu sınırın dışındadır.</p>

        <h2>8. Sona erme ve verilerin silinmesi</h2>
        <p>Hesabınızı istediğiniz zaman kapatabilirsiniz; ödenmiş dönem bitene kadar paketiniz açık kalır, kalan süre
          için iade yapılmaz (tüketiciler için mesafeli satış sözleşmesindeki haklar saklıdır). Koşulların ağır ihlalinde
          hesabı askıya alabilir ya da kapatabiliriz. Hesap kapandığında verileriniz, yasal saklama süreleri dışında,
          makul bir süre içinde silinir; silmeden önce dışa aktarmanız önerilir.</p>

        <h2>9. Değişiklikler</h2>
        <p>Bu koşulları güncelleyebiliriz. Önemli değişiklikleri yürürlüğe girmeden en az 15 gün önce e-postayla ya da
          panelde bildiririz. Değişiklikten sonra Hizmet'i kullanmaya devam etmeniz, yeni koşulları kabul ettiğiniz
          anlamına gelir.</p>

        <h2>10. Uygulanacak hukuk</h2>
        <p>Bu koşullara Türkiye Cumhuriyeti hukuku uygulanır. Uyuşmazlıklarda {F(o.Court, "yetkili mahkeme yeri")}
          mahkemeleri ve icra daireleri yetkilidir. Tüketici sıfatıyla işlem yapanların tüketici hakem heyetine ve tüketici
          mahkemelerine başvuru hakkı saklıdır.</p>
        """;

    private static string Privacy(LegalInfo o) => $"""
        <p>Bu metin, 6698 sayılı Kişisel Verilerin Korunması Kanunu ("KVKK") kapsamında aydınlatma yükümlülüğümüzü
          yerine getirmek için hazırlanmıştır. Veri sorumlusu {F(o.CompanyName, "unvan")}'dır.</p>

        <h2>1. Kimin verilerini işliyoruz?</h2>
        <ul>
          <li><strong>İşletme hesapları:</strong> OpenSlot'a kaydolan işletmelerin yetkilileri ve panel kullanıcıları.
            Bu veriler için veri sorumlusu biziz.</li>
          <li><strong>Randevu alan müşteriler:</strong> İşletmelerin widget'ı ya da sitesi üzerinden randevu alan kişiler.
            Bu veriler için veri sorumlusu ilgili işletmedir; biz yalnızca işletme adına işleriz. Bu verilerle ilgili
            başvurularınızı öncelikle randevu aldığınız işletmeye yapın; bize gelen başvuruları ilgili işletmeye
            iletiriz.</li>
        </ul>

        <h2>2. İşlediğimiz veriler</h2>
        <ul>
          <li>Kimlik ve iletişim: ad soyad, e-posta, telefon.</li>
          <li>İşletme bilgileri: işletme adı, adres, iletişim bilgileri, logo ve fotoğraflar.</li>
          <li>Hesap güvenliği: şifrenin geri döndürülemez özeti (şifrenin kendisi saklanmaz), giriş zamanları,
            IP adresi, panelde yapılan işlemlerin kayıtları.</li>
          <li>Paket ve ödeme: seçilen paket, ödeme tarihi ve tutarı, fatura bilgileri.</li>
        </ul>

        <h2>3. Amaçlar ve hukuki sebepler</h2>
        <ul>
          <li>Hesabı açmak ve Hizmet'i sunmak: sözleşmenin kurulması ve ifası (KVKK m. 5/2-c).</li>
          <li>Faturalama, muhasebe ve resmî makamların taleplerine yanıt: hukuki yükümlülük (m. 5/2-ç).</li>
          <li>Hesap güvenliği, kötüye kullanımın önlenmesi, hizmetin iyileştirilmesi: meşru menfaat (m. 5/2-f).</li>
          <li>Uyuşmazlıklarda hakların korunması: bir hakkın tesisi, kullanılması veya korunması (m. 5/2-e).</li>
        </ul>
        <p>Pazarlama amaçlı ileti göndermeyiz; ileride gönderirsek bunu yalnızca ayrıca onay vermeniz hâlinde yaparız.</p>

        <h2>4. Aktarım</h2>
        <p>Verileriniz yalnızca Hizmet'in gerektirdiği ölçüde; barındırma (sunucu) sağlayıcımıza, e-posta ve SMS/WhatsApp
          gönderim sağlayıcılarına, muhasebe ve hukuk danışmanlarımıza ve kanunen yetkili kurumlara aktarılabilir.
          Sağlayıcılarımızın yurt dışında bulunması hâlinde aktarım, KVKK m. 9'daki şartlara uygun olarak yapılır.
          Verilerinizi satmayız.</p>
        <p><strong>WhatsApp mesajları:</strong> Randevu aldığınız işletme WhatsApp bildirimini açtıysa ve randevu alırken ayrıca
          izin verdiyseniz adınız, telefon numaranız, işletmenin adı ve telefonu ile randevu tarihiniz ve saatiniz, mesajı
          iletmek için WhatsApp'ın sahibi Meta'ya (yurt dışına) aktarılır; aldığınız hizmetin adı aktarılmaz. İzin vermek
          zorunlu değildir. Gelen mesaja DUR yazarak vazgeçebilirsiniz; numaranız yeniden mesaj gönderilmemesi için saklanır.
          Bu numaraya yazdığınız diğer mesajların içeriği saklanmaz.</p>

        <h2>5. Saklama süresi</h2>
        <p>Hesap verileri, hesabınız açık kaldığı sürece ve kapandıktan sonra yasal zamanaşımı ve saklama süreleri
          boyunca saklanır; süre dolunca silinir, yok edilir ya da anonim hâle getirilir. Doğrulanmayan kayıt
          başvuruları 24 saat sonra geçersiz olur ve silinir.</p>

        <h2>6. Çerezler</h2>
        <p>Tanıtım sayfamızda reklam ya da izleme çerezi ve üçüncü taraf ölçüm aracı kullanmayız. Panelde oturumunuzu
          sürdürmek için yalnızca tarayıcınızın oturum depolaması kullanılır; sekme kapanınca
          silinir.</p>

        <h2>7. Haklarınız</h2>
        <p>KVKK m. 11 uyarınca; verilerinizin işlenip işlenmediğini öğrenme, bilgi isteme, amacına uygun kullanılıp
          kullanılmadığını öğrenme, aktarıldığı kişileri bilme, eksik ya da yanlışsa düzeltilmesini, şartları oluşmuşsa
          silinmesini isteme, otomatik sistemlerle analiz sonucu aleyhinize bir sonuca itiraz etme ve kanuna aykırı
          işleme nedeniyle zarara uğramanız hâlinde zararın giderilmesini talep etme haklarına sahipsiniz.</p>
        <p>Başvurularınızı {F(o.Email, "e-posta")} adresine{(string.IsNullOrWhiteSpace(o.Kep) ? "" : $", {E(o.Kep)} KEP adresine")}
          ya da aşağıdaki adrese yazılı olarak iletebilirsiniz. Başvurular en geç 30 gün içinde ücretsiz sonuçlandırılır.</p>
        """;

    private static string DistanceSale(LegalInfo o) => $"""
        <p>Bu metin, OpenSlot'un ücretli paketlerinin (Pro, Pro + Site) satın alınmasına ilişkin ön bilgilendirme
          formu ve mesafeli satış sözleşmesidir. Ücretsiz paket ve 14 günlük deneme bu
          sözleşmenin konusu değildir. Paketlerden önce kaydolan işletmelerin 1 yıl boyunca aldığı Temel ve Profesyonel web
          sitesi paketlerine de bu sözleşme uygulanır.</p>

        <h2>1. Taraflar</h2>
        <p><strong>Hizmet sağlayıcı:</strong> aşağıda bilgileri yazılı {F(o.CompanyName, "unvan")}.<br>
          <strong>Alıcı:</strong> OpenSlot'a kaydolan ve paket talep eden işletme; bilgileri kayıt sırasında verilen ve
          panelde kayıtlı olan bilgilerdir.</p>

        <h2>2. Konu ve hizmetin nitelikleri</h2>
        <ul>
          <li><strong>Pro paket:</strong> randevu sisteminin personel, oda, saha ve randevu sayısı sınırı olmadan kullanımı;
            e-posta ile hatırlatma, alıcının kendi Netgsm hesabıyla SMS gönderimi, raporlar ve seans paketleri.</li>
          <li><strong>Pro + Site paketi:</strong> Pro paketteki her şey ve işletmenin sektörüne uygun hazır web sitesi, size
            verilen alt alan adında ya da işletmenin kendi alan adında; hizmetler, fiyatlar, ekip ve çalışma saatleri
            panelden kendiliğinden gelir; sayfada online randevu; barındırma ve https sertifikası dahildir.</li>
          <li>Alan adının kaydı ve ücreti ile SMS ücretleri alıcıya aittir.</li>
          <li>Güncel aylık fiyatlar tanıtım sayfasında Türk lirası olarak ve KDV hariç yazar; KDV ve ödenecek toplam tutar
            ödeme bilgileriyle birlikte iletilir ve faturada gösterilir.</li>
        </ul>

        <h2>3. Ödeme ve ifa</h2>
        <ul>
          <li>Paket kayıt sırasında ya da panelden talep edilir; talep sonrası size ödeme bilgileri iletilir. Ödeme
            online alınmaz.</li>
          <li>Ödeme alındıktan sonra paket açılır (Pro + Site'ta siteniz yayına girer); ödenen dönem panelde "Paket"
            sayfasında görünür.</li>
          <li>Sözleşme, ödenen dönem boyunca geçerlidir ve yeni ödemeyle aynı koşullarla uzar. Ödeme yapılmazsa dönem
            sonunda hesap Ücretsiz pakete alınabilir ve site kapatılabilir; kayıtlar silinmez.</li>
        </ul>

        <h2>4. Cayma hakkı</h2>
        <p>Alıcı tüketici ise, sözleşmenin kurulduğu (ödemenin yapıldığı) tarihten itibaren 14 gün içinde gerekçe
          göstermeden cayma hakkına sahiptir. Cayma bildirimi {F(o.Email, "e-posta")} adresine yazılı olarak
          yapılabilir; ödenen tutar bildirimden itibaren 14 gün içinde aynı yöntemle iade edilir.</p>
        <p>Mesafeli Sözleşmeler Yönetmeliği m. 15/1-(ğ) uyarınca, cayma süresi dolmadan tüketicinin onayıyla ifasına
          başlanan hizmetlerde cayma hakkı kullanılamaz. Paketin açılmasını cayma süresi içinde istemeniz,
          bu onay anlamına gelir; paket açılmadan önce bu konuda ayrıca bilgilendirilirsiniz.</p>
        <p>Alıcının tacir olarak (ticari ya da mesleki amaçla) işlem yaptığı hâllerde tüketici mevzuatındaki cayma
          hakkı uygulanmaz; sona erme için kullanım koşullarının 8. maddesi geçerlidir.</p>

        <h2>5. Şikâyet ve uyuşmazlıklar</h2>
        <p>Şikâyetlerinizi {F(o.Email, "e-posta")} adresine iletebilirsiniz. Tüketiciler, parasal sınırlar
          dahilinde yerleşim yerlerindeki ya da işlemi yaptıkları yerdeki tüketici hakem heyetine, sınırları aşan
          uyuşmazlıklarda tüketici mahkemesine başvurabilir.</p>

        <h2>6. Diğer hükümler</h2>
        <p>Bu sözleşmede hüküm bulunmayan konularda <a href="/yasal/kullanim-kosullari">kullanım koşulları</a> ve
          <a href="/yasal/gizlilik">gizlilik politikası</a> uygulanır. Alıcı, paketi talep etmeden önce bu metni okuduğunu
          ve elektronik ortamda onayladığını kabul eder.</p>
        """;
}
