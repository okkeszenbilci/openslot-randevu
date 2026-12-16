<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * Galeri görselleri: doğrulama, meta veri temizliği ve diskte saklama.
 *
 * Tür, dosya adına ya da tarayıcının söylediğine değil içeriğin kendisine bakılarak belirlenir (JPEG, PNG, WebP).
 * Telefonla çekilen fotoğraflarda çekim yerinin GPS koordinatı bulunabilir: EXIF/XMP meta verisi kaydetmeden önce
 * silinir, görüntü verisine dokunulmaz.
 */
final class Media
{
    public const MAX_BYTES = 5 * 1024 * 1024;
    private const MAX_PIXELS = 8000;
    private const TYPES = [IMAGETYPE_JPEG => ['image/jpeg', 'jpg'], IMAGETYPE_PNG => ['image/png', 'png'], IMAGETYPE_WEBP => ['image/webp', 'webp']];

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

        $dir = $this->dir($slug);
        if (!is_dir($dir)) {
            mkdir($dir, 0750, true);
        }
        $file = bin2hex(random_bytes(12)) . '.' . $ext;
        if (file_put_contents($dir . '/' . $file, $clean, LOCK_EX) === false) {
            throw new \RuntimeException('Görsel kaydedilemedi.');
        }
        return ['file' => $file, 'content_type' => $contentType];
    }

    /**
     * Galeri kayıtlarına görselin piksel boyutunu ekler (w, h). Okunamayan dosyada boyut eklenmez.
     *
     * @param list<array{file:string}> $gallery
     * @return list<array{file:string,w?:int,h?:int}>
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
        }
        unset($g);
        return $gallery;
    }

    public function path(string $slug, string $file): ?string
    {
        // Dosya adı yalnızca bizim ürettiğimiz biçimde olabilir: dizin dışına çıkılamaz.
        if (!preg_match('{^[0-9a-f]{24}\.(jpg|png|webp)$}', $file)) {
            return null;
        }
        $path = $this->dir($slug) . '/' . $file;
        return is_file($path) ? $path : null;
    }

    public function delete(string $slug, string $file): void
    {
        $path = $this->path($slug, $file);
        if ($path !== null) {
            @unlink($path);
        }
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
