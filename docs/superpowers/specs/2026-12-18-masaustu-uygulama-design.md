# Masaüstü uygulaması (panel "uygulama olarak yükle") — tasarım

Tarih: 2026-12-18

## Amaç ve neden

İşletme sahipleri ve resepsiyon çalışanları OpenSlot işletme panelini (`/panel/`) bilgisayara kurulu bir
program gibi kullanabilsin: masaüstünde / Başlat menüsünde / Dock'ta simge, tıklayınca adres çubuğu olmayan
kendi penceresi, randevu ekleme-silme ve günlük işler. Her seferinde tarayıcı açıp link yazmak zorunda
kalmasınlar.

## Hedefler

- Panel, Edge / Chrome'un "Uygulama olarak yükle" özelliğiyle (PWA) Windows ve Mac'e kurulabilir.
- Kurulu uygulama kendi penceresinde, OpenSlot simgesi ve adıyla açılır; panel güncellenince uygulama da
  kendiliğinden güncellenir (ayrı dağıtım yok).
- Panelin içinde yükleme kolay bulunur: tarayıcı yüklemeye izin veriyorsa "Bilgisayara yükle" düğmesi.
- Oturum günde bir girişle yetinir: kullanılırken saatlik çıkış olmaz; "Bu bilgisayarda beni hatırla"
  seçilirse pencereyi kapatıp açmak oturumu bitirmez.
- İnternet yokken boş/hatalı sayfa yerine "Bağlantı yok, yeniden deneniyor" ekranı.

## Hedef dışı

- `.exe` / `.dmg` kurulum dosyası, Electron/Tauri, kod imzalama (kullanıcı PWA'yı seçti; ileride gerekirse
  aynı panelin üstüne eklenir).
- Çevrimdışı randevu ekleme / veri önbelleği (çakışma riski; veri sunucuda kalır).
- Masaüstü bildirimleri ("yeni randevu geldi") — sunucuda anlık bildirim altyapısı gerektirir, ayrı iş.
- Haftalarca süren oturum, sunucu tarafı iptal edilebilen yenileme token'ları, "tüm cihazlardan çıkış".

## Kaçınılacaklar (çalışsa bile başarısızlık sayılır)

- Panelin katı CSP'sini gevşetmek (`unsafe-inline`, dış kaynak vb.).
- Service worker'ın panel JS/CSS'ini önbellekten sunup güncellemeleri geciktirmesi (bugün `Cache-Control:
  no-cache` ile her açılışta güncel dosya geliyor; bu korunmalı).
- API yanıtlarını (müşteri verisi) service worker önbelleğine yazmak.
- Ürünün yapmadığı bir şeyi metinde iddia etmek (ör. "çevrimdışı çalışır", "bildirim gönderir").
- Tarayıcıda (kurulmadan) kullanılan paneli bozmak: her şey tarayıcı sekmesinde de aynen çalışmaya devam eder.

## Kısıtlar

- Panel: vanilla JS modülleri, hash yönlendirme, CSP `default-src 'self'; script-src 'self'; ...;
  connect-src 'self'; frame-ancestors 'none'`. Manifest ve service worker `'self'` kaynaklı olduğu için CSP
  değişikliği gerekmez.
- Oturum bugün `sessionStorage['openslot.session']` içinde `{ token, expiresAt, user, tenant }`.
- JWT durumsuz, süre `Jwt:ExpiryMinutes` = 60 (YET-02: token süresi sınırlı). Yenileme uç noktası yok.
- Mevcut simgeler: `/favicon.svg` (mor degrade takvim), `/apple-touch-icon.png` (180×180).

## Yaklaşımlar

1. **PWA "uygulama olarak yükle" — seçilen.** Manifest + küçük service worker. Windows/Mac, kendiliğinden
   güncelleme, imza sertifikası yok. Eksi: kurulum tarayıcıdan bir kez "Yükle"ye basarak yapılır.
2. Electron kurulum dosyası (`.exe`/`.dmg`). Tanıdık kurulum, ama imzasız "bilinmeyen yayıncı" uyarısı,
   yıllık sertifika maliyeti ve güncelleme dağıtımı bizim sorumluluğumuz. Reddedildi.
3. Yerel (native) uygulama. Paneli baştan yazmak demek; reddedildi.

Oturum için: **A) günde bir giriş + "beni hatırla" — seçilen**; B) 30 günlük, sunucuda iptal edilebilir
oturumlar — daha büyük iş ve ortak resepsiyon bilgisayarlarında riskli, reddedildi.

## Tasarım

### 1. Yüklenebilirlik

- `wwwroot/panel/manifest.webmanifest`: `name` "OpenSlot Yönetim Paneli", `short_name` "OpenSlot",
  `start_url` "/panel/", `scope` "/panel/", `display` "standalone", `theme_color` "#6d28d9",
  `background_color` panelin zemin rengi, `lang` "tr", simgeler: 192 ve 512 PNG (normal + `maskable`),
  ayrıca SVG. PNG'ler `favicon.svg`'den bir kez üretilip depoya konur (çalışma anında üretim yok).
- `index.html`: `<link rel="manifest">`, `<meta name="theme-color">`. `.webmanifest` için doğru içerik
  türünün (`application/manifest+json`) sunulduğu kontrol edilir; gerekirse `FileExtensionContentTypeProvider`
  eşlemesi eklenir.
- Service worker `wwwroot/panel/sw.js`, kapsam `/panel/`:
  - Yalnızca **gezinme isteklerinde** ağdan getirir; ağ hatası olursa önbellekteki `offline.html`'i döner.
  - Kurulumda yalnızca `offline.html` (+ onun CSS'i/simgesi) önbelleğe alınır. JS/CSS/API istekleri SW'ye
    hiç dokunmadan ağa gider → güncellemeler bugünkü gibi anında gelir, müşteri verisi önbelleğe girmez.
  - `offline.html`: "Bağlantı yok. İnternet bağlantınız gelince sayfa kendiliğinden açılacak." + "Yeniden dene"
    düğmesi; kendi JS dosyası `online` olayında / birkaç saniyede bir yeniden yükler (satır içi betik yok).
- `sw.js` kaydı `app.js` açılışında yapılır (`'serviceWorker' in navigator` ise).

### 2. Panelde "Bilgisayara yükle"

- Tarayıcı `beforeinstallprompt` olayını verirse (Chrome/Edge, henüz kurulmamış) kenar çubuğunda / kullanıcı
  menüsünde "Bilgisayara yükle" düğmesi görünür; tıklayınca tarayıcının yükleme penceresi açılır.
- Uygulama zaten kurulu pencerede açıksa (`display-mode: standalone`) düğme gösterilmez.
- Olay gelmeyen tarayıcılarda (Safari) düğme yok; yardım metni olarak kısa bir açıklama yeterli değilse
  sonraya bırakılır (oluşturucunun kararı: Safari için "Dosya → Dock'a Ekle" ipucu eklenebilir).

### 3. Oturum: günde bir giriş + beni hatırla

**Sunucu**

- Yeni uç nokta `POST /api/auth/refresh` (Owner, Staff, PlatformAdmin rollerinde, geçerli token ile):
  yeni 60 dakikalık token döner `{ token, expiresAt }`.
- Token'a iki yeni claim: `auth_time` (şifreyle girişin anı, yenilemede **taşınır**, değişmez) ve
  `pwd` (kullanıcının mevcut şifre hash'inden türetilmiş kısa özet).
- Yenileme reddedilir (401) eğer: kullanıcı yok / `IsActive` false / kilitli; `pwd` özeti kullanıcının şu anki
  şifre hash'iyle uyuşmuyor (şifre değişmiş); `auth_time` üzerinden **16 saat** geçmiş (günde bir giriş
  sınırı — açık bırakılan pencere bile ertesi gün şifre ister).
- 60 dakika kuralı (YET-02) aynen korunur: her token yine 60 dakika geçerli.

**Panel (`api.js`, `app.js`)**

- Giriş formuna "Bu bilgisayarda beni hatırla" onay kutusu (varsayılan işaretsiz). İşaretliyse oturum
  `localStorage`'a, değilse bugünkü gibi `sessionStorage`'a yazılır. Açılışta önce `sessionStorage`, sonra
  `localStorage` okunur. Çıkışta ikisi de silinir.
- Uygulama açıkken token bitimine 15 dakikadan az kaldığında (zamanlayıcı ile ve sekme/pencere yeniden
  görünür olduğunda) `/api/auth/refresh` çağrılır, yeni token aynı depoya yazılır. Yenileme 401 dönerse
  bugünkü "Oturumunuzun süresi doldu" akışı çalışır.
- Kapatılıp açılan uygulamada token süresi dolmuşsa doğrudan giriş ekranı gelir (bugünkü davranış).
- Aynı bilgisayarda birden çok sekme/pencere: `localStorage` paylaşılır; yenilenen token diğerlerinde de
  geçerli olduğundan çakışma sorunu yok (her token kendi süresince geçerli).

- **Beni hatırla + kapalı pencere (kullanıcı onayladı):** Girişte "beni hatırla" seçildiyse token'a `rm`
  claim'i eklenir (yenilemede taşınır). `/api/auth/refresh`, `rm` taşıyan token'ı **süresi dolmuş olsa bile**
  kabul eder: imza, issuer ve audience doğrulanır, yalnızca süre kontrolü atlanır; `auth_time` 16 saat sınırı
  ve kullanıcı/şifre kontrolleri aynen uygulanır. `rm` taşımayan süresi dolmuş token → 401. Bu istek
  `[Authorize]` arkasında olamaz (süresi dolmuş token kimlik doğrulamasından geçmez); token gövdede ya da
  başlıkta gönderilir ve uç nokta kendi doğrular. Oran sınırlaması uygulanır.
- Panel açılışında depolanan token'ın süresi dolmuşsa ve `rm` taşıyorsa önce refresh denenir; başarısızsa
  giriş ekranı.

Sonuç: Sabah bir kez giriş → gün boyu (en fazla 16 saat) açık kalır. "Beni hatırla" işaretliyse pencere aynı
gün içinde ne kadar kapalı kalırsa kalsın açılınca şifre sorulmaz; işaretsizse pencere kapanınca oturum biter.
Ertesi gün (16 saat sonra) her durumda yeniden şifre istenir.

### 4. Tanıtım ve kullanıcıya anlatım

- README'ye kısa "Masaüstü uygulaması olarak kurma" bölümü (Windows: Edge/Chrome, Mac: Chrome/Edge veya
  Safari "Dock'a Ekle").
- Tanıtım sayfası metnine dokunulmaz (koyu/mor görünüm tercihi); istenirse ayrı iş.

## Test

- Entegrasyon testleri: refresh başarılı (yeni token, `auth_time` korunur); süresi dolmuş token → 401;
  pasif kullanıcı → 401; şifre değişince → 401; `auth_time` 16 saati aşınca → 401 (TimeProvider ile);
  login yanıtındaki token'da yeni claim'ler.
- Playwright: manifest'in yüklendiği ve geçerli alanları içerdiği; SW'nin kaydolduğu; çevrimdışı gezinmede
  `offline.html` gösterildiği; "beni hatırla" işaretliyken yeni sayfa bağlamında oturumun sürdüğü, işaretsizken
  sürmediği; token yenilemenin çalıştığı (kısa süreli token ile ya da zamanlayıcı tetiklenerek).
- Elle: yerelde (localhost) Chrome'da "Yükle" ile kurup pencerenin açıldığını görmek.

## Oluşturucuya kalanlar

- Simge PNG'lerinin üretim yöntemi, "Bilgisayara yükle" düğmesinin panelde tam yeri ve görünümü.
- Yenileme zamanlayıcısının aralığı (ör. dakikada bir kontrol).
- `pwd` özetinin biçimi (ör. şifre hash'inin SHA-256'sının ilk 16 karakteri).

## Benim aldığım kararlar (kullanıcı onayı bekleyen)

- 16 saatlik üst sınır ("günde bir giriş" yorumu; sabah açıp akşam geç kapatan resepsiyonu kapsar).
- Şifre değişince açık uygulamalardaki oturumların en geç 60 dakika içinde düşmesi (`pwd` claim'i).
- "Beni hatırla" varsayılan olarak işaretsiz (ortak bilgisayarlar için güvenli taraf).
- Çevrimdışı ekranı yalnızca sayfa açılışında; açık panelde bağlantı koparsa bugünkü hata mesajları geçerli.
