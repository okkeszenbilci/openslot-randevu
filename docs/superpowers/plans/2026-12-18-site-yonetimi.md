# Site yönetimi paneli yenileme: uygulama planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `/yonetim` panelini sol menülü, bölümleri ayrı sayfalarda olan kurumsal bir yönetim paneline dönüştürmek.

**Architecture:** `Admin.php` GET adresini saf bir `Admin::route()` ile sayfaya çevirir, `Admin::overview()` Genel
bakış satırlarını kayıtlı veriden üretir. Her sayfa kendi şablonudur ve ortak `admin/frame.php` çerçevesine
(tam HTML belgesi, `site.css` yüklemez) yerleşir. Stil `yonetim.css`, kolaylıklar `yonetim.js` (bağımlılıksız,
JS kapalıyken her şey düz formla çalışır).

**Tech Stack:** PHP 8.3 (bağımlılıksız), düz CSS, düz JS.

**Spec:** `docs/superpowers/specs/2026-12-18-site-yonetimi-design.md`

## Global Constraints

- POST adresleri ve ContentStore/Media davranışı değişmez; CSRF her formda kalır.
- Renkler OpenSlot panelinden: `--primary #6d28d9`, `--primary-dark #5b21b6`, `--primary-soft #f3eefe`, zemin `#f6f6f9`, kenar `#e8e7ef`, metin `#18171f`, ikincil `#676677`, tehlike `#c0262d`, başarı `#15803d`; sistem yazı tipi.
- Satır içi `<script>` ve `onsubmit` yok; silme onayı `data-confirm`.
- Metinler Türkçe; ürünün yapmadığı şey anlatılmaz (istatistik vb. yok).
- Testler: `docker run --rm -v "$PWD/sites:/app:ro" -w /app php:8.3-cli-alpine sh -c 'for f in public/*.php src/*.php templates/*.php templates/admin/*.php tests/*.php; do php -l "$f" >/dev/null || exit 1; done && php tests/run.php'`

## Review Focus

1. Giriş yapmamış biri `/yonetim/galeri` açar → giriş ekranına (`/yonetim`) yönlenir, içerik sızmaz.
2. Var olmayan ya da başka işletmenin yazı numarası (`/yonetim/yazilar/999`) → Yazılar listesine yönlenir.
3. Yazı kaydı hatalı → düzenleme sayfasına eski değerlerle ve hatalarla döner (yeni yazıda `yeni`, var olanda numarası).
4. Galeri dolu (24) → yükleme alanı yerine "Galeri dolu" notu; menü sayacı 24/24.
5. Kullanıcı metinlerinde HTML (`<b>`) → her şablonda kaçırılır.

---

### Task 1: Yönlendirme ve Genel bakış verisi

**Files:**
- Modify: `sites/src/Admin.php`
- Test: `sites/tests/run.php` (Admin.php'yi require listesine ekle; `OpenSlotClient` tipine bağımlılık yalnızca constructor'da, statik metotlar onsuz çalışır — gerekirse `OpenSlotClient.php` de require edilir)

**Interfaces:**
- Produces: `Admin::route(string $path, array $query): array` → `['view' => 'genel'|'metinler'|'galeri'|'yazilar'|'yazi', 'article' => null|'yeni'|int]` ya da `['redirect' => string]`.
- Produces: `Admin::overview(array $content, int $galleryCount, list<array> $articles): list<array{key:string,label:string,ok:bool,text:string,href:string}>`

- [ ] **Step 1: Testleri yaz** (`run.php`, mevcut `$panel` testlerinin yerine bir "Site yönetimi" bloğu)

```php
check(Admin::route('/yonetim', []) === ['view' => 'genel', 'article' => null], 'yönetim: kök genel bakış');
check(Admin::route('/yonetim/metinler', [])['view'] === 'metinler' && Admin::route('/yonetim/galeri', [])['view'] === 'galeri'
    && Admin::route('/yonetim/yazilar', [])['view'] === 'yazilar', 'yönetim: bölüm sayfaları');
check(Admin::route('/yonetim/yazilar/yeni', []) === ['view' => 'yazi', 'article' => 'yeni'] && Admin::route('/yonetim/yazilar/12', []) === ['view' => 'yazi', 'article' => 12], 'yönetim: yazı düzenleme');
check(Admin::route('/yonetim', ['yazi' => '7']) === ['redirect' => '/yonetim/yazilar/7'] && Admin::route('/yonetim', ['yazi' => 'yeni']) === ['redirect' => '/yonetim/yazilar/yeni'], 'yönetim: eski yazı bağlantısı yönlenir');
check(Admin::route('/yonetim/bilinmez', []) === ['redirect' => '/yonetim'] && Admin::route('/yonetim/yazilar/abc', []) === ['redirect' => '/yonetim/yazilar'], 'yönetim: bilinmeyen adres');
$ov = Admin::overview(['tagline' => '', 'about' => 'x', 'seo_description' => '', 'instagram' => 'a', 'whatsapp' => '', 'updated_at' => ''], 0,
    [['published' => true], ['published' => false]]);
$ok = array_column($ov, 'ok', 'key');
check($ok === ['tagline' => false, 'about' => true, 'seo_description' => false, 'instagram' => true, 'whatsapp' => false, 'gallery' => false, 'articles' => true], 'genel bakış durumları');
check(str_contains(array_column($ov, 'text', 'key')['articles'], '1 yayında') && str_contains(array_column($ov, 'text', 'key')['articles'], '1 taslak')
    && array_column($ov, 'href', 'key')['gallery'] === '/yonetim/galeri', 'genel bakış metin ve bağlantı');
```

- [ ] **Step 2:** Testi çalıştır (Global Constraints komutu) → `Admin` sınıfı/metotları yok diye KALDI ya da hata.
- [ ] **Step 3:** `route()` ve `overview()` yaz. Boş durum metinleri spec'teki gibi (Slogan boş: "Sektöre uygun hazır bir cümle kullanılıyor"; Hakkımızda boş: "Tanıtım yazısı yok; bölümde yalnızca fotoğraflar ve sayılar görünüyor"; SEO boş: "Slogan ya da otomatik bir cümle kullanılıyor"; Instagram/WhatsApp boş: "Sitede görünmüyor"; Galeri 0: "Hazır fotoğraflar kullanılıyor", dolu: "n görsel"; Yazılar: "n yayında · m taslak", hiç yoksa "Henüz yazı yok" ve ok=false). Dolu metin alanlarında text = değerin kısaltılmışı (`mb_strimwidth` 60). href: metin alanları `/yonetim/metinler#<alan>`.
- [ ] **Step 4:** `handle()`'ı bağla: GET'te giriş yoksa her alt adres `/yonetim`'e yönlenir (kökte giriş ekranı); `route()` redirect dönerse 303. `article` int ise `findArticle` null → `/yonetim/yazilar`. POST sonrası yönlendirmeler: içerik → `/yonetim/metinler`, galeri → `/yonetim/galeri`, yazı başarı/silme → `/yonetim/yazilar`, yazı hata → `/yonetim/yazilar/{id|yeni}`. `redirect(string $to = '/yonetim')` tam yol alır.
- [ ] **Step 5:** Testler GEÇTİ.

### Task 2: Çerçeve ve sayfa şablonları

**Files:**
- Create: `sites/templates/admin/frame.php`, `genel.php`, `metinler.php`, `galeri.php`, `yazilar.php`, `yazi.php`
- Modify: `sites/templates/admin/login.php`, `sites/src/Admin.php` (sayfa çizimi), `sites/src/Icons.php` (eksik simgeler: `home`, `text`, `image`, `file`, `upload`, `trash`, `external`, `logout`, `menu`, `edit`, `bold`)
- Delete: `sites/templates/admin/panel.php`
- Test: `sites/tests/run.php`

**Interfaces:**
- Consumes: Task 1 `route()`, `overview()`.
- Produces: `frame.php` değişkenleri: `title`, `site`, `user` (null = giriş ekranı, menüsüz), `csrf`, `flash`, `active` (view adı), `counts` (`['gallery' => int, 'max' => int, 'articles' => int]`), `sector`, `panelUrl`, `body`. Admin tüm sayfaları `View::send(200, 'admin/frame', ...)` ile gönderir; sayfa gövdesi `View::render('admin/<view>', ...)`.
- Produces: işaretler JS için: `form[data-dirty]`, `[data-count-for]` (sayaç), `.dropzone`, `[data-md]` (araç çubuğu düğmesi, değer `h2|ul|ol|bold`), `[data-confirm]`, `.flash [data-close]`, `#seo-preview`.

- [ ] **Step 1: Testleri yaz**

```php
$frame = static fn(string $view, array $vars) => View::render('admin/' . $view, $vars + ['site' => ['slug' => 'a', 'name' => 'A <Kuaför>'], 'csrf' => 'c', 'sector' => $ks]);
$f = View::render('admin/frame', ['title' => 'T', 'site' => ['slug' => 'a', 'name' => 'A'], 'user' => ['name' => 'U'], 'csrf' => 'c', 'flash' => ['type' => 'success', 'message' => 'Kaydedildi'],
    'active' => 'galeri', 'counts' => ['gallery' => 24, 'max' => 24, 'articles' => 2], 'sector' => $ks, 'panelUrl' => '/panel/', 'body' => '<p>gövde</p>']);
check(str_contains($f, 'href="/yonetim/galeri" aria-current="page"') && str_contains($f, '24/24') && str_contains($f, 'yonetim.css') && !str_contains($f, '/assets/site.css')
    && str_contains($f, 'Kaydedildi') && !str_contains($f, 'onsubmit'), 'yönetim çerçevesi: menü, sayaç, kendi stili');
$m = $frame('metinler', ['content' => ['tagline' => '<b>', 'about' => '', 'seo_description' => '', 'instagram' => '', 'whatsapp' => '905551234567', 'updated_at' => ''], 'errors' => ['instagram' => 'Yalnızca kullanıcı adını yazın.']]);
check(str_contains($m, '&lt;b&gt;') && str_contains($m, 'data-dirty') && str_contains($m, 'Yalnızca kullanıcı adını') && str_contains($m, '0555 123 45 67') && !str_contains($m, 'ustaberber'), 'metinler sayfası');
check(str_contains($frame('galeri', ['gallery' => array_fill(0, 24, ['id' => 1, 'file' => str_repeat('d', 24) . '.jpg', 'caption' => '']), 'max' => 24]), 'Galeri dolu')
    && str_contains($frame('galeri', ['gallery' => [], 'max' => 24]), 'dropzone'), 'galeri: dolu ve boş');
$yl = $frame('yazilar', ['articles' => [['id' => 3, 'title' => '<i>', 'summary' => '', 'url' => 'x', 'published' => false, 'published_at' => null, 'updated_at' => '2026-12-01T10:00:00+00:00']]]);
check(str_contains($yl, '&lt;i&gt;') && str_contains($yl, 'Taslak') && str_contains($yl, '/yonetim/yazilar/3') && str_contains($yl, 'data-confirm'), 'yazı listesi');
$ye = $frame('yazi', ['editing' => ['id' => null, 'title' => '<b>', 'summary' => '', 'body' => '', 'image' => null, 'published' => true], 'articleErrors' => ['title' => 'Başlık gerekli.'],
    'gallery' => [['id' => 1, 'file' => str_repeat('d', 24) . '.jpg', 'caption' => '']]]);
check(str_contains($ye, 'action="/yonetim/yazi"') && str_contains($ye, '&lt;b&gt;') && str_contains($ye, 'Başlık gerekli.') && str_contains($ye, 'name="image"') && str_contains($ye, 'data-md="h2"'), 'yazı düzenleme');
```

Genel bakış ve giriş için de birer render testi: `genel` (`rows` = `overview()` çıktısı, `url` site adresi) satır metinlerini ve bağlantıları içerir; `login` e-posta değerini kaçırır, `action="/yonetim/giris"` ve csrf içerir.

- [ ] **Step 2:** Testleri çalıştır → KALDI.
- [ ] **Step 3:** Şablonları spec'e göre yaz (sol menü, sayfa başlığı + tek ana eylem, açıklamalı bölüm kartları, telefonda `<details class="nav-mobile">`). Metinler: Ana sayfa / Arama motorları (Google görünümü `#seo-preview`, sunucu tarafında kayıtlı değerle dolu) / İletişim kartları; her alan `maxlength` + `data-count-for`; formun sonunda normal "Kaydet" düğmesi ve `.savebar` (JS gösterir). Instagram örneği "kullanici.adi"; WhatsApp `905551234567` → `0555 123 45 67` biçiminde gösterilir (yalnızca `90` ile başlayan 12 haneli; diğerleri olduğu gibi). Yazı sayfası iki sütun (ana form + yan kart: yayın anahtarı, görsel seçimi, Kaydet, "← Yazılar"). Giriş: markalı kart, şifre göster/gizle düğmesi (`data-reveal`).
- [ ] **Step 4:** `Admin::handle()` sayfaları `admin/frame` ile çizer; `panel.php` silinir; eski `layout` ile `theme => yonetim` kullanımı kalkar.
- [ ] **Step 5:** Testler GEÇTİ.

### Task 3: Stil ve davranış

**Files:**
- Create: `sites/public/assets/yonetim.css`, `sites/public/assets/yonetim.js`
- Delete: `sites/public/assets/tema-yonetim.css`
- Test: tarayıcıda yerel doğrulama

- [ ] **Step 1:** `yonetim.css`: Global Constraints renkleri; masaüstünde 248 px sabit sol menü + içerik (en fazla 1080 px); açıklamalı bölüm (`grid-template-columns: 260px 1fr`, <900 px tek sütun); kartlar 14 px köşe, ince gölge; durum rozetleri; tablo; galeri ızgarası; yapışkan `.savebar`; <900 px'de menü üst çubuğa döner. `prefers-reduced-motion` saygısı, görünür `:focus-visible`.
- [ ] **Step 2:** `yonetim.js` (defer, IIFE): sayaçlar (yüzde 90'da uyarı sınıfı), `form[data-dirty]` değişince `.savebar` görünür + `beforeunload`, gönderimde kalkar, "Vazgeç" formu sıfırlar; `#seo-preview` canlı; dropzone (sürükle-bırak → `input.files`, dosya adı + önizleme); `[data-md]` seçili satırlara işaret ekler (bold seçimi `**` ile sarar); `[data-confirm]` gönderimde `confirm()`; flash kapatma; `[data-reveal]` şifre göster/gizle.
- [ ] **Step 3:** Yerel doğrulama (`http://sehir-poliklinigi.openslot.localhost:8088/yonetim`, demo sahip hesabı): her sayfa masaüstü 1280 ve telefon 375 genişlikte ekran görüntüsü; metin kaydet, hatalı Instagram, görsel yükle/sil, yazı oluştur/hata/düzenle/sil, giriş yapmadan alt sayfa, konsolda hata yok.
- [ ] **Step 4:** Test komutu → tümü GEÇTİ.
