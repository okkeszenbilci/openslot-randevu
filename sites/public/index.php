<?php
declare(strict_types=1);

/*
 * İşletme siteleri: tek giriş noktası. Caddy, tanıdığı her alan adının isteğini buraya iletir.
 *  1) Alan adından işletme bulunur (OpenSlot API, önbellekli).
 *  2) Esas adres farklıysa (www'li adres, alt alan adı) kalıcı yönlendirme yapılır.
 *  3) İstenen sayfa çizilir: ana sayfa, KVKK, galeri görseli, sitemap, robots ya da site yönetimi.
 *  Ayrıca onizleme.{site alan adı}: sektör tasarımlarının örnek işletmelerle canlı önizlemesi (tanıtım sayfasında çerçeve içinde).
 */

use OpenSlot\Sites\Admin;
use OpenSlot\Sites\ApiUnavailable;
use OpenSlot\Sites\ContentStore;
use OpenSlot\Sites\Media;
use OpenSlot\Sites\OpenSlotClient;
use OpenSlot\Sites\Pages;
use OpenSlot\Sites\Request;
use OpenSlot\Sites\Samples;
use OpenSlot\Sites\Sectors;
use OpenSlot\Sites\View;

foreach (['OpenSlotClient', 'Request', 'View', 'Icons', 'Sectors', 'Samples', 'ContentStore', 'Media', 'Admin', 'Pages'] as $class) {
    require dirname(__DIR__) . "/src/{$class}.php";
}

header('X-Content-Type-Options: nosniff');

$host = Request::host($_SERVER);
if ($host === '') {
    View::error(400, 'Geçersiz adres', 'İstek bir alan adı içermiyor.');
    return;
}

$api = OpenSlotClient::fromEnvironment(Request::clientIp($_SERVER));
try {
    $site = $api->resolveSite($host);
} catch (ApiUnavailable $e) {
    error_log($e->getMessage());
    header('Retry-After: 60');
    View::error(503, 'Kısa bir bakım', 'Site birkaç dakika içinde yeniden açılacak. Lütfen biraz sonra tekrar deneyin.');
    return;
}

if ($site === null) {
    View::error(404, 'Bu adreste bir site yok', 'Bu alan adı henüz bir işletmeye bağlanmamış.');
    return;
}

// Canlı önizleme: işletmeye bağlı değildir; örnek verilerle çizilir, arama motorlarına kapalıdır ve yalnızca
// OpenSlot tanıtım sayfasında çerçeve içinde açılabilir.
if (($site['kind'] ?? '') === 'preview') {
    $path = Request::path($_SERVER);
    $origin = (string) preg_replace('{^(https?://[^/]+).*$}', '$1', View::publicUrl());
    header('X-Robots-Tag: noindex, nofollow');
    header("Content-Security-Policy: frame-ancestors 'self' " . $origin);
    [$key, $rest] = array_pad(explode('/', trim($path, '/'), 2), 2, '');
    if ($path === '/') {
        View::send(200, 'layout', ['title' => 'Site tasarımları · Önizleme', 'description' => '', 'robots' => 'noindex',
            'head' => '<link rel="stylesheet" href="' . View::e(View::asset('/assets/sektorler.css')) . '">'
                . '<link rel="stylesheet" href="' . View::e(View::asset('/assets/onizleme.css')) . '">',
            'body' => View::render('preview-index', ['names' => Samples::names()])]);
        return;
    }
    if (!Samples::has($key)) {
        View::error(404, 'Böyle bir tasarım yok', 'Önizlemek istediğiniz sektörü listeden seçin.', true);
        return;
    }
    $profile = Samples::profile($key);
    $sector = Sectors::for($key);
    $root = '/' . $key;
    $page = ['sector' => $sector, 'brand' => $profile['business']['primaryColor'], 'siteName' => $profile['business']['name'], 'robots' => 'noindex'];
    $articles = Samples::articles($key);
    if ($rest !== '' && ($route = Pages::articleRoute($sector, '/' . $rest)) !== null && $articles !== []) {
        $article = null;
        if ($route['kind'] === 'article') {
            $found = array_values(array_filter($articles, static fn(array $a) => $a['url'] === $route['url']));
            if ($found === []) {
                View::error(404, 'Böyle bir yazı yok', 'Önizlemek istediğiniz yazıyı listeden seçin.', true);
                return;
            }
            $article = $found[0];
        }
        $r = Pages::renderArticles($article, $articles, $profile, Samples::content($key), $sector, true, $root, '');
        View::send(200, 'layout', $page + ['title' => $r['title'] . ' (önizleme)', 'description' => '', 'head' => Pages::script(), 'body' => $r['body']]);
        return;
    }
    if ($rest !== '') {
        // Hizmet ve ekip sayfalarının önizlemesi: boş saatler örnektir.
        $match = Pages::match($profile, $sector, '/' . $rest);
        if ($match === null) {
            View::error(404, 'Böyle bir sayfa yok', 'Önizlemek istediğiniz sayfayı tasarımın ana sayfasından seçin.', true);
            return;
        }
        $slotsFor = static fn(int $service, ?int $resource): array => View::sampleDays($profile['hours'], $profile['business']['timeZone'] ?? null);
        $r = Pages::render($match, $profile, Samples::content($key), $sector, true, $root, $slotsFor, '', null, $articles);
        View::send(200, 'layout', $page + ['title' => $r['title'] . ' (önizleme)', 'description' => '',
            'head' => Pages::script(), 'body' => $r['body']]);
        return;
    }
    $slotService = View::slotService($profile['services']);
    View::send(200, 'layout', [
        'title' => $profile['business']['name'] . ' · ' . $sector['label'] . ' tasarımı (önizleme)', 'description' => '', 'robots' => 'noindex',
        'sector' => $sector, 'brand' => $profile['business']['primaryColor'], 'siteName' => $profile['business']['name'], 'head' => Pages::script(),
        'body' => View::render('home', ['profile' => $profile, 'content' => Samples::content($key), 'gallery' => [], 'sector' => $sector,
            'photos' => Sectors::photos($key, ''), 'preview' => true, 'slotService' => $slotService,
            'links' => Pages::links($profile, $sector, $root, $articles), 'articles' => $articles,
            'nextSlot' => $slotService === null ? null : View::sampleSlot($profile['hours'], $profile['business']['timeZone'] ?? null)]),
    ]);
    return;
}

// İşletme sitesi başka sayfalarda çerçeve içine alınamaz (tıklama tuzağı). Caddy de X-Frame-Options gönderir; ama
// "onizleme." ile başlayan adlarda göndermez (sistemin önizleme adresi için), müşterinin onizleme.isletmem.com gibi
// kendi alan adı da korumasız kalmasın diye kural burada da konur.
header("Content-Security-Policy: frame-ancestors 'self'");

if ($site['canonicalHost'] !== $host) {
    header('Location: ' . Request::origin($_SERVER, $site['canonicalHost']) . Request::uri($_SERVER), true, 301);
    return;
}

$path = Request::path($_SERVER);
$method = $_SERVER['REQUEST_METHOD'] ?? 'GET';
$slug = $site['slug'];
$canonical = Request::origin($_SERVER, $site['canonicalHost']);

// Site yönetimi askıdaki işletmede de açıktır (içerik hazırlığı sürebilir).
if ($path === '/yonetim' || str_starts_with($path, '/yonetim/')) {
    (new Admin($site, ContentStore::fromEnvironment(), Media::fromEnvironment(), $api))->handle($method, $path);
    return;
}

if ($method !== 'GET' && $method !== 'HEAD') {
    header('Allow: GET, HEAD');
    View::error(405, 'İzin verilmeyen istek', 'Bu adres yalnızca görüntülenebilir.', true);
    return;
}

if ($path === '/robots.txt') {
    header('Content-Type: text/plain; charset=utf-8');
    echo "User-agent: *\nDisallow: /yonetim\n\nSitemap: {$canonical}/sitemap.xml\n";
    return;
}

// Galeri görseli: yalnızca bu işletmeye ait dosya sunulur.
// Küçük kopya (<ad>-k.webp) ve paylaşım kopyası (<ad>-p.jpg): asıl görsel bu işletmenin galerisindeyse sunulur.
if (preg_match('{^/medya/(([0-9a-f]{24})(?:\.(?:jpg|png|webp)|-k\.webp|-p\.jpg))$}', $path, $m)) {
    $copy = str_ends_with($m[1], '-k.webp') ? 'image/webp' : (str_ends_with($m[1], '-p.jpg') ? 'image/jpeg' : null);
    $type = $copy !== null ? (ContentStore::fromEnvironment()->findImageByStem($slug, $m[2]) !== null ? $copy : null)
        : ContentStore::fromEnvironment()->findImage($slug, $m[1]);
    $file = $type === null ? null : Media::fromEnvironment()->path($slug, $m[1]);
    if ($file === null) {
        View::error(404, 'Görsel bulunamadı', 'Bu görsel kaldırılmış olabilir.', true);
        return;
    }
    header('Content-Type: ' . $type);
    header('Content-Length: ' . filesize($file));
    header('Cache-Control: public, max-age=31536000, immutable');
    readfile($file);
    return;
}

if ($site['suspended']) {
    header('Retry-After: 3600');
    View::error(503, $site['name'], 'Bu sitenin online randevu hizmeti geçici olarak kullanılamıyor.');
    return;
}

try {
    $profile = $api->profile($slug);
} catch (ApiUnavailable $e) {
    error_log($e->getMessage());
    header('Retry-After: 60');
    View::error(503, 'Kısa bir bakım', 'Site birkaç dakika içinde yeniden açılacak. Lütfen biraz sonra tekrar deneyin.');
    return;
}
if ($profile === null) {
    View::error(404, 'Bu adreste bir site yok', 'Bu alan adı henüz bir işletmeye bağlanmamış.');
    return;
}

$b = $profile['business'];
$sector = Sectors::for((string) $b['theme']);

$store = ContentStore::fromEnvironment();
$articles = $store->articles($slug);

if ($path === '/sitemap.xml') {
    header('Content-Type: application/xml; charset=utf-8');
    echo '<?xml version="1.0" encoding="UTF-8"?>' . "\n"
        . '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">' . "\n"
        . '  <url><loc>' . View::e($canonical . '/') . "</loc></url>\n"
        . '  <url><loc>' . View::e($canonical . '/kvkk') . "</loc></url>\n";
    $pages = Pages::links($profile, $sector, '', $articles);
    foreach ([...array_values($pages['service']), ...array_values($pages['person'])] as $url) {
        echo '  <url><loc>' . View::e($canonical . $url) . "</loc></url>\n";
    }
    if ($pages['blog'] !== null) {
        echo '  <url><loc>' . View::e($canonical . $pages['blog']) . "</loc></url>\n";
    }
    foreach ($articles as $a) {
        echo '  <url><loc>' . View::e($canonical . $pages['article'][$a['id']]) . '</loc><lastmod>'
            . View::e(substr($a['updated_at'], 0, 10)) . "</lastmod></url>\n";
    }
    echo "</urlset>\n";
    return;
}

$content = $store->content($slug);
$gallery = Media::fromEnvironment()->withSizes($slug, $store->gallery($slug));
$common = ['sector' => $sector, 'brand' => $b['primaryColor'] ?? null, 'siteName' => $b['name']];

if ($path === '/kvkk') {
    View::send(200, 'layout', $common + [
        'title' => 'Kişisel verilerin korunması · ' . $b['name'], 'description' => '', 'canonical' => $canonical . '/kvkk',
        'body' => View::render('kvkk', ['profile' => $profile]),
    ]);
    return;
}

// Yazılar (/rehber, /rehber/<adres>): yalnızca yayımlanmış olanlar.
$route = Pages::articleRoute($sector, $path);
if ($route !== null && $articles !== []) {
    $article = $route['kind'] === 'article' ? $store->articleByUrl($slug, $route['url']) : null;
    if ($route['kind'] === 'article' && $article === null) {
        View::send(404, 'layout', $common + [
            'title' => 'Yazı bulunamadı · ' . $b['name'], 'description' => '', 'robots' => 'noindex',
            'body' => View::render('error', ['title' => 'Yazı bulunamadı', 'message' => 'Bu yazı kaldırılmış ya da adresi değişmiş olabilir.', 'home' => true]),
        ]);
        return;
    }
    $r = Pages::renderArticles($article, $articles, $profile, $content, $sector, false, '', $canonical, null, $gallery);
    $links = Pages::links($profile, $sector, '', $articles);
    View::send(200, 'layout', $common + [
        'title' => $r['title'], 'description' => $r['description'],
        'canonical' => $canonical . ($article !== null ? $links['article'][$article['id']] : $links['blog']),
        'image' => ($article['image'] ?? null) !== null ? $canonical . '/medya/' . Media::fromEnvironment()->share($slug, $article['image'])
            : ($r['image'] !== null ? $canonical . Sectors::shareImage($r['image']) : View::imageUrl($b['logoUrl'] ?? null)),
        'head' => $r['head'] . Pages::script(), 'body' => $r['body'],
    ]);
    return;
}

// Hizmet ve ekip sayfaları: önümüzdeki boş saatler takvimden (kısa önbellekli; alınamazsa sayfa onsuz çizilir).
$match = Pages::match($profile, $sector, $path);
if ($match !== null) {
    $tz = View::zone($b['timeZone'] ?? null);
    $slotsFor = static function (int $service, ?int $resource) use ($api, $slug, $tz): array {
        try {
            return $api->upcoming($slug, $service, $tz, $resource);
        } catch (\Throwable $e) {
            error_log('Boş saatler alınamadı: ' . $e->getMessage());
            return [];
        }
    };
    $r = Pages::render($match, $profile, $content, $sector, false, '', $slotsFor, $canonical, null, $articles, $gallery);
    $links = Pages::links($profile, $sector);
    $own = $links[$match['kind']][(int) $match['item']['id']];
    $cover = Sectors::photos($sector['key'], '')['cover'];
    View::send(200, 'layout', $common + [
        'title' => $r['title'], 'description' => $r['description'], 'canonical' => $canonical . $own,
        'image' => View::imageUrl($match['item']['photoUrl'] ?? null) ?? View::imageUrl($b['logoUrl'] ?? null) ?? ($cover !== null ? $canonical . Sectors::shareImage($cover) : null),
        'head' => $r['head'] . Pages::script(), 'body' => $r['body'],
    ]);
    return;
}

if ($path !== '/') {
    View::send(404, 'layout', $common + [
        'title' => 'Sayfa bulunamadı · ' . $b['name'], 'description' => '', 'robots' => 'noindex',
        'body' => View::render('error', ['title' => 'Sayfa bulunamadı', 'message' => 'Aradığınız sayfa bu sitede yok.', 'home' => true]),
    ]);
    return;
}

// En yakın boş saat: randevu takviminden (kısa önbellekli). Alınamazsa sayfa onsuz çizilir.
$slotService = View::slotService($profile['services']);
$nextSlot = null;
if ($slotService !== null) {
    try {
        $nextSlot = $api->nextSlot($slug, (int) $slotService['id'], View::zone($b['timeZone'] ?? null));
    } catch (\Throwable $e) {
        error_log('En yakın boş saat alınamadı: ' . $e->getMessage());
    }
}
$photos = Sectors::photos($sector['key'], '');
$image = View::imageUrl($b['logoUrl'] ?? null) ?? ($gallery !== [] ? $canonical . '/medya/' . Media::fromEnvironment()->share($slug, $gallery[0]['file']) : null)
    ?? ($photos['cover'] !== null ? $canonical . Sectors::shareImage($photos['cover']) : null);
$description = $content['seo_description'] !== '' ? $content['seo_description']
    : ($content['tagline'] !== '' ? $content['tagline'] : $b['name'] . ' · ' . $sector['tagline']);
$title = $b['name'] . ($content['tagline'] !== '' ? ' · ' . $content['tagline'] : ' · Online randevu');

View::send(200, 'layout', $common + [
    'title' => mb_strimwidth($title, 0, 70, '…'),
    'description' => $description,
    'canonical' => $canonical . '/',
    'image' => $image,
    'head' => View::jsonLd($profile, $content, $sector, $canonical . '/', $image) . Pages::script(),
    'body' => View::render('home', ['profile' => $profile, 'content' => $content, 'gallery' => $gallery, 'sector' => $sector,
        'photos' => $photos, 'slotService' => $slotService, 'nextSlot' => $nextSlot,
        'links' => Pages::links($profile, $sector, '', $articles), 'articles' => $articles]),
]);
