<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * Galeri görselleri: doğrulama, meta veri temizliği, küçültme ve diskte saklama.
 *
 * Tür, dosya adına ya da tarayıcının söylediğine değil içeriğin kendisine bakılarak belirlenir (JPEG, PNG, WebP).
 * Telefonla çekilen fotoğraflarda çekim yerinin GPS koordinatı bulunabilir: EXIF/XMP meta verisi kaydetmeden önce
 * silinir. Ardından (PHP'de gd varsa) görsel, telefonun kaydettiği yöne çevrilir, uzun kenarı en fazla 2000 piksele
 * küçültülür ve WebP olarak saklanır: telefondan yüklenen 4 MB'lık fotoğraf sitede birkaç yüz KB'a iner.
 * gd yoksa ya da görsel çözülemezse (çok büyük, hareketli WebP) temizlenmiş özgün dosya saklanır.
 */
final class Media
{
    public const MAX_BYTES = 5 * 1024 * 1024;
    private const MAX_PIXELS = 8000;
    private const TYPES = [IMAGETYPE_JPEG => ['image/jpeg', 'jpg'], IMAGETYPE_PNG => ['image/png', 'png'], IMAGETYPE_WEBP => ['image/webp', 'webp']];
    /** Sitede gösterilen en uzun kenar (tam ekran açılış için yeterli). */
    public const MAX_EDGE = 2000;
    /** Küçük kopya (<ad>-k.webp): galeri kareleri, fotoğraf bandı, kartlar; ekranda küçük gösterilen yerler. */
    public const THUMB_EDGE = 1200;
    /** Paylaşım kopyası (<ad>-p.jpg): WhatsApp gibi uygulamaların bağlantı önizlemesi için küçük JPEG. */
    public const SHARE_EDGE = 1200;
    private const SHARE_QUALITY = 78;
    /** Bundan büyük görsel belleğe açılmaz (yaklaşık 50 MP; açmak için ~250 MB gerekir), özgün dosya saklanır. */
    private const MAX_DECODE_PIXELS = 50_000_000;
    private const WEBP_QUALITY = 82;

    public function __construct(private readonly string $root)
    {
    }

    public static function fromEnvironment(): self
    {
        return new self(getenv('OPENSLOT_UPLOADS_DIR') ?: dirname(__DIR__) . '/var/uploads');
    }

    /**
     * Yüklenen dosyayı doğrular, temizler ve saklar.
     *
     * @return array{file:string,content_type:string}
     * @throws \InvalidArgumentException Türkçe, kullanıcıya gösterilebilir mesajla
     */
    public function store(string $slug, string $tmpPath, int $size): array
    {
        if ($size <= 0 || !is_file($tmpPath)) {
            throw new \InvalidArgumentException('Dosya yüklenemedi.');
        }
        if ($size > self::MAX_BYTES) {
            throw new \InvalidArgumentException('Görsel en fazla 5 MB olabilir.');
        }
        $info = @getimagesize($tmpPath);
        if ($info === false || !isset(self::TYPES[$info[2]])) {
            throw new \InvalidArgumentException('Yalnızca JPEG, PNG ya da WebP görsel yüklenebilir.');
        }
        if ($info[0] < 1 || $info[1] < 1 || $info[0] > self::MAX_PIXELS || $info[1] > self::MAX_PIXELS) {
            throw new \InvalidArgumentException('Görselin kenarları en fazla 8000 piksel olabilir.');
        }
        [$contentType, $ext] = self::TYPES[$info[2]];

        $data = (string) file_get_contents($tmpPath);
        $clean = match ($info[2]) {
            IMAGETYPE_JPEG => self::stripJpeg($data),
            IMAGETYPE_PNG => self::stripPng($data),
            IMAGETYPE_WEBP => self::stripWebp($data),
        };
        if ($clean === null) {
            throw new \InvalidArgumentException('Görsel dosyası bozuk görünüyor.');
        }
        $orientation = $info[2] === IMAGETYPE_JPEG ? self::jpegOrientation($data) : 1;
        $optimized = self::optimize($clean, (int) $info[0], (int) $info[1], $info[2], $orientation);
        if ($optimized !== null) {
            [$clean, $contentType, $ext] = [$optimized, 'image/webp', 'webp'];
        }

        $dir = $this->dir($slug);
        if (!is_dir($dir)) {
            mkdir($dir, 0750, true);
        }
        $file = bin2hex(random_bytes(12)) . '.' . $ext;
        if (file_put_contents($dir . '/' . $file, $clean, LOCK_EX) === false) {
            throw new \RuntimeException('Görsel kaydedilemedi.');
        }
        $this->makeThumb($slug, $file);
        return ['file' => $file, 'content_type' => $contentType];
    }

    /** Küçük kopyanın dosya adı: abc….webp / .jpg / .png → abc…-k.webp */
    public static function thumbName(string $file): string
    {
        return substr($file, 0, 24) . '-k.webp';
    }

    /**
     * Görselin küçük kopyasını üretir (uzun kenarı THUMB_EDGE'den büyükse; gd gerekir). Üretildiyse ya da zaten
     * varsa true.
     */
    public function makeThumb(string $slug, string $file): bool
    {
        $src = $this->path($slug, $file);
        if ($src === null || !preg_match('{^[0-9a-f]{24}\.(jpg|png|webp)$}', $file)) {
            return false;
        }
        $target = $this->dir($slug) . '/' . self::thumbName($file);
        if (is_file($target)) {
            return true;
        }
        $info = @getimagesize($src);
        if ($info === false || max($info[0], $info[1]) <= self::THUMB_EDGE) {
            return false;
        }
        $out = self::optimize((string) file_get_contents($src), (int) $info[0], (int) $info[1], $info[2], 1, self::THUMB_EDGE);
        return $out !== null && file_put_contents($target, $out, LOCK_EX) !== false;
    }

    /** Paylaşım kopyasının dosya adı: abc….webp → abc…-p.jpg */
    public static function shareName(string $file): string
    {
        return substr($file, 0, 24) . '-p.jpg';
    }

    /**
     * Görselin paylaşım önizlemesi için küçük JPEG kopyası; ilk istendiğinde üretilir, sonra diskten okunur.
     * Dosya adını döndürür; üretilemezse (gd yok, görsel çözülemedi) özgün dosyanın adını.
     */
    public function share(string $slug, string $file): string
    {
        $src = $this->path($slug, $file);
        if ($src === null || !preg_match('{^[0-9a-f]{24}\.(jpg|png|webp)$}', $file)) {
            return $file;
        }
        $target = $this->dir($slug) . '/' . self::shareName($file);
        if (is_file($target)) {
            return self::shareName($file);
        }
        $info = @getimagesize($src);
        if ($info === false || !function_exists('imagejpeg') || $info[0] * $info[1] > self::MAX_DECODE_PIXELS) {
            return $file;
        }
        $limit = ini_get('memory_limit');
        ini_set('memory_limit', '384M');
        try {
            $im = @imagecreatefromstring((string) file_get_contents($src));
            if ($im === false) {
                return $file;
            }
            [$sw, $sh] = [imagesx($im), imagesy($im)];
            $k = min(1, self::SHARE_EDGE / max($sw, $sh));
            [$dw, $dh] = [max(1, (int) round($sw * $k)), max(1, (int) round($sh * $k))];
            // JPEG'de saydamlık yoktur: saydam yerler siyah değil beyaz çıksın.
            $dst = imagecreatetruecolor($dw, $dh);
            imagefill($dst, 0, 0, imagecolorallocate($dst, 255, 255, 255));
            imagecopyresampled($dst, $im, 0, 0, 0, 0, $dw, $dh, $sw, $sh);
            imagedestroy($im);
            ob_start();
            $ok = imagejpeg($dst, null, self::SHARE_QUALITY);
            $out = (string) ob_get_clean();
            imagedestroy($dst);
            // Önce geçici ada yazılır: aynı anda gelen istek yarım dosya görmez.
            $tmp = $target . '.' . bin2hex(random_bytes(4));
            if (!$ok || $out === '' || @file_put_contents($tmp, $out) === false || !@rename($tmp, $target)) {
                @unlink($tmp);
                return $file;
            }
            return self::shareName($file);
        } finally {
            ini_set('memory_limit', (string) $limit);
        }
    }

    /**
     * Galeri kayıtlarına görselin piksel boyutunu ekler (w, h). Okunamayan dosyada boyut eklenmez.
     *
     * @param list<array{file:string}> $gallery
     * Küçük kopyası varsa adı da eklenir (thumb).
     *
     * @return list<array{file:string,w?:int,h?:int,thumb?:string}>
     */
    public function withSizes(string $slug, array $gallery): array
    {
        foreach ($gallery as &$g) {
            $path = $this->path($slug, $g['file']);
            $info = $path !== null ? @getimagesize($path) : false;
            if ($info !== false) {
                $g['w'] = (int) $info[0];
                $g['h'] = (int) $info[1];
            }
            if ($path !== null && is_file($this->dir($slug) . '/' . self::thumbName($g['file']))) {
                $g['thumb'] = self::thumbName($g['file']);
            }
        }
        unset($g);
        return $gallery;
    }

    public function path(string $slug, string $file): ?string
    {
        // Dosya adı yalnızca bizim ürettiğimiz biçimde olabilir: dizin dışına çıkılamaz.
        if (!preg_match('{^[0-9a-f]{24}(\.(jpg|png|webp)|-k\.webp|-p\.jpg)$}', $file)) {
            return null;
        }
        $path = $this->dir($slug) . '/' . $file;
        return is_file($path) ? $path : null;
    }

    public function delete(string $slug, string $file): void
    {
        foreach ([$file, self::thumbName($file), self::shareName($file)] as $f) {
            $path = $this->path($slug, $f);
            if ($path !== null) {
                @unlink($path);
            }
        }
    }

    /**
     * Görseli yönüne çevirir, gerekirse küçültür ve WebP'ye dönüştürür. Değişiklik gerekmiyorsa, gd yoksa ya da
     * görsel çözülemezse null (özgün dosya saklanır).
     */
    public static function optimize(string $data, int $w, int $h, int $type, int $orientation = 1, int $maxEdge = self::MAX_EDGE): ?string
    {
        if (!function_exists('imagewebp') || $w * $h > self::MAX_DECODE_PIXELS) {
            return null;
        }
        $resize = max($w, $h) > $maxEdge;
        $rotate = $orientation >= 2 && $orientation <= 8;
        if (!$resize && !$rotate && $type === IMAGETYPE_WEBP) {
            return null;
        }
        $limit = ini_get('memory_limit');
        ini_set('memory_limit', '384M');
        try {
            $im = @imagecreatefromstring($data);
            if ($im === false) {
                return null;
            }
            if (!imageistruecolor($im)) {
                imagepalettetotruecolor($im);
            }
            if ($rotate) {
                $im = self::orient($im, $orientation);
            }
            if ($resize) {
                $sw = imagesx($im);
                $sh = imagesy($im);
                $k = $maxEdge / max($sw, $sh);
                $dw = max(1, (int) round($sw * $k));
                $dh = max(1, (int) round($sh * $k));
                $dst = imagecreatetruecolor($dw, $dh);
                imagealphablending($dst, false);
                imagesavealpha($dst, true);
                imagefill($dst, 0, 0, imagecolorallocatealpha($dst, 0, 0, 0, 127));
                imagecopyresampled($dst, $im, 0, 0, 0, 0, $dw, $dh, $sw, $sh);
                imagedestroy($im);
                $im = $dst;
            }
            imagesavealpha($im, true);
            ob_start();
            $ok = imagewebp($im, null, self::WEBP_QUALITY);
            $out = (string) ob_get_clean();
            imagedestroy($im);
            if (!$ok || $out === '') {
                return null;
            }
            // Yalnızca biçim değişecekse ve WebP daha büyük çıktıysa özgün dosya daha iyidir.
            return !$resize && !$rotate && strlen($out) >= strlen($data) ? null : $out;
        } finally {
            ini_set('memory_limit', (string) $limit);
        }
    }

    /** EXIF yön değerine (2–8) göre görseli dik konuma getirir. */
    private static function orient(\GdImage $im, int $o): \GdImage
    {
        // imagerotate saat yönünün tersine döndürür: 270 = saat yönünde 90 derece.
        $turn = [3 => 180, 5 => 270, 6 => 270, 7 => 90, 8 => 90][$o] ?? 0;
        if ($turn !== 0) {
            $r = imagerotate($im, $turn, 0);
            if ($r !== false) {
                imagedestroy($im);
                $im = $r;
            }
        }
        match ($o) {
            2, 5, 7 => imageflip($im, IMG_FLIP_HORIZONTAL),
            4 => imageflip($im, IMG_FLIP_VERTICAL),
            default => null,
        };
        return $im;
    }

    /** JPEG'in EXIF yön etiketi (1–8); yoksa ya da okunamazsa 1. Meta veri silinmeden önce okunur. */
    public static function jpegOrientation(string $d): int
    {
        if (!str_starts_with($d, "\xFF\xD8")) {
            return 1;
        }
        $i = 2;
        $len = strlen($d);
        while ($i + 4 <= $len && $d[$i] === "\xFF") {
            $marker = ord($d[$i + 1]);
            if ($marker === 0xDA) {
                break;
            }
            $size = unpack('n', substr($d, $i + 2, 2))[1];
            if ($size < 2 || $i + 2 + $size > $len) {
                break;
            }
            if ($marker === 0xE1 && substr($d, $i + 4, 6) === "Exif\0\0") {
                $t = substr($d, $i + 10, $size - 8);
                $le = substr($t, 0, 2) === 'II';
                if (!$le && substr($t, 0, 2) !== 'MM') {
                    return 1;
                }
                $u16 = static fn(int $p) => $p + 2 <= strlen($t) ? unpack($le ? 'v' : 'n', substr($t, $p, 2))[1] : null;
                $u32 = static fn(int $p) => $p + 4 <= strlen($t) ? unpack($le ? 'V' : 'N', substr($t, $p, 4))[1] : null;
                $ifd = $u32(4);
                $n = $ifd === null ? null : $u16($ifd);
                for ($k = 0; $n !== null && $k < $n; $k++) {
                    $e = $ifd + 2 + 12 * $k;
                    if ($u16($e) === 0x0112) {
                        $v = $u16($e + 8);
                        return $v !== null && $v >= 1 && $v <= 8 ? $v : 1;
                    }
                }
                return 1;
            }
            $i += 2 + $size;
        }
        return 1;
    }

    private function dir(string $slug): string
    {
        return $this->root . '/' . preg_replace('{[^a-z0-9-]}', '', $slug);
    }

    /** JPEG: APP1 (EXIF, XMP) ve APP13 (IPTC) bölümleri atlanır. */
    public static function stripJpeg(string $d): ?string
    {
        if (!str_starts_with($d, "\xFF\xD8")) {
            return null;
        }
        $out = "\xFF\xD8";
        $i = 2;
        $len = strlen($d);
        while ($i + 4 <= $len) {
            if ($d[$i] !== "\xFF") {
                return null;
            }
            $marker = ord($d[$i + 1]);
            if ($marker === 0xDA) { // Tarama başlangıcı: geri kalanı görüntü verisi.
                return $out . substr($d, $i);
            }
            $size = unpack('n', substr($d, $i + 2, 2))[1];
            if ($size < 2 || $i + 2 + $size > $len) {
                return null;
            }
            if ($marker !== 0xE1 && $marker !== 0xED) {
                $out .= substr($d, $i, 2 + $size);
            }
            $i += 2 + $size;
        }
        return null;
    }

    /** PNG: eXIf, tEXt, zTXt, iTXt parçaları atlanır. */
    public static function stripPng(string $d): ?string
    {
        if (!str_starts_with($d, "\x89PNG\r\n\x1A\n")) {
            return null;
        }
        $out = substr($d, 0, 8);
        $i = 8;
        $len = strlen($d);
        while ($i + 12 <= $len) {
            $size = unpack('N', substr($d, $i, 4))[1];
            $type = substr($d, $i + 4, 4);
            if ($i + 12 + $size > $len) {
                return null;
            }
            if (!in_array($type, ['eXIf', 'tEXt', 'zTXt', 'iTXt'], true)) {
                $out .= substr($d, $i, 12 + $size);
            }
            $i += 12 + $size;
            if ($type === 'IEND') {
                return $out;
            }
        }
        return null;
    }

    /** WebP: EXIF ve XMP parçaları atlanır, VP8X bayrakları ve RIFF boyutu düzeltilir. */
    public static function stripWebp(string $d): ?string
    {
        if (strlen($d) < 12 || !str_starts_with($d, 'RIFF') || substr($d, 8, 4) !== 'WEBP') {
            return null;
        }
        $body = '';
        $i = 12;
        $len = strlen($d);
        while ($i + 8 <= $len) {
            $type = substr($d, $i, 4);
            $size = unpack('V', substr($d, $i + 4, 4))[1];
            $padded = $size + ($size & 1);
            if ($i + 8 + $size > $len) {
                return null;
            }
            $chunk = substr($d, $i, 8 + min($padded, $len - $i - 8));
            if ($type === 'VP8X' && $size >= 1) {
                $chunk[8] = chr(ord($chunk[8]) & ~0x0C); // EXIF (0x08) ve XMP (0x04) bayrakları
            }
            if ($type !== 'EXIF' && $type !== 'XMP ') {
                $body .= $chunk;
            }
            $i += 8 + $padded;
        }
        return 'RIFF' . pack('V', 4 + strlen($body)) . 'WEBP' . $body;
    }
}
