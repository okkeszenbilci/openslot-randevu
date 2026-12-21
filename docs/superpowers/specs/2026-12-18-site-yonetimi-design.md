# Site yönetimi paneli yenileme: tasarım

Tarih: 2026-12-18 · Durum: kullanıcı yönü onayladı ("Uygun")

## Amaç ve neden

İşletme sitelerindeki `/yonetim` paneli (Metinler, Galeri, Yazılar) için kullanıcı "çok kötü" dedi; sorulunca
"bütün kısım" kötü dedi ve "kurumsal olduğu belli olsun, internetteki örneklere bak" istedi. Bugün panel tek uzun
sayfada alt alta üç beyaz karttan oluşuyor, menü yok, kaydedilince ne olduğu ve sitede neyin göründüğü belli değil.

Başarı: işletme sahibi paneli açtığında ciddi, düzenli, OpenSlot ürününün parçası olan bir yönetim ekranı görür;
ne düzenleyeceğini menüden bulur, her bölüm kendi sayfasında açılır.

## Hedefler

- Kurumsal yönetim paneli düzeni (Shopify Polaris, CMS örnekleri): solda sabit menü, üstte sayfa başlığı ve tek ana
  eylem, ayarlar "açıklamalı bölüm" kartlarında (solda başlık + açıklama, sağda alanlar).
- Renk, yazı tipi, köşe, gölge OpenSlot işletme panelinden (`src/OpenSlot.Api/wwwroot/panel/app.css`) alınır:
  `--primary #6d28d9`, zemin `#f6f6f9`, kenar `#e8e7ef`, sistem yazı tipi. Sahip aynı ürünün içinde olduğunu hisseder.
- Her bölüm ayrı sayfa: Genel bakış, Metinler, Galeri, Yazılar (liste) ve yazı düzenleme.
- Telefonda kullanılabilir: sol menü üstte açılır menüye dönüşür.

## Hedef dışı

- Giriş yöntemi, oturum, CSRF, kaydedilen veri ve doğrulama kuralları değişmez (ContentStore, Media aynen kalır).
- Ziyaretçi sitesi değişmez.
- Canlı önizlemeli (Wix tarzı) düzenleyici, sürükle-sırala galeri, zengin metin (WYSIWYG) editör yok.

## Anti-hedefler

- Ürünün yapmadığı bir şeyi yapıyormuş gibi gösteren metin ya da gösterge (ör. ziyaretçi istatistiği yok, uydurulmaz).
- JavaScript kapalıyken bozulan panel: her şey düz form gönderimiyle çalışmaya devam eder, JS yalnızca kolaylık ekler.

## Yaklaşımlar

1. **Sol menülü kurumsal panel, bölümler ayrı sayfa** (seçilen). Kurumsal örneklerin ortak kalıbı; mevcut PHP
   sunucu tarafı yapıya oturur.
2. Aynı görünüm, tek sayfada sekmeler: daha az iş, ama uzun form hissi tam gitmez.
3. Canlı önizlemeli site düzenleyici: çok büyük iş ve "site kurucu" hissi verir, istenen kurumsal panel değil.

Kullanıcı yolu bana bıraktı; 1. seçildi, kullanıcı "Uygun" dedi.

## Tasarım

### Adresler

| GET | Sayfa |
|---|---|
| `/yonetim` | Giriş yapılmamışsa giriş ekranı; yapılmışsa Genel bakış |
| `/yonetim/metinler` | Metinler |
| `/yonetim/galeri` | Galeri |
| `/yonetim/yazilar` | Yazı listesi |
| `/yonetim/yazilar/yeni`, `/yonetim/yazilar/{no}` | Yazı düzenleme |

POST adresleri aynen kalır (`/yonetim/giris`, `/cikis`, `/icerik`, `/galeri`, `/galeri/sil`, `/yazi`, `/yazi/sil`);
yalnızca işlemden sonra ilgili sayfaya yönlendirirler (metin → `/yonetim/metinler`, galeri → `/yonetim/galeri`,
yazı → `/yonetim/yazilar`; yazı hatalıysa düzenleme sayfasına geri). Eski `/yonetim?yazi=...` bağlantısı yeni
adrese yönlendirilir. Giriş yapılmamışken alt sayfalar giriş ekranına (`/yonetim`) gider. Bilinmeyen alt adres
Genel bakışa gider. OpenSlot panelindeki "Site yönetimi" bağlantısı (`…/yonetim`) değişmeden çalışır.

### Çerçeve (her sayfada)

- **Sol menü** (masaüstünde sabit, ~240 px): üstte OpenSlot işareti + "Site yönetimi" ve işletme adı; menü öğeleri
  simgeli: Genel bakış, Metinler, Galeri (sayaç "3/24"), Yazılar ya da sektöre göre "Hasta rehberi" (sayaç); etkin
  öğe vurgulu ve `aria-current="page"`. Altta "Siteyi görüntüle ↗", "OpenSlot paneli ↗", kullanıcı adı ve Çıkış.
- **Sayfa başlığı**: başlık, bir satır açıklama, sağda en fazla bir ana eylem (ör. Yazılar'da "Yeni yazı").
- **Bildirim** (flash): başlığın altında, simgeli, kapatılabilir şerit; başarı yeşil, hata kırmızı.
- **Telefonda** (<900 px): menü üstte bir çubuk + "Menü" düğmesine dönüşür (JS olmadan `<details>` ile açılır).
- Panel kendi yerleşimini kullanır (`site.css` ziyaretçi stilleri yüklenmez), stil dosyası `tema-yonetim.css` yerine
  yeni `yonetim.css`.

### Genel bakış

- Site adresi kartı: alan adı, "Siteyi görüntüle" düğmesi.
- "Sitenizde görünenler" listesi, her satır durumlu (dolu / eksik) ve ilgili sayfaya bağlantılı. Boş alanın
  sitede gerçekte ne yaptığı (koddan okundu: `home.php`, `public/index.php`) yazılır:
  Slogan (boşsa "Sektöre uygun hazır bir cümle kullanılıyor"), Hakkımızda (boşsa "Hakkımızda bölümünde tanıtım
  yazısı yok; yalnızca fotoğraflar ve sayılar görünüyor"), Arama motoru açıklaması (boşsa "Slogan ya da otomatik
  bir cümle kullanılıyor"), Instagram ve WhatsApp (boşsa "Sitede görünmüyor"), Galeri (n/24; boşsa "Hazır
  fotoğraflar kullanılıyor"), Yazılar (n yayında, m taslak). Durumlar yalnızca kayıtlı veriden hesaplanır.
- Bilgi kutusu: "İşletme adı, hizmetler, ekip, saatler, adres, telefon OpenSlot panelinden yönetilir" + bağlantı.
- Son güncelleme zamanı (site_content.updated_at varsa).

### Metinler

Tek form, iki açıklamalı bölüm kartı:
- **Ana sayfa**: Slogan, Hakkımızda.
- **Arama motorları**: Arama motoru açıklaması; altında Google sonucuna benzeyen küçük canlı görünüm (başlık,
  adres, açıklama; JS ile yazdıkça güncellenir, JS yoksa yalnızca kayıtlı değer).
- **İletişim**: Instagram (önünde sabit `@`), WhatsApp.
Her alanda karakter sayacı (`0/120`, sınıra yaklaşınca uyarı rengi). Örnekler sektöre bağlı olmayan genel ifadeler
(ör. "kullanici.adi"). Kaydedilmemiş değişiklik varsa altta yapışkan çubuk: "Kaydedilmemiş değişiklikler ·
Vazgeç · Kaydet"; sayfadan ayrılırken tarayıcı uyarısı. JS yoksa formun sonunda normal Kaydet düğmesi görünür.
Hata olduğunda alan kırmızı kenarlı, mesaj alanın altında.

### Galeri

- Üstte sayaç ve kapasite çubuğu (n/24).
- Yükleme alanı: kesik çizgili bırakma alanı ("Görseli sürükleyip bırakın ya da seçin"; JPEG/PNG/WebP, 5 MB),
  seçilince dosya adı ve küçük önizleme, isteğe bağlı açıklama, Yükle. Tek dosya (sunucu bugün tek dosya alıyor).
  Dolu galeride alan yerine "Galeri dolu, yeni görsel için birini silin" notu.
- Izgara: kare kırpılmış kartlar, açıklama, köşede Sil (onaylı). Boşsa simgeli boş durum.
- Not: konum ve cihaz bilgisinin silindiği.

### Yazılar

- Liste: tablo (Başlık + özet, Durum rozeti Yayında/Taslak, Tarih, eylemler: Düzenle, Sitede gör, Sil onaylı).
  Telefonda satırlar karta döner. Boşsa simgeli boş durum + "İlk yazınızı yazın".
- Sektör notu (sağlık bilgilendirme) liste üstünde bilgi kutusu.
- Düzenleme sayfası: iki sütun. Solda Başlık, Kısa özet, Metin; metin kutusunun üstünde araç çubuğu: Ara başlık,
  Madde, Numaralı madde, Kalın — seçili satırlara bugünkü işaretleri (`## `, `- `, `1. `, `**`) ekler (JS; JS yoksa
  bugünkü açıklama metni görünür). Sağda yan kart: Yayın durumu (Yayında/Taslak anahtarı), Görsel seçimi
  (galeriden küçük ızgara), Kaydet; geri bağlantısı "← Yazılar". Sayaçlar ve kaydedilmemiş değişiklik uyarısı
  Metinler'deki gibi.

### Giriş ekranı

Ortalanmış kart: üstte OpenSlot işareti, "Site yönetimi", işletme adı; e-posta, şifre (göster/gizle), Giriş yap;
altta "Şifremi unuttum" açıklaması. Zemin OpenSlot paneli gibi açık, hafif desenli/gradyanlı.

### JavaScript

Tek küçük dosya (`yonetim.js`, bağımlılık yok): karakter sayaçları, kaydedilmemiş değişiklik çubuğu ve ayrılma
uyarısı, Google görünümü, yükleme alanı (sürükle-bırak, önizleme), yazı araç çubuğu, bildirim kapatma. CSP/inline
script yok; `onsubmit="return confirm(...)"` yerine `data-confirm` ile.

## Kısıtlar

- PHP 8.3, bağımlılıksız; şablonlar `sites/templates/admin/`, stiller `sites/public/assets/`.
- Testler `sites/tests/run.php` (CI'da `php -l` + run.php). Mevcut `admin/panel` testleri yeni şablonlara taşınır.
- Metinler Türkçe; ürünün yapmadığı bir şey anlatılmaz.
- Canlıda hesap açılmaz, form gönderilmez; doğrulama yerelde (`*.openslot.localhost:8088`, demo sahip hesabı).

## Builder'a bırakılanlar

- Simge seti (mevcut `Icons.php` ya da satır içi SVG), kesin boşluk/ölçüler, kapasite çubuğu biçimi.
- Şablonların parçalara bölünüşü (ortak çerçeve + sayfa şablonları).
- Genel bakıştaki "boşsa" cümleleri, uygulama sırasında şablon davranışıyla bir kez daha karşılaştırılır.
- WhatsApp numarası bugün rakam olarak saklanıyor (`905551234567`); formda okunur biçimde (`0555 123 45 67`)
  gösterilmesi builder'ın kararı (kayıt biçimi değişmez).
