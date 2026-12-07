# OpenSlot

**Açık kaynak, kural tabanlı kaynak rezervasyon motoru.**

Hastane, halı saha, spor salonu, stüdyo, araç kiralama... Hepsi aynı problemi çözer:
*bir kaynağı, belirli bir zaman aralığı için, kurallara uyarak ve çakışma olmadan ayırmak.*

OpenSlot bu problemi tek seferde ve doğru şekilde çözer. Her işletme kod yazmadan, sadece
**ayar yaparak** kendi rezervasyon sistemini kurar.

| İşletme | Kaynaklar | Hizmet | Kural |
|---|---|---|---|
| Şehir Polikliniği | 3 doktor, 3 oda | Muayene / kontrol / check-up = 1 doktor **+** 1 oda | Oda temizliği 10 dk, öğle arası, en az 1 saat önceden, en fazla 30 gün ileri |
| Yıldız Halı Saha | 2 saha, 30 çift krampon | Maç (60/90 dk), maç + 10 çift krampon | Ekipman stoğu kontrolü, 6 saat öncesine kadar iptal |
| FitLife Spor Salonu | 20 kişilik yoga, 12 kişilik pilates stüdyosu, 3 eğitmen | Grup dersleri, kişisel antrenman | Kapasite kontrolü, eğitmen seçimi |

Üçü de **aynı kod**, sadece farklı ayar.

**Demo verisi** ilk açılışta otomatik yüklenir: her işletme için son 8 haftanın rezervasyon geçmişi
(tamamlandı / gelmedi / iptal) ve önümüzdeki 3 haftanın onaylı rezervasyonları, tekrar gelen müşteriler,
KVKK onay kayıtları ve kapalı dönemler (izin, bakım, yılbaşı). Toplam ~6.500 rezervasyon; hepsi motorun
kurallarına uyar (çakışma denetimi 0 döner). Sıfırdan yüklemek için: `docker compose down -v && docker compose up --build`.

---

## Neden OpenSlot? Çift rezervasyon problemi

Çoğu randevu sistemi şöyle yazılır:

```
1. SELECT → bu saat dolu mu?
2. Değilse INSERT
```

İki kişi **aynı anda** aynı saati isterse ikisi de 1. adımda "boş" görür ve ikisi de kaydedilir.
OpenSlot ilgili kaynak satırlarını `UPDLOCK, HOLDLOCK` ile kilitler. İkinci istek, ilki bitene kadar
bekler ve güncel veriyi görür.

### Yük testi sonucu (50 kişi aynı anda aynı saati istiyor)

| Senaryo | Gerçek kapasite | Kilitsiz yöntem | OpenSlot |
|---|---|---|---|
| Halı saha (2 saha) | 2 | **10 maç sattı** ❌ | 2 ✅ |
| Yoga dersi (20 kişi) | 20 | **34 kişi aldı** ❌ | 20 ✅ |

Kendin dene: `dotnet run --project tests/OpenSlot.LoadTest`

---

## Hızlı başlangıç

### Docker ile (önerilen)

```bash
docker compose up --build
```

- Yönetim paneli: http://localhost:5080/panel/ (aşağıdaki demo hesaplarıyla giriş yapın)
- Swagger arayüzü: http://localhost:5080/swagger
- Widget'ın gömülü olduğu örnek işletme sitesi: http://localhost:8081 (`samples/ornek-site`)
- Demo e-posta kutusu (Mailpit): http://localhost:8025 — onay, iptal ve hatırlatma e-postaları buraya düşer

### Yönetim paneli

Ek bir derleme adımı olmayan, API ile aynı sunucudan servis edilen bir web arayüzü (`wwwroot/panel`,
saf HTML/CSS/JS modülleri):

- **Bugün (ana sayfa):** günün rezervasyon sayısı (sırada / devam eden), kaynak türü başına bugünkü doluluk,
  tamamlanan / gelmeyen / iptal sayıları, sıradaki 5 randevu, şu an devam edenler ve bugünün iptalleri. Saati geçip
  "Tamamlandı / Gelmedi" işaretlenmemiş rezervasyonlar ayrıca uyarı olarak listelenir. Satıra tıklamak rezervasyon
  detayını açar; ekran 60 sn'de bir yenilenir.
- **Takvim:** gün görünümünde her kaynak bir sütun, hafta görünümünde seçilen kaynağın 7 günü. Çalışma
  saati dışı ve kapalı dönemler taralı gösterilir, şu anki saat çizgisi vardır, ekran 60 sn'de bir yenilenir.
  Boş bir hücreye tıklamak o saat ve kaynakla yeni rezervasyon penceresini açar.
- **Rezervasyon ekleme:** hizmet ve tarih seçilince API'nin önerdiği boş saatler listelenir; kaynak tercihi
  verilebilir. Saat bu arada dolarsa (409) liste yenilenir.
- **Rezervasyon detayı:** iki adımlı iptal; **saati değiştir** (REZ-07: tarih ve kaynak tercihiyle boş saatler,
  seçip onaylayınca tek işlemde taşınır, kod aynı kalır, müşteriye "saat değişti" bildirimi gider); saati gelen rezervasyonu "Tamamlandı" / "Gelmedi" olarak işaretleme
  ve bu ikisi arasında düzeltme.
- **Müşteriler:** rezervasyonlar telefon numarasıyla (biçimden bağımsız, son 10 hane) aynı müşteri kartında
  toplanır. Liste arama ve sıralama (son rezervasyon, ad, en çok gelen, en çok gelmeyen) sunar; kart toplam /
  geldi / gelmedi / iptal / yaklaşan sayılarını ve tüm rezervasyon geçmişini gösterir. Ad ve e-posta
  düzeltilebilir. Sık gelmeyen müşteri işaretlenir (yalnızca görsel uyarı).
- **KVKK silme talebi:** işletme sahibi müşteriyi anonimleştirebilir. Ad, telefon, e-posta, notlar, bildirim
  içerikleri ve rıza kayıtlarındaki IP silinir; rezervasyonlar ve durumları istatistik için kalır. İleri tarihli
  onaylı rezervasyonu olan müşteri önce iptal edilmelidir. Geri alınamaz.
- **Rezervasyonlar listesi:** tarih aralığı, hizmet, kaynak, durum ve müşteri adı/telefonuna göre filtre.
- **Kaynaklar:** kaynak listesi ve formu (ad, tür, kapasite, tampon, sıra, açıklama, aktiflik); gün gün
  çalışma saati düzenleyici (bir güne birden çok aralık, ör. öğle arası; Pazartesi'yi hafta içine kopyalama).
  Kaynak türleri ekleme/yeniden adlandırma/silme (kullanımdaki tür silinemez). Kapalı dönemler: kaynak veya
  tüm işletme, tüm gün ya da saat aralığı; çakışan onaylı rezervasyonlar uyarı olarak gösterilir.
  **Resmi tatiller** (ÇAL-04) düğmesi seçilen yılın Türkiye resmi tatillerini (arifeler 13:00'ten itibaren yarım gün)
  işletme geneli kapalı dönem olarak tek seferde ekler; eklenmiş ve geçmiş olanlar işaretlenir.
- **Hizmetler:** süre, slot adımı, fiyat, açıklama, kaynak gereksinimleri (tür + miktar) ve rezervasyon
  kuralları (en az önceden, en fazla ileri, müşteri iptal süresi).
- **Ayarlar:** işletme bilgileri (ad, saat dilimi, para birimi, ana renk, logo, iletişim), widget'tan aynı
  telefonla günde en fazla kaç rezervasyon yapılabileceği (REZ-10; 0 = sınırsız, personel girişleri sınıra takılmaz), kullanıcılar ve
  roller (ekleme, rol/aktiflik, şifre sıfırlama / kilit açma), kendi şifresini değiştirme.
- **Widget ve KVKK:** dile göre hazır gömme kodu (kopyala düğmesi), müşterinin kaynak seçip seçemeyeceği,
  KVKK aydınlatma metni (değiştikçe sürümü artar) ve widget'ın canlı önizlemesi.
- **Bildirimler:** bildirimleri açıp kapatma, hatırlatma süresi (0–168 saat önce), kanal durumu, gönderim
  kaydı (durum filtresi, mesaj içeriği) ve başarısız bildirimi elle yeniden deneme.
- **Entegrasyon** (ENT-01/02): API anahtarı oluşturma (yetki seçerek; anahtar yalnızca bir kez gösterilir, sunucuda
  SHA-256 özeti tutulur), iptal etme ve son kullanım zamanı. Webhook ekleme/düzenleme/durdurma, "Test gönder",
  gönderim kaydı (HTTP kodu, süre, gönderilen JSON gövde) ve başarısız gönderimi elle yeniden gönderme.
- **Roller:** işletme sahibi her şeyi düzenler; personel kaynak, hizmet ve ayarları yalnızca görüntüler.
- **Raporlar:** tarih aralığı (son 7/30/90 gün, bu ay, geçen ay, önümüzdeki 14 gün veya özel). Kaynak türü
  başına doluluk, iptal ve gelmeme oranı kutuları; kaynak başına doluluk çubukları; seçilen kaynak türü için
  günlük doluluk grafiği (tablo görünümüyle); gün × saat yoğunluk ısı haritası; hizmet bazında durum ve oranlar.
- **Askıya alma** (İŞL-04): platform yöneticisi Ayarlar'dan işletmeyi gerekçesiyle askıya alır / askıdan çıkarır.
  Askıdaki işletme yeni rezervasyon almaz (widget "şu anda rezervasyon kabul etmiyor" der, API 403
  `tenant_suspended`); panel açık kalır ve her ekranda uyarı gösterilir, mevcut rezervasyonlar yönetilebilir.
- Platform yöneticisi önce işletme seçer veya yeni işletmeyi sahibiyle birlikte oluşturur. Yeni işletme boş ya da
  bir **sektör şablonuyla** açılabilir (aşağıda).
  Oturum sekme kapanınca biter (sessionStorage).

Sıfırdan kurulum akışı: **Yeni işletme → Ayarlar → Kaynak türleri → Kaynaklar (çalışma saatleri) →
Hizmetler → Takvimden rezervasyon.** Hiçbiri kod veya SQL gerektirmez.

**Sektör şablonları** (İŞL-05) bu adımları tek seçimle yapar; her şey sonra panelden değiştirilebilir:

| Şablon | Kaynaklar | Hizmetler |
|---|---|---|
| 🏥 Klinik / poliklinik | 2 doktor (hafta içi, öğle arası), 2 muayene odası (10 dk temizlik) | Muayene, Kontrol (doktor + oda) |
| ⚽ Halı saha | 2 saha (her gün 10–23), krampon stoğu (kapasite 20) | Maç 60 / 90 dk, Maç + 10 çift krampon |
| 💈 Berber / kuaför | 3 usta (Salı–Pazar, 5 dk hazırlık) | Saç kesimi, Sakal tıraşı, Saç + sakal |
| 💪 Spor salonu / stüdyo | Grup stüdyosu (15 kişi), 2 eğitmen | Grup dersi, Kişisel antrenman |

Şablonlar `Templates/SectorTemplates.cs` içinde veri olarak tanımlıdır; yeni sektör, listeye bir kayıt eklenerek
eklenir.

- Güvenlik: sıkı CSP (`script-src 'self'`, satır içi stil/betik yok), kullanıcı verisi yalnızca metin düğümü
  olarak eklenir (innerHTML kullanılmaz).

### Rezervasyon widget'ı

İşletmenin kendi web sitesine tek satırla eklenir:

```html
<script src="https://openslot.example.com/widget/openslot.js" data-tenant="sehir-poliklinigi" data-lang="tr" async></script>
```

Widget betiğin bulunduğu yere yerleşir. Konumu kendiniz belirlemek isterseniz etiketi sayfada istediğiniz yere koyun:
`<openslot-booking tenant="sehir-poliklinigi" lang="en"></openslot-booking>` (`api` niteliği farklı bir sunucu için).

- **Shadow DOM:** sitenin CSS'i widget'ı bozmaz, widget'ın CSS'i siteye sızmaz. Renk ve logo işletme ayarlarından
  gelir; yazı rengi, ana rengin kontrastına göre (WCAG) otomatik seçilir.
- **Adımlar:** hizmet (tek hizmet varsa atlanır) → kaynak tercihi (isteğe bağlı, "fark etmez") → takvimde boş günler
  → sabah/öğle/akşam gruplu boş saatler → bilgiler ve KVKK onayı → rezervasyon kodu, takvime ekle (.ics).
- **Yönetim:** müşteri rezervasyon kodu + telefonla rezervasyonunu görür, iptal süresi içindeyse iptal eder.
- Mobil uyumlu, klavyeyle kullanılabilir (odak her adımda başlığa taşınır), Türkçe ve İngilizce.
- Seçilen saat bu arada dolarsa (409) müşteri uyarılır ve güncel saatler gösterilir.

**KVKK:** girişsiz rezervasyon, müşterinin güncel aydınlatma metni sürümünü onaylamasını gerektirir
(`consentVersion`). Onay, rezervasyonla aynı işlemde metin sürümü, zaman (UTC) ve IP adresiyle `Consents`
tablosuna yazılır. Panelden eklenen rezervasyonlar bu kontrolden muaftır.

### Giriş ve demo hesapları

Yönetim uç noktaları JWT ile korunur. `POST /api/auth/login` ile token alın, Swagger'da **Authorize**
düğmesine yapıştırın. Rezervasyon widget'ının kullandığı uç noktalar (widget yapılandırması, müsaitlik,
rezervasyon oluşturma, kodla görüntüleme ve iptal) girişsiz çalışır ama IP başına hız sınırına tabidir.

| Rol | E-posta | Yetki |
|---|---|---|
| Platform yöneticisi | `ADMIN_EMAIL` (varsayılan `admin@openslot.test`) | İşletme ekleme, tüm işletmeler |
| İşletme sahibi | `sahip@{slug}.test` (ör. `sahip@sehir-poliklinigi.test`) | İşletmedeki her şey, kullanıcı yönetimi |
| Personel | `personel@{slug}.test` | Kaynak/rezervasyon/kapalı dönem görüntüleme, rezervasyon iptali |

Demo şifreleri `docker-compose.yml` içindeki `ADMIN_PASSWORD` ve `DEMO_USER_PASSWORD` varsayılanlarıdır.

> ⚠ Bu değerler (JWT anahtarı dahil) yalnızca yerel demo içindir. Gerçek kurulumda `.env` dosyasıyla
> `JWT_KEY` (en az 32 karakter, rastgele), `ADMIN_EMAIL`, `ADMIN_PASSWORD` verin ve `DEMO_USER_PASSWORD`'ı boş bırakın.

### Docker olmadan

1. SQL Server kurulu olsun (Express veya Developer sürümü yeterli).
2. `src/OpenSlot.Api/appsettings.json` içindeki bağlantı cümlesini düzenle.
3. Çalıştır:

```bash
cd src/OpenSlot.Api
dotnet run
```

Uygulama açılışta veritabanını ve tabloları kendisi oluşturur (EF Core migration).
Tabloları elle kurmak istersen: `db/schema.sql`

### Testler

```bash
dotnet test tests/OpenSlot.Tests                     # birim testleri (kural motoru, raporlar, şablonlar…)
dotnet test tests/OpenSlot.IntegrationTests          # entegrasyon testleri (Docker gerekir)
(cd tests/OpenSlot.UiTests && npx playwright test)   # arayüz testleri (çalışan sistem gerekir, aşağıya bakın)
dotnet run --project tests/OpenSlot.LoadTest -- \
  http://localhost:5080 yildiz-halisaha 2   # eşzamanlılık testi (varsayılan: 40 gün sonra 20:00, 50 istek)
```

**Entegrasyon testleri** Testcontainers ile geçici bir SQL Server 2022 kapsayıcısı açar ve API'yi derlenmiş
haliyle gerçek Kestrel sunucusunda (rastgele yerel port) bu veritabanına bağlayıp HTTP üzerinden sınar:

- her sektör şablonuyla açılan işletmenin hemen rezervasyon alabilmesi,
- rezervasyonun müsaitliği düşürmesi, kapasite dolunca 409, iptalin saati geri açması, kodla görüntüleme,
- girişsiz rezervasyonda KVKK onayı zorunluluğu,
- aynı saate 20 eş zamanlı istek: yalnızca kapasite kadar (2 saha) kabul, kapasite aşımı 0,
- tenant ayrımı (başka işletmenin verisine 403/404), girişsiz 401, personel yetki sınırları,
- SQL enjeksiyonu denemeleri (arama alanları ve işletme adı),
- telefonla müşteri eşleştirme ve bildirim giden kutusu,
- doluluk ve iptal raporunun rezervasyonlarla tutarlılığı.

**Arayüz testleri (Playwright)** widget'ı gerçek bir tarayıcıda, OpenSlot'tan farklı bir kökende açılan
"müşteri sitesine" gömülü olarak uçtan uca sınar. Her test masaüstü (Chrome) ve mobil (Pixel 7) görünümde çalışır:

- rezervasyon → kod → "Rezervasyonumu yönet" → iki adımlı iptal (API ile doğrulanır),
- KVKK onayı olmadan gönderilememesi,
- saat bu arada dolarsa "az önce doldu" mesajı ve güncel saatler,
- sitenin saldırgan stillerinin widget'ı bozmaması (Shadow DOM), İngilizce widget, askıdaki işletme,
- mobilde her adımda yatay taşma olmaması, ≥ 44 px dokunma hedefleri (takvim günleri ≥ 40 px), telefon alanında `type=tel`.

```bash
docker compose up -d                 # testler çalışan sisteme bağlanır
cd tests/OpenSlot.UiTests
npm install
npx playwright install chromium      # ilk seferde (~150 MB)
npx playwright test                  # rapor: npx playwright show-report
```

Ortam değişkenleri: `OPENSLOT_URL` (varsayılan `http://localhost:5080`), `OPENSLOT_ADMIN_EMAIL`,
`OPENSLOT_ADMIN_PASSWORD` (varsayılan: docker-compose demo yöneticisi). Testler her çalıştırmada
şablonla yeni bir işletme açar; demo verisine dokunmaz. Açılan işletmeler (`ui-…`) test bitince
silinir; yarıda kalmış eski çalıştırmaların artıkları da bir sonraki çalıştırmada temizlenir. Hız sınırı nedeniyle arka arkaya çalıştırmalar
arasında bir dakika beklemek gerekebilir.

**Kabul testi:** gereksinim tablosundaki her Zorunlu madde için elle uygulanan senaryolar ve ilgili
otomatik testler [docs/KABUL-KONTROL-LISTESI.md](docs/KABUL-KONTROL-LISTESI.md) dosyasındadır.

---

## Mimari

```
src/OpenSlot.Api
├── Domain/Entities.cs         Tenant, ResourceType, Resource, WorkingHour,
│                              Service, ServiceRequirement, Booking, BookingResource
├── Data/                      EF Core DbContext, migration'lar, demo verisi
├── Engine/BookingEngine.cs    ★ Rezervasyon motoru (müsaitlik + kilitli rezervasyon)
├── Notifications/             Giden kutusu, şablonlar, e-posta/SMS kanalları, arka plan gönderici
├── Reports/ReportCalculator   Doluluk, oran ve ısı haritası hesapları (saf fonksiyonlar)
├── Templates/SectorTemplates  Sektör şablonları
└── Api/                       REST uç noktaları (Endpoints, CustomerEndpoints, ReportEndpoints)
tests/
├── OpenSlot.Tests             Birim testleri (xUnit)
├── OpenSlot.IntegrationTests  Entegrasyon testleri (xUnit + Testcontainers + gerçek SQL Server)
└── OpenSlot.LoadTest          Eşzamanlılık testi
db/schema.sql                  SQL Server şeması
```

### Veri modeli

```
Tenant ─┬─ ResourceType ── Resource ── WorkingHour
        │                     │
        ├─ Service ── ServiceRequirement (hangi türden kaç birim?)
        │
        ├─ Customer ── Booking ── BookingResource (hangi kaynaktan kaç birim kullanıldı?)
        │                 └──── NotificationLog (onay / iptal / hatırlatma × e-posta / SMS)
        └─ (Consent: rezervasyondaki KVKK rızası)
```

- **Resource.Capacity**: aynı anda kaç birim kullanılabilir (doktor 1, yoga salonu 20, krampon 30).
- **Resource.BufferMinutes**: her rezervasyondan sonraki hazırlık/temizlik süresi.
- **ServiceRequirement**: bir hizmetin hangi kaynak türlerinden kaçar birim istediği.
  "Muayene = 1 Doktor + 1 Oda" gibi çoklu kaynak ihtiyacı buradan gelir.

### Bildirimler

```
Rezervasyon oluştur/iptal ──(aynı SaveChanges)──▶ NotificationLogs (giden kutusu, Pending)
NotificationWorker (15–30 sn'de bir) ──▶ hatırlatma zamanı gelenleri kuyruğa ekler
                                     └─▶ Pending kayıtları kanala gönderir ──▶ Sent / yeniden dene / Failed
```

- **Giden kutusu (outbox):** bildirim, rezervasyon değişikliğiyle aynı işlemde yazılır. Rezervasyon kaydedilip
  bildirimi kaybolmaz; SMTP çökse bile rezervasyon alınır.
- **Mesajlar:** onay, iptal (yalnızca ileri tarihli rezervasyonlar) ve hatırlatma. E-posta yalnızca adresini
  bırakan müşteriye, SMS her müşteriye gider. Şablonlar Türkçedir (`Notifications/NotificationTemplates.cs`).
- **Hatırlatma:** başlangıçtan `ReminderHours` saat önce gönderilir. Bu pencere açıldıktan sonra alınan
  rezervasyona hatırlatma gitmez (müşteri az önce onay aldı). Her rezervasyona en fazla bir hatırlatma.
- **Yeniden deneme:** 1, 5, 15, 60 dakika arayla; 5 denemeden sonra "Başarısız". Birden çok sunucu
  çalışırsa her kayıt kısa süreli bir kira ile tek sunucuda gönderilir.
- **Kanallar (adaptör):** `INotificationChannel`. E-posta SMTP ile (`Notifications__Email__Host`, `__Port`,
  `__EnableSsl`, `__UserName`, `__Password`, `__From`); Docker'da Mailpit'e gider. SMS için gerçek sağlayıcı
  yerine sahte adaptör (`Notifications__Sms__Provider=log`) mesajı uygulama loguna yazar (telefonun son 4
  hanesiyle). Gerçek bir SMS firması, yeni bir `INotificationChannel` sınıfıyla eklenir.

### Raporlar

- **Doluluk (RAP-01)** = dolu süre / açık süre. Açık süre, haftalık çalışma aralıklarından kapalı dönemler
  (kaynağa özel ve işletme geneli, çakışanlar bir kez) düşülerek bulunur. Kapasiteli kaynakta ikisi de birimle
  çarpılır: 20 kişilik salonda 1 saatlik derse 5 kişi = %25. İptaller doluluğa girmez, "gelmedi" girer (saat
  müşteriye ayrılmıştı). Pasif kaynak yalnızca aralıkta rezervasyonu varsa listelenir.
- **İptal oranı (RAP-02)** = iptal / tüm rezervasyonlar; **gelmeme oranı** = gelmedi / (geldi + gelmedi),
  yani yalnızca sonucu işaretlenenler üzerinden.
- **Isı haritası (RAP-03)**: her hücre, o gün ve saatte ortalama kaç rezervasyonun sürdüğüdür (saat dilimine
  düşen rezervasyon dakikası / 60, aralıktaki o gün sayısına bölünür).

### Rezervasyon akışı

1. Hizmetin gereksinimlerine uyan aday kaynaklar bulunur.
2. Aday kaynak satırları **Id sırasıyla** kilitlenir (sıralı kilit = deadlock önleme).
3. Kilitten **sonra** mevcut rezervasyonlar okunur.
4. `TryAssign` her gereksinim için çalışma saatine, kapalı dönemlere, kapasiteye ve tampona uyan ilk kaynağı seçer.
   Kapasite, istenen aralıkta **aynı anda** kullanılan en yüksek birimle karşılaştırılır (**sweep line**, aşağıda).
5. Rezervasyon kaydedilir, transaction commit edilir, kilit bırakılır.

**Kapasiteli kaynaklarda sweep line.** Mevcut rezervasyonlar (tampon süresi kadar uzatılmış) istenen pencereye
kırpılır; her başlangıç `+miktar`, her bitiş `−miktar` olayıdır. Olaylar zamana göre sıralanır (aynı anda biten
önce: aralıklar yarı açık) ve akan toplamın en yüksek değeri alınır — O(n log n). Örnek: 20 kişilik salonda
09–10 arası 15, 10–11 arası 15 kişi varken 09:30–10:30 için aynı anda en çok 15 kişi vardır; 5 kişilik grup sığar.
Önceki temkinli hesap aralığa değen her rezervasyonu toplayıp 30 der ve gereksiz reddederdi. Kapasitesi 1 olan
kaynakta sonuç aynıdır. `BookingEngine.PeakUsage` saf bir fonksiyondur; birim testi rastgele senaryolarda dakika dakika
sayımla karşılaştırır.

Müsaitlik listesi de aynı `TryAssign` fonksiyonunu kullanır. Böylece listede görünen ile
rezerve edilebilen her zaman aynı kurala göre hesaplanır.

---

## API özeti

Tüm işletme uç noktaları `/api/t/{slug}/...` altındadır. Erişim: 🌐 herkes (hız sınırlı),
👤 personel ve işletme sahibi, 🔑 yalnızca işletme sahibi, 🛡 platform yöneticisi.
Platform yöneticisi tüm işletmelerde işletme sahibi yetkisine sahiptir.

| Metot | Yol | Açıklama |
|---|---|---|
| POST | `/api/auth/login` | 🌐 Giriş, JWT token (5 hatalı denemede 15 dk kilit) |
| GET | `/api/auth/me` | 👤 Oturumdaki kullanıcı ve bağlı işletme (`{ user, tenant }`) |
| POST | `/api/auth/change-password` | 👤 Kendi şifresini değiştir |
| GET/POST | `/api/t/{slug}/users` | 🔑 Panel kullanıcıları |
| PUT | `/api/t/{slug}/users/{id}` | 🔑 Ad, rol, aktiflik |
| POST | `/api/t/{slug}/users/{id}/reset-password` | 🔑 Şifre sıfırla, kilidi kaldır |
| POST | `/api/tenants/{id}/suspend`, `/api/tenants/{id}/resume` | 🛡 İşletmeyi askıya al (`{ "reason": "..." }`) / askıdan çıkar |
| GET/POST | `/api/tenants` | 🛡 İşletmeleri listele (askı durumu dahil) / ekle. POST'ta isteğe bağlı `template`: `klinik`, `halisaha`, `berber`, `spor-salonu` |
| DELETE | `/api/tenants/{id}?confirm={slug}` | 🛡 İşletmeyi tüm verisiyle kalıcı olarak sil. Önce askıya alınmış olmalı; `confirm` kısa adla aynı olmalı |
| GET | `/api/tenants/templates` | 🛡 Sektör şablonları ve ne oluşturacakları |
| GET/PUT | `/api/t/{slug}/settings` | 👤 GET, 🔑 PUT — İşletme ayarları: ad, saat dilimi (IANA), para birimi, ana renk, logo (https), iletişim, `notificationsEnabled`, `reminderHours` (0–168), `maxBookingsPerPhonePerDay` (0–50, 0 = sınırsız) |
| GET/POST | `/api/t/{slug}/resource-types` | 👤 GET, 🔑 POST — Kaynak türleri (GET kullanım sayılarını da döner) |
| PUT/DELETE | `/api/t/{slug}/resource-types/{id}` | 🔑 Yeniden adlandır / sil (kaynak veya hizmet kullanıyorsa 409) |
| GET/POST | `/api/t/{slug}/resources` | 👤 GET, 🔑 POST — Kaynaklar + çalışma saatleri |
| PUT | `/api/t/{slug}/resources/{id}` | 🔑 Kaynağı düzenle / pasife al (`isActive: false`) |
| DELETE | `/api/t/{slug}/resources/{id}` | 🔑 Hiç kullanılmamışsa sil, rezervasyon geçmişi varsa pasife al |
| GET/POST | `/api/t/{slug}/services` | 🌐 GET, 🔑 POST — Hizmetler + gereksinimleri (`?includeInactive=true` pasifleri de getirir) |
| PUT | `/api/t/{slug}/services/{id}` | 🔑 Hizmeti düzenle / pasife al |
| DELETE | `/api/t/{slug}/services/{id}` | 🔑 Hiç kullanılmamışsa sil, rezervasyon geçmişi varsa pasife al |
| GET | `/api/t/{slug}/widget` | 🌐 Widget yapılandırması: işletme adı, renk, logo, iletişim, KVKK metni ve sürümü, `emailNotifications` (e-posta alanı gösterilsin mi), hizmetler ve seçilebilir kaynaklar |
| GET | `/api/t/{slug}/services/{id}/availability?date=2026-12-08` | 🌐 Boş saatler (`resourceId` ile belirli bir kaynak için) |
| GET | `/api/t/{slug}/services/{id}/available-days?from=…&to=…` | 🌐 Boş saati olan günler (en fazla 62 gün; `resourceId` isteğe bağlı) |
| POST | `/api/t/{slug}/bookings` | 🌐 Rezervasyon oluştur. Girişsiz isteklerde `consentVersion` güncel aydınlatma metni sürümü olmalı (yoksa 400 `consent_required`). Askıdaki işletmede 403 `tenant_suspended`; telefon başına günlük sınır aşılırsa 429 `daily_limit`. İsteğe bağlı `customerEmail` onay/hatırlatma e-postası içindir. Yanıtta 8 karakterlik rezervasyon `code` döner |
| POST | `/api/t/{slug}/bookings/lookup` | 🌐 Müşteri rezervasyonunu görüntüler: `{ "code": "...", "customerPhone": "..." }` |
| GET | `/api/t/{slug}/bookings?from=…&to=…` | 👤 Rezervasyonları listele. Filtreler: `date`, `from`/`to` (dahil), `serviceId`, `resourceId`, `status`, `q` (ad/telefon), `limit` (≤2000; kesilirse `X-Truncated: true`) |
| PATCH | `/api/t/{slug}/bookings/{id}/status` | 👤 `{ "status": "Completed" \| "NoShow" }`, saati gelmiş rezervasyon için |
| POST | `/api/t/{slug}/bookings/{id}/cancel` | 👤 İşletme iptali (iptal politikası uygulanmaz) |
| POST | `/api/t/{slug}/bookings/{id}/reschedule` | 👤 Saati değiştir: `{ "start": "...", "preferredResourceIds": [..] }`. Kod aynı kalır; dolu saatte 409 ve hiçbir şey değişmez |
| POST | `/api/t/{slug}/bookings/customer-reschedule` | 🌐 Müşteri saat değişikliği: `{ "code", "customerPhone", "start", "preferredResourceId" }`, iptal süresi içinde 409 `too_late` |
| POST | `/api/t/{slug}/bookings/customer-cancel` | 🌐 Müşteri iptali: `{ "code": "...", "customerPhone": "..." }`, iptal süresi kontrol edilir |
| GET | `/api/t/{slug}/customers?q=…&sort=recent\|name\|visits\|noshow&page=1` | 👤 Müşteri listesi ve sayıları |
| GET/PUT | `/api/t/{slug}/customers/{id}` | 👤 Müşteri kartı (özet + rezervasyon geçmişi) / ad ve e-posta düzelt |
| POST | `/api/t/{slug}/customers/{id}/anonymize` | 🔑 KVKK: kişisel verileri sil (ileri tarihli onaylı rezervasyon varsa 409) |
| GET | `/api/t/{slug}/notifications?status=Failed&limit=100` | 🔑 Kanal durumu ve gönderim kaydı |
| POST | `/api/t/{slug}/notifications/{id}/retry` | 🔑 Başarısız bildirimi yeniden kuyruğa al |
| GET/POST | `/api/t/{slug}/time-offs` | 👤 GET, 🔑 POST — Kapalı dönemler (izin, bakım, tatil). `resourceId: null` = tüm işletme |
| DELETE | `/api/t/{slug}/time-offs/{id}` | 🔑 Kapalı dönemi kaldır |
| GET | `/api/t/{slug}/time-offs/holidays?year=2027` | 👤 Yılın resmi tatilleri (`added`, `past` işaretli; `hasReligiousHolidays`) |
| POST | `/api/t/{slug}/time-offs/holidays` | 🔑 `{ "year": 2027, "keys": ["23-nisan", ...] }` seçilenleri işletme geneli kapalı dönem olarak ekler; eklenmiş olanları atlar, çakışan rezervasyonları döner |
| GET | `/api/t/{slug}/today` | 👤 Bugün ekranı: sayılar, kaynak türü doluluğu, sıradaki 5 randevu, devam eden, işaretlenmeyi bekleyen, iptaller |
| GET | `/api/t/{slug}/reports/occupancy?from=…&to=…` | 👤 Doluluk: kaynak, kaynak türü ve gün bazında (açık / dolu dakika, oran). Varsayılan son 30 gün, en fazla 366 gün |
| GET | `/api/t/{slug}/reports/activity?from=…&to=…` | 👤 Durum sayıları, iptal ve gelmeme oranları (toplam + hizmet bazında), gün × saat yoğunluğu |
| GET/POST | `/api/t/{slug}/api-keys` | 🔑 API anahtarları / yeni anahtar `{ "name", "scopes": ["bookings:read", ...] }` (yanıttaki `key` bir kez gösterilir) |
| POST | `/api/t/{slug}/api-keys/{id}/revoke` | 🔑 Anahtarı iptal et (hemen geçersiz olur) |
| GET/POST | `/api/t/{slug}/webhooks` | 🔑 Webhook'lar (son gönderim durumuyla) / ekle `{ "url", "events": ["booking.created", ...], "isActive" }` |
| PUT/DELETE | `/api/t/{slug}/webhooks/{id}` | 🔑 Düzenle / sil |
| POST | `/api/t/{slug}/webhooks/{id}/test` | 🔑 `ping` olayı gönder |
| GET | `/api/t/{slug}/webhooks/deliveries?webhookId=&limit=` | 🔑 Gönderim kaydı (gövde dahil) |
| POST | `/api/t/{slug}/webhooks/deliveries/{id}/retry` | 🔑 Başarısız gönderimi yeniden kuyruğa al |
| GET | `/api/t/{slug}/diagnostics/conflicts` | 🔑 (demo modunda 🌐) Kapasitesi aşılmış kaynak var mı? |
| POST | `/api/t/{slug}/bookings/naive` | ⚠ Kilitsiz yöntem (sadece demo) |

### API anahtarı ile erişim (ENT-01)

İşletmenin kendi yazılımı panelden oluşturulan anahtarı `X-Api-Key` başlığında gönderir. Anahtar yalnızca kendi
işletmesinde ve seçilen yetkilerle çalışır; panel yönetimi (ayarlar, kullanıcılar, anahtarlar, webhook'lar) anahtarla
yapılamaz.

| Yetki | Açtığı uç noktalar |
|---|---|
| `bookings:read` | `GET /bookings` |
| `bookings:write` | `POST /bookings` (personel gibi: rıza ve günlük sınır uygulanmaz), `POST /bookings/{id}/cancel`, `/reschedule`, `PATCH /bookings/{id}/status` |
| `customers:read` | `GET /customers`, `GET /customers/{id}` |
| `catalog:read` | `GET /resources`, `/resource-types`, `/time-offs` |

```bash
curl -H "X-Api-Key: osk_xxxxxxxx_…" "http://localhost:5080/api/t/sehir-poliklinigi/bookings?date=2026-12-08"
```

Geçersiz veya iptal edilmiş anahtar 401, yetkisi olmayan uç nokta 403 alır.

### Webhook'lar (ENT-02)

`booking.created`, `booking.cancelled` ve `booking.rescheduled` olaylarında, olaya abone etkin her webhook adresine
JSON gövdeli `POST` gönderilir (başlıklar: `X-OpenSlot-Event`, `X-OpenSlot-Delivery`):

```json
{
  "event": "booking.created",
  "occurredAt": "2026-12-07T09:12:44Z",
  "tenant": "sehir-poliklinigi",
  "data": {
    "id": 412, "code": "XT3YKM3K", "status": "Confirmed", "serviceId": 1, "serviceName": "Genel Muayene",
    "start": "2026-12-10T11:00:00", "end": "2026-12-10T11:20:00", "timeZone": "Europe/Istanbul",
    "customer": { "name": "Ali Veli", "phone": "0555 123 45 67", "email": null },
    "note": null,
    "resources": [ { "id": 2, "name": "Dr. Ayşe Yılmaz", "quantity": 1 }, { "id": 5, "name": "Oda 101", "quantity": 1 } ]
  }
}
```

- Olay, rezervasyon değişikliğiyle **aynı işlemde** giden kutusuna (`WebhookDeliveries`) yazılır; arka plan görevi
  gönderir. 2xx dışı yanıt veya zaman aşımı (10 sn) "Başarısız" olarak kaydedilir ve panelden elle yeniden gönderilir.
- **SSRF koruması:** üretimde yalnızca `https://` adresler kabul edilir ve istek, yerel/özel ağ adreslerine
  (127.0.0.1, 10.x, 192.168.x, 169.254.x bulut metadata…) bağlantı anında engellenir; yönlendirmeler izlenmez.
  Yerel demoda (`docker-compose.yml`) `Webhooks__AllowHttp` ve `Webhooks__AllowPrivateNetworks` açıktır; örnek alıcı
  `http://localhost:8080/demo/webhook-inbox` adresidir, gelenler http://localhost:5080/demo/webhook-inbox adresinde görünür.
- HMAC imzası ve artan aralıklarla otomatik yeniden deneme (ENT-03) sonraki sürümdedir.

Örnek rezervasyon isteği:

```json
POST /api/t/sehir-poliklinigi/bookings
{
  "serviceId": 1,
  "start": "2026-12-08T09:00:00",
  "customerName": "Ali Veli",
  "customerPhone": "5551234567",
  "preferredResourceIds": [2],
  "consentVersion": 1
}
```

---

## Yol haritası

- [x] Çok kiracılı (multi-tenant) veri modeli
- [x] Kaynak, kapasite, tampon süre, haftalık çalışma saatleri
- [x] Çoklu kaynak gereksinimi (doktor + oda, saha + ekipman)
- [x] Eşzamanlılığa dayanıklı rezervasyon + yük testi
- [x] Müsaitlik hesaplama; kapasiteli kaynaklarda sweep line (eşzamanlı en yüksek kullanım)
- [x] Yönetim paneli: "Bugün" ana sayfası, takvim, rezervasyon ekleme/detay/durum, filtreli liste
- [x] Yönetim paneli: kaynak, hizmet, kapalı dönem, ayar ve kullanıcı yönetimi ekranları
- [x] İşletme ayarları: saat dilimi ("şu an" işletme diliminde hesaplanır), para birimi, renk, logo, iletişim
- [x] Yönetim paneli: widget kodu ve önizleme ekranı
- [x] Web sitelerine gömülebilir rezervasyon widget'ı (`<script src=".../openslot.js">`), rezervasyon kodu ile görüntüleme/iptal/saat değişikliği
- [x] Atomik saat değişikliği (eski saat bırakılmadan yenisi kilitlenir), telefon başına günlük rezervasyon sınırı
- [x] İşletmeyi askıya alma (platform yöneticisi)
- [x] Kimlik doğrulama: JWT, roller (platform yöneticisi, işletme sahibi, personel), hız sınırı, hesap kilitleme
- [x] API anahtarı (yetki kapsamlı, hash'li, iptal edilebilir) ve webhook (giden kutusu, gönderim kaydı, SSRF koruması)
- [ ] Webhook HMAC imzası ve otomatik yeniden deneme
- [x] Tatil ve izin günleri (kaynak bazlı ve işletme geneli kapalı dönemler), Türkiye resmi tatillerini tek tıkla ekleme
- [x] Hizmet kuralları: minimum önceden rezervasyon, maksimum ileri tarih, müşteri iptal süresi
- [x] E-posta ve SMS bildirimleri: onay, iptal, hatırlatma (giden kutusu + yeniden deneme; SMS sağlayıcısı sahte adaptör)
- [x] Müşteri kartı: rezervasyon geçmişi, gelme/gelmeme sayıları, KVKK anonimleştirme
- [ ] WhatsApp kanalı, işletmenin düzenleyebileceği bildirim şablonları
- [x] KVKK açık rıza kaydı (aydınlatma metni sürümü, zaman, IP)
- [x] Raporlar: doluluk oranı, iptal ve gelmeme oranı, gün × saat yoğunluğu
- [x] Hazır sektör şablonları (klinik, halı saha, berber, spor salonu)
- [x] Entegrasyon testleri (gerçek SQL Server, Testcontainers)
- [x] Arayüz testleri (Playwright: widget akışı uçtan uca, mobil görünüm) ve kabul kontrol listesi
- [ ] Raporların CSV / Excel dışa aktarımı

## Bilinen sınırlamalar (MVP)

- Saatler işletmenin yerel "duvar saati" olarak, dilim bilgisi olmadan tutulur; "şu an" işletmenin ayarlardaki
  saat diliminde hesaplandığı için sunucunun dilimi önemli değildir. Saat dilimi sonradan değiştirilirse mevcut
  rezervasyonların saatleri kaydırılmaz (09:00 yine 09:00 kalır).
- Gece yarısını aşan rezervasyonlar desteklenmez.
- Dini bayram tarihleri ay takvimine göre değiştiği için `Engine/PublicHolidays.cs` içinde yıl yıl tablodadır
  (şu an 2026 ve 2027, Diyanet takvimi). Tabloda olmayan yıl için yalnızca sabit tarihli tatiller önerilir ve panel
  bunu belirtir.
- Webhook gövdesi müşterinin adını ve telefonunu içerir (işletmenin kendi sistemine gider); adresi tanımlarken
  alıcının güvenilir olduğundan emin olun.
- Hatırlatma süresi içine taşınan rezervasyonda müşteri hem "saat değişti" hem hatırlatma mesajı alabilir.
- Bildirim şablonları sabittir (Türkçe); işletme metni değiştiremez. SMS gerçek bir sağlayıcıya bağlı değildir.
- Müşteri telefonun son 10 hanesiyle eşleşir; aynı numarayı paylaşan iki kişi aynı kartta görünür.

## Lisans

MIT
