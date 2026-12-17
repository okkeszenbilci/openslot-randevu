# Tanıtım sayfası yenilemesi: tasarım

Tarih: 2026-12-17 · Kapsam: `src/OpenSlot.Api/wwwroot/index.html`, `wwwroot/site/site.css`, `wwwroot/site/site.js`, yeni `wwwroot/gelistirici.html`

## Amaç ve neden

Kullanıcı (ürün sahibi) tanıtım sayfasını "çok karmaşık" buluyor; sadeleşmesini, yeni eklenen özelliklerin girmesini ve daha şık görünmesini istiyor.

Sayfanın tek hedefi **ücretsiz kayıt**. İlk kez gelen işletme sahibi (berber, klinik, halı saha… teknolojiyle arası iyi olmayabilir) en kısa yoldan "bu bana uyar, ücretsiz deneyeyim" demeli. Web sitesi paketi sayfada kalır ama ikinci planda: "isterseniz siteniz de olur".

Bugünkü sayfa: masaüstünde 11,5 ekran, telefonda 19 ekran; menüde 7 bağlantı, 9 bölüm. Aynı şey iki-üç yerde anlatılıyor (özellikler iki bölümde, kurulum hem videonun 9 bölümlük listesinde hem "Üç adımda"da; web sitesi bölümü önizleme + karşılaştırma tablosu + paketler). Koyu mor zemin, renkli bulutlar ve yoğun kartlar.

## Hedefler

- Tek belirgin eylem: "Ücretsiz başlayın" (`/panel/#/kayit`). Her bölümden bu düğmeye kolay dönülür.
- 6 içerik bölümü + kapanış çağrısı; menüde 4 bağlantı. Hedef uzunluk: masaüstünde ~6 ekran, telefonda ~10 ekran.
- Yeni görünüm (A, "açık ve ferah"): krem/beyaz zemin, iri koyu başlıklar, mor (`#6d4aff`) yalnızca vurgu ve birincil düğmelerde.
- Sayfada hiç anlatılmayan özellikler eklenir (aşağıda listede "YENİ").
- Yalnızca ürünün gerçekten yaptığı yazılır (kural: doğrulanmamış iddia yok).

## Hedef olmayanlar

- İşletme paneli, işletme siteleri, widget, yasal sayfalar, `degerlendir.html` ve `bekleme.html` değişmez.
- Fiyatlar ya da paket içerikleri değişmez; fiyat davranışı (`/api/pricing`, boşsa "Bilgi alın") aynen kalır.
- Online ödeme yok.
- Yeni dil (İngilizce tanıtım) yok.

## Kaçınılacaklar (iş "çalışsa" bile başarısızlık sayılır)

- Sayfanın yine kalabalık görünmesi: kart içinde kart, her bölümde farklı renkli zemin, bölüm başına birden fazla görsel efekt.
- Ücretsiz kaydın arka plana düşmesi (ör. fiyat kartlarında Temel/Profesyonel'in daha belirgin olması).
- Gerçek olmayan rakam ya da iddia ("10.000 işletme", müşteri yorumu, sahte logo şeridi).
- Referans tasarımları kopyalamak.
- Hız ve erişilebilirlikte gerileme (bugünkü sayfa harici kaynak yüklemiyor; öyle kalmalı).

## Kısıtlar

- CSP (Program.cs): `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; frame-src <önizleme kökü>`. Satır içi `<style>`/`style=""`/`<script>` yok; harici yazı tipi/CDN yok. Stil değerleri JS'den CSSOM ile verilir (bugünkü gibi).
- Yazı tipi: sistem yazı tipi (`system-ui`, -apple-system, "Segoe UI", Roboto…). Gömülü yazı tipi eklenmez (hız + CSP + lisans işi yok).
- `__PUBLIC_BASE__` yer tutucusu (canonical, og:url, og:image) korunur; Program.cs onu sunucu tarafında değiştirir.
- Sayfa tek dosya olarak bellekte önbelleklenir (`landingHtml ??=`); geliştirmede değişiklik için API yeniden başlatılır.
- İkonlar panelle aynı modülden (`data-icon="…"`, site.js içindeki ikon modülü) gelir.
- Entegrasyon testi `DomainTests` tanıtım sayfasının CSP başlığını denetliyor; davranış korunmalı.
- Türkçe metin; sade, işletme sahibinin dili.

## Yaklaşımlar

1. **Yalnızca sadeleştirme, bugünkü görünüm kalır.** Hızlı ve güvenli, ama "şık" isteğini karşılamaz.
2. **Sadeleştirme + yeni görünüm (seçilen).** Aynı sadeleştirilmiş yapı, üstüne açık ve ferah yeni görsel dil; site.css baştan yazılır. İşletme sitelerinin kalitesine yaklaşır.
3. **Tek ekranlık ana sayfa + alt sayfalar.** En sade; ama kararsız ziyaretçi ve arama motorları için ana sayfada çok az bilgi kalır.

Kullanıcı 2'yi seçti. Görünüm için üç açılış taslağı gösterildi (A açık-ferah, B koyu-sade, C ortalanmış + geniş panel); A seçildi. Kullanıcıya geri dönüş yolu anlatıldı: commit'ten önce yerelde gösterilecek; sonra da tek revert ile eski sayfaya dönülebilir.

## Sayfa yapısı (kullanıcının onayladığı sıra)

Üst menü: logo · Özellikler · Web sitesi · Fiyat · SSS · "Giriş yap" (`/panel/`) · "Ücretsiz başlayın". Kaydırınca hafif gölge; telefonda menü düğmesi (bugünkü erişilebilir aç/kapa korunur).

1. **Açılış.** Küçük üst satır "Berber, klinik, halı saha, stüdyo… 17 sektör". Başlık: "Randevularınız siz uyurken de dolsun." Alt metin bir cümle (7/24 online randevu; takvim, hatırlatma ve web siteniz tek yerde). Düğmeler: "Ücretsiz başlayın" (mor) + "2 dk'lık video" yerine gerçek süreyle "Videoyu izleyin" (video ~6 dk; "2 dk" yazılmaz). Güven satırı: Kredi kartı gerekmez · Birkaç dakikada kurulum · KVKK uyumlu. Sağda ürün görseli: panel haftalık takvimi + önünde telefondaki randevu formu (bugünkü sahnenin sadeleşmiş hâli; HTML/CSS ile çizilir, görsel dosyası değil). Bugünkü "sektöre bürünen sahne" ve sektör çipleri: çipler kalkar; takvim sektörler arasında kendiliğinden ve yavaşça dönebilir (hareket azaltma tercihinde durur). Bugünkü 4'lü istatistik şeridi (7/24, 0 çift rezervasyon, 3 kanal, 1 satır) kalkar.
2. **Özellikler** (`#ozellikler`). Başlık "Telefonla randevu defteri tutmaya son." 6 kart (3×2; telefonda tek sütun):
   - Çakışmasız takvim · Hatırlatmalar (e-posta, SMS, WhatsApp) · Müşteri saatini kodla kendisi değiştirir/iptal eder · Ekip, oda, saha (çoklu kaynak) · **YENİ** Randevu sonrası değerlendirme isteme · Raporlar.
   - Altında "daha fazlası" çip satırı: **YENİ** Tekrarlayan randevu · **YENİ** Seans paketi · **YENİ** Takvim eşitleme (iCal akışı; dış takvimden meşguliyet alma) · Bekleme listesi · Müşteri kartı · Personel yetkileri · KVKK (açık rıza, anonimleştirme, denetim kaydı).
   - Bugünkü "Neden OpenSlot" ve "Müşteriniz için / sizin için" bu bölümde birleşir. Kartlarda küçük, sade görsel ipucu olabilir (ikon); bugünkü mini arayüz çizimleri en fazla bir-ikisinde kalır.
3. **Nasıl çalışır** (`#nasil`, menüde yok). Solda 3 adım: Kaydolun ve sektörünüzü seçin · Formu sitenize ekleyin (tek satır kod; siteniz yoksa hazır web sitesi — Fiyat bölümüne bağlantı) · Randevular gelsin. Sağda video (poster + oynat; oynatıcıda bölüm atlama bugünkü gibi çalışabilir ama 9 bölümlük liste kartları kalkar). "Yeni" etiketi yok.
4. **Web sitesi** (`#web-sitesi`). Başlık "İsterseniz işletmenize hazır bir web sitesi." Bir cümle açıklama. Sektör seçmeli canlı önizleme (bugünkü `livePreview` mantığı: `/api/pricing` → `previewUrl`; yoksa sabit görseller `site/media/site-onizleme-*.jpg`). Masaüstü/telefon düğmesi kalır. Altında 4 kısa madde: Sayfada randevu · **YENİ** Canlı durum ("Şu an açık", en yakın boş saat) · **YENİ** Hizmet ve ekip sayfaları · **YENİ** Blog ve galeri. "Tek seferlik siteden farkı" tablosu kalkar (en güçlü bir cümlesi bölüm açıklamasına girebilir).
5. **Fiyat** (`#fiyat`, yeni). Başlık "Randevu sistemi ücretsiz. Web sitesi isteğe bağlı." Üç kart: **Ücretsiz** (₺0; online randevu formu, takvim ve panel, e-posta ile onay ve hatırlatma; en belirgin, mor çerçeve; "Ücretsiz başlayın") · **Temel** (fiyat `/api/pricing`'ten, yoksa "Bilgi alın"; + hazır site, alt alan adında; "Temel ile başlayın" → kayıt formu Temel seçili, bugünkü bağlantı) · **Profesyonel** (+ kendi alan adı, https kendiliğinden; "Profesyonel ile başlayın"). Altında bugünkü paket notu kısaltılmış (kaydolmak ücretsiz; ödeme bu sayfadan alınmaz; mesafeli satış bağlantısı).
6. **SSS** (`#sss`). 5 soru: Web sitem yoksa kullanabilir miyim? · Aynı saate iki kişi randevu alabilir mi? · Birden fazla çalışanım ya da odam var, olur mu? · Müşterilerime SMS veya WhatsApp gidiyor mu? · Müşteri verilerim güvende mi? KVKK'ya uygun mu? Yanıtlar bugünküler, kısaltılmış. Çıkan iki soru (kendi alan adı, sektör listede yok) — kendi alan adı Fiyat kartında anlatılıyor; "sektörüm yok" yanıtı ("Boş işletme" ile başlayın) özellikler ya da kapanış metnine bir cümle olarak girebilir.

Kapanış: koyu tek blok "Bugün kurun, yarın ilk online randevunuzu alın." + "Ücretsiz başlayın" (+ ikincil "Panele giriş").

Alt bilgi: bugünkü sütunlar sadeleşir; **Geliştiriciler** bağlantısı yeni `/gelistirici.html` sayfasına; yasal bağlantılar (`/yasal/...`) aynen.

## Geliştirici sayfası

`wwwroot/gelistirici.html`: bugünkü "Kendi sisteminize bağlayın" bölümünün içeriği (API, API anahtarları, imzalı webhook'lar, örnek JSON, "API belgesine göz atın" → Swagger) aynı yeni görünümle (site.css'i paylaşır). Üst menü ve alt bilgi ana sayfayla aynı. Program.cs'teki tanıtım CSP koşuluna `/gelistirici.html` eklenir. Sayfa `__PUBLIC_BASE__` kullanmaz (canonical göreli değil; gerekirse yalnızca `<link rel="canonical">` eklenmez).

## Görsel dil (A)

- Zemin `#faf9f7` (krem); dönüşümlü bölümlerde `#fff`. Metin `#16131f`, ikincil `#5b5868`. Çizgi `#ece9e3`. Vurgu `#6d4aff` (yalnızca birincil düğme, küçük üst etiketler, odak halkası, seçili durum). Kapanış bloğu koyu `#16131f`.
- Başlıklar iri ve sıkı (`letter-spacing` negatif), ağırlık 750–800; gövde 16–17 px, satır aralığı ~1,6.
- Kartlar: beyaz, ince çizgi, büyük köşe yarıçapı, gölge yok ya da çok hafif. Kart içinde kart yok.
- Bol boşluk; bölüm içi en fazla bir "görsel efekt".
- Kaydırınca belirme bugünkü gibi hafif; `prefers-reduced-motion` tümünü kapatır.
- Erişilebilirlik: kontrast ≥ 4,5:1 (mor üstünde beyaz yazı kontrol edilir), görünür odak, başlık sırası h1→h2→h3, "İçeriğe geç" bağlantısı korunur, video altyazı/erişim bugünkü gibi.

## Teknik notlar

- `index.html` yeniden yazılır; `site.css` baştan yazılır (yalnızca index.html ve gelistirici.html kullanıyor — doğrulandı). `site.js` sadeleşir: menü, ikonlar, açılış takvimi (dönüş), video, fiyat + canlı önizleme, kaydırınca belirme kalır; yoğunluk haritası ve sektör çip satırı kodu kalkar.
- `og-image.png` ve meta etiketleri aynen.
- `review.css`, `legal.css`, `hold.js`, `review.js` dokunulmaz.

## Doğrulama

- Yerelde `http://localhost:5080/` gerçek tarayıcıda 390, 768, 1366, 1920 genişlikte: taşma yok, kırık görsel yok, konsol hatası yok (CSP ihlali dahil).
- Sayfa uzunluğu: masaüstü ≤ ~7 ekran, telefon ≤ ~11 ekran.
- Bağlantılar: tüm "Ücretsiz başlayın" → `/panel/#/kayit`; paket düğmeleri → bugünkü paket seçili kayıt bağlantıları; menü çapaları doğru bölüme.
- Fiyat: `/api/pricing` fiyat dönerken rakam, dönmezken "Bilgi alın". Önizleme adresi varken canlı çerçeve, yokken sabit görseller.
- Erişilebilirlik taraması (kontrast, başlık sırası, etiketler, odak) — işletme sitelerinde kullanılan tarama betiği.
- Hız: tanıtım sayfası harici istek yapmıyor; aktarılan toplam bugünküyle karşılaştırılır.
- Mevcut testler: .NET entegrasyon testleri (DomainTests CSP), Playwright arayüz testleri.
- Kullanıcıya önce/sonra ekran görüntüleri; commit kullanıcı isteyince.

## Denetimde çıkanlar

Belge, uygulayacak biri gözüyle okundu; kod incelemesiyle doğrulananlar:

- **Paylaşılabilir randevu bağlantısı yok.** Ücretsiz işletmenin müşterisi yalnızca widget'ı kendi sitesine eklerse randevu alabilir; tek başına açılan bir randevu sayfası (`/r/<kısa-ad>` gibi) yok. Bugünkü SSS'deki "bağlantısını Instagram'a koyabilirsiniz" yanıtı bu yüzden doğru değil; yeni sayfada yazılmaz. 2. adımın metni kullanıcı kararına bağlı (açık soru 1).
- **Değerlendirme isteme kendiliğinden gidiyor** (NotificationWorker, ReviewRequest) — kart metni doğru.
- **SMS ve WhatsApp platformun hesabıyla gider** (`NETGSM_*`, `WHATSAPP_*` .env'de; işletme kendi hesabını bağlamaz). Ücretsiz kartında nasıl yazılacağı kullanıcı kararına bağlı (açık soru 2).
- Video yaklaşık 6 dakika: düğme "Videoyu izleyin · 6 dk" (taslaktaki "2 dk'lık" yazılmaz). *(Uygulayıcı kararı)*
- Paket düğmeleri bugünkü bağlantıları kullanır: `/panel/#/kayit?paket=temel`, `?paket=profesyonel`. *(Doğrulandı)*

## Kullanıcı kararları (2026-12-17)

1. **Dürüst metin.** Ücretsiz işletme formu kendi sitesine tek satırla ekler; sitesi yoksa hazır web sitesi önerilir. Sayfanın hiçbir yerinde "bağlantıyı Instagram'a koyun" yazılmaz (SSS "Web sitem yoksa…" yanıtı buna göre yeniden yazılır). Paylaşılabilir ücretsiz randevu sayfası ayrı, sonraki iş; gelince metin güncellenir.
2. **Ücretsiz kartında yalnızca e-posta hatırlatmaları.** SMS ve WhatsApp özellikler bölümünde genel özellik olarak geçer; Ücretsiz kartında "dahil" diye yazılmaz.

## Uygulayıcıya bırakılanlar

- Metinlerin son hâli (yukarıdaki başlıklar onaylı; açıklama cümleleri sadeleştirilerek yazılır, yalnızca ürünün yaptığı anlatılır).
- Kartlardaki ikon seçimi, açılış görselinin ayrıntıları, tam boşluk/ölçü değerleri.
- Videonun bölüm atlamasının oynatıcı içinde nasıl sunulacağı (kalkması da kabul).

## Sonuç (2026-12-17): eski görünüme dönüldü

Kullanıcı açık ve ferah yeni görünümü (A) beğenmedi; "eski tasarım daha iyiydi, sadece biraz düzenleme" dedi.
Eski sayfa (koyu açılış, mor tonlar) geri getirildi ve içinde yalnızca küçük düzenlemeler yapıldı:
menüden Video ve Geliştiriciler çıktı; "Yeni eklenenler" kartı (değerlendirme isteme, tekrarlayan randevu,
seans paketi, Google ve Outlook takvimiyle eşitleme); Instagram iddiaları düzeltildi; video bölüm listesi kaldırıldı;
Temel pakete hizmet/ekip sayfaları ve blog eklendi; geliştirici anlatımı `/gelistirici.html` sayfasına taşındı.
Yeni görünümün dosyaları `.onizleme-yeni/tanitim-yeni-surum/` altında saklı (depoda değil).
