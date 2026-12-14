<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * OpenSlot API istemcisi. Tek veri kaynağı OpenSlot'tur: işletme adı, hizmetler, fiyatlar, saatler buradan okunur,
 * sitede kopyası tutulmaz.
 *
 * Yanıtlar kısa süre dosyada önbelleğe alınır. API geçici olarak ulaşılamazsa son bilinen yanıt (en çok 1 gün)
 * kullanılır; böylece OpenSlot güncellenirken ya da yeniden başlarken siteler açık kalır.
 */
final class OpenSlotClient
{
    private const FRESH_SECONDS = 60;
    private const NOT_FOUND_SECONDS = 30;
    private const STALE_SECONDS = 86400;

    public function __construct(
        private readonly string $baseUrl,
        private readonly string $cacheDir,
        private readonly ?string $clientIp = null,
    ) {
    }

    public static function fromEnvironment(?string $clientIp): self
    {
        $base = getenv('OPENSLOT_API_INTERNAL') ?: 'http://api:8080';
        $cache = getenv('OPENSLOT_CACHE_DIR') ?: dirname(__DIR__) . '/var/cache';
        return new self(rtrim($base, '/'), $cache, $clientIp);
    }

    /**
     * Alan adına bağlı işletme. Bilinmeyen alan adında null.
     *
     * @return array{slug:string,name:string,suspended:bool,host:string,kind:string,canonicalHost:string}|null
     * @throws ApiUnavailable API'ye ulaşılamıyor ve önbellekte yanıt yok
     */
    public function resolveSite(string $host): ?array
    {
        return $this->cachedGet('/api/sites/resolve?host=' . rawurlencode($host));
    }

    /** @return array<string,mixed>|null */
    private function cachedGet(string $path): ?array
    {
        $file = $this->cacheDir . '/' . sha1($path) . '.json';
        $cached = $this->readCache($file);
        $age = $cached === null ? PHP_INT_MAX : time() - $cached['at'];
        $ttl = $cached !== null && $cached['status'] === 404 ? self::NOT_FOUND_SECONDS : self::FRESH_SECONDS;
        if ($cached !== null && $age < $ttl) {
            return $cached['data'];
        }

        $response = $this->get($path);
        if ($response === null) {
            // API'ye ulaşılamadı: son bilinen yanıt yeterince yeniyse onu kullan.
            if ($cached !== null && $age < self::STALE_SECONDS) {
                return $cached['data'];
            }
            throw new ApiUnavailable('OpenSlot API yanıt vermiyor: ' . $path);
        }

        [$status, $data] = $response;
        $this->writeCache($file, ['at' => time(), 'status' => $status, 'data' => $data]);
        return $data;
    }

    /** @return array{0:int,1:array<string,mixed>|null}|null 200 → veri, 404 → null, diğerleri/ağ hatası → null (ulaşılamadı) */
    private function get(string $path): ?array
    {
        $headers = ['Accept: application/json'];
        // Hız sınırı ziyaretçinin IP'sine göre işlesin (API bu kapsayıcının ağını ters vekil olarak tanır).
        if ($this->clientIp !== null) {
            $headers[] = 'X-Forwarded-For: ' . $this->clientIp;
        }
        $context = stream_context_create(['http' => [
            'method' => 'GET',
            'header' => implode("\r\n", $headers),
            'timeout' => 5,
            'ignore_errors' => true,
        ]]);

        $body = @file_get_contents($this->baseUrl . $path, false, $context);
        if ($body === false || !isset($http_response_header[0])) {
            return null;
        }
        if (!preg_match('{^HTTP/\S+\s+(\d{3})}', $http_response_header[0], $m)) {
            return null;
        }
        $status = (int) $m[1];
        if ($status === 404) {
            return [404, null];
        }
        if ($status !== 200) {
            return null;
        }
        $data = json_decode($body, true);
        return is_array($data) ? [200, $data] : null;
    }

    /** @return array{at:int,status:int,data:array<string,mixed>|null}|null */
    private function readCache(string $file): ?array
    {
        $raw = @file_get_contents($file);
        if ($raw === false) {
            return null;
        }
        $entry = json_decode($raw, true);
        return is_array($entry) && isset($entry['at'], $entry['status']) ? $entry : null;
    }

    /** @param array<string,mixed> $entry */
    private function writeCache(string $file, array $entry): void
    {
        if (!is_dir($this->cacheDir)) {
            @mkdir($this->cacheDir, 0700, true);
        }
        // Önce geçici dosyaya yazılır, sonra yer değiştirilir: aynı anda okuyan istek yarım dosya görmez.
        $tmp = $file . '.' . bin2hex(random_bytes(4));
        if (@file_put_contents($tmp, json_encode($entry, JSON_UNESCAPED_UNICODE)) !== false) {
            @rename($tmp, $file);
        }
    }
}

final class ApiUnavailable extends \RuntimeException
{
}
