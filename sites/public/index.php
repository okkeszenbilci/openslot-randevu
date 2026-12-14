<?php
declare(strict_types=1);

/*
 * İşletme siteleri: tek giriş noktası. Caddy, tanıdığı her alan adının isteğini buraya iletir.
 *  1) Alan adından işletme bulunur (OpenSlot API, önbellekli).
 *  2) Esas adres farklıysa (www'li adres, alt alan adı) kalıcı yönlendirme yapılır.
 *  3) İstenen sayfa çizilir: ana sayfa, KVKK, galeri görseli, sitemap, robots ya da site yönetimi.
 */

use OpenSlot\Sites\Admin;
use OpenSlot\Sites\ApiUnavailable;
use OpenSlot\Sites\ContentStore;
use OpenSlot\Sites\Media;
use OpenSlot\Sites\OpenSlotClient;
use OpenSlot\Sites\Request;
use OpenSlot\Sites\Sectors;
use OpenSlot\Sites\View;

foreach (['OpenSlotClient', 'Request', 'View', 'Sectors', 'ContentStore', 'Media', 'Admin'] as $class) {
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

if ($site['canonicalHost'] !== $host) {
    header('Location: https://' . $site['canonicalHost'] . Request::uri($_SERVER), true, 301);
    return;
}

$path = Request::path($_SERVER);
$method = $_SERVER['REQUEST_METHOD'] ?? 'GET';
$slug = $site['slug'];
$canonical = 'https://' . $site['canonicalHost'];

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
if (preg_match('{^/medya/([0-9a-f]{24}\.(?:jpg|png|webp))$}', $path, $m)) {
    $type = ContentStore::fromEnvironment()->findImage($slug, $m[1]);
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

if ($path === '/sitemap.xml') {
    header('Content-Type: application/xml; charset=utf-8');
    echo '<?xml version="1.0" encoding="UTF-8"?>' . "\n"
        . '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">' . "\n"
        . '  <url><loc>' . View::e($canonical . '/') . "</loc></url>\n"
        . '  <url><loc>' . View::e($canonical . '/kvkk') . "</loc></url>\n"
        . "</urlset>\n";
    return;
}

$store = ContentStore::fromEnvironment();
$content = $store->content($slug);
$common = ['theme' => $sector['css'], 'sectorKey' => preg_replace('{[^a-z0-9-]}', '', (string) $b['theme']), 'brand' => $b['primaryColor'] ?? null, 'siteName' => $b['name']];

if ($path === '/kvkk') {
    View::send(200, 'layout', $common + [
        'title' => 'Kişisel verilerin korunması · ' . $b['name'], 'description' => '', 'canonical' => $canonical . '/kvkk',
        'body' => View::render('kvkk', ['profile' => $profile]),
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

$gallery = $store->gallery($slug);
$image = View::imageUrl($b['logoUrl'] ?? null) ?? ($gallery !== [] ? $canonical . '/medya/' . $gallery[0]['file'] : null);
$description = $content['seo_description'] !== '' ? $content['seo_description']
    : ($content['tagline'] !== '' ? $content['tagline'] : $b['name'] . ' · ' . $sector['tagline']);
$title = $b['name'] . ($content['tagline'] !== '' ? ' · ' . $content['tagline'] : ' · Online randevu');

View::send(200, 'layout', $common + [
    'title' => mb_strimwidth($title, 0, 70, '…'),
    'description' => $description,
    'canonical' => $canonical . '/',
    'image' => $image,
    'head' => View::jsonLd($profile, $content, $sector, $canonical . '/', $image),
    'body' => View::render('home', ['profile' => $profile, 'content' => $content, 'gallery' => $gallery, 'sector' => $sector]),
]);
