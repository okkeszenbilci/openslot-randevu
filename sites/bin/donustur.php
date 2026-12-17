<?php
declare(strict_types=1);

/**
 * Eski galeri yüklemelerini yeni biçime getirir (tek seferlik; tekrar çalıştırmak zararsızdır).
 *
 *  - JPEG/PNG ya da uzun kenarı 2000 pikselden büyük görsel: küçültülür ve WebP olarak kaydedilir (aynı ad, .webp).
 *    Galeri kaydı ve o görseli kullanan yazılar yeni adla güncellenir, eski dosya silinir.
 *  - Her görselin küçük kopyası (<ad>-k.webp) yoksa üretilir.
 *
 * Varsayılan: yalnızca rapor (hiçbir şey değişmez). Uygulamak için --uygula. Önce yedek alın (deploy/yedekle.sh).
 * Canlıda: docker compose -f docker-compose.prod.yml exec sites php bin/donustur.php [--uygula]
 *
 * Not: eski yüklemelerde telefonun yön bilgisi kaydedilirken silindiği için yan duran fotoğraflar burada
 * düzeltilemez; işletme o fotoğrafı yeniden yüklemelidir.
 */

spl_autoload_register(static function (string $class): void {
    if (str_starts_with($class, 'OpenSlot\\Sites\\')) {
        require dirname(__DIR__) . '/src/' . substr($class, 15) . '.php';
    }
});

use OpenSlot\Sites\ContentStore;
use OpenSlot\Sites\Media;

if (PHP_SAPI !== 'cli') {
    exit(1);
}
$apply = in_array('--uygula', $argv, true);
if (!function_exists('imagewebp')) {
    fwrite(STDERR, "Bu PHP'de gd yok: sites kalıbı yeniden derlenmeli (docker compose ... up -d --build).\n");
    exit(1);
}
ini_set('memory_limit', '512M');

$store = ContentStore::fromEnvironment();
$media = Media::fromEnvironment();
$kb = static fn(int $b): string => number_format($b / 1024, 0, ',', '.') . ' KB';
$before = $after = 0;
$stats = ['donusen' => 0, 'kucuk' => 0, 'ayni' => 0, 'eksik' => 0, 'hata' => 0];

echo $apply ? "UYGULANIYOR\n\n" : "DENEME (hiçbir şey değişmez; uygulamak için --uygula)\n\n";
foreach ($store->gallerySlugs() as $slug) {
    foreach ($store->gallery($slug) as $g) {
        $file = $g['file'];
        $path = $media->path($slug, $file);
        if ($path === null) {
            echo "  {$slug}/{$file}: dosya yok, atlandı\n";
            $stats['eksik']++;
            continue;
        }
        $info = @getimagesize($path);
        $size = (int) filesize($path);
        $before += $size;
        if ($info === false) {
            echo "  {$slug}/{$file}: okunamadı, atlandı\n";
            $stats['hata']++;
            $after += $size;
            continue;
        }
        $isWebp = str_ends_with($file, '.webp');
        $needs = !$isWebp || max($info[0], $info[1]) > Media::MAX_EDGE;
        $out = $needs ? Media::optimize((string) file_get_contents($path), (int) $info[0], (int) $info[1], $info[2]) : null;
        $target = $file;
        if ($out !== null) {
            $target = substr($file, 0, 24) . '.webp';
            echo "  {$slug}/{$file} ({$info[0]}×{$info[1]}, {$kb($size)}) → {$target} ({$kb(strlen($out))})\n";
            $after += strlen($out);
            $stats['donusen']++;
            if ($apply) {
                $tmp = dirname($path) . '/.' . $target . '.tmp';
                if (file_put_contents($tmp, $out, LOCK_EX) === false || !rename($tmp, dirname($path) . '/' . $target)) {
                    @unlink($tmp);
                    echo "    HATA: yazılamadı\n";
                    $stats['hata']++;
                    continue;
                }
                if ($target !== $file) {
                    if (!$store->replaceImageFile($slug, $file, $target, 'image/webp')) {
                        @unlink(dirname($path) . '/' . $target);
                        echo "    HATA: kayıt güncellenemedi, eski dosya korundu\n";
                        $stats['hata']++;
                        continue;
                    }
                    @unlink($path);
                }
            }
        } else {
            $after += $size;
            $stats['ayni']++;
        }
        $hasThumb = is_file(dirname($path) . '/' . Media::thumbName($target));
        if (!$hasThumb && max($info[0], $info[1]) > Media::THUMB_EDGE) {
            if ($apply && $media->makeThumb($slug, $target)) {
                $stats['kucuk']++;
            } elseif (!$apply) {
                $stats['kucuk']++;
            }
        }
    }
}
printf("\nDönüştürülen: %d, olduğu gibi kalan: %d, küçük kopya%s: %d, eksik dosya: %d, hata: %d\n",
    $stats['donusen'], $stats['ayni'], $apply ? ' üretilen' : ' üretilecek', $stats['kucuk'], $stats['eksik'], $stats['hata']);
printf("Galeri boyutu: %s → %s\n", $kb($before), $kb($after));
exit($stats['hata'] === 0 ? 0 : 1);
