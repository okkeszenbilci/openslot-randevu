# Tanıtım sayfası yenilemesi: uygulama planı

> **Sonuç:** Bu plan uygulandı, ancak kullanıcı yeni görünümü beğenmedi ve eski görünüme dönüldü. Uygulanan son hâl için tasarım belgesindeki "Sonuç" bölümüne bakın. Planın yalnızca geliştirici sayfası (Task 1) ve tanıtım sayfası testleri kısmı son hâlde yaşıyor.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Tanıtım sayfasını (`/`) 6 bölüm + kapanışa indirip açık ve ferah yeni görünümle yeniden yazmak; API/webhook anlatımını `/gelistirici.html` sayfasına taşımak.

**Architecture:** Statik `wwwroot/index.html` + `wwwroot/site/site.css` + `wwwroot/site/site.js` baştan yazılır (yalnızca tanıtım ve geliştirici sayfası kullanıyor). Davranış veren JS parçaları (menü, ikonlar, açılış takvimi, video, `/api/pricing` fiyatları ve canlı önizleme, kaydırınca belirme) korunur; `data-*` kancaları aynı adlarla kalır. Program.cs'te yalnızca CSP yol listesine `/gelistirici.html` eklenir.

**Tech Stack:** Düz HTML/CSS/ES modülü (derleme yok), ASP.NET Core 8 (Program.cs), Playwright (`tests/OpenSlot.UiTests`), xUnit entegrasyon testleri (`tests/OpenSlot.IntegrationTests`).

**Spec:** `docs/superpowers/specs/2026-12-17-tanitim-sayfasi-design.md`

## Global Constraints

- CSP: satır içi `<style>`, `style=""`, satır içi `<script>` yok; harici kaynak (yazı tipi, CDN, görsel) yok. Stil değerleri JS'den yalnızca CSSOM ile.
- Yazı tipi: `system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif`.
- Renkler: zemin `#faf9f7`, alternatif `#fff`, metin `#16131f`, ikincil `#5b5868`, çizgi `#ece9e3`, vurgu `#6d4aff`, kapanış bloğu `#16131f`.
- `__PUBLIC_BASE__` yer tutucuları (canonical, og:url, og:image) ve tüm `<meta>` paylaşım etiketleri aynen kalır.
- Metin Türkçe; yalnızca ürünün yaptığı yazılır. Hiçbir yerde "bağlantıyı Instagram'a/Google'a/WhatsApp'a koyun" yazılmaz. Ücretsiz kartında SMS/WhatsApp yazılmaz (yalnızca e-posta ile onay ve hatırlatma).
- Kayıt bağlantıları: `/panel/#/kayit`, `/panel/#/kayit?paket=temel`, `/panel/#/kayit?paket=profesyonel`; giriş `/panel/`.
- `prefers-reduced-motion: reduce` tüm animasyonları kapatır. Kontrast ≥ 4,5:1.
- Commit yalnızca kullanıcı isteyince; commit mesajına Claude ortak yazar satırı eklenmez (`git -c user.name="Aras BULUT" commit`).
- Yerelde görmek için API imajı yeniden derlenir: `docker compose build api && docker compose up -d api` (wwwroot imaja kopyalanıyor, bağlı değil; sayfa ayrıca bellekte önbellekleniyor).

## Review Focus

- `/api/pricing` fiyat döndürmezse (fiyat .env'de boş) Temel/Profesyonel kartında "Bilgi alın" görünmeli, kart düzeni bozulmamalı → Task 4 testi.
- Önizleme adresi yoksa (`previewUrl` null) canlı çerçeve yerine sabit görseller (`site/media/site-onizleme-*.jpg`) görünmeli, boş beyaz kutu kalmamalı → Task 4 testi.
- 390 px telefonda yatay taşma olmamalı (fiyat kartları, önizleme, kod blokları) → Task 4 testi.
- CSP ihlali konsolda hata olarak görünür (satır içi stil kaçağı) → Task 4 testi konsol hatası olmamasını denetler.
- Menü çapaları (`#ozellikler`, `#web-sitesi`, `#fiyat`, `#sss`) gerçekten var olan bölümlere gitmeli → Task 4 testi.

---

### Task 1: Geliştirici sayfası ve CSP yolu

**Files:**
- Create: `src/OpenSlot.Api/wwwroot/gelistirici.html`
- Modify: `src/OpenSlot.Api/Program.cs:204` (tanıtım CSP koşulu)
- Test: `tests/OpenSlot.IntegrationTests/DomainTests.cs` (mevcut CSP testinin yanına)

**Interfaces:**
- Produces: `/gelistirici.html` (Task 2'nin alt bilgisi bağlanır). Üst menü/alt bilgi işaretlemesi Task 2'dekiyle aynı sınıf adlarını kullanır (`.top`, `.footer`), stil Task 3'ten gelir.

- [ ] **Step 1: Failing test** — `Gelistirici_sayfasi_tanitimla_ayni_csp_ile_sunulur`: `GET /gelistirici.html` → 200; `Content-Security-Policy` başlığı `script-src 'self'` ve `frame-ancestors 'none'` içerir; gövde "Kendi sisteminize bağlayın" ve `/swagger` içerir.
- [ ] **Step 2:** `dotnet test tests/OpenSlot.IntegrationTests --filter Gelistirici_sayfasi` → FAIL (404 ya da CSP yok).
- [ ] **Step 3:** Program.cs koşuluna `|| ctx.Request.Path == "/gelistirici.html"` ekle. `gelistirici.html`: bugünkü index.html'deki `#gelistirici` bölümünün içeriği (başlık, açıklama, 4 madde, "API belgesine göz atın" → `/swagger`, örnek webhook JSON'u) + ana sayfayla aynı üst menü ve alt bilgi; `<link rel="stylesheet" href="/site/site.css">`, `<script type="module" src="/site/site.js">`.
- [ ] **Step 4:** Aynı test → PASS; ayrıca `DomainTests` tümü → PASS.

### Task 2: Yeni index.html

**Files:**
- Modify (yeniden yaz): `src/OpenSlot.Api/wwwroot/index.html`

**Interfaces:**
- Consumes: `/gelistirici.html` (Task 1).
- Produces (Task 3 ve 4'ün dayandığı kancalar): `.top`, `#top-nav`, `.menu-btn`; bölüm kimlikleri `#ozellikler`, `#nasil`, `#web-sitesi`, `#fiyat`, `#sss`; `[data-cal]` (açılış takvimi), `#tutorial-video` (video; poster `site/media/kullanim-poster.jpg`, kaynak `site/media/kullanim.webm`), `[data-plans]` + `[data-price="basic"]` / `[data-price="professional"]` (içerik varsayılanı "Bilgi alın"), `[data-live]`, `[data-live-frame]`, `[data-live-stage]`, `[data-live-address]`, `[data-live-open]`, `[data-sector="<anahtar>"]`, `[data-device="desktop|mobile"]`, sabit görsel yedeği `[data-live-fallback]`, `[data-icon="<ad>"]`, kaydırınca belirme sınıfı `.reveal`.

- [ ] **Step 1:** Spec'teki "Sayfa yapısı" sırasıyla yaz: üst menü (Özellikler · Web sitesi · Fiyat · SSS · Giriş yap · Ücretsiz başlayın), 1 Açılış, 2 Özellikler (6 kart + çip satırı; "Yeni" etiketleri: değerlendirme isteme, tekrarlayan randevu, seans paketi, takvim eşitleme), 3 Nasıl çalışır (3 adım; 2. adım "Formu sitenize ekleyin" + siteniz yoksa `#fiyat` bağlantısı; video, düğmesi "Videoyu izleyin · 6 dk"), 4 Web sitesi (sektör düğmeleri bugünkü 17 anahtarla, masaüstü/telefon, 4 madde), 5 Fiyat (Ücretsiz ₺0 / Temel / Profesyonel; Ücretsiz en belirgin), 6 SSS (5 soru, `<details>`; "Web sitem yoksa…" yanıtı: formu sitenize ekleyebilirsiniz ya da hazır web sitesini (Temel) alabilirsiniz; telefonla gelen randevuları panelden eklersiniz), kapanış, alt bilgi (Geliştiriciler → `/gelistirici.html`, yasal bağlantılar bugünküler). `<head>` bugünküyle aynı.
- [ ] **Step 2:** Doğrula: `grep -c 'style=' index.html` → 0; `grep -c '<script>' index.html` → 0; `grep -ci 'instagram' index.html` yalnızca site özelliği bağlamında (bağlantı paylaşma iddiası yok).

### Task 3: Yeni site.css

**Files:**
- Modify (yeniden yaz): `src/OpenSlot.Api/wwwroot/site/site.css`

**Interfaces:**
- Consumes: Task 2'deki sınıf ve kancalar.

- [ ] **Step 1:** Global Constraints'teki renk ve yazı tipiyle yaz: krem/beyaz dönüşümlü bölümler, iri başlıklar (h1 `clamp(2.4rem, 5vw, 4.2rem)`, ağırlık 800, `letter-spacing: -.035em`), kartlar beyaz + `1px solid #ece9e3` + yarıçap 18px, gölgesiz; birincil düğme mor, ikincil çizgili; görünür `:focus-visible` (mor halka); `.reveal` belirme ve `@media (prefers-reduced-motion: reduce)` kapatma; 720 px altında tek sütun; Ücretsiz fiyat kartı mor çerçeve.
- [ ] **Step 2:** Tarayıcıda 390/768/1366/1920'de ekran görüntüsü al; taşma yok, bölümler spec'teki sırayla.

### Task 4: site.js sadeleştirme ve tanıtım sayfası testleri

**Files:**
- Modify: `src/OpenSlot.Api/wwwroot/site/site.js`
- Create: `tests/OpenSlot.UiTests/tests/landing.spec.js`

**Interfaces:**
- Consumes: Task 2 kancaları.

- [ ] **Step 1: Failing tests** (`landing.spec.js`, her iki projede: masaüstü ve mobil):
  - `menü dört bölüme gider`: `#top-nav` içindeki çapa bağlantıları tam olarak `#ozellikler`, `#web-sitesi`, `#fiyat`, `#sss`; her hedef sayfada var.
  - `kayıt düğmeleri kayda gider`: "Ücretsiz başlayın" metinli tüm bağlantıların `href`'i `/panel/#/kayit`; Temel ve Profesyonel düğmeleri `?paket=temel` / `?paket=profesyonel`.
  - `fiyat yoksa Bilgi alın`: `page.route('**/api/pricing', r => r.fulfill({ json: { currency: 'TRY', basicMonthly: null, professionalMonthly: null, previewUrl: null } }))` → `[data-price="basic"]` metni "Bilgi alın"; `[data-live-fallback]` görünür, `[data-live-frame]` gizli.
  - `fiyat varsa rakam`: aynı rota `basicMonthly: 149, professionalMonthly: 499` → `[data-price="basic"]` "₺149" içerir.
  - `taşma ve konsol hatası yok`: sayfa yüklenip sona kadar kaydırılınca `document.documentElement.scrollWidth <= innerWidth`; `page.on('console')` ile hata düzeyinde ileti yok (CSP ihlali dahil).
  - `ücretsiz kartında SMS sözü yok`: `#fiyat` içindeki Ücretsiz kartı "SMS" ve "WhatsApp" içermez.
- [ ] **Step 2:** `cd tests/OpenSlot.UiTests && npx playwright test landing` → yeni sayfa derlenmeden önce FAIL.
- [ ] **Step 3:** site.js: yoğunluk haritası (`[data-heat]`), sektör çip satırı (`[data-sectors]`) ve video bölüm kartı kodlarını kaldır; menü, ikonlar, açılış takvimi (sektörler arasında 6 sn'de bir dönüş, dokununca ya da hareket azaltmada durur), video oynat düğmesi, fiyat + `livePreview` (yoksa `[data-live-fallback]` görünür kalır), `.reveal` gözlemcisi kalır.
- [ ] **Step 4:** `docker compose build api && docker compose up -d api`; ardından `npx playwright test` (tümü) → PASS; `dotnet test tests/OpenSlot.IntegrationTests` → PASS.

### Task 5: Son doğrulama ve kullanıcıya sunum

- [ ] **Step 1:** Sayfa uzunluğu ölç: masaüstü (1366×900) ≤ ~7 ekran, telefon (390×844) ≤ ~11 ekran.
- [ ] **Step 2:** Erişilebilirlik taraması (işletme sitelerinde kullanılan `erisim2.mjs` mantığı: kontrast, başlık sırası, etiketsiz alan, odak) → sorun yok.
- [ ] **Step 3:** Hız: aktarılan toplam ve istek sayısı bugünkü sayfayla karşılaştır; harici istek yok.
- [ ] **Step 4:** Önce/sonra ekran görüntüleri (masaüstü ve telefon, `.onizleme-yeni/`) kullanıcıya gönder; commit için kullanıcının onayını bekle.
