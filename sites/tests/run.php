<?php
declare(strict_types=1);

/*
 * İşletme siteleri için küçük test koşucusu (bağımlılık yok):  php tests/run.php
 * Kapsam: içerik doğrulama/sadeleştirme, galeri sınırı ve işletme ayrımı, görsel meta veri temizliği, görsel doğrulama.
 */

foreach (['ContentStore', 'Media', 'Icons', 'Request', 'Sectors', 'Samples', 'View', 'Pages', 'Admin'] as $c) {
    require dirname(__DIR__) . "/src/{$c}.php";
}

use OpenSlot\Sites\Admin;
use OpenSlot\Sites\ContentStore;
use OpenSlot\Sites\Media;
use OpenSlot\Sites\Pages;
use OpenSlot\Sites\Request;
use OpenSlot\Sites\Samples;
use OpenSlot\Sites\Sectors;
use OpenSlot\Sites\View;

$failed = 0;
$count = 0;
function check(bool $ok, string $name): void
{
    global $failed, $count;
    $count++;
    if (!$ok) {
        $failed++;
    }
    echo ($ok ? 'GEÇTİ ' : 'KALDI ') . $name . "\n";
}

$tmp = sys_get_temp_dir() . '/osite-test-' . bin2hex(random_bytes(4));
mkdir($tmp);

// İçerik deposu
$store = ContentStore::open($tmp . '/sites.sqlite');
check($store->content('a')['tagline'] === '', 'kaydı olmayan site boş içerik döner');
$errors = $store->saveContent('a', ['tagline' => 'Merhaba', 'instagram' => 'https://www.instagram.com/usta.berber/', 'whatsapp' => '0555 123 45 67'], 'x@y.test');
$c = $store->content('a');
check($errors === [] && $c['instagram'] === 'usta.berber', 'Instagram adresi kullanıcı adına indirgenir');
check($c['whatsapp'] === '905551234567', 'Türkiye cep numarası uluslararası biçime çevrilir');
$store->saveContent('a', ['instagram' => '@usta'], 'x@y.test');
check($store->content('a')['instagram'] === 'usta', 'baştaki @ atılır');
check(isset($store->saveContent('a', ['instagram' => 'boşluklu ad'], 'x')['instagram']), 'geçersiz Instagram adı reddedilir');
check(isset($store->saveContent('a', ['whatsapp' => '12'], 'x')['whatsapp']), 'geçersiz telefon reddedilir');
check(isset($store->saveContent('a', ['tagline' => str_repeat('ş', 121)], 'x')['tagline']), 'uzunluk sınırı karakterle ölçülür');
check($store->saveContent('a', ['tagline' => str_repeat('ş', 120)], 'x') === [], 'sınırdaki Türkçe metin kabul edilir');
check($store->content('b')['tagline'] === '', 'işletmelerin içerikleri birbirinden ayrı');

$id = $store->addImage('a', str_repeat('a', 24) . '.jpg', 'image/jpeg', 'Kapı');
check($store->findImage('a', str_repeat('a', 24) . '.jpg') === 'image/jpeg', 'görsel kendi işletmesinde bulunur');
check($store->findImage('b', str_repeat('a', 24) . '.jpg') === null, 'görsel başka işletmenin adresinden sunulmaz');
check($store->removeImage('b', $id) === null && $store->galleryCount('a') === 1, 'başka işletme görseli silemez');
check($store->removeImage('a', $id) === str_repeat('a', 24) . '.jpg' && $store->galleryCount('a') === 0, 'sahibi görseli siler');

// Yazılar
$r = $store->saveArticle('a', ['title' => '', 'body' => ''], 'x');
check(isset($r['errors']['title'], $r['errors']['body']), 'başlıksız ve metinsiz yazı kaydedilmez');
check(isset($store->saveArticle('a', ['title' => 'T', 'body' => 'b', 'image' => 'yok.jpg'], 'x')['errors']['image']), 'görsel yalnızca kendi galerisinden');
$taslak = $store->saveArticle('a', ['title' => 'Diş Taşı Temizliği', 'body' => 'Metin'], 'x')['id'];
check($store->articles('a') === [] && count($store->articles('a', true)) === 1, 'taslak sitede görünmez, yönetimde görünür');
$store->saveArticle('a', ['title' => 'Diş taşı neden temizlenir?', 'body' => 'Metin', 'published' => '1'], 'x', $taslak);
$y = $store->findArticle('a', $taslak);
check($y['published'] && $y['url'] === 'dis-tasi-neden-temizlenir' && $y['published_at'] !== null, 'yayımlanınca tarih alır; taslakta adres başlığı izler');
$store->saveArticle('a', ['title' => 'Yeni başlık', 'body' => 'Metin', 'published' => '1'], 'x', $taslak);
check($store->findArticle('a', $taslak)['url'] === 'dis-tasi-neden-temizlenir', 'yayımlandıktan sonra başlık değişse de adres değişmez');
$ikinci = $store->saveArticle('a', ['title' => 'Dis tasi neden temizlenir', 'body' => 'x', 'published' => '1'], 'x')['id'];
check($store->findArticle('a', $ikinci)['url'] === 'dis-tasi-neden-temizlenir-2', 'aynı adres ikinci yazıda numaralanır');
check($store->articleByUrl('b', 'dis-tasi-neden-temizlenir') === null && $store->articleByUrl('a', 'dis-tasi-neden-temizlenir')['id'] === $taslak, 'yazı yalnızca kendi sitesinde');
check(isset($store->saveArticle('b', ['title' => 'T', 'body' => 'b'], 'x', $taslak)['errors']['title']), 'başka işletmenin yazısı düzenlenemez');
check(!$store->removeArticle('b', $taslak) && $store->removeArticle('a', $ikinci) && $store->findArticle('a', $ikinci) === null, 'yazıyı yalnızca sahibi siler');

$html = View::richText("Giriş <script>alert(1)</script> **önemli**\nikinci satır\n\n## Başlık\n\n- bir\n- iki\n\n1. ilk\n2. son\n\n<img src=x onerror=alert(1)>");
check(!str_contains($html, '<script') && !str_contains($html, '<img') && str_contains($html, '&lt;script&gt;'), 'yazıda HTML çalışmaz, kaçırılır');
check(str_contains($html, '<strong>önemli</strong>') && str_contains($html, 'önemli</strong><br>ikinci satır') && str_contains($html, '<h2>Başlık</h2>')
    && str_contains($html, '<ul><li>bir</li><li>iki</li></ul>') && str_contains($html, '<ol><li>ilk</li><li>son</li></ol>'), 'sade biçim: kalın, ara başlık, madde');
check(View::readMinutes(str_repeat('kelime ', 450)) === 3 && View::readMinutes('') === 1, 'okuma süresi');

// Meta veri temizliği
$jpeg = "\xFF\xD8" . "\xFF\xE1\x00\x11Exif\x00\x00GPS-GIZLI" . "\xFF\xDB\x00\x04\x01\x02" . "\xFF\xDA\x00\x02VERI\xFF\xD9";
$clean = Media::stripJpeg($jpeg);
check($clean !== null && !str_contains($clean, 'GPS-GIZLI') && str_contains($clean, "\xFF\xDB\x00\x04\x01\x02") && str_ends_with($clean, "VERI\xFF\xD9"), 'JPEG: EXIF silinir, görüntü verisi korunur');
check(Media::stripJpeg("\xFF\xD8\xFF\xE1\x7F\xFF") === null, 'JPEG: bozuk bölüm boyu reddedilir');

$chunk = fn(string $t, string $d) => pack('N', strlen($d)) . $t . $d . pack('N', crc32($t . $d));
$png = "\x89PNG\r\n\x1A\n" . $chunk('IHDR', str_repeat("\0", 13)) . $chunk('tEXt', "Yer\0GPS-GIZLI") . $chunk('eXIf', 'GPS-GIZLI') . $chunk('IDAT', 'xx') . $chunk('IEND', '');
$clean = Media::stripPng($png);
check($clean !== null && !str_contains($clean, 'GPS-GIZLI') && str_contains($clean, 'IDAT') && str_ends_with($clean, $chunk('IEND', '')), 'PNG: metin ve EXIF parçaları silinir');

$wchunk = fn(string $t, string $d) => $t . pack('V', strlen($d)) . $d . (strlen($d) % 2 ? "\0" : '');
$body = $wchunk('VP8X', "\x0C" . str_repeat("\0", 9)) . $wchunk('VP8 ', 'abc') . $wchunk('EXIF', 'GPS-GIZLI') . $wchunk('XMP ', 'GPS-GIZLI');
$webp = 'RIFF' . pack('V', 4 + strlen($body)) . 'WEBP' . $body;
$clean = Media::stripWebp($webp);
check($clean !== null && !str_contains($clean, 'GPS-GIZLI') && ord($clean[20]) === 0, 'WebP: EXIF/XMP silinir, bayraklar temizlenir');
check($clean !== null && unpack('V', substr($clean, 4, 4))[1] === strlen($clean) - 8, 'WebP: RIFF boyu düzeltilir');

// Görsel doğrulama ve saklama
$media = new Media($tmp . '/uploads');
$fake = $tmp . '/sahte.jpg';
file_put_contents($fake, '<?php echo 1;');
try {
    $media->store('a', $fake, filesize($fake));
    check(false, 'görsel olmayan dosya reddedilir');
} catch (InvalidArgumentException) {
    check(true, 'görsel olmayan dosya reddedilir');
}
$gif = $tmp . '/a.gif';
file_put_contents($gif, base64_decode('R0lGODlhAQABAAAAACw='));
try {
    $media->store('a', $gif, filesize($gif));
    check(false, 'GIF kabul edilmez');
} catch (InvalidArgumentException) {
    check(true, 'GIF kabul edilmez');
}
try {
    $media->store('a', $fake, Media::MAX_BYTES + 1);
    check(false, '5 MB üstü reddedilir');
} catch (InvalidArgumentException $e) {
    check(str_contains($e->getMessage(), '5 MB'), '5 MB üstü reddedilir');
}
$png1 = $tmp . '/bir.png';
$raw = "\x00\xFF\x00\x00";
file_put_contents($png1, "\x89PNG\r\n\x1A\n" . $chunk('IHDR', pack('NN', 1, 1) . "\x08\x02\x00\x00\x00") . $chunk('tEXt', "Yer\0GPS-GIZLI") . $chunk('IDAT', gzcompress($raw)) . $chunk('IEND', ''));
$saved = $media->store('a', $png1, filesize($png1));
$path = $media->path('a', $saved['file']);
check(in_array($saved['content_type'], ['image/png', 'image/webp'], true) && $path !== null && !str_contains((string) file_get_contents($path), 'GPS-GIZLI'), 'gerçek PNG temizlenip rastgele adla saklanır');
check($media->path('b', $saved['file']) === null, 'dosya yalnızca kendi işletmesinin klasöründe aranır');
check($media->path('a', '../../etc/passwd') === null && $media->path('a', 'x.php') === null, 'dosya adı dizin dışına çıkamaz');

// Görünüm yardımcıları
check(View::price(400.0, 'TRY') === '₺400' && View::price(1250.5, 'TRY') === '₺1.250,50', 'fiyat Türkçe biçimde yazılır');
check(View::duration(45) === '45 dk' && View::duration(90) === '1 sa 30 dk' && View::duration(120) === '2 sa', 'süre okunur biçimde yazılır');
check(View::initials('çağrı öztürk') === 'ÇÖ', 'baş harfler Türkçe büyük harfe çevrilir');
check(count(View::week([['day' => 2, 'open' => '10:00', 'close' => '20:00']])) === 7, 'haftanın yedi günü listelenir');
$ld = View::jsonLd(['business' => ['name' => '</script><b>', 'contactPhone' => null, 'address' => null], 'hours' => []],
    ['seo_description' => '', 'tagline' => '', 'instagram' => ''], Sectors::for('berber'), 'https://a.test/', null);
check(!str_contains(substr($ld, 35, -9), '</script>') && str_contains($ld, '"HairSalon"'), 'yapılandırılmış veride betik kaçışı güvenli');
check(Sectors::for('bilinmeyen')['schema'] === 'LocalBusiness', 'tanımsız sektör genel ayarları alır');
$notStage = array_filter(Sectors::keys(), static fn(string $k) => Sectors::for($k)['hero'] !== 'stage');
check($notStage === [] && Sectors::for('bilinmeyen')['hero'] === 'stage', 'tüm sektörlerde sahne açılışı' . ($notStage ? ': ' . implode(', ', $notStage) : ''));
$css = (string) file_get_contents(dirname(__DIR__) . '/public/assets/sektorler.css');
$missing = array_filter(Sectors::keys(), static fn(string $k) => !str_contains($css, '.d-' . $k . ' {'));
check($missing === [], 'her sektörün kendi stili var' . ($missing ? ': ' . implode(', ', $missing) : ''));
$noPhoto = array_filter(Sectors::keys(), static fn(string $k) => in_array(null, Sectors::photos($k, ''), true));
check($noPhoto === [], 'her sektörün kapak ve iç fotoğrafı var' . ($noPhoto ? ': ' . implode(', ', $noPhoto) : ''));
check(Sectors::photos('bilinmeyen', '') === ['cover' => null, 'inside' => null, 'extra' => []], 'tanımsız sektörde hazır fotoğraf yok');
$fewExtra = array_filter(Sectors::keys(), static fn(string $k) => count(Sectors::photos($k, '')['extra']) !== 4);
check($fewExtra === [], 'her sektörün 4 ek fotoğrafı var' . ($fewExtra ? ': ' . implode(', ', $fewExtra) : ''));
$noSample = array_filter(Sectors::keys(), static fn(string $k) => !Samples::has($k));
check($noSample === [] && !Samples::has('../x'), 'her sektörün önizleme örneği var, başka ad kabul edilmez');
$fonts = (string) file_get_contents(dirname(__DIR__) . '/public/assets/fonts/fonts.css');
preg_match_all('{url\(\./([^)]+)\)}', $fonts, $fm);
$lost = array_filter($fm[1], static fn(string $f) => !is_file(dirname(__DIR__) . '/public/assets/fonts/' . $f));
check($fm[1] !== [] && $lost === [] && !str_contains($fonts, 'googleapis'), 'yazı tipleri sunucudan gelir, dosyaları eksiksiz');
$used = [];
preg_match_all('{--(?:head|body): "([^"]+)"}', $css . file_get_contents(dirname(__DIR__) . '/public/assets/site.css'), $um);
$notEmbedded = array_filter(array_unique($um[1]), static fn(string $f) => !str_contains($fonts, "font-family: '{$f}'"));
check($notEmbedded === [], 'stilde adı geçen her yazı tipi gömülü' . ($notEmbedded ? ': ' . implode(', ', $notEmbedded) : ''));
$html = View::render('home', ['profile' => Samples::profile('berber'), 'content' => Samples::content('berber'), 'gallery' => [],
    'sector' => Sectors::for('berber'), 'photos' => Sectors::photos('berber', ''), 'preview' => true]);
check(str_contains($html, 'Usta Berber') && str_contains($html, 'demo-widget') && !str_contains($html, 'widget/openslot.js'), 'önizlemede gerçek randevu formu yüklenmez');
check(str_contains($html, '/assets/stok/berber/kapak.webp?v='), 'galeri yoksa sektörün kapak fotoğrafı kullanılır');
$sample = Samples::profile('klinik');
$sample['business']['slug'] = 'gercek-klinik';
$html = View::render('home', ['profile' => $sample, 'content' => Samples::content('klinik'), 'gallery' => [['file' => str_repeat('a', 24) . '.jpg', 'caption' => '']],
    'sector' => Sectors::for('klinik'), 'photos' => Sectors::photos('klinik', '')]);
check(str_contains($html, '<openslot-booking tenant="gercek-klinik" lang="tr"') && !str_contains($html, 'Önizleme'), 'gerçek sitede randevu formu işletmeye bağlanır');
check(str_contains($html, 'data-src="' . View::publicUrl('/widget/openslot.js') . '"') && !str_contains($html, '<script src="' . View::publicUrl('/widget/openslot.js')),
    'randevu formunun kodu sayfayla birlikte inmez (sayfa.js sonradan indirir)');
check(str_contains($html, '/medya/' . str_repeat('a', 24) . '.jpg') && !str_contains($html, '4,6'), 'işletmenin kendi fotoğrafı öne geçer; sağlıkta puan yok');
$hrs = [['day' => 2, 'open' => '10:00', 'close' => '20:00'], ['day' => 3, 'open' => '10:00', 'close' => '20:00']];
$tue = new DateTimeImmutable('2026-12-15 12:00:00+03:00');
check(View::status($hrs, 'Europe/Istanbul', $tue)['open'] === true && View::status($hrs, 'Europe/Istanbul', $tue)['detail'] === 'Kapanış 20:00', 'açıkken kapanış saati yazılır');
check(View::status($hrs, 'Europe/Istanbul', new DateTimeImmutable('2026-12-15 21:00:00+03:00'))['detail'] === 'Yarın 10:00 açılış', 'kapalıyken bir sonraki açılış yazılır');
check(View::status([], 'Europe/Istanbul', $tue) === null, 'saat girilmemişse durum gösterilmez');
check(View::when(new DateTimeImmutable('2026-12-16 10:00:00+03:00'), $tue) === 'Yarın 10:00'
    && View::when(new DateTimeImmutable('2026-12-18 09:30:00+03:00'), $tue) === 'Cuma 18 Aralık, 09:30', 'boş saat okunur biçimde yazılır');
$ss = View::sampleSlot($hrs, 'Europe/Istanbul', new DateTimeImmutable('2026-12-15 19:30:00+03:00'));
check($ss !== null && $ss->format('Y-m-d H:i') === '2026-12-16 10:00', 'örnek boş saat çalışma saatleri içinde kalır');
check(View::slotService([['name' => 'Uzun', 'durationMinutes' => 60], ['name' => 'Kısa', 'durationMinutes' => 20]])['name'] === 'Kısa', 'boş saat en kısa hizmet için gösterilir');
$sp = Samples::profile('berber');
$html = View::render('home', ['profile' => $sp, 'content' => Samples::content('berber'), 'gallery' => [], 'sector' => Sectors::for('berber'),
    'photos' => [], 'preview' => true, 'nextSlot' => new DateTimeImmutable('2026-12-16 10:00:00+03:00'), 'slotService' => $sp['services'][1], 'now' => $tue]);
check(str_contains($html, 'En yakın boş saat · Sakal tıraşı') && str_contains($html, 'Yarın 10:00'), 'en yakın boş saat açılışta gösterilir');
check(str_contains($html, 'Randevumu unutursam?') && !str_contains($html, 'member-avatar'), 'hatırlatma açıksa sık sorulanlarda yer alır; ekip boş kutu olmadan çizilir');
$sp['business']['reminders'] = false;
$html = View::render('home', ['profile' => $sp, 'content' => Samples::content('berber'), 'gallery' => [], 'sector' => Sectors::for('berber'), 'photos' => [], 'preview' => true]);
check(!str_contains($html, 'hatırlatma') && !str_contains($html, 'next-slot'), 'hatırlatma kapalıysa vaat edilmez; boş saat yoksa kart çıkmaz');
$today = View::today([['day' => 1, 'open' => '09:00', 'close' => '18:00']], 'Europe/Istanbul', new DateTimeImmutable('2026-12-13 22:30:00+00:00'));
check($today['day'] === 1 && $today['open'] === '09:00', 'bugün, işletmenin saat dilimine göre bulunur');
preg_match('{--brand-glow: (#[0-9a-f]{6})}', (string) View::brandStyle('#1F2937'), $gm);
check(View::contrast(array_map('hexdec', str_split(substr($gm[1] ?? '#000000', 1), 2)), [17, 17, 17]) >= 4.5, 'koyu renkten türetilen vurgu koyu zeminde okunur');
check(!Sectors::for('klinik')['rating'] && !Sectors::for('dis')['rating'] && Sectors::for('berber')['rating'], 'sağlık sektörlerinde puan gösterilmez');
check(!Sectors::for('hukuk')['rating'] && !Sectors::for('musavir')['rating'], 'avukat ve mali müşavirde puan gösterilmez');
foreach (['hukuk', 'musavir'] as $sk) {
    check(array_filter(array_column(Samples::profile($sk)['services'], 'price')) === [], "örnekte fiyat yok: {$sk}");
}
check(View::serviceIcon('Taşınmaz hukuku', 'hukuk') === 'hukuk' && View::serviceIcon('Karma aşı', 'veteriner') === 'veteriner', 'hizmet simgesi sözcük başından eşleşir');
check(Sectors::for('hukuk')['person_path'] === 'avukat', 'avukat sayfaları /avukat/ adresinde');
check(Sectors::for('berber')['label'] !== Sectors::for('kuafor')['label'], 'kadın kuaförünün kendi etiketi var');
check(Sectors::for('halisaha')['places'] && !Sectors::for('spor')['places'], 'saha ve kort mekân olarak gösterilir');
check(View::initials('Dr. Ayşe Yılmaz') === 'AY' && View::initials('Dt. Hekim 1') === 'H1' && View::initials('Dr.') === 'D', 'unvan baş harfe katılmaz');
$lime = View::brandStyle('#84CC16');
check(str_contains((string) $lime, '--on-brand: #111111'), 'açık renkte düğme yazısı koyu');
preg_match('{--brand-ink: (#[0-9a-f]{6})}', (string) $lime, $m);
$ink = array_map('hexdec', str_split(substr($m[1] ?? '#ffffff', 1), 2));
check(View::contrast($ink, [255, 255, 255]) >= 4.5, 'açık renkten türetilen metin rengi beyaz zeminde okunur');
check(str_contains((string) View::brandStyle('#9F1239'), '--on-brand: #ffffff'), 'koyu renkte düğme yazısı beyaz');
check(View::brandStyle('red; } body { x') === null && View::brandStyle(null) === null, 'geçersiz renk stile yazılmaz');

array_map('unlink', glob($tmp . '/uploads/a/*') ?: []);
@rmdir($tmp . '/uploads/a');
@rmdir($tmp . '/uploads');
// Sitenin kökü: protokol ve port ziyaretçinin isteğinden, alan adı her zaman API'nin verdiğinden.
check(Request::origin(['HTTPS' => 'on', 'HTTP_HOST' => 'berberali.com'], 'berberali.com') === 'https://berberali.com', 'canlı adreste port eklenmez');
check(Request::origin(['HTTP_HOST' => 'usta.openslot.localhost:8088'], 'usta.openslot.localhost') === 'http://usta.openslot.localhost:8088', 'yerelde http ve port korunur');
check(Request::origin(['HTTPS' => 'on', 'HTTP_HOST' => 'kotu.example:8443'], 'berberali.com') === 'https://berberali.com:8443', 'Host başlığından alan adı alınmaz');

// Stil dosyaları sürümlü adresle verilir (eski önbellek yeni sayfayla karışmaz).
check((bool) preg_match('{^/assets/site\.css\?v=[0-9a-z]+$}', View::asset('/assets/site.css')) && View::asset('/assets/yok.css') === '/assets/yok.css', 'stil dosyası sürümlü adresle');

// Hizmet kartları: ilk kart öne çıkar; boyu hizmet sayısına göre seçilir (3 sütunda son satırda tek kart kalmaz).
$feat = static function (int $n, array $gallery = []): string {
    $p = Samples::profile('klinik');
    $p['services'] = array_slice(array_merge($p['services'], $p['services'], $p['services']), 0, $n);
    foreach ($p['services'] as $k => &$sv) { $sv['id'] = 100 + $k; $sv['name'] .= " $k"; } unset($sv);
    return View::render('home', ['profile' => $p, 'content' => Samples::content('klinik'), 'gallery' => $gallery, 'sector' => Sectors::for('klinik'),
        'photos' => Sectors::photos('klinik', ''), 'preview' => false]);
};
check(str_contains($feat(5), 'feat-tall') && str_contains($feat(6), 'feat-big') && str_contains($feat(4), 'feat-wide') && str_contains($feat(2), 'feat-two'), 'öne çıkan kartın boyu hizmet sayısına göre');
$g3 = array_map(static fn($c) => ['file' => str_repeat($c, 24) . '.jpg', 'caption' => ''], ['a', 'b', 'c']);
check(str_contains($feat(5), 'class="card-photo" src="/assets/stok/klinik/foto-') && !str_contains($feat(5), 'class="card-photo" src="/assets/stok/klinik/ic.jpg"'),
    'işletme fotoğrafı yoksa öne çıkan kartta hazır kare (Hakkımızda fotoğrafı tekrar edilmez)');
check(str_contains($feat(5, $g3), 'src="/medya/' . str_repeat('c', 24) . '.jpg"'), 'galerinin 3. fotoğrafı da sayfada kullanılır');
$h5 = $feat(5);
preg_match_all('{<img class="(?:stage-bg|hero-main|hero-inset|card-photo)" src="([^"]+)"}', $h5, $hm);
check(count($hm[1]) >= 2 && count(array_unique($hm[1])) === count($hm[1]), 'açılış ve öne çıkan kart aynı fotoğrafı tekrar etmez');
check(str_contains($h5, 'class="hero hero-stage"') && str_contains($h5, 'class="stage-name"') && str_contains($h5, 'class="stage-card"')
    && str_contains($h5, 'class="stage-strip"') && !str_contains($h5, 'class="util-bar"') && str_contains($h5, 'site-header over'), 'sahne açılışı: iri ad, canlı kart, bilgi şeridi, saydam menü');
check(str_contains($h5, 'class="ticker"') && str_contains($h5, 'class="photo-band"') && str_contains($h5, 'class="roster') && str_contains($h5, 'class="contact-panel"'),
    'kayan bant, fotoğraf bandı, ekip listesi ve iletişim paneli var');
check(View::serviceIcon('Göz muayenesi', 'klinik') === 'eye' && View::serviceIcon('Kardiyoloji', 'klinik') === 'heart' && View::serviceIcon('Masaj', 'spa') === 'spa', 'hizmet adına göre simge');

// Hizmet ve ekip sayfaları.
check(View::slugify('Göz Muayenesi') === 'goz-muayenesi' && View::slugify('Saç & Sakal') === 'sac-ve-sakal' && View::slugify('??') === 'sayfa', 'Türkçe ad adrese çevrilir');
check(View::slugs([['id' => 3, 'name' => 'Kesim'], ['id' => 9, 'name' => 'kesim']]) === [3 => 'kesim', 9 => 'kesim-9'], 'aynı adlı kayıtlar ayrı adres alır');
check(View::dayRange([1, 2, 3, 4, 5]) === 'Pzt – Cum' && View::dayRange([5, 1, 3]) === 'Pzt, Çar, Cum', 'çalışma günleri kısa yazılır');
$kp = Samples::profile('klinik');
$ks = Sectors::for('klinik');
$kl = Pages::links($kp, $ks);
check($kl['service'][3] === '/hizmet/goz-muayenesi' && $kl['person'][1] === '/hekim/dr-ayse-yilmaz', 'klinikte ekip adresi /hekim');
check(Pages::links(Samples::profile('berber'), Sectors::for('berber'))['person'][1] === '/ekip/' . View::slugify(Samples::profile('berber')['team']['members'][0]['name']), 'diğer sektörlerde /ekip');
check(Pages::match($kp, $ks, '/hizmet/goz-muayenesi')['item']['id'] === 3 && Pages::match($kp, $ks, '/hizmet/yok') === null
    && Pages::match($kp, $ks, '/ekip/dr-ayse-yilmaz') === null && Pages::match($kp, $ks, '/hekim/dr-ayse-yilmaz')['kind'] === 'person', 'adres doğru kayda gider');
$fake = static fn(int $s, ?int $r): array => [['date' => new DateTimeImmutable('2026-12-16'), 'slots' => [new DateTimeImmutable('2026-12-16 10:30')]]];
$asked = [];
$spy = static function (int $s, ?int $r) use (&$asked, $fake): array { $asked[] = [$s, $r]; return $fake($s, $r); };
$sp = Pages::render(Pages::match($kp, $ks, '/hizmet/goz-muayenesi'), $kp, Samples::content('klinik'), $ks, false, '', $spy, 'https://ornek.com', new DateTimeImmutable('2026-12-15 09:00'));
check(str_contains($sp['body'], 'data-date="2026-12-16"') && str_contains($sp['body'], ' service="3"') && str_contains($sp['head'], 'BreadcrumbList')
    && str_starts_with($sp['title'], 'Göz muayenesi'), 'hizmet sayfasında boş saatler ve hizmetle açılan form');
$pp = Pages::render(Pages::match($kp, $ks, '/hekim/dr-mehmet-demir'), $kp, Samples::content('klinik'), $ks, false, '', $spy, 'https://ornek.com');
check(end($asked)[1] === 2 && str_contains($pp['body'], ' resource="2"'), 'kişi sayfasında o kişinin saatleri ve form o kişiyle');
$kp2 = $kp; $kp2['business']['resourceChoice'] = false; $asked = [];
$np = Pages::render(Pages::match($kp2, $ks, '/hekim/dr-mehmet-demir'), $kp2, Samples::content('klinik'), $ks, false, '', $spy, 'https://ornek.com');
check($asked === [] && !str_contains($np['body'], ' resource="') && !str_contains($np['body'], 'slot-card'), 'kişi seçimi kapalıysa kişiye özel saat yok');

// Yazı sayfaları
check(Pages::articleRoute(Sectors::for('klinik'), '/rehber') === ['kind' => 'articles'] && Pages::articleRoute(Sectors::for('klinik'), '/rehber/abc')['url'] === 'abc'
    && Pages::articleRoute(Sectors::for('berber'), '/blog/abc')['url'] === 'abc' && Pages::articleRoute(Sectors::for('berber'), '/rehber') === null, 'sağlıkta /rehber, diğerlerinde /blog');
$ka = Samples::articles('klinik', new DateTimeImmutable('2026-12-15'));
$kl2 = Pages::links($kp, $ks, '', $ka);
check($kl2['blog'] === '/rehber' && $kl2['article'][1] === '/rehber/' . $ka[0]['url'] && Pages::links($kp, $ks)['blog'] === null, 'yazı yoksa menüde bağlantı yok');
$home = View::render('home', ['profile' => $kp, 'content' => Samples::content('klinik'), 'gallery' => [], 'sector' => $ks, 'photos' => [], 'links' => $kl2, 'articles' => $ka]);
check(str_contains($home, 'id="yazilar"') && str_contains($home, 'href="/rehber">Hasta rehberi</a>') && substr_count($home, 'class="post-card"') === 3, 'ana sayfada son yazılar ve menüde rehber');
// Bölümler çoğu zaman tonlu zeminlidir (kartlar, ara bölümler): vurgu metni bu zeminlerde de 4,5:1 sağlamalı.
$hexRgb = static fn(string $h): array => array_map('hexdec', str_split(substr($h, 1), 2));
$tintOk = true;
foreach ([...array_map(static fn(string $k) => Samples::card($k)['color'], array_keys(Samples::names())), '#84CC16', '#F5C400', '#1F2937'] as $hex) {
    $st = (string) View::brandStyle($hex);
    preg_match('{--brand-ink: (#[0-9a-f]{6})}', $st, $im);
    preg_match('{--brand-glow: (#[0-9a-f]{6})}', $st, $gm2);
    $tintOk = $tintOk && View::contrast($hexRgb($im[1] ?? '#ffffff'), [239, 232, 226]) >= 4.5
        && View::contrast($hexRgb($gm2[1] ?? '#000000'), [36, 39, 31]) >= 4.5;
}
check($tintOk, 'vurgu rengi tonlu açık ve koyu bölüm zeminlerinde de okunur');
$card = static fn(array $extra) => View::render('parca/yazi-kart', ['article' => $ka[0], 'url' => '/rehber/x', 'sector' => $ks, 'profile' => $kp, 'i' => 0] + $extra);
check(str_contains($card(['level' => 2]), '<h2><a class="card-link"') && str_contains($card([]), '<h3><a class="card-link"'), 'yazı listesinde kart başlıkları h2, ana sayfada h3');
$homeNo = View::render('home', ['profile' => $kp, 'content' => Samples::content('klinik'), 'gallery' => [], 'sector' => $ks, 'photos' => []]);
check(!str_contains($homeNo, 'id="yazilar"') && !str_contains($homeNo, 'Hasta rehberi'), 'yazı yoksa bölüm ve bağlantı yok');
$ya = Pages::renderArticles($ka[0], $ka, $kp, Samples::content('klinik'), $ks, false, '', 'https://ornek.com');
check(str_contains($ya['body'], 'tanı ve tedavi için hekiminize danışın') && str_contains($ya['head'], '"BlogPosting"') && str_contains($ya['head'], 'https://ornek.com/rehber/'), 'yazı sayfası: bilgilendirme notu ve yapılandırılmış veri');
$bp = Samples::profile('berber');
$yb = Pages::renderArticles(null, [['id' => 7] + $ka[0]], $bp, Samples::content('berber'), Sectors::for('berber'), false, '', '');
check(str_contains($yb['body'], '/blog/') && !str_contains($yb['body'], 'hekiminize'), 'sağlık dışında not yok, adres /blog');

// Site yönetimi: adresler ve genel bakış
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
    && array_column($ov, 'href', 'key')['gallery'] === '/yonetim/galeri' && str_contains(array_column($ov, 'text', 'key')['tagline'], 'hazır bir cümle'), 'genel bakış metin ve bağlantı');
check(array_column(Admin::overview(['tagline' => '', 'about' => '', 'seo_description' => '', 'instagram' => '', 'whatsapp' => '', 'updated_at' => ''], 3, []), 'ok', 'key')['articles'] === false, 'yazı yoksa eksik görünür');

$frame = static fn(string $view, array $vars) => View::render('admin/' . $view, $vars + ['site' => ['slug' => 'a', 'name' => 'A <Kuaför>'], 'csrf' => 'c', 'sector' => $ks]);
$f = View::render('admin/frame', ['title' => 'T', 'site' => ['slug' => 'a', 'name' => 'A'], 'user' => ['name' => 'U'], 'csrf' => 'c', 'flash' => ['type' => 'success', 'message' => 'Kaydedildi'],
    'active' => 'galeri', 'counts' => ['gallery' => 24, 'max' => 24, 'articles' => 2], 'sector' => $ks, 'panelUrl' => '/panel/', 'body' => '<p>gövde</p>']);
check(str_contains($f, 'href="/yonetim/galeri" aria-current="page"') && str_contains($f, '24/24') && str_contains($f, 'yonetim.css') && !str_contains($f, '/assets/site.css')
    && str_contains($f, 'Kaydedildi') && str_contains($f, '<p>gövde</p>') && str_contains($f, 'Hasta rehberi') && !str_contains($f, 'onsubmit'), 'yönetim çerçevesi: menü, sayaç, kendi stili');
$fl = View::render('admin/frame', ['title' => 'T', 'site' => ['slug' => 'a', 'name' => 'A'], 'user' => null, 'csrf' => 'c', 'flash' => null, 'active' => null, 'counts' => [],
    'sector' => null, 'panelUrl' => '/panel/', 'body' => '<p>giriş</p>']);
check(str_contains($f, 'href="/panel/#/destek"'), 'yönetim çerçevesi: panelin destek sayfasına bağlantı');
check(!str_contains($fl, 'href="/yonetim/galeri"') && !str_contains($fl, '#/destek') && str_contains($fl, '<p>giriş</p>'), 'giriş ekranında menü yok');
$m = $frame('metinler', ['content' => ['tagline' => '<b>', 'about' => '', 'seo_description' => '', 'instagram' => '', 'whatsapp' => '905551234567', 'updated_at' => ''], 'errors' => ['instagram' => 'Yalnızca kullanıcı adını yazın.']]);
check(str_contains($m, '&lt;b&gt;') && str_contains($m, 'data-dirty') && str_contains($m, 'Yalnızca kullanıcı adını') && str_contains($m, '0555 123 45 67') && !str_contains($m, 'ustaberber')
    && str_contains($m, 'id="seo-preview"') && str_contains($m, 'action="/yonetim/icerik"'), 'metinler sayfası');
check(str_contains($frame('galeri', ['gallery' => array_fill(0, 24, ['id' => 1, 'file' => str_repeat('d', 24) . '.jpg', 'caption' => '']), 'max' => 24]), 'Galeri dolu')
    && !str_contains($frame('galeri', ['gallery' => array_fill(0, 24, ['id' => 1, 'file' => str_repeat('d', 24) . '.jpg', 'caption' => '']), 'max' => 24]), 'name="image"')
    && str_contains($frame('galeri', ['gallery' => [], 'max' => 24]), 'dropzone'), 'galeri: dolu ve boş');
$yl = $frame('yazilar', ['articles' => [['id' => 3, 'title' => '<i>', 'summary' => '', 'url' => 'x', 'published' => false, 'published_at' => null, 'updated_at' => '2026-12-01T10:00:00+00:00']]]);
check(str_contains($yl, '&lt;i&gt;') && str_contains($yl, 'Taslak') && str_contains($yl, '/yonetim/yazilar/3') && str_contains($yl, 'data-confirm') && str_contains($yl, '/yonetim/yazilar/yeni'), 'yazı listesi');
$ye = $frame('yazi', ['editing' => ['id' => null, 'title' => '<b>', 'summary' => '', 'body' => '', 'image' => null, 'published' => true], 'articleErrors' => ['title' => 'Başlık gerekli.'],
    'gallery' => [['id' => 1, 'file' => str_repeat('d', 24) . '.jpg', 'caption' => '']]]);
check(str_contains($ye, 'action="/yonetim/yazi"') && str_contains($ye, '&lt;b&gt;') && str_contains($ye, 'Başlık gerekli.') && str_contains($ye, 'name="image"') && str_contains($ye, 'data-md="h2"')
    && !str_contains($ye, 'name="id"'), 'yazı düzenleme');
$g = $frame('genel', ['rows' => $ov, 'url' => 'https://a.ornek.com/', 'suspended' => false, 'updatedAt' => '', 'panelUrl' => '/panel/']);
check(str_contains($frame('genel', ['rows' => $ov, 'url' => 'https://a.ornek.com/', 'suspended' => true, 'updatedAt' => '', 'panelUrl' => '/panel/']), 'Geçici olarak kapalı') && str_contains($g, 'Yayında'), 'genel bakış: askıdaki site yayında görünmez');
check(str_contains($g, 'https://a.ornek.com/') && str_contains($g, 'hazır bir cümle') && str_contains($g, 'href="/yonetim/galeri"') && str_contains($g, '1 yayında') && str_contains($g, 'Hasta rehberi'), 'genel bakış sayfası');
$lg = $frame('login', ['email' => '"x@y.test']);
check(str_contains($lg, 'action="/yonetim/giris"') && str_contains($lg, '&quot;x@y.test') && str_contains($lg, 'name="csrf" value="c"') && str_contains($lg, 'A &lt;Kuaför&gt;'), 'giriş ekranı');

// İşletme fotoğrafı açılışa uygun mu (geniş ve yatay)
check(View::isWide(['file' => 'x']) && View::isWide(['w' => 1600, 'h' => 1000]) && !View::isWide(['w' => 1000, 'h' => 1500])
    && !View::isWide(['w' => 900, 'h' => 600]) && !View::isWide(['w' => 1600, 'h' => 1400]), 'açılış fotoğrafı: en az 1200 px ve yatay');
$tall = [['file' => str_repeat('a', 24) . '.jpg', 'caption' => '', 'w' => 1000, 'h' => 1500], ['file' => str_repeat('b', 24) . '.jpg', 'caption' => '', 'w' => 2000, 'h' => 1300]];
$ht = View::render('home', ['profile' => Samples::profile('klinik'), 'content' => Samples::content('klinik'), 'gallery' => $tall, 'sector' => Sectors::for('klinik'),
    'photos' => Sectors::photos('klinik', '')]);
check(str_contains($ht, 'class="stage-bg" src="/medya/' . str_repeat('b', 24) . '.jpg"') && str_contains($ht, 'src="/medya/' . str_repeat('a', 24) . '.jpg"'),
    'dikey fotoğraf açılışa konmaz, ilk geniş fotoğraf konur; dikey olan sayfada kalır');
$ht2 = View::render('home', ['profile' => Samples::profile('klinik'), 'content' => Samples::content('klinik'), 'gallery' => [$tall[0]], 'sector' => Sectors::for('klinik'),
    'photos' => Sectors::photos('klinik', '')]);
check(str_contains($ht2, 'class="stage-bg" src="/assets/stok/klinik/kapak.webp?v='), 'geniş fotoğraf yoksa açılışta hazır kapak');
$bn = \OpenSlot\Sites\Pages::banners($tall, 'klinik');
check(in_array('/medya/' . str_repeat('b', 24) . '.jpg', $bn, true) && !in_array('/medya/' . str_repeat('a', 24) . '.jpg', $bn, true) && $bn[0] === '/medya/' . str_repeat('b', 24) . '.jpg',
    'sayfa başlıklarında önce işletmenin geniş fotoğrafı, dikey olan kullanılmaz');

$mroot = sys_get_temp_dir() . '/os-media-' . bin2hex(random_bytes(4));
mkdir($mroot . '/deneme', 0700, true);
copy(dirname(__DIR__) . '/public/assets/stok/klinik/kapak.jpg', $mroot . '/deneme/' . str_repeat('c', 24) . '.jpg');
$ms = (new \OpenSlot\Sites\Media($mroot))->withSizes('deneme', [['file' => str_repeat('c', 24) . '.jpg'], ['file' => str_repeat('d', 24) . '.jpg']]);
check(($ms[0]['w'] ?? 0) === 1600 && isset($ms[0]['h']) && !isset($ms[1]['w']), 'galeri görsellerinin boyutu diskten okunur (olmayan dosyada boyut yok)');
unlink($mroot . '/deneme/' . str_repeat('c', 24) . '.jpg'); rmdir($mroot . '/deneme'); rmdir($mroot);

// Küçük kopyalar: açılış ve büyük görünüm asıl görseli, galeri kareleri ve kartlar küçük kopyayı kullanır.
$tg = [];
foreach (['1', '2', '3', '4'] as $c) {
    $tg[] = ['id' => (int) $c, 'file' => str_repeat($c, 24) . '.webp', 'caption' => '', 'content_type' => 'image/webp', 'w' => 2000, 'h' => 1333, 'thumb' => str_repeat($c, 24) . '-k.webp'];
}
$th = View::render('home', ['profile' => Samples::profile('berber'), 'content' => Samples::content('berber'), 'gallery' => $tg, 'sector' => Sectors::for('berber'),
    'photos' => Sectors::photos('berber', '')]);
$gal = (string) strstr((string) strstr($th, 'data-lightbox'), '</ul>', true);
check(str_contains($th, 'class="stage-bg" src="/medya/' . str_repeat('1', 24) . '.webp"') && substr_count($gal, '-k.webp"') === 4
    && substr_count($gal, 'href="/medya/' . str_repeat('1', 24) . '.webp"') === 1 && !preg_match('{<img[^>]*src="/medya/[0-9a-f]{24}\.webp"[^>]*loading="lazy"}', $th),
    'açılış ve büyük görünüm asıl görseli, sayfadaki küçük görseller küçük kopyayı kullanır');
check(Pages::thumbs($tg)['/medya/' . str_repeat('2', 24) . '.webp'] === '/medya/' . str_repeat('2', 24) . '-k.webp' && Pages::thumbs([['file' => 'x.webp']]) === [],
    'küçük kopya eşlemesi yalnızca kopyası olan görsellerde');

// Yükleme: EXIF yön etiketi okunur; gd varsa görsel döndürülür, küçültülür ve WebP olarak saklanır.
$exifJpeg = static function (string $jpeg, int $orientation): string {
    $tiff = 'MM' . "\x00\x2A" . pack('N', 8) . pack('n', 1) . pack('nnN', 0x0112, 3, 1) . pack('n', $orientation) . "\x00\x00" . pack('N', 0);
    $gps = 'GPS 41.0082N 28.9784E';
    $app1 = "Exif\x00\x00" . $tiff . $gps;
    return "\xFF\xD8\xFF\xE1" . pack('n', 2 + strlen($app1)) . $app1 . substr($jpeg, 2);
};
$plain = (string) file_get_contents(dirname(__DIR__) . '/public/assets/stok/klinik/foto-1.jpg');
check(Media::jpegOrientation($exifJpeg($plain, 6)) === 6 && Media::jpegOrientation($exifJpeg($plain, 3)) === 3 && Media::jpegOrientation($plain) === 1
    && Media::jpegOrientation('bozuk') === 1, 'JPEG yön etiketi okunur');
if (function_exists('imagewebp')) {
    $up = sys_get_temp_dir() . '/os-yukle-' . bin2hex(random_bytes(4));
    mkdir($up, 0700, true);
    $media = new Media($up);
    // 3000×2000, sol üst köşesi kırmızı; telefon "saat yönünde 90° çevir" (6) demiş: sonuç dikey, kırmızı sağ üstte.
    $src = imagecreatetruecolor(3000, 2000);
    imagefill($src, 0, 0, imagecolorallocate($src, 20, 90, 200));
    imagefilledrectangle($src, 0, 0, 599, 399, imagecolorallocate($src, 230, 20, 20));
    ob_start(); imagejpeg($src, null, 90); $big = $exifJpeg((string) ob_get_clean(), 6); imagedestroy($src);
    file_put_contents($up . '/a.jpg', $big);
    $r = $media->store('deneme', $up . '/a.jpg', strlen($big));
    $out = $media->path('deneme', $r['file']);
    $oi = $out !== null ? getimagesize($out) : false;
    $px = $out !== null ? imagecreatefromwebp($out) : false;
    $rgb = $px !== false ? imagecolorsforindex($px, imagecolorat($px, imagesx($px) - 20, 20)) : ['red' => 0, 'blue' => 255];
    $tl = $px !== false ? imagecolorsforindex($px, imagecolorat($px, 20, 20)) : ['red' => 255];
    check($r['content_type'] === 'image/webp' && str_ends_with($r['file'], '.webp') && $oi !== false && $oi[0] === 1333 && $oi[1] === 2000,
        'telefon fotoğrafı WebP, uzun kenarı 2000 piksele küçültülmüş' . ($oi ? " ({$oi[0]}×{$oi[1]})" : ''));
    check($rgb['red'] > 180 && $rgb['blue'] < 90 && $tl['red'] < 100, 'telefonun kaydettiği yön uygulanır (dik fotoğraf yan yatmaz)');
    $saved = (string) file_get_contents((string) $out);
    check(!str_contains($saved, 'Exif') && !str_contains($saved, '41.0082') && strlen($saved) < strlen($big) / 3, 'saklanan görselde konum bilgisi yok, boyut küçük');
    // Saydam PNG: saydamlık korunur.
    $pn = imagecreatetruecolor(2400, 1200); imagealphablending($pn, false); imagesavealpha($pn, true);
    imagefill($pn, 0, 0, imagecolorallocatealpha($pn, 0, 0, 0, 127));
    imagefilledrectangle($pn, 1000, 400, 1400, 800, imagecolorallocatealpha($pn, 10, 160, 80, 0));
    ob_start(); imagepng($pn); $png = (string) ob_get_clean(); imagedestroy($pn);
    file_put_contents($up . '/b.png', $png);
    $rp = $media->store('deneme', $up . '/b.png', strlen($png));
    $pw = imagecreatefromwebp((string) $media->path('deneme', $rp['file']));
    $corner = imagecolorsforindex($pw, imagecolorat($pw, 5, 5));
    check($rp['content_type'] === 'image/webp' && imagesx($pw) === 2000 && $corner['alpha'] > 120, 'saydam PNG küçültülür, saydamlık korunur');
    // Küçük WebP: olduğu gibi kalır.
    $sm = imagecreatetruecolor(800, 600); imagefill($sm, 0, 0, imagecolorallocate($sm, 200, 200, 0));
    ob_start(); imagewebp($sm, null, 80); $webp = (string) ob_get_clean(); imagedestroy($sm);
    file_put_contents($up . '/c.webp', $webp);
    $rw = $media->store('deneme', $up . '/c.webp', strlen($webp));
    check(file_get_contents((string) $media->path('deneme', $rw['file'])) === $webp, 'küçük WebP yeniden sıkıştırılmaz');
    // Küçük kopya: büyük görselde üretilir, galeri kaydına eklenir, görselle birlikte silinir.
    $tn = $up . '/deneme/' . Media::thumbName($r['file']);
    $ti = is_file($tn) ? getimagesize($tn) : false;
    $ws = $media->withSizes('deneme', [['file' => $r['file']], ['file' => $rw['file']]]);
    check($ti !== false && max($ti[0], $ti[1]) === Media::THUMB_EDGE && ($ws[0]['thumb'] ?? '') === Media::thumbName($r['file']) && !isset($ws[1]['thumb'])
        && $media->path('deneme', Media::thumbName($r['file'])) !== null, 'büyük görselin 1200 piksellik küçük kopyası üretilir (küçük görselde yok)');
    // Paylaşım kopyası: WhatsApp için küçük JPEG; saydam yer beyaz olur.
    $sn = $media->share('deneme', $r['file']);
    $si = getimagesize((string) $media->path('deneme', $sn));
    check($sn === Media::shareName($r['file']) && $si[2] === IMAGETYPE_JPEG && max($si[0], $si[1]) === Media::SHARE_EDGE, 'paylaşım kopyası 1200 piksellik JPEG');
    $sp = imagecreatefromjpeg((string) $media->path('deneme', $media->share('deneme', $rp['file'])));
    check((imagecolorat($sp, 3, 3) & 0xFF) > 245, 'paylaşım kopyasında saydam yer beyaz');
    check($media->share('deneme', '../../x.webp') === '../../x.webp' && $media->share('deneme', str_repeat('f', 24) . '.webp') === str_repeat('f', 24) . '.webp', 'olmayan görselde paylaşım kopyası üretilmez');
    $shareFile = $up . '/deneme/' . $sn;
    $media->delete('deneme', $r['file']);
    check(!is_file($shareFile), 'görsel silinince paylaşım kopyası da silinir');
    check(!is_file($tn) && $media->path('deneme', $r['file']) === null, 'görsel silinince küçük kopyası da silinir');
    $r = ['file' => str_repeat('0', 24) . '.webp'];
    // Dönüştürme komutu: eski biçim JPEG → WebP + küçük kopya; galeri ve yazı kaydı güncellenir.
    $cv = sys_get_temp_dir() . '/os-donustur-' . bin2hex(random_bytes(4));
    mkdir($cv . '/up/eski', 0700, true);
    $cs = ContentStore::open($cv . '/sites.sqlite');
    $old = str_repeat('e', 24) . '.jpg';
    $oi = imagecreatetruecolor(2600, 1700); imagefill($oi, 0, 0, imagecolorallocate($oi, 120, 60, 30));
    imagejpeg($oi, $cv . '/up/eski/' . $old, 95); imagedestroy($oi);
    $cs->addImage('eski', $old, 'image/jpeg', 'Eski');
    $art = $cs->saveArticle('eski', ['title' => 'Yazı', 'body' => 'Metin', 'image' => $old, 'published' => '1'], 'x')['id'];
    $cmd = 'OPENSLOT_SITES_DB=' . escapeshellarg($cv . '/sites.sqlite') . ' OPENSLOT_UPLOADS_DIR=' . escapeshellarg($cv . '/up') . ' ' . escapeshellarg(PHP_BINARY)
        . ' ' . escapeshellarg(dirname(__DIR__) . '/bin/donustur.php');
    exec($cmd . ' 2>&1', $dry, $dryCode);
    $untouched = is_file($cv . '/up/eski/' . $old) && $cs->gallery('eski')[0]['file'] === $old;
    exec($cmd . ' --uygula 2>&1', $run, $runCode);
    $new = str_repeat('e', 24) . '.webp';
    $cg = $cs->gallery('eski')[0];
    $ni = is_file($cv . '/up/eski/' . $new) ? getimagesize($cv . '/up/eski/' . $new) : false;
    check($dryCode === 0 && $untouched && $runCode === 0 && $cg['file'] === $new && $cg['content_type'] === 'image/webp' && !is_file($cv . '/up/eski/' . $old)
        && $ni !== false && $ni[0] === Media::MAX_EDGE && is_file($cv . '/up/eski/' . Media::thumbName($new))
        && $cs->findArticle('eski', $art)['image'] === $new && $cs->findImageByStem('eski', str_repeat('e', 24)) === $new,
        'dönüştürme komutu: denemede dokunmaz; uygulayınca WebP, küçük kopya, galeri ve yazı kaydı güncel' . ($runCode !== 0 ? ': ' . implode(' | ', $run) : ''));
    exec($cmd . ' --uygula 2>&1', $again, $againCode);
    check($againCode === 0 && str_contains(implode("\n", $again), 'Dönüştürülen: 0'), 'dönüştürme komutu ikinci kez çalışınca değişiklik yapmaz');
    array_map('unlink', glob($cv . '/up/eski/*') ?: []); rmdir($cv . '/up/eski'); rmdir($cv . '/up');
    array_map('unlink', glob($cv . '/*') ?: []); rmdir($cv);
    foreach ([$r, $rp, $rw] as $x) { $media->delete('deneme', $x['file']); }
    array_map('unlink', glob($up . '/*.*') ?: []); @rmdir($up . '/deneme'); @rmdir($up);
} else {
    echo "ATLANDI yükleme işleme testleri (bu PHP'de gd yok; sites kalıbında çalıştırın)\n";
}

// Tek iletişim düğmesi
$fk = View::render('home', ['profile' => $kp, 'content' => Samples::content('klinik'), 'gallery' => [], 'sector' => $ks, 'photos' => []]);
check(substr_count($fk, 'class="fab"') === 1 && str_contains($fk, 'google.com/maps/dir/') && str_contains($fk, 'class="btn dock-book"') && !str_contains($fk, 'mobile-cta'), 'iletişim seçenekleri tek düğmede');
$kn = $kp; $kn['business']['contactPhone'] = null; $kn['business']['address'] = null;
$fn = View::render('home', ['profile' => $kn, 'content' => ['whatsapp' => ''] + Samples::content('klinik'), 'gallery' => [], 'sector' => $ks, 'photos' => []]);
check(!str_contains($fn, 'class="fab"') && str_contains($fn, 'dock-book'), 'iletişim bilgisi yoksa yalnızca randevu düğmesi');

// Kurumsal öğeler tüm sektörlerde; fotoğraf üstü kartlar yalnızca bölünmüş açılışta.
foreach (['berber', 'spa', 'diyetisyen', 'halisaha', 'fizyoterapi'] as $sk) {
    $sh = View::render('home', ['profile' => Samples::profile($sk), 'content' => Samples::content($sk), 'gallery' => [], 'sector' => Sectors::for($sk),
        'photos' => Sectors::photos($sk, ''), 'nextSlot' => new DateTimeImmutable('+1 day 10:00')]);
    $hk = Sectors::for($sk)['hero'];
    check(!str_contains($sh, 'class="util-bar"') && str_contains($sh, $hk === 'stage' ? 'class="stage-strip"' : 'class="hero-team"')
        && str_contains($sh, 'hero-float') === ($hk === 'split'), "kurumsal öğeler: {$sk}");
    check(count(Samples::articles($sk)) === 3, "örnek yazılar: {$sk}");
}

// Önizleme vitrini: her sektörün örnek işletme kartı ve küçük kapak fotoğrafı.
$card = Samples::card('berber');
check($card['name'] === 'Usta Berber' && $card['place'] === 'Kadıköy / İstanbul' && $card['color'] === '#B08D57', 'önizleme kartı örnek işletmeden');
check(str_starts_with((string) Sectors::thumb('berber'), '/assets/stok/berber/kucuk.webp?v=') && Sectors::thumb('yok') === null, 'kartta küçük kapak kullanılır');

// Stok fotoğraflar: sayfada WebP (sürüm ekiyle, uzun önbellek), paylaşım önizlemesinde JPEG.
$noWebp = [];
foreach (glob(dirname(__DIR__) . '/public/assets/stok/*/*.jpg') as $jpg) {
    if (!is_file(substr($jpg, 0, -4) . '.webp')) { $noWebp[] = basename(dirname($jpg)) . '/' . basename($jpg); }
}
check($noWebp === [], 'her stok fotoğrafın WebP kopyası var' . ($noWebp ? ': ' . implode(', ', $noWebp) : ''));
$kp = Sectors::photos('klinik', '');
check((bool) preg_match('~^/assets/stok/klinik/kapak\.webp\?v=[0-9a-z]+$~', (string) $kp['cover']) && count($kp['extra']) === 4
    && !array_filter($kp['extra'], static fn(string $u) => !str_contains($u, '.webp?v=')), 'stok fotoğraf adresleri WebP ve sürümlü');
check(Sectors::shareImage($kp['cover']) === '/assets/stok/klinik/kapak.jpg' && Sectors::shareImage('/medya/abc.png') === '/medya/abc.png'
    && Sectors::shareImage(null) === null, 'paylaşım önizlemesinde stok kapak JPEG');
$vitrin = View::render('preview-index', ['names' => Samples::names()]);
$kart = View::render('parca/yazi-kart', ['article' => ['id' => 1, 'title' => 'T', 'summary' => '', 'body' => 'b', 'image' => null, 'published_at' => '2026-12-01 10:00:00', 'updated_at' => '2026-12-01 10:00:00'],
    'url' => '/blog/t', 'sector' => Sectors::for('spa'), 'profile' => Samples::profile('spa'), 'i' => 0]);
check(str_contains($kart, 'src="/assets/stok/spa/foto-') && !str_contains($kart, 'no-photo'), 'görselsiz yazı kartında sektörün hazır karesi');
check(substr_count($vitrin, 'class="pv-card d-') === count(Samples::names()) && str_contains($vitrin, 'href="/berber"'), 'vitrinde her sektöre kart');
$dh = View::render('home', ['profile' => Samples::profile('danisman'), 'content' => Samples::content('danisman'), 'gallery' => [], 'sector' => Sectors::for('danisman'),
    'photos' => Sectors::photos('danisman', ''), 'nextSlot' => null]);
check(str_contains($dh, 'class="member-days roster-days"') && str_contains($dh, 'class="kicker-city"'), 'ekip listesinde çalışma günleri; etikette şehir tek parça');
check(str_contains($dh, 'class="roster"') && !str_contains($dh, 'tile-mono') && substr_count($dh, 'class="roster-row"') === count(Samples::profile('danisman')['team']['members']),
    'fotoğrafsız kişiler iri isimli listede (boş baş harf kutusu yok)');
$hp = View::render('home', ['profile' => Samples::profile('halisaha'), 'content' => Samples::content('halisaha'), 'gallery' => [], 'sector' => Sectors::for('halisaha'),
    'photos' => Sectors::photos('halisaha', ''), 'nextSlot' => null]);
check(str_contains($hp, 'class="team team-tiles team-places"') && !str_contains($hp, 'class="roster"'), 'mekânlar fotoğraflı karolarda');
$badHours = [];
foreach (array_keys(Samples::names()) as $sk) {
    foreach (Samples::profile($sk)['hours'] as $hh) {
        if ($hh['close'] <= $hh['open']) { $badHours[] = $sk; break; }
    }
}
check($badHours === [], 'örnek saatlerde kapanış açılıştan sonra (API ile aynı kural): ' . implode(',', $badHours));
preg_match_all('{class="pv-card d-[a-z]+" data-group="([a-z]*)"}', $vitrin, $gm);
check(!in_array('', $gm[1], true), 'vitrinde her sektör bir süzgeç grubunda');
check(str_contains($vitrin, 'class="pv-filter"') && str_contains($vitrin, ' hidden>') && str_contains($vitrin, 'pv-card-own'), 'süzgeç JS ile açılır; kayıt kartı var');

array_map('unlink', glob($tmp . '/*') ?: []);
rmdir($tmp);

echo "\n{$count} testten " . ($count - $failed) . " geçti.\n";
exit($failed === 0 ? 0 : 1);
