<?php
declare(strict_types=1);

/*
 * İşletme siteleri: tek giriş noktası. Caddy, tanıdığı her alan adının isteğini buraya iletir.
 *  1) Alan adından işletme bulunur (OpenSlot API, önbellekli).
 *  2) Esas adres farklıysa (www'li adres, alt alan adı) kalıcı yönlendirme yapılır.
 *  3) Sayfa çizilir. Sektör şablonları (Aşama 3) bu çekirdeğin üzerine gelir.
 */

use OpenSlot\Sites\ApiUnavailable;
use OpenSlot\Sites\OpenSlotClient;
use OpenSlot\Sites\Request;

require dirname(__DIR__) . '/src/OpenSlotClient.php';
require dirname(__DIR__) . '/src/Request.php';
require dirname(__DIR__) . '/src/View.php';

header('X-Content-Type-Options: nosniff');

$host = Request::host($_SERVER);
if ($host === '') {
    View::error(400, 'Geçersiz adres', 'İstek bir alan adı içermiyor.');
    return;
}

try {
    $site = OpenSlotClient::fromEnvironment(Request::clientIp($_SERVER))->resolveSite($host);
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

if ($site['suspended']) {
    header('Retry-After: 3600');
    View::error(503, $site['name'], 'Bu sitenin online randevu hizmeti geçici olarak kullanılamıyor.');
    return;
}

if (Request::path($_SERVER) !== '/') {
    View::error(404, 'Sayfa bulunamadı', 'Aradığınız sayfa bu sitede yok.', $site);
    return;
}

View::home($site);
