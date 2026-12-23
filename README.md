# OpenSlot

[![CI](https://github.com/okkeszenbilci/openslot-randevu/actions/workflows/ci.yml/badge.svg)](https://github.com/okkeszenbilci/openslot-randevu/actions/workflows/ci.yml)
[![Lisans: MIT](https://img.shields.io/badge/lisans-MIT-blue.svg)](LICENSE)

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

## Ekran görüntüleri

> Görüntüler demo verisiyle çalışan yerel kurulumdan alınmıştır (`docker compose up --build`). Kişiler ve telefonlar örnektir.

### Tanıtım sayfası

![OpenSlot tanıtım sayfası: karşılama alanı, haftalık takvim ve telefonda rezervasyon örneği](docs/gorseller/01-tanitim.jpg)

### Yönetim paneli

Panel, işletmenin sektörüne göre giyinir: renk, desen, köşe dili ve amblem sektörden gelir. Aşağıdaki görüntüler klinik temasıyla.

<table>
  <tr>
    <td width="50%"><img src="docs/gorseller/02-bugun.jpg" alt="Bugün ekranı: günün rezervasyonları, doluluk oranları ve sıradaki randevular"><br><b>Bugün</b>: günün özeti, doluluk ve sıradaki randevular</td>
    <td width="50%"><img src="docs/gorseller/03-takvim.jpg" alt="Takvim: kaynak sütunlarında günlük randevular"><br><b>Takvim</b>: kaynak kaynak gün ve hafta görünümü</td>
  </tr>
  <tr>
    <td><img src="docs/gorseller/04-rezervasyonlar.jpg" alt="Rezervasyon listesi: filtreler, durum özeti ve tablo"><br><b>Rezervasyonlar</b>: filtreler ve tıklanınca süzen durum özeti</td>
    <td><img src="docs/gorseller/08-musteri-karti.jpg" alt="Müşteri kartı: rezervasyon sayıları, iletişim, seans paketleri ve notlar"><br><b>Müşteri kartı</b>: geçmiş, paketler, notlar ve KVKK işlemleri</td>
  </tr>
  <tr>
    <td><img src="docs/gorseller/05-raporlar.jpg" alt="Raporlar: doluluk ve gelmeme oranları"><br><b>Raporlar</b>: doluluk, iptal ve gelmeme oranları</td>
    <td><img src="docs/gorseller/06-ciro.jpg" alt="Ciro raporu: toplam ciro, günlük grafik ve hizmete göre tablo"><br><b>Ciro</b>: gerçekleşen, beklenen ve kaybedilen ciro (yalnızca işletme sahibi)</td>
  </tr>
  <tr>
    <td><img src="docs/gorseller/07-kaynaklar.jpg" alt="Kaynaklar: doktorlar ve odalar, çalışma saatleri"><br><b>Kaynaklar</b>: kişi, oda, saha ve ekipmanlar; çalışma saatleri ve kapalı dönemler</td>
    <td><img src="docs/gorseller/13-ayarlar.jpg" alt="Ayarlar: bölümlere ayrılmış işletme formu, logo yükleme ve işletme kartı önizlemesi"><br><b>Ayarlar</b>: logo yükleme ve müşterinin göreceği kartın canlı önizlemesi</td>
  </tr>
</table>

### Rezervasyon widget'ı

Tek satır kodla herhangi bir siteye eklenir; Shadow DOM içinde çalıştığı için sitenin stillerinden etkilenmez.

![Örnek bir klinik sitesine gömülü rezervasyon widget'ı](docs/gorseller/09-widget.jpg)

Her sektöre ayrı tasarım: berberde direk şeritli klasik dükkân, güzellik merkezinde pudra ve altın, klinikte sade ve ferah…

![Widget'ın berber, güzellik merkezi ve klinik tasarımları yan yana](docs/gorseller/10-sektor-temalari.jpg)

### Mobil

<p>
  <img src="docs/gorseller/11-mobil-panel.jpg" alt="Mobilde yönetim paneli, Bugün ekranı" width="280">
  &nbsp;&nbsp;
  <img src="docs/gorseller/12-mobil-widget.jpg" alt="Mobilde rezervasyon widget'ı" width="280">
</p>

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
git clone https://github.com/okkeszenbilci/openslot-randevu.git
cd openslot-randevu
docker compose up --build
```

- Tanıtım sayfası: http://localhost:5080/ (ürünü anlatan ön yüz; kayıt ve giriş bağlantıları panele gider)
- Yönetim paneli: http://localhost:5080/panel/ (aşağıdaki demo hesaplarıyla giriş yapın)
- Swagger arayüzü: http://localhost:5080/swagger
- Widget'ın gömülü olduğu örnek işletme sitesi: http://localhost:8081 (`samples/ornek-site`)
- 20 sektörün tasarımlarını yan yana gösteren vitrin: http://localhost:8081/temalar.html
- Demo e-posta kutusu (Mailpit): http://localhost:8025 — onay, iptal ve hatırlatma e-postaları buraya düşer

### İşletmenin kendi kendine kaydı

Bir işletme (ör. bir berber) platform yöneticisini beklemeden panelin giriş ekranındaki **"Ücretsiz kayıt olun"**
bağlantısıyla kendi hesabını açabilir:

1. İşletme adı, kısa ad (anında "uygun / kullanılıyor" kontrolü), isteğe bağlı sektör şablonu, yönetici adı, e-posta
   ve şifre girilir; kişisel verilerin hesap için işlenmesi onaylanır.
2. E-postaya tek kullanımlık, 24 saat geçerli bir doğrulama bağlantısı gider (Docker'da Mailpit: http://localhost:8025).
3. Bağlantı açılınca işletme (şablonun kaynak ve hizmetleriyle) ve işletme sahibi hesabı **tek işlemde** oluşur;
   kişi şifresiyle giriş yapar. Doğrulanmamış kayıt hiçbir hesap veya işletme oluşturmaz.

Güvenlik ayrıntıları:

- Bağlantıdaki kod 32 rastgele bayttır; veritabanında yalnızca SHA-256 özeti saklanır. Kod adresin `#` kısmında
  taşınır (sunucu loglarına ve Referer başlığına düşmez), doğrulanınca adres çubuğundan silinir.
- Bağlantı kökü yapılandırmadan (`Signup__PublicBaseUrl`) okunur, isteğin `Host` başlığından değil: sahte Host ile
  kodu başka bir alan adına yönlendirme saldırısı yapılamaz. Bu ayar boşsa ya da SMTP yoksa kayıt kapalıdır.
- Kayıtlı bir e-postayla kayıt denendiğinde yanıt değişmez (adres sorgulanamaz); adres sahibine "zaten hesabınız var"
  e-postası gider. Aynı adrese 60 saniye içinde ikinci bağlantı gönderilmez; IP başına dakikada 5 istek.
- Bekleyen kayıt kısa adı ayırır; süresi dolunca kısa ad serbest kalır. Doğrulama denetim kaydına yazılır.

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `Signup__Enabled` | `true` | `false` ise yalnızca platform yöneticisi işletme açar |
| `Signup__PublicBaseUrl` | — (Docker'da `http://localhost:5080`) | Doğrulama bağlantısının kökü; gerçek kurulumda dışarıdan erişilen https adresi |
| `Signup__TokenHours` | `24` | Bağlantının geçerlilik süresi |
| `Signup__ResendSeconds` | `60` | Aynı adrese yeni bağlantı için bekleme |
| `Signup__LogLinks` | `false` | Yalnızca geliştirme/test: SMTP yoksa bağlantıyı loga yazar. Üretimde açmayın |
| `Signup__ResetMinutes` | `60` | Şifre sıfırlama bağlantısının geçerlilik süresi (dakika) |
| `RateLimit__SignupPerMinute` | `5` | IP başına kayıt / doğrulama / şifre sıfırlama isteği |

Kayıt ekranı üç adımlı bir sihirbazdır (İşletme → Sektör → Hesap); sol tarafta seçilen sektörün renkleriyle panelin
canlı önizlemesi görünür. Yeni kullanıcı panele ilk girdiğinde menüyü adım adım anlatan bir **tanıtım turu** açılır;
tur bitirilince ya da atlanınca bir daha kendiliğinden açılmaz, menünün altındaki `?` düğmesiyle yeniden başlatılır.

### Platform konsolu (platform yöneticisi)

Platform yöneticisi (`admin@openslot.test`) giriş yapınca işletme panelinden ayrı, koyu menülü **Platform konsolu**
açılır:

- **Genel bakış:** işletme, kullanıcı, rezervasyon, bekleyen kayıt ve kilitli hesap sayıları; son 30 günün günlük
  rezervasyon grafiği, sektörlere göre dağılım, en hareketli ve en yeni işletmeler, son olaylar.
- **İşletmeler:** tüm işletmeler (sahip, kullanıcı sayısı, 30 günlük rezervasyon, son giriş, durum); arama, durum
  filtresi ve sıralama. **Panele gir** ile işletmenin kendi paneli (kendi tasarımıyla) açılır; üstteki şeritten
  "Konsola dön" ile geri dönülür. İşletme ayrıntısında bilgiler, istatistikler, kullanıcılar, son olaylar ve
  askıya alma / yeniden etkinleştirme / (askıdayken) kısa adı yazarak kalıcı silme.
- **Kullanıcılar:** tüm işletmelerin panel kullanıcıları; ad, e-posta ya da işletmeyle arama, rol ve durum
  (kilitli, pasif, hiç giriş yapmamış) filtresi. Kilit açma, şifre sıfırlama bağlantısı gönderme, pasifleştirme.
- **Kayıt istekleri:** e-postasını henüz doğrulamamış kendi kendine kayıtlar; istek silinebilir.
- **Denetim kaydı:** tüm işletmelerde girişler, değişiklikler ve yetkisiz denemeler; arama ve işletme filtresi.

Yöneticinin şifreleri görmesi ya da kullanıcı yerine şifreyle girmesi yoktur: işletmeyi kendi yetkisiyle yönetir,
şifre için kullanıcının e-postasına sıfırlama bağlantısı gönderir. Konsoldaki her değişiklik denetim kaydına yazılır.

### Şifremi unuttum

Giriş ekranındaki **"Şifremi unuttum"** bağlantısıyla her panel kullanıcısı e-postasına tek kullanımlık, 60 dakika
geçerli bir sıfırlama bağlantısı ister; bağlantı açılınca yeni şifre belirlenir ve hesap kilidi de kalkar. Kod kayıt
doğrulamasındaki gibi saklanır (yalnızca SHA-256 özeti, adresin `#` kısmında). Kayıtlı olmayan adres için yanıt
değişmez ve e-posta gitmez; aynı hesaba 60 saniye içinde ikinci bağlantı gönderilmez, yeni bağlantı eskisini geçersiz
kılar. İstek ve şifre değişikliği denetim kaydına yazılır. SMTP ya da `Signup__PublicBaseUrl` yoksa özellik kapalıdır
(kayıt kapatılsa bile açık kalır).

### Yönetim paneli

Ek bir derleme adımı olmayan, API ile aynı sunucudan servis edilen bir web arayüzü (`wwwroot/panel`,
saf HTML/CSS/JS modülleri):

- **Bugün (ana sayfa):** günün rezervasyon sayısı (sırada / devam eden), kaynak türü başına bugünkü doluluk,
  tamamlanan / gelmeyen / iptal sayıları, sıradaki 5 randevu, şu an devam edenler ve bugünün iptalleri. Saati geçip
  "Tamamlandı / Gelmedi" işaretlenmemiş rezervasyonlar ayrıca uyarı olarak listelenir. Satıra tıklamak rezervasyon
  detayını açar; ekran 60 sn'de bir yenilenir.
- **Randevu doğrulama penceresi:** girişte ve panel açıkken (hangi sayfada olursa olsun) kendiliğinden çıkar. Başlamasına
  10 dk kalan onaylı randevuyu sorar ("Bekleniyor / İptal et"), saati geleni sonuçlandırır ("Geldi / Gelmedi / İptal et").
  "Sonra sor" denirse bugünün randevusu 15 dk sonra, önceki günlerinki sonraki girişte yeniden sorulur. Yazı yazarken,
  tur ya da başka pencere açıkken araya girmez; platform yöneticisine çıkmaz (`panel/js/attendance.js`).
- **Takvim:** gün görünümünde her kaynak bir sütun, hafta görünümünde seçilen kaynağın 7 günü. Çalışma
  saati dışı ve kapalı dönemler taralı gösterilir, şu anki saat çizgisi vardır, ekran 60 sn'de bir yenilenir.
  Boş bir hücreye tıklamak o saat ve kaynakla yeni rezervasyon penceresini açar.
- **Tekrarlayan randevu:** rezervasyon penceresinde "Tekrar: her hafta / iki haftada bir / dört haftada bir" ve
  toplam sayı seçilir (ör. 8 hafta boyunca her Salı 10:00). Her tarih ayrı ayrı alınır; dolu ya da kapalı günler
  atlanır ve sonuç penceresinde nedeniyle listelenir. Serideki bir randevunun detayından serinin kalanı topluca iptal edilir.
- **Seans paketi:** müşteri kartında "Seans paketi tanımla" (ör. 10 seans fizik tedavi; hizmete özel ya da tüm hizmetler,
  isteğe bağlı son kullanma tarihi). Müşterinin sonraki her rezervasyonu (panel, widget ya da seri) pakette hak varsa bir
  seans düşer; iptal edilen seans geri gelir. Kalan hak müşteri listesinde ve kartında, kullanım rezervasyon detayında görünür.
- **Takvim senkronu (iCal):** Kaynaklar → bir kaynağın "Takvim" düğmesi → bağlantı oluştur. Google Takvim'e tek tıkla,
  Apple Takvim / Outlook'a `webcal://` ile abone olunur. Bağlantı gizli bir anahtar taşır; yenilenince eskisi çalışmaz.
- **İki yönlü takvim (dış takvim → OpenSlot, TAK-02):** aynı penceredeki "Dış takvim" bölümüne kişinin Google / Outlook /
  Apple takviminin gizli iCal adresi girilir. Oradaki etkinlikler 15 dakikada bir okunur ve o kaynak için dolu sayılır:
  müşteri o saatlere randevu alamaz, takvimde "Dış takvimde dolu" olarak görünür. Yalnızca saatler alınır (başlık ve
  içerik saklanmaz); iptal edilmiş ve "serbest" işaretli etkinlikler, tüm gün etkinlikleri, saat dilimleri, tekrarlayan
  etkinlikler (günlük / haftalık / aylık / yıllık, istisna günleri, tek tekrarı değiştirilmiş seriler) desteklenir.
  Adres https olmalı (`webcal://` kendiliğinden çevrilir); yerel ağ adresleri reddedilir. "Şimdi eşitle" ile hemen okunur.
- **Randevu sonrası değerlendirme:** randevu bittikten 30 dk sonra müşteriye (e-posta / SMS) değerlendirme
  bağlantısı gider (`/degerlendir.html#anahtar`, en geç 30 gün açık). Müşteri 1–5 yıldız ve isteğe bağlı yorum bırakır;
  Raporlar sayfasında ortalama, dağılım ve son yorumlar görünür. Ayarlar → Bildirimler'den kapatılabilir; bildirim kanalı
  yoksa rezervasyon detayındaki "Değerlendirme bağlantısı" ile kopyalanıp elle gönderilir.
- **Rezervasyon ekleme:** hizmet ve tarih seçilince API'nin önerdiği boş saatler listelenir; kaynak tercihi
  verilebilir. Saat bu arada dolarsa (409) liste yenilenir.
- **Onay bekleyen talepler** (HİZ-07): "Onay gerektirir" işaretli hizmette widget'tan gelen rezervasyon
  "Onay bekliyor" durumunda oluşur ve saati tutar. Bugün ekranının en üstünde listelenir; detaydan **Onayla**
  (müşteriye onay mesajı) veya gerekçeyle **Reddet** (müşteriye iptal mesajı, gerekçe yalnızca panelde). Panelden
  eklenen rezervasyon doğrudan onaylıdır. Saati gelene kadar karar verilmeyen talep artık onaylanamayacağı için
  **otomatik kapanır** (HİZ-08): iptal edilir, gerekçesi panelde görünür, müşteriye iptal mesajı ve `booking.cancelled`
  webhook'u gider. Kontrol dakikada bir yapılır (`Bookings__PendingExpiryIntervalSeconds`).
- **Rezervasyon detayı:** iki adımlı iptal; **saati değiştir** (REZ-07: tarih ve kaynak tercihiyle boş saatler,
  seçip onaylayınca tek işlemde taşınır, kod aynı kalır, müşteriye "saat değişti" bildirimi gider); saati gelen rezervasyonu "Tamamlandı" / "Gelmedi" olarak işaretleme
  ve bu ikisi arasında düzeltme.
- **Müşteriler:** rezervasyonlar telefon numarasıyla (biçimden bağımsız, son 10 hane) aynı müşteri kartında
  toplanır. Liste arama ve sıralama (son rezervasyon, ad, en çok gelen, en çok gelmeyen) sunar; kart toplam /
  geldi / gelmedi / iptal / yaklaşan sayılarını ve tüm rezervasyon geçmişini gösterir. Ad ve e-posta
  düzeltilebilir. Sık gelmeyen müşteri işaretlenir (yalnızca görsel uyarı). Personel notu eklenebilir (MÜŞ-03);
  işletme sahibi müşteriyi gerekçesiyle **engelleyebilir** (MÜŞ-04): engelli telefon widget'tan rezervasyon ve
  bekleme kaydı yapamaz (403 `customer_blocked`, gerekçe müşteriye gösterilmez), personel yine ekleyebilir.
- **KVKK silme talebi:** işletme sahibi müşteriyi anonimleştirebilir. Ad, telefon, e-posta, notlar, bildirim
  içerikleri ve rıza kayıtlarındaki IP silinir; rezervasyonlar ve durumları istatistik için kalır. İleri tarihli
  onaylı rezervasyonu olan müşteri önce iptal edilmelidir. Geri alınamaz.
- **Rezervasyonlar listesi:** tarih aralığı, hizmet, kaynak, durum ve müşteri adı/telefonuna göre filtre.
  **Bekleme listesi** (REZ-11) düğmesi dolu günlere yazılan müşterileri ve durumlarını (bekliyor / yer ayrıldı /
  süre doldu / rezervasyon yaptı) gösterir. **Süreli yer ayırma (REZ-13):** iptal ya da kapalı dönemin kalkmasıyla yer
  açılınca saat, listedeki **sıradaki** kişiye `Waitlist:HoldMinutes` (varsayılan 30 dk; randevu daha yakınsa randevu
  saatine kadar) ayrılır. Bu sürede o saat başkasına dolu görünür. Kişiye onay bağlantısı (`/bekleme.html#anahtar`)
  gider; tek tıkla onaylarsa rezervasyon oluşur. Süre dolarsa yer kendiliğinden sıradaki kişiye geçer.
  `HoldMinutes=0` ya da `Signup__PublicBaseUrl` tanımsızsa eski davranış sürer (hepsine "yer açıldı" mesajı).
- **Kaynaklar:** kaynak listesi ve formu (ad, tür, kapasite, tampon, sıra, açıklama, aktiflik); gün gün
  çalışma saati düzenleyici (bir güne birden çok aralık, ör. öğle arası; Pazartesi'yi hafta içine kopyalama).
  Kaynak türleri ekleme/yeniden adlandırma/silme (kullanımdaki tür silinemez). Kapalı dönemler: kaynak veya
  tüm işletme, tüm gün ya da saat aralığı; çakışan onaylı rezervasyonlar uyarı olarak gösterilir.
  **Resmi tatiller** (ÇAL-04) düğmesi seçilen yılın Türkiye resmi tatillerini (arifeler 13:00'ten itibaren yarım gün)
  işletme geneli kapalı dönem olarak tek seferde ekler; eklenmiş ve geçmiş olanlar işaretlenir.
  Kaynağa isteğe bağlı fotoğraf yüklenebilir (bilgisayardan dosya ya da https adresi); widget'ta kaynak seçerken gösterilir (KAY-05).
  **Özel günler** (ÇAL-05): belirli bir tarihte farklı çalışma saati (ör. arife 09:00–13:00, cumartesi ek mesai;
  birden çok aralık olabilir). İşletme geneli özel saat kaynakların o günkü normal saatlerini **daraltır** (o gün
  çalışmayan kaynak kapalı kalır); kaynağa özel özel saat o günün saatlerinin **yerine geçer** (kapalı günü açabilir).
  Müsaitlik, rezervasyon ve doluluk raporu bunu dikkate alır; yeni saatlerin dışında kalan rezervasyonlar uyarı olarak
  gösterilir. Günü tamamen kapatmak için kapalı dönem kullanılır.
- **Hizmetler:** süre, slot adımı, fiyat, açıklama, kaynak gereksinimleri (tür + miktar) ve rezervasyon
  kuralları (en az önceden, en fazla ileri, müşteri iptal süresi, onay gerektirir).
- **Ayarlar:** işletme bilgileri (ad, saat dilimi, para birimi, ana renk, logo, iletişim) ve müşterinin göreceği
  işletme kartının canlı önizlemesi. Logo ve kaynak fotoğrafı bilgisayardan yüklenir: büyük görseller tarayıcıda
  küçültülür, PNG / JPEG / WebP / GIF kabul edilir (en fazla 1 MB, tür dosya imzasından denetlenir, SVG reddedilir),
  görseller veritabanında saklandığı için yedeklemeye dahildir. Widget'tan aynı
  telefonla günde en fazla kaç rezervasyon yapılabileceği (REZ-10; 0 = sınırsız, personel girişleri sınıra takılmaz), kullanıcılar ve
  roller (ekleme, rol/aktiflik, şifre sıfırlama / kilit açma), kendi şifresini değiştirme.
- **Tasarım ve widget:** sektöre özel widget tasarımı (aşağıda), dile göre hazır gömme kodu (kopyala düğmesi),
  müşterinin kaynak seçip seçemeyeceği, KVKK aydınlatma metni (değiştikçe sürümü artar) ve widget'ın canlı önizlemesi.
- **Bildirimler:** bildirimleri açıp kapatma, hatırlatma süresi (0–168 saat önce), kanal durumu, gönderim
  kaydı (durum filtresi, mesaj içeriği) ve başarısız bildirimi elle yeniden deneme. **Mesaj şablonları** (BİL-04):
  her tür × kanal (e-posta, SMS) için işletmenin kendi metni; değişken çipleri (`{ad}`, `{tarih}`,
  `{kod}`…), örnek verili önizleme, bilinmeyen değişken uyarısı ve "Varsayılana dön".
- **KVKK ve denetim** (KVK-04/05, yalnızca işletme sahibi): kişisel veri **saklama süresi** (kapalı veya 6 ay – 10 yıl):
  son rezervasyonundan bu süre geçen müşteri günde birkaç kez otomatik anonimleştirilir; ekran kaç müşterinin
  etkileneceğini önceden gösterir ve "Şimdi uygula" ile elle çalıştırılabilir. **Denetim kaydı**: panelden ve API
  anahtarıyla yapılan her değişiklik, CSV dışa aktarımları, giriş denemeleri ve yetkisiz denemeler (403) kim, ne
  zaman, hangi IP'den bilgisiyle; kullanıcıya ve tarihe göre filtre, sayfalama.
- **Entegrasyon** (ENT-01/02): API anahtarı oluşturma (yetki seçerek; anahtar yalnızca bir kez gösterilir, sunucuda
  SHA-256 özeti tutulur), iptal etme ve son kullanım zamanı. Webhook ekleme/düzenleme/durdurma, "Test gönder",
  gönderim kaydı (HTTP kodu, süre, gönderilen JSON gövde) ve başarısız gönderimi elle yeniden gönderme.
- **Roller:** işletme sahibi her şeyi düzenler; personel kaynak, hizmet ve ayarları yalnızca görüntüler.
- **Raporlar:** tarih aralığı (son 7/30/90 gün, bu ay, geçen ay, önümüzdeki 14 gün veya özel). Kaynak türü
  başına doluluk, iptal ve gelmeme oranı kutuları; kaynak başına doluluk çubukları; seçilen kaynak türü için
  günlük doluluk grafiği (tablo görünümüyle); gün × saat yoğunluk ısı haritası; hizmet bazında durum ve oranlar.
  **CSV indir** (RAP-04): kaynak doluluğu, günlük doluluk, hizmet bazında durumlar ve rezervasyon listesi; `;`
  ayraçlı, UTF-8 BOM'lu (Excel Türkçe karakterleri doğru açar), formül enjeksiyonuna karşı `= + - @` ile başlayan
  hücreler etkisizleştirilir.
- **Askıya alma** (İŞL-04): platform yöneticisi Ayarlar'dan işletmeyi gerekçesiyle askıya alır / askıdan çıkarır.
  Askıdaki işletme yeni rezervasyon almaz (widget "şu anda rezervasyon kabul etmiyor" der, API 403
  `tenant_suspended`); panel açık kalır ve her ekranda uyarı gösterilir, mevcut rezervasyonlar yönetilebilir.
- Platform yöneticisi önce işletme seçer veya yeni işletmeyi sahibiyle birlikte oluşturur. Yeni işletme boş ya da
  bir **sektör şablonuyla** açılabilir (aşağıda).
  Oturum sekme kapanınca biter (sessionStorage); giriş ekranında **"Bu bilgisayarda beni hatırla"** seçilirse aynı
  gün içinde kapatılıp açılan pencerede de sürer (aşağıda, *Masaüstü uygulaması olarak kurma*).

Sıfırdan kurulum akışı: **Yeni işletme → Ayarlar → Kaynak türleri → Kaynaklar (çalışma saatleri) →
Hizmetler → Takvimden rezervasyon.** Hiçbiri kod veya SQL gerektirmez.

**Sektör şablonları** (İŞL-05) bu adımları tek seçimle yapar; her şey sonra panelden değiştirilebilir:

| Şablon | Kaynaklar | Hizmetler |
|---|---|---|
| 🏥 Klinik / poliklinik | 2 doktor (hafta içi, öğle arası), 2 muayene odası (10 dk temizlik) | Muayene, Kontrol (doktor + oda) |
| ⚽ Halı saha | 2 saha (her gün 10–23), krampon stoğu (kapasite 20) | Maç 60 / 90 dk, Maç + 10 çift krampon |
| 💈 Berber / erkek kuaförü | 3 usta (Salı–Pazar, 5 dk hazırlık) | Saç kesimi, Sakal tıraşı, Saç + sakal |
| 💇‍♀️ Kadın kuaförü | 3 kuaför (Pazartesi–Cumartesi, 10 dk hazırlık) | Kesim ve fön, Fön, Dip boya, Ombre / röfle, Saç bakımı, Gelin saçı |
| 💪 Spor salonu / stüdyo | Grup stüdyosu (15 kişi), 2 eğitmen | Grup dersi, Kişisel antrenman |
| 🦷 Diş kliniği | 2 diş hekimi, 2 ünit (15 dk sterilizasyon), Cumartesi yarım gün | Muayene, Diş taşı temizliği, Dolgu, Kanal tedavisi (hekim + ünit) |
| 🐾 Veteriner kliniği | 2 veteriner hekim, pet kuaför masası | Muayene, Aşı, Kontrol, Pet kuaför |
| 🧠 Psikolog / danışmanlık | 2 danışman, 2 görüşme odası; en az 1 gün önceden | Bireysel, Çift / aile (danışman + oda), Online (yalnız danışman) |
| 🥗 Diyetisyen / beslenme | 2 diyetisyen, görüşme odası (vücut analizi); Cumartesi yarım gün | İlk görüşme ve vücut analizi, Kontrol (diyetisyen + oda), Online (yalnız diyetisyen) |
| 🦴 Fizyoterapi / rehabilitasyon | 2 fizyoterapist, 2 tedavi odası (10 dk hazırlık) | İlk değerlendirme, Fizik tedavi seansı, Manuel terapi (terapist + oda), Online egzersiz takibi |
| 💅 Güzellik merkezi | 3 uzman, 2 kabin | Manikür, Pedikür, Kaş & kirpik, Cilt bakımı ve Lazer (uzman + kabin) |
| 💆 Spa & masaj | 3 terapist, 2 masaj odası, hamam (4 kişi) | Klasik / aromaterapi / sıcak taş masajı, Hamam + köpük |
| 🎾 Tenis / padel kortu | 2 tenis kortu, padel kortu, antrenör | Kort kiralama, Padel 90 dk, Özel ders (kort + antrenör) |
| 🖋️ Dövme / piercing stüdyosu | 2 sanatçı (30 dk sterilizasyon), piercing uzmanı | Tasarım görüşmesi, Küçük / büyük dövme seansı, Piercing |
| 📷 Fotoğraf stüdyosu | 2 stüdyo, 2 fotoğrafçı | Vesikalık, Portre, Ürün çekimi, Fotoğrafçısız stüdyo kiralama |
| 🚗 Oto servis / yıkama | 2 yıkama hattı, 2 usta, 2 lift | Yıkama, Detaylı temizlik, Periyodik bakım ve Lastik (usta + lift) |
| 📚 Eğitim / özel ders | 2 öğretmen, etüt dersliği (8 öğrenci) | Birebir, Online, Grup etüdü |
| ⚖️ Avukat / hukuk bürosu | 2 avukat, görüşme odası; en az 1 gün önceden, fiyatsız | Ön görüşme, Hukuki danışma, Dosya görüşmesi (avukat + oda), Online (yalnız avukat) |
| 🧾 Mali müşavir / muhasebe | 2 mali müşavir, görüşme odası; fiyatsız | Tanışma, Şirket kuruluşu, Vergi ve beyanname (müşavir + oda), Online (yalnız müşavir) |
| 🏢 Ortak çalışma / toplantı odası | 2 toplantı odası, ortak alan (20 masa) | Toplantı odası 1 saat / yarım gün, Günlük masa |

Şablonlar `Templates/SectorTemplates.cs` içinde veri olarak tanımlıdır; yeni sektör, listeye bir kayıt eklenerek
eklenir.

**Sektöre özel tasarım.** Her şablon kendi widget tasarımıyla gelir; işletme sahibi tasarımı **Ayarlar → Tasarım ve
widget** bölümünden değiştirebilir (seçince önizleme hemen değişir, kaydedince sitedeki widget yeni görünümle açılır).
Tasarımlar yalnızca renk değil; yazı tipi, köşe biçimi, başlık süslemesi, kart ve saat düğmesi biçimi de farklıdır:

| Tasarım | Görünüm |
|---|---|
| Modern | Canlı degrade başlık, yumuşak köşeler (varsayılan, her işletmeye uyar) |
| Klinik | Beyaz ve ferah, tıbbi artı simgesi, ince çizgiler, köşeli düğmeler |
| Diş kliniği | Nane yeşili, dalgalı başlık, kabarcık köşeler, yuvarlak gün düğmeleri |
| Veteriner | Krem zemin, pati izleri, kesikli çerçeveli kartlar, tombul düğmeler |
| Danışmanlık / terapi | Kum tonları, serif yazı, gölgesiz ve bol boşluklu sade liste |
| Berber | Kömür başlıkta berber direği şeridi, eski usul büyük harfler, keskin gölgeli kartlar |
| Güzellik merkezi | Pudra pembesi, altın çizgiler, italik serif başlık, yuvarlak saatler |
| Spa & masaj | Toprak tonları, yaprak motifi, çakıl taşı gibi organik köşeler |
| Spor salonu | Koyu tema, neon vurgu, eğik düğmeler, kalın büyük harfler |
| Halı saha | Saha çizgili başlık, skorbord gibi saat düğmeleri |
| Tenis / padel kortu | Mavi kort ve beyaz çizgiler, tenis topu sarısı vurgular |
| Dövme stüdyosu | Siyah mürekkep zemin, gotik başlık, çift çerçeveli kartlar, damga gibi saatler |
| Fotoğraf stüdyosu | Film şeridi başlık, polaroid kartlar, daktilo yazısı |
| Oto servis / yıkama | Çelik gri, sarı-siyah ikaz şeridi, plaka gibi saat düğmeleri |
| Eğitim / özel ders | Kara tahta başlık, çizgili defter zemini, yapışkan not kartları |
| Ofis / toplantı odası | Mavi kopya ızgara zemin, düz kurumsal görünüm, bölmeli ilerleme çubuğu |

Tasarımlar widget'ın CSS'inde (`.t-…` sınıfları) yalnızca sistem yazı tipleriyle yapılır: dış kaynaktan yazı tipi
yüklenmez (KVKK, hız). Ana renk her tasarımda işletmenin rengidir; yazı ve bağlantı renkleri zemine göre yeterli
kontrast (4,5:1) yoksa otomatik koyulaşır. Gömme koduna `data-theme="berber"` (ya da etikete `theme="…"`)
eklenerek kayıtlı tasarımın yerine başka biri denenebilir. Demo verisi her sektör için rezervasyonsuz bir örnek
işletme de açar (`usta-berber`, `lal-guzellik`, `gulus-dis`…; sahip hesabı `sahip@{kısa-ad}.test`).

**Yönetim paneli de aynı tasarımı giyer.** Panelde solda gruplu bir yan menü (çizgi ikonlar, işletme kartı ve
sektör amblemi, kullanıcı kartı) ve sade, açık zeminli bir çalışma alanı vardır; mobilde menü çekmeceye dönüşür.
İşletmeye girildiğinde panel o işletmenin tasarımına geçer (`<html data-theme="…">`): berberde kömür rengi menü,
bordo vurgu ve slab başlıklar; klinikte beyaz ve camgöbeği; güzellik merkezinde pudra tonları, altın ayrıntılar
ve italik serif başlıklar; spada koyu zeytin menü; spor salonunda gece siyahı ve limon yeşili gibi. **Bugün** sayfası sektörün rengi, deseni (berberde direk çizgileri,
veterinerde pati izleri, halı sahada saha çizgileri, kortta kort çizgileri, eğitimde kara tahta…), büyük amblemi ve
sektöre özel bir karşılama satırıyla açılır. Temalar yalnızca
`app.css`'teki değişkenleri (palet, yan menü tonu, başlık yazı tipi, köşeler, amblem) değiştirir; metin kontrastı
en az 4,5:1'dir. Tasarım kaydedilince panel anında yeni görünüme geçer; giriş, kayıt ve işletme seçimi ekranları
OpenSlot'un kendi tasarımıyla kalır.

- Güvenlik: sıkı CSP (`script-src 'self'`, satır içi stil/betik yok), kullanıcı verisi yalnızca metin düğümü
  olarak eklenir (innerHTML kullanılmaz).

### Masaüstü uygulaması olarak kurma

Panel, tarayıcının **"uygulama olarak yükle"** özelliğiyle bilgisayara kurulabilir (PWA): masaüstünde, Başlat
menüsünde / Dock'ta OpenSlot simgesi olur ve panel adres çubuğu olmadan kendi penceresinde açılır. Ayrı bir
kurulum dosyası yoktur; panel güncellendiğinde kurulu uygulama da kendiliğinden güncel sürümü açar.

- **Windows ve Mac — Edge veya Chrome:** paneli (`/panel/`) açın, giriş yapın; sol menünün altındaki
  **"Bilgisayara yükle"** düğmesine (ya da adres çubuğundaki yükleme simgesine) tıklayın. Düğme yalnızca tarayıcı
  yüklemeye izin verdiğinde ve panel henüz kurulu pencerede açılmamışken görünür.
- **Mac — Safari 17 ve sonrası:** paneli açın, **Dosya → Dock'a Ekle**.
- **Giriş:** her token 60 dakika geçerlidir; panel açıkken arka planda kendiliğinden yenilenir, şifreyle girişten
  16 saat sonra (`Jwt:MaxSessionHours`) yeniden şifre istenir. "Bu bilgisayarda beni hatırla" seçilirse oturum
  bu bilgisayarda saklanır (localStorage) ve pencere aynı gün içinde kapatılıp açılsa da şifre sorulmaz;
  seçilmezse pencere kapanınca oturum biter. Ortak kullanılan bilgisayarlarda işaretlemeyin.
  Şifre değişince ya da kullanıcı pasife alınınca açık oturumlar en geç token süresi (60 dk) dolunca kapanır.
- **Bildirimler (pencere kapalıyken de):** müşteri siteden ya da widget'tan randevu aldığında, onay talebi
  gönderdiğinde, randevusunu iptal ettiğinde veya saatini değiştirdiğinde bilgisayarın bildirimi çıkar ("Yeni randevu ·
  Ad · Hizmet · gün saat"); tıklanınca açık panel öne gelir ya da yeni pencere açılır ve Rezervasyonlar gösterilir.
  Panel öndeyse bildirim yerine köşe mesajı çıkar ve Bugün/Takvim/Rezervasyonlar yenilenir. Panelden yapılan işlemler
  bildirim üretmez. Ayar bilgisayar başınadır: üstteki "Yeni randevularda bu bilgisayarda bildirim göster" şeridi ya da
  Ayarlar → Bildirimler (personel için Ayarlar → Hesabım). İşletme sahibi ve personel alır, platform yöneticisi almaz.
  - **Web Push:** izin verilen bilgisayar sunucuya kaydedilir; OpenSlot penceresi kapalıyken bildirim tarayıcı
    üreticisinin push servisi (Chrome: Google, Edge: Microsoft, Safari: Apple, Firefox: Mozilla) üzerinden gelir.
    İçerik uçtan uca şifrelidir (RFC 8291); servis metni okuyamaz. Tarayıcı arka planda çalışıyor olmalıdır; bilgisayar
    kapalı ya da uykudaysa bildirimler açılınca (en fazla 24 saat içinde) gelir. Çıkışta, ayar kapatılınca, şifre
    değişince ya da push servisi aboneliğin bittiğini söyleyince kayıt silinir; pasif kullanıcıya gönderilmez.
    Sunucu yalnızca bilinen push servislerine istek atar (`Push__AllowedHosts`). VAPID anahtarı ilk açılışta üretilip
    veritabanında saklanır; ayar gerekmez (`Push__Subject` boşsa `Signup__PublicBaseUrl` kullanılır).
  - **Yoklama:** panel açıkken 30 saniyede bir de sorar; açılışta kaçırılanlar (son 24 saat) tek özetle bildirilir.
    İki yol aynı olay için aynı etiketi kullanır, bildirim iki kez görünmez. Olaylar sunucuda kişisel veri olmadan
    (`PanelEvents`: rezervasyon no, tür, zaman) 7 gün tutulur.
- **İnternet yokken:** panel açılışta "Bağlantı yok" ekranını gösterir ve bağlantı gelince kendiliğinden açılır.
  Panel çevrimdışı çalışmaz; randevu verisi bilgisayarda saklanmaz (service worker yalnızca bu ekranı önbelleğe alır).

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
| Platform yöneticisi | `ADMIN_EMAIL` (varsayılan `admin@openslot.test`) | İşletme ekleme, tüm işletmeler (işletmeler kendi de kayıt olabilir, bkz. aşağıda) |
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
- müşteri notu ve engellenen müşterinin widget'tan reddedilmesi, CSV dışa aktarım (BOM, formül etkisizleştirme),
- webhook HMAC imzası ve geçici hatada yeniden deneme,
- özel gün saatlerinin müsaitliği daraltması ve kapalı günü açması,
- onay gerektiren hizmette talebin "Onay bekliyor" kalması, onay/ret ve bildirimleri,
- dolu güne bekleme listesi kaydı; iptalde yerin sıradakine süreli ayrılması, başkasına dolu görünmesi, bağlantıyla
  onay; süre dolunca yerin bir sonraki kişiye geçmesi,
- dış takvim (iCal) eşitlemesi: etkinliğin saatleri doldurması, iptal / serbest etkinliklerin atlanması, etkinlik
  silinince saatin açılması, okunamayan adresin kaydedilmesi,
- birden fazla sunucu için dağıtık kilidin aynı anda tek sahibe verilmesi ve bağlantı kapanınca bırakılması,
- saklama süresi dolan müşterinin anonimleştirilmesi (yenisi korunur),
- denetim kaydının değişiklikleri, girişleri ve yetkisiz denemeleri tutması,
- işletmenin kendi kaydı: doğrulamadan önce hesap/işletme olmaması, kısa ad ayrımı, tek kullanımlık ve süreli bağlantı,
  kayıtlı e-postanın sorgulanamaması.

**Arayüz testleri (Playwright)** widget'ı gerçek bir tarayıcıda, OpenSlot'tan farklı bir kökende açılan
"müşteri sitesine" gömülü olarak uçtan uca sınar. Her test masaüstü (Chrome) ve mobil (Pixel 7) görünümde çalışır:

- rezervasyon → kod → "Rezervasyonumu yönet" → iki adımlı iptal (API ile doğrulanır),
- KVKK onayı olmadan gönderilememesi,
- saat bu arada dolarsa "az önce doldu" mesajı ve güncel saatler,
- sitenin saldırgan stillerinin widget'ı bozmaması (Shadow DOM), İngilizce widget, askıdaki işletme,
- mobilde her adımda yatay taşma olmaması, ≥ 44 px dokunma hedefleri (takvim günleri ≥ 40 px), telefon alanında `type=tel`.

Yönetim paneli de aynı şekilde (masaüstü ve mobil) sınanır (`tests/panel.spec.js`):

- ilk girişte tanıtım turunun açılması ve kapatılınca bir daha açılmaması,
- menüdeki tüm ekranların (Bugün, Takvim, Rezervasyonlar, Müşteriler, Raporlar, Kaynaklar, Hizmetler, Ayarlar)
  konsol hatası olmadan, hata kutusu göstermeden ve yatay taşmadan açılması,
- panelden rezervasyon ekleme (boş saat seçimi), listede arama, iki adımlı iptal,
- ayarların kaydedilip yeniden açılınca korunması, müşteri arama, raporlar,
- kaynağın takvim penceresinde dış takvim bölümü ve geçersiz adresin reddedilmesi.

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

## Canlıya çıkış

Tek sunucuda (ör. 2 vCPU / 4 GB RAM bir VPS) Docker ile. Dışarıya yalnızca **Caddy** açılır: alan adı için
Let's Encrypt sertifikasını kendisi alır ve yeniler, http'yi https'ye yönlendirir. API ve SQL Server yalnızca iç ağdadır.

```
İnternet ──443──▶ Caddy ──┬─ OPENSLOT_DOMAIN ──http──▶ api:8080 ──▶ db:1433
                 (TLS,    │                          ▲
                 sıkıştır.)└─ diğer alan adları ─────▶ sites:9000 (PHP, işletme siteleri)
```

**Hızlı kurulum (önerilen):** temiz bir Ubuntu 24.04 ya da Debian 12 sunucusunda, root olarak:

```bash
git clone <depo-adresi> /opt/openslot && cd /opt/openslot && ./deploy/kurulum.sh
```

Betik Docker'ı resmi depodan kurar, otomatik güvenlik güncellemelerini açar, bellek 8 GB'tan azsa 4 GB takas alanı
ekler, güvenlik duvarında yalnızca SSH/80/443'ü açık bırakır, beş soru sorup `.env`'yi şifreleri ve JWT anahtarını
rastgele üreterek yazar, uygulamayı başlatıp sağlık denetimini bekler, günlük yedeği (03:30) cron'a ekler ve gereken DNS
kayıtlarını şu anki durumlarıyla listeler. Yönetici şifresi yalnızca sonda bir kez gösterilir. Tekrar çalıştırılabilir:
yapılmış adımları atlar, var olan `.env`'ye dokunmaz.

**Elle kurulum:**

1. Alan adının DNS **A** kaydını sunucunun IP'sine yönlendirin; 80 ve 443 portları açık olsun.
2. Ayarları hazırlayın:

   ```bash
   cp .env.example .env
   openssl rand -base64 48   # JWT_KEY için
   ```

   `.env` içinde en az `OPENSLOT_DOMAIN`, `ACME_EMAIL`, `DB_PASSWORD`, `JWT_KEY`, `ADMIN_EMAIL`, `ADMIN_PASSWORD`
   doldurulmalı. Kayıt ve şifre sıfırlama e-postası için `SMTP_*` da gerekir.
3. Başlatın:

   ```bash
   docker compose -f docker-compose.prod.yml up -d --build
   ```

4. `https://<alan-adı>/health/ready` → `{"status":"healthy"}` dönünce `https://<alan-adı>/panel/` adresinden
   `ADMIN_EMAIL` ile giriş yapın.

### İşletme siteleri ve müşterinin kendi alan adı

İşletmelerin web siteleri (`sites/`, PHP) aynı sunucuda çalışır. Her işletmenin sitesi iki adreste açılabilir:

- **Alt alan adı:** `{kısa-ad}.SITES_BASE_DOMAIN`, kendiliğinden. DNS'te bir kez `*.SITES_BASE_DOMAIN` için `SERVER_IP`'yi
  gösteren wildcard A kaydı eklenir.
- **Kendi alan adı:** Platform konsolunda işletme sayfasındaki "Web sitesi ve alan adları" bölümünden eklenir. Müşteri
  alan adının A kaydını `SERVER_IP`'ye, `www` kaydını (CNAME) `SITES_CNAME_TARGET`'a yönlendirir; "Denetle" ile doğrulanır.

Caddy bu adreslerin sertifikasını ilk ziyarette alır, ama önce API'ye sorar (`/internal/domains/check`, yalnızca iç ağ):
onaylanmamış bir alan adı sunucuya yönlendirilse bile sertifika alınmaz, bağlantı reddedilir. `www`'li adres ve alt alan
adı, işletmenin kendi alan adına kalıcı olarak yönlendirilir. Site, OpenSlot API'sine kısa süreli ulaşılamazsa son bilinen
bilgiyle açık kalır.

Let's Encrypt aynı ana alan adı için haftada 50 sertifika verir; alt alan adı kullanan işletme sayısı hızla artarsa
wildcard sertifikaya (DNS doğrulamalı) geçilmelidir.

Bağlantılardaki port `Sites__PublicPort` ile verilir (yalnızca protokolün varsayılanı değilse).

**Yerelde:** `docker compose up -d` yeterlidir; hosts dosyası ya da sertifika gerekmez. Siteler düz http ile
`*.openslot.localhost` adreslerinde açılır (tarayıcılar `.localhost` adlarını kendiliğinden bu bilgisayara yönlendirir;
`Sites__PublicScheme: http`, `deploy/Caddyfile.gelistirme`):

| Ne | Adres |
|---|---|
| Örnek işletme sitesi | http://usta-berber.openslot.localhost:8088 |
| Site yönetimi | http://usta-berber.openslot.localhost:8088/yonetim |
| Sektör tasarımlarının önizlemesi | http://onizleme.openslot.localhost:8088 |
| Tanıtım sayfasındaki canlı önizleme | http://localhost:5080/#web-sitesi |

Panelde "Web sitem" sekmesindeki "Siteyi aç" ve "Sektör tasarımlarını önizleyin" bu adreslere gider. Kendi alan adı
akışı (TLS dahil) için https bloğu yerelde de çalışır; örnek: panelde Usta Berber'e `berberali.test` ekleyin, sonra

```bash
curl -k --resolve berberali.test:8443:127.0.0.1 https://berberali.test:8443/
```

#### Site içeriği

Site tek sayfadır ve bilgilerin çoğunu OpenSlot'tan alır (`GET /api/t/{kısa-ad}/site`, 60 sn önbellekli): işletme adı,
logo ve ana renk, hizmetler ve fiyatlar, ekip, çalışma saatleri, iletişim bilgileri, en az 3 değerlendirme varsa ortalama
puan (yorumlar gösterilmez). Bunlar OpenSlot panelinden değiştirilir, siteye kendiliğinden yansır. Sayfanın altında online
randevu bileşeni vardır. Ayrıca `/kvkk` (işletmenin aydınlatma metni; yazılmamışsa bileşendeki varsayılan metin),
`/sitemap.xml`, `/robots.txt` ve arama motorları için schema.org yapılandırılmış verisi üretilir.

Tasarım işletmenin sektörüne (panelde "Tasarım ve widget") göre seçilir; renk, işletmenin ana rengidir:

| Tasarım | Sektörler |
|---|---|
| Berber (koyu, klasik) | berber, dövme |
| Kuaför (sıcak, bakır) | kadın kuaförü |
| Büro (ölçülü, sade) | hukuk bürosu, mali müşavirlik |
| Sağlık (açık, sakin) | klinik, diş, diyetisyen, fizyoterapi, psikolog, veteriner |
| Güzellik (zarif, serif) | güzellik, spa ve masaj |
| Spor (koyu, kalın) | spor salonu, halı saha, tenis ve padel |
| Genel | eğitim, fotoğraf stüdyosu, ofis, oto yıkama ve tanımsız sektörler |

Her sektörün kendi slogan önerisi, ekip başlığı ("Doktorlarımız", "Sahalarımız") ve schema.org türü vardır
(`sites/src/Sectors.php`). Saha, kort, stüdyo ve oda gibi kaynaklar kişi yerine mekân kartı olarak gösterilir. Sağlık
mesleklerinde (veteriner hariç), hukuk bürosunda ve mali müşavirlikte müşteri puanı sitede gösterilmez. Açık ana renklerde düğme yazısı otomatik olarak
koyulaşır.

**Tasarımlar ve canlı önizleme:** 20 sektörün her birinin kendi tasarımı vardır (renk paleti, yazı tipi eşleşmesi,
açılış düzeni, hizmet listesi biçimi; `sites/src/Sectors.php`, `sites/public/assets/sektorler.css`). İşletmenin ana rengi
vurgu olarak kullanılır; galeriye fotoğraf yüklenmemişse sektörün hazır fotoğrafları görünür (`sites/public/assets/stok`,
Pexels Lisansı, kaynaklar `KAYNAK.txt`). Yazı tipleri sunucudan gelir (`sites/public/assets/fonts`, SIL OFL); ziyaretçiden
Google'a istek gitmez. `onizleme.SITES_BASE_DOMAIN` adresi örnek işletmelerle tüm tasarımları gösterir
(`/berber`, `/klinik` …); tanıtım sayfasındaki "Web sitesi" bölümü bunu çerçeve içinde açar. Bu adres hiçbir işletmeye
verilmez (`onizleme` ve `www` kısa ad olarak alınamaz), arama motorlarına kapalıdır ve yalnızca OpenSlot'un kendi
sayfasında çerçeveye alınabilir. Wildcard DNS kaydı bu adresi de kapsar; ek ayar gerekmez.

**Paketler:** Fiyatlar `.env`'den gelir (`PRICE_PRO=399`, `PRICE_PRO_SITE=649`, aylık TL, KDV hariç).

| Paket | İçerik |
|---|---|
| Ücretsiz | Her türden 1 açık kaynak, ayda 30 randevu, online form, takvim, müşteri listesi, KVKK işlemleri, onay/iptal/saat değişikliği e-postaları |
| Pro | Sınırsız kaynak ve randevu, e-posta ve SMS hatırlatma, tüm SMS'ler, raporlar, yeni seans paketi tanımlama |
| Pro + Site | Pro ve hazır web sitesi; sahip kendi alan adını panelden ekler |

- Her yeni işletme (kayıtla ya da konsoldan) **14 günlük Pro denemesiyle** başlar; süre bitince Ücretsiz sayılır. Hiçbir
  kayıt silinmez: fazla kaynaklar yalnızca yeni randevu almaz, hangisinin alacağını sahip Kaynaklar sayfasından seçer.
- Ayda 30 randevu aşılınca **hiçbir şey durmaz**; sahibe panelde ve bir kez e-postayla haber verilir, konsolda işaretlenir.
- Bu paketlerden önce kayıtlı işletmeler geçişte **1 yıl "eski koşullar"** alır: sınırsız kullanım ve eski fiyatlı site paketleri
  (Temel, Profesyonel; `PRICE_SITE_BASIC`, `PRICE_SITE_PROFESSIONAL`). Bu süre ve ücretli Pro kendiliğinden kapanmaz.
- Bilgi e-postaları: deneme bitmeden 3 gün önce ve bitince; eski koşullar bitmeden 30 gün önce (satış e-postasına da).
- Paketi platform yöneticisi işletme sayfasındaki **Paket** kartından değiştirir; ödeme sistemde alınmaz. Siteyi kapatan bir
  pakete geçmeden önce kendi alan adları silinmelidir. Site kapalıyken hiçbir adreste açılmaz, sertifika alınmaz.

Kurallar `src/OpenSlot.Api/Plans/` altında. Pro'ya özgü uçlar Ücretsiz pakette 403 ve `code: "plan"` döner.

**Paket talebi:** İşletme kayıt olurken **Ücretsiz**, **Pro** ya da **Pro + Site** seçer (tanıtım sayfasındaki paket düğmeleri
kayıt formunu o paket seçili açar). Ödeme kayıtta alınmaz: seçim talep olarak saklanır, hesap denemeyle başlar. Sahip sonradan
da paneldeki **Paket** sayfasından talep gönderebilir ya da geri alabilir. Talepler konsolda görünür: genel bakışta sayısı,
İşletmeler listesinde "Paket talebi" süzgeci ve "Paket" sütunu, işletme sayfasında sahibin iletişim bilgisiyle birlikte;
Kayıt istekleri listesinde de seçilen paket yazar. Konsol → **Bildirimler** sayfasında satış
e-postası girilmişse her talep oraya da bildirilir (`.env` gerekmez; eski `SALES_EMAIL` satırı artık okunmaz).
Yönetici ödemeyi alıp paketi açınca talep kapanır.

**Ödeme takibi:** Online ödeme yoktur. Yönetici aldığı ödemeyi işletme sayfasındaki **Ödemeler** kartından kaydeder
(süre 1/3/6/12 ay, tutar paket fiyatından önerilir); yeni dönem önceki dönemin bitişinden başlar. Süresi geçen paket
kendiliğinden kapanmaz: genel bakışta gecikenlerin ve bu hafta bitenlerin sayısı, İşletmeler listesinde "Ödeme" süzgeci
ve her satırda durum görünür. İşletme sahibi ödenen dönemin bitişini "Paket" sayfasında görür.

**Telegram bildirimleri:** Konsoldaki **Bildirimler** sayfasından bağlanır (`.env` gerekmez): @BotFather'dan alınan bot anahtarı
yapıştırılır, bota "merhaba" yazılır, sohbet (kişi ya da grup) seçilir, deneme mesajı gönderilir. Yeni üyelik (kayıt tamamlanınca),
destek talebi / müşterinin yeni mesajı ve kayıtlı işletmenin paket isteği ayrı ayrı açılıp kapatılır. Mesajda işletme adı, sektör,
paket, destek başlığı ve konsol bağlantısı bulunur; kişi adı, telefon ve destek mesajının içeriği gönderilmez. Anahtar veritabanında
şifreli durur. Mesajlar kuyruktan gider (`Telegram/`): başarısız olan 1 dk, 5 dk, 30 dk ve 2 saat sonra yeniden denenir, son hata
sayfada görünür; Telegram'a ulaşılamaması kayıt ya da destek işlemini etkilemez.

**Yasal metinler:** `/yasal/kullanim-kosullari`, `/yasal/gizlilik`, `/yasal/mesafeli-satis` sunucuda çizilir; hizmet
sağlayıcı bilgileri platform konsolundaki **Yasal bilgiler** sayfasından girilir ve veritabanında saklanır (boşken konsolda uyarı çıkar). Kayıtta kullanım koşulları ve
gizlilik politikası onaylanır; onaylanan sürüm işletmeyle saklanır (`Tenant.TermsVersion`). Metinler taslaktır, yayından
önce bir hukukçuya okutulmalıdır.

**Site yönetimi (`/yonetim`):** İşletme sahibi panelde **Ayarlar → Web sitem** sekmesinden sitesinin adreslerini görür ve
"Siteyi düzenle" ile (sitenin adresi + `/yonetim`) OpenSlot e-posta ve şifresiyle
girer (ayrı şifre yok; yalnızca o işletmenin sahibi ya da platform yöneticisi girebilir). Burada slogan, "Hakkımızda"
metni, arama motoru açıklaması, Instagram ve WhatsApp ile galeri (en fazla 24 görsel; JPEG/PNG/WebP, 5 MB) düzenlenir.
Yüklenen fotoğraflardaki konum ve cihaz bilgileri (EXIF/XMP) kaydedilmeden silinir. Oturum çerezi yalnızca `/yonetim`
yolunda geçerlidir; ziyaretçi sayfaları çerez kullanmaz. Formlar CSRF anahtarıyla korunur.

Bu içerikler sitelerin kendi veritabanında (SQLite, PDO) ve görseller diskte tutulur: `sites-data` birimi (`/app/var`).
`yedekle.sh` bu birimi de yedekler (`siteler-<tarih>.tar.gz`). Testler: `docker run --rm -v "$PWD/sites:/app:ro" -w /app
php:8.3-cli-alpine php tests/run.php`.

**Güncelleme:** `git pull && docker compose -f docker-compose.prod.yml up -d --build` (migration'lar açılışta uygulanır;
öncesinde yedek alın).

### Birden fazla sunucuda çalıştırma

API sunucuları durumsuzdur; aynı veritabanına bağlı birden çok kopya bir yük dengeleyicinin arkasında çalışabilir:

- **Arka plan işleri tek sunucuda çalışır.** Hatırlatma / değerlendirme / bekleme listesi taraması, saklama süresi
  temizliği, onay taleplerinin kapanması ve dış takvim eşitlemesi, SQL Server uygulama kilidiyle (`sp_getapplock`)
  korunur: kilidi alan sunucu o turu çalıştırır, diğerleri atlar. Sunucu çökerse bağlantısı kapanır, kilit kendiliğinden
  bırakılır. Bildirim ve webhook gönderimi zaten satır bazında kiralanır; her sunucu çalışabilir, aynı mesaj iki kez gitmez.
- **Açılış:** migration ve demo verisi de kilitle korunur; aynı anda açılan sunucular sırayla bekler.
- **Aynı `JWT_KEY`** bütün sunucularda olmalı (bir sunucunun verdiği oturum diğerinde geçsin).
- **Hız sınırları sunucu başınadır** (bellekte tutulur): N sunucuda toplam sınır yaklaşık N katıdır. Sıkı sınır
  gerekiyorsa yük dengeleyicide de sınır koyun.
- Yüklenen görseller veritabanında tutulduğu için paylaşılan disk gerekmez.

### Güvenlik ayarları

- **Katı üretim denetimi** (`Production__Strict=true`): uygulama örnek JWT anahtarı, demo verisi, http/yerel ağ
  webhook'u, loga yazılan doğrulama bağlantıları, https olmayan `Signup__PublicBaseUrl` veya örnek yönetici şifresiyle
  **açılmaz** ve hangi ayarın düzeltilmesi gerektiğini yazar.
- **Ters vekil** (`ReverseProxy__Enabled=true`): `X-Forwarded-For` / `X-Forwarded-Proto` yalnızca
  `ReverseProxy__KnownNetworks` (CIDR, virgülle; compose'da Caddy'nin bulunduğu `172.30.0.0/24`) ve
  `ReverseProxy__KnownProxies` adreslerinden kabul edilir. Böylece hız sınırı ve denetim kaydı gerçek istemci IP'sini
  görür, istemci sahte başlıkla sınırı aşamaz. HSTS (1 yıl) bu modda https isteklerine eklenir.
- İmaj kök olmayan `app` kullanıcısıyla çalışır; `.dockerignore` `.git`, testler ve `.env` dosyalarını imaja almaz.
- Kapsayıcı logları 5 × 20 MB ile sınırlıdır (`docker compose -f docker-compose.prod.yml logs -f api`).

### Sağlık kontrolleri

| Adres | Ne kontrol eder | Kullanım |
|---|---|---|
| `GET /health/live` | Süreç ayakta mı (veritabanına bakmaz) | Yeniden başlatma kararı |
| `GET /health/ready` | Veritabanına bağlanabiliyor mu (değilse 503) | Trafik yönlendirme; Caddy 15 sn'de bir bakar |

Yanıt yalnızca `{"status": "healthy" | "unhealthy"}` içerir; hata ayrıntısı dışarı verilmez.

### Yedekleme ve geri yükleme

```bash
./deploy/yedekle.sh                                  # openslot-<tarih>.bak ve siteler-<tarih>.tar.gz (son 14 tutulur)
./deploy/geri-yukle.sh deploy/yedekler/openslot-20261210-031500.bak
./deploy/geri-yukle.sh deploy/yedekler/siteler-20261210-031500.tar.gz   # site içerikleri ve galeri
```

Yedek sağlama toplamlıdır (Express sürümü sıkıştırmalı yedeği desteklemez); alındıktan sonra `RESTORE VERIFYONLY` ile doğrulanır. Günlük yedek için
crontab örneği betiğin başındadır (`kurulum.sh` bunu kendisi ekler).

#### Yedekleri sunucu dışına kopyalama

Sunucu kaybolursa yedekler de kaybolmasın diye `yedekle.sh` her yedeği [rclone](https://rclone.org) ile bir depolama
hizmetine (Backblaze B2, Cloudflare R2, S3, Google Drive, başka bir sunucuya SFTP, …) de kopyalayabilir.

**Cloudflare R2:** herkese kapalı bir bucket ve yalnızca ona yetkili "Object Read & Write" API anahtarı oluşturup sunucuda
şunu çalıştırın. Betik bilgileri sorar, bağlantıyı dener, `.env`'i ayarlar ve ilk yedeği gönderir:

```bash
./deploy/yedek-uzak-kur.sh
```

**Başka bir hizmet:** bir kez elle tanımlanır:

```bash
docker run --rm -it -v /root/.config/rclone:/config/rclone rclone/rclone config   # ör. "b2" adlı bir hedef tanımlayın
```

Sonra `.env`'de `YEDEK_UZAK=b2:openslot-yedek` yazın. Her yedekten sonra yeni dosyalar oraya kopyalanır, orada
`YEDEK_UZAK_GUN` (varsayılan 30) günden eski yedekler silinir; hedefteki başka dosyalara dokunulmaz.

### Sürekli entegrasyon

`.github/workflows/ci.yml` her push ve pull request'te dört işi paralel çalıştırır: derleme + birim testleri,
entegrasyon testleri (Testcontainers ile gerçek SQL Server), Playwright arayüz testleri (`docker compose` ile açılan
demo ortamına karşı) ve canlı ortam yapılandırmasının (`docker-compose.prod.yml`, `Caddyfile`, betikler) doğrulanması.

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
- **Mesajlar:** onay, iptal (yalnızca ileri tarihli rezervasyonlar), hatırlatma, saat değişikliği, "talebiniz onay
  bekliyor" (HİZ-07) ve bekleme listesine "yer açıldı" (REZ-11). E-posta yalnızca adresini bırakan müşteriye, SMS
  her müşteriye, WhatsApp yalnızca izin veren müşteriye gider. Varsayılan metinler `Notifications/NotificationTemplates.cs` içindedir; işletme
  panelden kendi metnini yazabilir (BİL-04).
- **Hatırlatma:** başlangıçtan `ReminderHours` saat önce gönderilir. Bu pencere açıldıktan sonra alınan
  rezervasyona hatırlatma gitmez (müşteri az önce onay aldı). Her rezervasyona en fazla bir hatırlatma.
- **Yeniden deneme:** 1, 5, 15, 60 dakika arayla; 5 denemeden sonra "Başarısız". Birden çok sunucu
  çalışırsa her kayıt kısa süreli bir kira ile tek sunucuda gönderilir.
- **Kanallar (adaptör):** `INotificationChannel`. E-posta SMTP ile (`Notifications__Email__Host`, `__Port`,
  `__EnableSsl`, `__UserName`, `__Password`, `__From`); Docker'da Mailpit'e gider. Her türden aynı anda bir
  sağlayıcı açık olur (BİL-03):

  | Kanal | Ayar | Not |
  |---|---|---|
  | SMS (sahte) | `Notifications__Sms__Provider=log` | Uygulama loguna yazar (telefonun son 4 hanesi). Docker demosunda açık |
  | SMS (Netgsm) | `…__Sms__Provider=netgsm`, `…__Sms__Netgsm__UserCode`, `__Password`, `__Header` (onaylı başlık) | HTTP GET API (`__BaseUrl`, varsayılan `https://api.netgsm.com.tr/sms/send/get`). `00` yanıtı başarı; diğer kodlar Türkçe hata ile yeniden denenir |

  Gizli değerler (şifre, token) ortam değişkeniyle verilir; istek adresleri loglanmaz. Netgsm sınıfı
  birim testlerinde sahte HTTP ile sınanır; gerçek hesapla denenmemiştir, hesabınızın güncel belgesiyle
  karşılaştırın. Yeni bir sağlayıcı, `INotificationChannel` uygulayan bir sınıfla eklenir.

### WhatsApp

Müşteri izin verdiyse onay, hatırlatma, saat değişikliği ve iptal mesajı platformun **tek WhatsApp numarasından** gider
(Meta Cloud API, `WhatsApp/`). `.env` ayarı yoktur; konsoldaki **WhatsApp** sayfasından adım adım bağlanır: kimlikler ve
anahtarlar (şifreli saklanır, geri gösterilmez), bildirim adresi, dört sabit şablonun Meta onayı, deneme ve ana düğme.

- **Koşullar:** ana düğme, işletmenin düğmesi (Ayarlar → Bildirimler, varsayılan kapalı), Pro paket, müşterinin izni,
  onaylı şablon ve işletme başına ayda 1.000 mesaj sınırı. Biri eksikse e-posta ve varsa SMS gider.
- **SMS ile ilişki:** WhatsApp giden mesaj SMS olarak gitmez. WhatsApp kesin başarısız olursa ve işletmenin SMS'i açıksa SMS gider.
- **Bildirim adresi:** `POST /api/whatsapp/webhook`, `X-Hub-Signature-256` imzasıyla doğrulanır. "İletilemedi" durumu gönderim
  kaydına yansır. "DUR" yazan numaraya bir daha WhatsApp gitmez; diğer mesajlara günde en çok bir kez "işletmeyi arayın" yanıtı
  verilir. Gelen metin saklanmaz.
- **Metin değiştirme:** `WhatsAppTemplates.All` içinde metinle birlikte şablon adını da (`_v1` → `_v2`) değiştirin ve konsoldan yeniden
  onaya gönderin.
- Canlıda açmadan önce yurt dışına (Meta) aktarım ve gizlilik metinleri bir hukukçuya onaylatılmalıdır.

### Raporlar

- **Doluluk (RAP-01)** = dolu süre / açık süre. Açık süre, haftalık çalışma aralıklarından kapalı dönemler
  (kaynağa özel ve işletme geneli, çakışanlar bir kez) düşülerek bulunur. Kapasiteli kaynakta ikisi de birimle
  çarpılır: 20 kişilik salonda 1 saatlik derse 5 kişi = %25. İptaller doluluğa girmez, "gelmedi" girer (saat
  müşteriye ayrılmıştı). Pasif kaynak yalnızca aralıkta rezervasyonu varsa listelenir.
- **İptal oranı (RAP-02)** = iptal / tüm rezervasyonlar; **gelmeme oranı** = gelmedi / (geldi + gelmedi),
  yani yalnızca sonucu işaretlenenler üzerinden.
- **Isı haritası (RAP-03)**: her hücre, o gün ve saatte ortalama kaç rezervasyonun sürdüğüdür (saat dilimine
  düşen rezervasyon dakikası / 60, aralıktaki o gün sayısına bölünür).
- **Ciro (RAP-05, yalnızca işletme sahibi)**: "Geldi" işaretlenen randevuların **rezervasyon anındaki** fiyatı
  (hizmetin fiyatı sonradan değişse de geçmiş ciro değişmez). Paketten düşen seans ciroya ayrıca girmez; paketin
  satış fiyatı satıldığı gün yazılır. Ayrıca gösterilenler: **beklenen** (onaylı, henüz sonuçlanmamış), **gelmeme
  kaybı**, iptal edilen tutar, ortalama randevu tutarı ve önceki eşit uzunluktaki döneme göre değişim. Fiyatı
  girilmemiş hizmetler ciroya katılmaz, sayıları belirtilir. Bu sürümden önceki rezervasyonlara hizmetin o anki
  fiyatı yazılmıştır.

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
| POST | `/api/auth/refresh` | 🌐 Oturumu yenile: gövdede mevcut token; yeni 60 dk'lık token. Şifreyle girişten 16 saat sonra, şifre değişince ya da hesap pasife alınınca 401. "Beni hatırla" ile alınan token'ın süresi dolmuş olsa da (16 saat içinde) yenilenir |
| GET | `/api/auth/me` | 👤 Oturumdaki kullanıcı ve bağlı işletme (`{ user, tenant }`) |
| POST | `/api/auth/change-password` | 👤 Kendi şifresini değiştir |
| POST | `/api/auth/forgot-password` | 🌐 Şifre sıfırlama bağlantısı iste (yanıt her zaman 202) |
| POST | `/api/auth/reset-password` | 🌐 Bağlantıdaki kodla yeni şifre belirle |
| POST | `/api/auth/onboarding` | 👤 Panel tanıtım turunu tamamlandı olarak işaretle |
| GET | `/api/admin/overview` | 🛡 Platform özeti (sayılar, 30 günlük rezervasyon, sektörler, son olaylar) |
| GET | `/api/admin/tenants`, `/api/admin/tenants/{id}` | 🛡 İşletmeler (sahip, kullanım) ve işletme ayrıntısı |
| GET | `/api/admin/users?q=&role=&status=` | 🛡 Tüm panel kullanıcıları |
| POST | `/api/admin/users/{id}/unlock`, `/active`, `/send-reset` | 🛡 Kilit aç, etkin/pasif, sıfırlama bağlantısı gönder |
| GET / DELETE | `/api/admin/signups`, `/api/admin/signups/{id}` | 🛡 Doğrulama bekleyen kayıtlar |
| GET | `/api/admin/audit?q=&tenantId=&page=` | 🛡 Platform geneli denetim kaydı |
| GET/POST | `/api/t/{slug}/users` | 🔑 Panel kullanıcıları |
| PUT | `/api/t/{slug}/users/{id}` | 🔑 Ad, rol, aktiflik |
| POST | `/api/t/{slug}/users/{id}/reset-password` | 🔑 Şifre sıfırla, kilidi kaldır |
| POST | `/api/tenants/{id}/suspend`, `/api/tenants/{id}/resume` | 🛡 İşletmeyi askıya al (`{ "reason": "..." }`) / askıdan çıkar |
| GET | `/api/signup/config` | 🌐 Kendi kendine kayıt açık mı, sektör şablonları |
| GET | `/api/signup/slug?value=` | 🌐 Kısa ad uygun mu |
| POST | `/api/signup` | 🌐 Kayıt isteği: `{ businessName, slug, template?, ownerName, email, password, acceptTerms }` → 202, doğrulama e-postası. 409 `slug_taken`, 429 `too_soon`, 503 `signup_disabled` |
| POST | `/api/signup/verify` | 🌐 `{ "token": "..." }` → 201, işletme + işletme sahibi oluşur. 400 `invalid_token` (geçersiz, kullanılmış ya da süresi dolmuş) |
| GET/POST | `/api/tenants` | 🛡 İşletmeleri listele (askı durumu dahil) / ekle. POST'ta isteğe bağlı `template`: `klinik`, `halisaha`, `berber`, `spor-salonu`, `dis`, `veteriner`, `danisman`, `diyetisyen`, `fizyoterapi`, `guzellik`, `spa`, `kort`, `dovme`, `foto`, `oto`, `egitim`, `ofis`, `kuafor`, `hukuk`, `musavir` |
| DELETE | `/api/tenants/{id}?confirm={slug}` | 🛡 İşletmeyi tüm verisiyle kalıcı olarak sil. Önce askıya alınmış olmalı; `confirm` kısa adla aynı olmalı |
| GET | `/api/tenants/templates` | 🛡 Sektör şablonları ve ne oluşturacakları |
| GET/PUT | `/api/t/{slug}/settings` | 👤 GET, 🔑 PUT — İşletme ayarları: ad, saat dilimi (IANA), para birimi, ana renk, logo (https adresi ya da yüklenmiş görselin `/api/images/{id}` yolu), iletişim, `notificationsEnabled`, `reminderHours` (0–168), `maxBookingsPerPhonePerDay` (0–50, 0 = sınırsız), `dataRetentionMonths` (0 veya 6–120), `theme` (widget tasarımı; gönderilmezse korunur) |
| GET/POST | `/api/t/{slug}/resource-types` | 👤 GET, 🔑 POST — Kaynak türleri (GET kullanım sayılarını da döner) |
| PUT/DELETE | `/api/t/{slug}/resource-types/{id}` | 🔑 Yeniden adlandır / sil (kaynak veya hizmet kullanıyorsa 409) |
| GET/POST | `/api/t/{slug}/resources` | 👤 GET, 🔑 POST — Kaynaklar + çalışma saatleri |
| PUT | `/api/t/{slug}/resources/{id}` | 🔑 Kaynağı düzenle / pasife al (`isActive: false`) |
| POST | `/api/t/{slug}/resources/{id}/keep-open` | 🔑 Ücretsiz pakette türünün yeni randevu alan kaynağı bu olsun |
| GET | `/api/t/{slug}/plan` | 👤 Randevu paketi: durum, kalan gün, bu ayki randevu, fiyatlar |
| DELETE | `/api/t/{slug}/resources/{id}` | 🔑 Hiç kullanılmamışsa sil, rezervasyon geçmişi varsa pasife al |
| GET/POST | `/api/t/{slug}/services` | 🌐 GET, 🔑 POST — Hizmetler + gereksinimleri (`?includeInactive=true` pasifleri de getirir) |
| PUT | `/api/t/{slug}/services/{id}` | 🔑 Hizmeti düzenle / pasife al |
| DELETE | `/api/t/{slug}/services/{id}` | 🔑 Hiç kullanılmamışsa sil, rezervasyon geçmişi varsa pasife al |
| GET | `/api/widget-themes` | 🌐 Widget tasarımları: anahtar, ad, açıklama, önerilen renk |
| POST | `/api/t/{slug}/images` | 🔑 Görsel yükleme (logo, kaynak fotoğrafı): gövde ham dosya (`Content-Type: image/png` vb.), en fazla 1 MB; PNG / JPEG / WebP / GIF, tür dosya imzasından belirlenir. Yanıt: `{ "url": "/api/images/{id}" }`. Hiçbir yerde kullanılmayan görseller 1 saat sonra silinir |
| GET | `/api/images/{id}` | 🌐 Yüklenmiş görsel; değişmez olduğu için uzun süreli önbelleklenir |
| GET | `/api/t/{slug}/widget` | 🌐 Widget yapılandırması: işletme adı, renk, tasarım (`theme`), logo, iletişim, KVKK metni ve sürümü, `emailNotifications` (e-posta alanı gösterilsin mi), hizmetler ve seçilebilir kaynaklar |
| GET | `/api/t/{slug}/services/{id}/availability?date=2026-12-08` | 🌐 Boş saatler (`resourceId` ile belirli bir kaynak için) |
| GET | `/api/t/{slug}/services/{id}/available-days?from=…&to=…` | 🌐 Boş saati olan günler (en fazla 62 gün; `resourceId` isteğe bağlı) |
| GET | `/api/t/{slug}/services/{id}/full-days?from=…&to=…` | 🌐 Dolu günler: çalışılan ama boş saati kalmamış (bekleme listesine açık) |
| POST | `/api/t/{slug}/waitlist` | 🌐 Bekleme listesine yazıl: `{ serviceId, date, customerName, customerPhone, customerEmail?, consentVersion }`. Gün dolu değilse 409 `has_slots`; mesaj kanalı yoksa 409 `waitlist_unavailable` |
| GET | `/api/t/{slug}/waitlist?includeClosed=true` | 👤 Bekleme listesi (bugünden itibaren) |
| DELETE | `/api/t/{slug}/waitlist/{id}` | 👤 Bekleme kaydını kaldır |
| GET | `/api/waitlist-holds/{anahtar}` | 🌐 Ayrılan yer: işletme, hizmet, saat, son onay anı, durum (`active` / `expired` / `booked`) |
| POST | `/api/waitlist-holds/{anahtar}` | 🌐 Ayrılan yeri onayla → rezervasyon. Süresi dolduysa 410, zaten alındıysa 409 `already_booked` |
| POST | `/api/t/{slug}/bookings` | 🌐 Rezervasyon oluştur. Girişsiz isteklerde `consentVersion` güncel aydınlatma metni sürümü olmalı (yoksa 400 `consent_required`). Askıdaki işletmede 403 `tenant_suspended`; telefon başına günlük sınır aşılırsa 429 `daily_limit`. İsteğe bağlı `customerEmail` onay/hatırlatma e-postası içindir. Yanıtta 8 karakterlik rezervasyon `code` döner |
| POST | `/api/t/{slug}/bookings/series` | 👤 Tekrarlayan randevu: rezervasyon alanları + `intervalDays` (1–28; 7 = her hafta) ve `count` (2–52, ilki dahil). Her tarih ayrı ayrı (aynı kilit ve kurallarla) alınır; dolu/kapalı olanlar `skipped` listesinde nedeniyle döner. Hiçbiri alınamazsa 409 `series_empty`. Personelin serisinde hizmetin "en fazla N gün ileri" sınırı uygulanmaz |
| POST | `/api/t/{slug}/bookings/series/{seriesId}/cancel` | 👤 Serinin henüz başlamamış randevularını iptal et → `{ cancelled }` |
| POST | `/api/t/{slug}/bookings/{id}/review-link` | 👤 Değerlendirme bağlantısı üret (müşteriye elle iletmek için) → `{ url }` |
| GET/POST | `/api/reviews/{token}` | 🌐 Değerlendirme sayfasının verisi / gönderimi `{ rating: 1–5, comment? }`. Randevu bitmeden 409 `not_yet`, ikinci kez 409 `already_reviewed`, bitişten 30 gün sonra 409 `expired` |
| GET | `/api/t/{slug}/reviews?limit=` | 👤 Ortalama puan, 1–5 dağılımı ve son yorumlar |
| GET/POST | `/api/t/{slug}/customers/{id}/packages` | 👤 Müşterinin seans paketleri (kullanılan / kalan) / yeni paket `{ name, sessions, serviceId?, expiresOn?, note? }` |
| DELETE | `/api/t/{slug}/customers/{id}/packages/{packageId}` | 👤 Hiç kullanılmamış paketi sil (kullanılmışsa 409 `package_used`) |
| GET/POST/DELETE | `/api/t/{slug}/resources/{id}/calendar-feed` | 👤/🔑 Kaynağın iCal bağlantısı: durum / oluştur ya da yenile (eskisi geçersiz olur) / kapat |
| GET/PUT/DELETE | `/api/t/{slug}/resources/{id}/external-calendar` | 👤 Dış takvim: durum (gizli adres maskeli, son eşitleme, hata, dolu aralık sayısı) / `{ url }` bağla ve hemen eşitle / kaldır (dış aralıklar silinir) |
| POST | `/api/t/{slug}/resources/{id}/external-calendar/sync` | 👤 Dış takvimi şimdi eşitle |
| GET | `/ical/{token}.ics` | 🌐 iCal akışı (RFC 5545, UTC saatler): son 30 gün + önümüzdeki 180 gün, iptaller hariç |
| POST | `/api/t/{slug}/bookings/lookup` | 🌐 Müşteri rezervasyonunu görüntüler: `{ "code": "...", "customerPhone": "..." }` |
| GET | `/api/t/{slug}/bookings?from=…&to=…` | 👤 Rezervasyonları listele. Filtreler: `date`, `from`/`to` (dahil), `serviceId`, `resourceId`, `status`, `q` (ad/telefon), `limit` (≤2000; kesilirse `X-Truncated: true`) |
| POST | `/api/t/{slug}/bookings/{id}/approve` | 👤 Onay bekleyen talebi onayla (müşteriye onay mesajı, `booking.confirmed` webhook'u) |
| POST | `/api/t/{slug}/bookings/{id}/reject` | 👤 Talebi reddet `{ "reason": "..." }` (gerekçe yalnızca panelde; müşteriye iptal mesajı) |
| PATCH | `/api/t/{slug}/bookings/{id}/status` | 👤 `{ "status": "Completed" \| "NoShow" }`, saati gelmiş rezervasyon için |
| POST | `/api/t/{slug}/bookings/{id}/cancel` | 👤 İşletme iptali (iptal politikası uygulanmaz) |
| POST | `/api/t/{slug}/bookings/{id}/reschedule` | 👤 Saati değiştir: `{ "start": "...", "preferredResourceIds": [..] }`. Kod aynı kalır; dolu saatte 409 ve hiçbir şey değişmez |
| POST | `/api/t/{slug}/bookings/customer-reschedule` | 🌐 Müşteri saat değişikliği: `{ "code", "customerPhone", "start", "preferredResourceId" }`, iptal süresi içinde 409 `too_late` |
| POST | `/api/t/{slug}/bookings/customer-cancel` | 🌐 Müşteri iptali: `{ "code": "...", "customerPhone": "..." }`, iptal süresi kontrol edilir |
| GET | `/api/t/{slug}/customers?q=…&sort=recent\|name\|visits\|noshow&page=1` | 👤 Müşteri listesi ve sayıları |
| GET/PUT | `/api/t/{slug}/customers/{id}` | 👤 Müşteri kartı (özet + rezervasyon geçmişi) / ad ve e-posta düzelt |
| POST | `/api/t/{slug}/customers/{id}/anonymize` | 🔑 KVKK: kişisel verileri sil (ileri tarihli onaylı rezervasyon varsa 409) |
| PUT | `/api/t/{slug}/customers/{id}/note` | 👤 Personel notu `{ "note": "..." }` |
| POST | `/api/t/{slug}/customers/{id}/block`, `/unblock` | 🔑 Müşteriyi engelle `{ "reason": "..." }` / engeli kaldır. Liste `?blocked=true` ile yalnızca engellileri getirir |
| GET | `/api/t/{slug}/notification-templates` | 🔑 Tüm tür × kanal şablonları (varsayılan + işletmenin metni) ve değişkenler |
| PUT/DELETE | `/api/t/{slug}/notification-templates/{kind}/{channel}` | 🔑 Şablonu kaydet `{ subject?, body }` / varsayılana dön |
| POST | `/api/t/{slug}/notification-templates/preview` | 🔑 Örnek verilerle önizleme |
| GET | `/api/t/{slug}/privacy/retention` | 🔑 Saklama süresi önizlemesi (kaç müşteri anonimleştirilecek) |
| POST | `/api/t/{slug}/privacy/retention/run` | 🔑 Saklama süresini şimdi uygula |
| GET | `/api/t/{slug}/audit?from=&to=&q=&page=` | 🔑 Denetim kaydı (sayfa başına 50, en yeni önce) |
| GET | `/api/t/{slug}/notifications?status=Failed&limit=100` | 🔑 Kanal durumu ve gönderim kaydı |
| POST | `/api/t/{slug}/notifications/{id}/retry` | 🔑 Başarısız bildirimi yeniden kuyruğa al |
| GET | `/api/t/{slug}/events?after={id}` | 👤 Masaüstü bildirimleri: müşterinin kendi işlemleri (randevu, onay talebi, iptal, saat değişikliği), son 24 saat, en fazla 50. `after` yoksa yalnızca `{ lastId }`. İşletme sahibi ve personel; platform yöneticisi 403 |
| GET | `/api/t/{slug}/push/key` | 👤 Web Push genel anahtarı (VAPID, base64url). İşletme sahibi ve personel |
| PUT | `/api/t/{slug}/push/subscription` | 👤 Bu bilgisayarı Web Push için kaydeder: `{ endpoint, keys: { p256dh, auth } }` (tarayıcının `PushSubscription.toJSON()`). Yalnızca bilinen push servisleri; kullanıcı başına en fazla 10 bilgisayar |
| POST | `/api/t/{slug}/push/unsubscribe` | 👤 Bu bilgisayarın kaydını siler `{ endpoint }` (yalnızca kendi kaydı) |
| GET/POST | `/api/t/{slug}/time-offs` | 👤 GET, 🔑 POST — Kapalı dönemler (izin, bakım, tatil). `resourceId: null` = tüm işletme |
| DELETE | `/api/t/{slug}/time-offs/{id}` | 🔑 Kapalı dönemi kaldır |
| GET | `/api/t/{slug}/special-hours?from=&to=` | 👤 Özel günler (tarih × kapsam başına aralık listesi) |
| PUT | `/api/t/{slug}/special-hours` | 🔑 `{ "resourceId": null, "date": "2026-12-31", "intervals": [{ "start": "09:00", "end": "13:00" }], "note": "Arife" }` o günün aralıklarının yerine geçer; saat dışı kalan rezervasyonları döner |
| DELETE | `/api/t/{slug}/special-hours?date=&resourceId=` | 🔑 Özel günü kaldır (normal saatler geçerli) |
| GET | `/api/t/{slug}/time-offs/holidays?year=2027` | 👤 Yılın resmi tatilleri (`added`, `past` işaretli; `hasReligiousHolidays`) |
| POST | `/api/t/{slug}/time-offs/holidays` | 🔑 `{ "year": 2027, "keys": ["23-nisan", ...] }` seçilenleri işletme geneli kapalı dönem olarak ekler; eklenmiş olanları atlar, çakışan rezervasyonları döner |
| GET | `/api/t/{slug}/today` | 👤 Bugün ekranı: sayılar, kaynak türü doluluğu, sıradaki 5 randevu, devam eden, işaretlenmeyi bekleyen, iptaller |
| GET | `/api/t/{slug}/reports/occupancy?from=…&to=…` | 👤 Doluluk: kaynak, kaynak türü ve gün bazında (açık / dolu dakika, oran). Varsayılan son 30 gün, en fazla 366 gün |
| GET | `/api/t/{slug}/reports/activity?from=…&to=…` | 👤 Durum sayıları, iptal ve gelmeme oranları (toplam + hizmet bazında), gün × saat yoğunluğu |
| GET | `/api/t/{slug}/reports/revenue?from=…&to=…` | 🔑 Ciro: gerçekleşen, paket satışı, beklenen, gelmeme kaybı; günlük ve hizmet bazında; önceki döneme göre değişim |
| GET | `/api/t/{slug}/reports/export?kind=resources\|daily\|services\|revenue\|bookings&from=…&to=…` | 👤 CSV dışa aktarım (denetim kaydına yazılır; `revenue` yalnızca sahip) |
| POST | `/api/t/{slug}/webhooks/{id}/rotate-secret` | 🔑 İmza anahtarını yenile (yeni anahtar bir kez gösterilir) |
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

`booking.created`, `booking.cancelled`, `booking.rescheduled` ve `booking.confirmed` (onay bekleyen talep onaylandı)
olaylarında, olaya abone etkin her webhook adresine JSON gövdeli `POST` gönderilir (başlıklar: `X-OpenSlot-Event`,
`X-OpenSlot-Delivery`, `X-OpenSlot-Timestamp`, `X-OpenSlot-Signature`):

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
  gönderir.
- **Otomatik yeniden deneme** (ENT-03): bağlantı hatası, zaman aşımı (10 sn), 5xx, 408 ve 429 yanıtları
  1 dk, 5 dk, 30 dk, 2 sa ve 6 sa sonra tekrar denenir (`Webhooks__RetrySchedule`, saniye). Diğer 4xx yanıtlar
  kalıcı hata sayılır ve hemen "Başarısız" olur. Başarısız gönderim panelden elle yeniden gönderilebilir.
- **HMAC imzası** (ENT-03): her webhook'un `whsec_…` gizli anahtarı vardır (oluşturulurken ve "Anahtarı yenile"de
  bir kez gösterilir). `X-OpenSlot-Signature: t=<unix saniye>,v1=<hex>`; `v1 = HMAC-SHA256(anahtar, "{t}.{ham gövde}")`.
  Alıcı, ham gövde üzerinden imzayı sabit zamanlı karşılaştırmalı ve `t` eskiyse (ör. 5 dk) reddetmelidir (replay):

  ```csharp
  var parts = header.Split(',').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);
  var t = long.Parse(parts["t"]);
  if (Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - t) > 300) return Unauthorized();
  var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{t}.{rawBody}"));
  var ok = CryptographicOperations.FixedTimeEquals(
      Encoding.ASCII.GetBytes(Convert.ToHexString(mac).ToLowerInvariant()), Encoding.ASCII.GetBytes(parts["v1"]));
  ```
- **SSRF koruması:** üretimde yalnızca `https://` adresler kabul edilir ve istek, yerel/özel ağ adreslerine
  (127.0.0.1, 10.x, 192.168.x, 169.254.x bulut metadata…) bağlantı anında engellenir; yönlendirmeler izlenmez.
  Yerel demoda (`docker-compose.yml`) `Webhooks__AllowHttp` ve `Webhooks__AllowPrivateNetworks` açıktır; örnek alıcı
  `http://localhost:8080/demo/webhook-inbox` adresidir, gelenler http://localhost:5080/demo/webhook-inbox adresinde görünür.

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
- [x] İşletmenin kendi kendine kaydı (e-posta doğrulamalı, sektör şablonuyla)
- [x] 20 sektör şablonu ve her sektöre özel widget tasarımı
- [x] Yönetim paneli işletmenin sektör tasarımını giyer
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
- [x] Webhook HMAC imzası ve otomatik yeniden deneme (geçici hatalarda artan aralıklarla)
- [x] Tatil ve izin günleri (kaynak bazlı ve işletme geneli kapalı dönemler), Türkiye resmi tatillerini tek tıkla ekleme
- [x] Hizmet kuralları: minimum önceden rezervasyon, maksimum ileri tarih, müşteri iptal süresi
- [x] E-posta ve SMS bildirimleri: onay, iptal, hatırlatma (giden kutusu + yeniden deneme; SMS sağlayıcısı sahte adaptör)
- [x] Müşteri kartı: rezervasyon geçmişi, gelme/gelmeme sayıları, KVKK anonimleştirme
- [x] Netgsm SMS, tek numaradan WhatsApp (Meta Cloud API) ve işletmenin düzenleyebileceği e-posta/SMS şablonları
- [x] KVKK açık rıza kaydı (aydınlatma metni sürümü, zaman, IP)
- [x] Raporlar: doluluk oranı, iptal ve gelmeme oranı, gün × saat yoğunluğu
- [x] Hazır sektör şablonları (klinik, halı saha, berber, spor salonu)
- [x] Entegrasyon testleri (gerçek SQL Server, Testcontainers)
- [x] Arayüz testleri (Playwright: widget akışı uçtan uca, mobil görünüm) ve kabul kontrol listesi
- [x] Raporların CSV dışa aktarımı (Excel uyumlu)
- [x] Müşteri notu ve engelleme, kaynak fotoğrafı
- [x] Belirli tarihler için özel çalışma saatleri (arife, ek mesai)
- [x] Onay gerektiren hizmetler ("Onay bekliyor" durumu)
- [x] Dolu günler için bekleme listesi ("yer açıldı" mesajı)
- [x] KVKK: kişisel veri saklama süresi (otomatik anonimleştirme) ve denetim kaydı
- [x] Üç adımlı kayıt sihirbazı (canlı panel önizlemesi) ve ilk girişte panel tanıtım turu
- [x] E-postayla şifre sıfırlama ("Şifremi unuttum")
- [x] Tekrarlayan randevu (her hafta / iki haftada bir aynı saat; dolu haftalar atlanıp raporlanır)
- [x] Seans paketi (müşteriye N seanslık paket; her rezervasyon bir hak düşer, iptal geri verir)
- [x] Kaynak başına iCal takvim aboneliği (Google, Apple, Outlook)
- [x] Randevu sonrası 1–5 yıldız değerlendirme ve yorum; panelde ortalama ve dağılım
- [x] Platform konsolu: tüm işletmeler, kullanıcılar, bekleyen kayıtlar, denetim kaydı; işletme paneline tek tıkla giriş
- [x] Ciro raporu (rezervasyon anındaki fiyatla, paket satışı dahil) ve saati geçen onay taleplerinin otomatik kapanması
- [x] Canlıya çıkış: üretim compose dosyası (Caddy + otomatik https), katı üretim denetimi, ters vekil ayarı, sağlık kontrolleri, yedekleme/geri yükleme betikleri, GitHub Actions CI
- [x] Tanıtım sayfası (`/`): özellikler, sektör seçicili canlı panel maketi, nasıl çalışır, geliştirici bölümü, SSS
- [x] İki yönlü takvim: kişinin dış takvimindeki (Google / Outlook / Apple) meşgul saatler OpenSlot'ta dolu sayılır
- [x] Bekleme listesinde sıradaki kişiye süreli yer ayırma ve tek tıkla onay
- [x] Birden fazla sunucuda çalışma (arka plan işleri ve açılış için dağıtık kilit)
- [x] Panel ekranları için otomatik arayüz testleri (masaüstü + mobil)
- [x] İşletme siteleri için müşterinin kendi alan adı: DNS doğrulaması, onaylı alan adlarına otomatik sertifika, PHP site çekirdeği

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
- Netgsm ve WhatsApp gerçek hesapla denenmemiştir (sahte sunucularla testli).
- Bekleme listesi hizmet ve gün bazındadır (belirli kaynak / saat seçilemez); ayrılan saat o günün ilk boş saatidir.
- Dış takvim okunur ama OpenSlot dış takvime yazmaz; OpenSlot randevuları dış takvime iCal aboneliğiyle gider
  (takvim uygulamasının yenileme sıklığına bağlıdır). Dış takvimdeki değişiklik en geç 15 dakikada yansır.
- Denetim kaydı uygulama içinden silinmez; uzun vadeli arşivleme veritabanı yöneticisinin işidir. İstek gövdeleri
  kaydedilmez (yalnızca kim, ne, hangi kayıt, ne zaman, IP).
- Müşteri telefonun son 10 hanesiyle eşleşir; aynı numarayı paylaşan iki kişi aynı kartta görünür.

## Lisans

MIT
