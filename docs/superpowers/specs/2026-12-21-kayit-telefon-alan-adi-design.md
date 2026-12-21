# Kayıt formu: iletişim telefonu ve alan adı talebi: tasarım

Tarih: 2026-12-21 · Durum: kullanıcı yönü onayladı ("uygun")

## Amaç ve neden

Kullanıcı: "Müşteri kayıt olurken telefon yazmıyor. Kayıt olurken kendi domaininde site istiyorsa domainini yazması
lazım; domain boşta ise, satın alınmamış ise iletişime geç gibi alan olsun; profesyonel bir şekilde ayarla."

Bugün kayıt formu (panel `#/kayit`, 4 adım: İşletme · Sektör · Paket · Hesap) telefon istemiyor; Temel/Profesyonel
seçenlere "sizinle iletişime geçeriz" denmesine rağmen satış ekibinin elinde yalnızca e-posta var. Profesyonel
("kendi alan adınızda") seçen kişiden alan adı da alınmıyor.

Başarı: satış ekibi her yeni kaydın sahibine telefonla ulaşabilir; Profesyonel isteyenin alan adını ve o alan
adının alınmış mı, boşta mı olduğunu konsolda ve satış e-postasında görür; müşteri formda durumu dürüstçe öğrenir.

## Kararlar (kullanıcının)

- Telefon, **müşteriye ulaşmak için** ayrı bir alandır (işletme telefonu değil). Sitede, widget'ta, randevu
  e-postalarında hiçbir yerde görünmez.
- Alan adı kontrolü **kayıt sırasında canlı**: resmi kayıt sorgusu (RDAP; gTLD'ler) ve `.tr` için TRABIS whois;
  yanıt alınamazsa "kontrol edemedik" denir, tahmin yürütülmez.

## Hedefler

- Hesap adımında zorunlu **Telefon** alanı ("Size ulaşmamız için; sitenizde görünmez").
- Paket adımında Profesyonel seçilince isteğe bağlı **Alan adınız** alanı ve canlı durum satırı:
  - alınmış → "isletmem.com kayıtlı görünüyor. Ödemeden sonra sitenizi bu adrese bağlarız; DNS ayarını size
    göstereceğiz."
  - boşta → "isletmem.com henüz alınmamış. Alan adını satın almanız gerekir; ekibimiz sizi arayıp satın alma ve
    kurulumda yardımcı olur."
  - bilinmiyor → "Bu alan adını otomatik kontrol edemedik; ekibimiz kontrol edip size dönecek."
  - geçersiz → doğrulama hatası (ör. "Alan adını isletmem.com biçiminde yazın.").
  - boş bırakılırsa not: "Alan adınız yok mu? Boş bırakın; ekibimiz uygun bir ad seçmenize yardım eder."
- Alan adı ve durumu kayıt isteğinde, sonra işletmede saklanır; telefon sahibin kullanıcısında saklanır.
- Görünürlük: yönetici konsolu (İşletmeler listesi sahip sütunu, işletme sayfası, Kayıt istekleri) ve satış
  e-postası (`SitePlanRequest` şablonuna `{telefon}`, `{alan_adi}` yer tutucuları).

## Hedef dışı

- Alan adının satın alınması ya da otomatik bağlanması (bugünkü süreç aynı: yönetici paketi açar, sahip ya da
  yönetici alan adını "Web sitem"/konsoldan ekler).
- Ayarlar → Web sitem'den sonradan Profesyonel isteyen için alan adı alanı (ayrı iş olabilir).
- Sahibin telefonunu sonradan panelden düzenlemesi; mevcut kullanıcılar için telefon zorunluluğu.
- Telefona SMS doğrulaması.

## Anti-hedefler

- Yanlış "boşta" / "alınmış" bilgisi: emin olunamayan her durumda "kontrol edemedik".
- Telefonun herkese açık bir yerde görünmesi.
- Alan adı sorgusunun kayıt formunu yavaşlatması ya da dış servis yokken kaydı engellemesi.

## Yaklaşımlar

1. **Kayıt sırasında canlı kontrol** (seçilen): RDAP + TRABIS whois, önbellek, sınır, "bilinmiyor" geri dönüşü.
2. DNS'e bakarak tahmin: basit ama alınmış-ayarlanmamış adı "boşta" gösterebilir; yanlış bilgi.
3. Kontrol yok, yalnızca kaydet: istenen bu değil.

## Tasarım

### Veri

- `User.Phone` (`string?`, en fazla 30). Kayıtta sahip için zorunlu; diğer kullanıcılar için boş.
- `SignupRequest`: `OwnerPhone` (`string?`), `RequestedDomain` (`string?`), `RequestedDomainStatus` (`DomainRegistration?`).
- `Tenant`: `RequestedDomain`, `RequestedDomainStatus` (kayıt tamamlanınca istekten kopyalanır). Paket açılınca
  silinmez: yönetici alan adını eklerken başvuru olarak görür.
- `enum DomainRegistration { Registered, Available, Unknown }`.
- Tek migration.

### Alan adı sorgusu

- `IDomainRegistry.CheckAsync(string registrable, CancellationToken) → DomainRegistration` (testte sahte).
- Gerçek uygulama:
  - `.tr` ile bitenler: `whois.trabis.gov.tr:43`; yanıtta "No match found" → Available, "Domain Name:" → Registered,
    başka her şey / zaman aşımı → Unknown.
  - Diğerleri: IANA RDAP önyükleme dosyası (`https://data.iana.org/rdap/dns.json`, 24 saat önbellek) → TLD'nin
    RDAP adresi; `GET {base}domain/{ad}`: 404 → Available, 200 → Registered, başka → Unknown. TLD listede yoksa Unknown.
  - Her dış çağrı en fazla 4 sn; sonuç 10 dk bellekte önbellekli.
- Kayıt edilebilir ad: `DomainNames.TryNormalize` ile normalleştirilir, baştaki `www.` atılır; `.tr` altında ikinci
  düzey (`com.tr`, `net.tr`, `org.tr`, `gen.tr`, `web.tr`, `biz.tr`, `info.tr`, `av.tr`, `dr.tr`, `bel.tr`, `tel.tr`,
  `name.tr`, `tv.tr`, `edu.tr`, `k12.tr`, `gov.tr`, `pol.tr`, `bbs.tr`, `nom.tr`) ise son 3 etiket, değilse son 2.
  Platformun kendi alan adı altındaki adlar reddedilir (`DomainNames.IsUnder`).
- `GET /api/signup/domain?value=` → `{ ok, domain, status: "registered"|"available"|"unknown", error }`;
  `RateLimits.PublicRead` ile sınırlı.
- `POST /api/signup`: alan adı yalnızca `sitePlan = professional` iken kabul edilir; durum sunucuda yeniden
  hesaplanır (istemciye güvenilmez; önbellekten gelir). Dış servis hatası kaydı engellemez (Unknown).

### Form (panel `app.js` → `renderSignup`)

- Paket adımı: Profesyonel seçiliyken plan notunun altında "Alan adınız (isteğe bağlı)" alanı + `aria-live` durum
  satırı (300 ms gecikmeli sorgu, kısa adın kontrolüyle aynı kalıp). Başka paket seçilince alan gizlenir ve
  gönderilmez. Geçersiz alan adıyla "Devam" edilemez.
- Hesap adımı: Ad soyad · E-posta · **Telefon** (`type=tel`, `autocomplete=tel`, ipucu: "Size ulaşmamız için; sitenizde
  görünmez.") · Şifre · onay.
- Kayıt sonrası ekran (`renderSignupSent`): Profesyonel ve alan adı boştaysa/bilinmiyorsa bir cümle: "Alan adınız
  için sizi arayacağız."

### Sunucu doğrulaması

- `SignupDto` + `Phone`, `Domain`. `SignupEndpoints.Validate`: telefon zorunlu, mevcut `PhonePattern` kuralı ve en az
  10 rakam ("Size ulaşabilmemiz için geçerli bir telefon numarası yazın."); alan adı yalnız Profesyonel'de, geçerli
  biçimde.

### Konsol ve e-posta

- İşletmeler listesi: sahip sütununda telefon (varsa). İşletme sayfası: sahibin telefonu (`tel:` bağlantısı) ve
  "Kayıtta istenen alan adı: isletmem.com · Boşta/Kayıtlı/Kontrol edilemedi" satırı.
- Kayıt istekleri tablosu: telefon ve alan adı (durum çipiyle).
- `SitePlanRequest` e-postası: "Telefon: {telefon}" ve "Alan adı: {alan_adi}" satırları (`{alan_adi}` örn.
  "isletmem.com (henüz alınmamış, satın alınması gerekiyor)" ya da "belirtilmedi").

## Kısıtlar

- .NET 8 API, vanilla JS panel; mevcut kalıplar (kısa ad kontrolü, `Validation`, `PlatformEmails`).
- Canlıda hesap açılmaz, form gönderilmez: doğrulama yerelde ve testlerle.
- Metinler Türkçe; ürünün yapmadığı bir şey vaat edilmez (alan adını biz satın almıyoruz, "yardımcı olur" deriz).
- Testler: `tests/OpenSlot.Tests` (birim: doğrulama, kayıt edilebilir ad, whois/RDAP yanıt yorumlama) ve
  `tests/OpenSlot.IntegrationTests` (uç nokta, sahte `IDomainRegistry`).

## Builder'a bırakılanlar

- Durum satırlarının simge/renkleri (mevcut `slug-state` sınıfları), alan adının konsolda tam yeri.
- Whois/RDAP istemcisinin iç yapısı; önbellek anahtarı.
- Mevcut kayıtlı `SitePlanRequest` şablonu özelleştirilmişse yeni yer tutucular yalnızca varsayılan metne eklenir.
