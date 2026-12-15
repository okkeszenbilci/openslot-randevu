<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * OpenSlot API istemcisi. Tek veri kaynağı OpenSlot'tur: işletme adı, hizmetler, fiyatlar, ekip ve saatler buradan
 * okunur, sitede kopyası tutulmaz.
 *
 * Okuma yanıtları kısa süre dosyada önbelleğe alınır. API geçici olarak ulaşılamazsa son bilinen yanıt (en çok 1 gün)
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

    /**
     * Sitenin içeriği: işletme bilgileri, hizmetler, ekip, çalışma saatleri, puan özeti.
     *
     * @return array<string,mixed>|null
     * @throws ApiUnavailable
     */
    public function profile(string $slug): ?array
    {
        return $this->cachedGet('/api/t/' . rawurlencode($slug) . '/site');
    }

    /**
     * Bir hizmetin en yakın boş saati (önümüzdeki iki hafta). Randevu formuyla aynı müsaitlik hesabından gelir;
     * yanıtlar diğer okumalar gibi kısa süre önbellekte tutulur. Boş saat yoksa null.
     *
     * @throws ApiUnavailable
     */
    /**
     * Önümüzdeki boş saatler (hizmet ya da kişi sayfası): boş saati olan ilk $days gün, her gün en fazla $perDay saat.
     * $resourceId verilirse yalnızca o kişinin (ya da yerin) saatleri. Yanıtlar kısa önbellekli.
     *
     * @return list<array{date:\DateTimeImmutable,slots:list<\DateTimeImmutable>}>
     */
    public function upcoming(string $slug, int $serviceId, \DateTimeZone $tz, ?int $resourceId = null, int $days = 3, int $perDay = 6,
        ?\DateTimeImmutable $now = null): array
    {
        $now = ($now ?? new \DateTimeImmutable('now'))->setTimezone($tz);
        $base = '/api/t/' . rawurlencode($slug) . '/services/' . $serviceId;
        $rid = $resourceId !== null ? '&resourceId=' . $resourceId : '';
        $list = $this->cachedGet($base . '/available-days?from=' . $now->format('Y-m-d') . '&to=' . $now->modify('+20 days')->format('Y-m-d') . $rid) ?? [];
        $out = [];
        foreach ($list as $day) {
            if (count($out) >= $days) {
                break;
            }
            if (!is_string($day) || !preg_match('{^\d{4}-\d{2}-\d{2}$}', $day)) {
                continue;
            }
            $slots = [];
            foreach ($this->cachedGet($base . '/availability?date=' . $day . $rid) ?? [] as $slot) {
                try {
                    $start = new \DateTimeImmutable((string) ($slot['start'] ?? ''), $tz);
                } catch (\Exception) {
                    continue;
                }
                if ($start > $now) {
                    $slots[] = $start;
                }
                if (count($slots) >= $perDay) {
                    break;
                }
            }
            if ($slots !== []) {
                $out[] = ['date' => new \DateTimeImmutable($day, $tz), 'slots' => $slots];
            }
        }
        return $out;
    }

    public function nextSlot(string $slug, int $serviceId, \DateTimeZone $tz, ?\DateTimeImmutable $now = null): ?\DateTimeImmutable
    {
        $now = ($now ?? new \DateTimeImmutable('now'))->setTimezone($tz);
        $base = '/api/t/' . rawurlencode($slug) . '/services/' . $serviceId;
        $days = $this->cachedGet($base . '/available-days?from=' . $now->format('Y-m-d') . '&to=' . $now->modify('+13 days')->format('Y-m-d')) ?? [];
        foreach (array_slice($days, 0, 3) as $day) {
            if (!is_string($day) || !preg_match('{^\d{4}-\d{2}-\d{2}$}', $day)) {
                continue;
            }
            foreach ($this->cachedGet($base . '/availability?date=' . $day) ?? [] as $slot) {
                try {
                    $start = new \DateTimeImmutable((string) ($slot['start'] ?? ''), $tz);
                } catch (\Exception) {
                    continue;
                }
                if ($start > $now) {
                    return $start;
                }
            }
        }
        return null;
    }

    /**
     * OpenSlot hesabıyla giriş. Başarılıysa kullanıcı ve işletmesi döner; şifre yanlışsa ya da hesap kilitliyse
     * API'nin Türkçe hata mesajı <see cref="LoginFailed"/> ile fırlatılır.
     *
     * @return array{user:array<string,mixed>,tenant:array<string,mixed>|null}
     * @throws LoginFailed|ApiUnavailable
     */
    public function login(string $email, string $password): array
    {
        $res = $this->request('POST', '/api/auth/login', ['email' => $email, 'password' => $password]);
        if ($res === null) {
            throw new ApiUnavailable('Giriş sırasında OpenSlot API yanıt vermedi.');
        }
        [$status, $data] = $res;
        if ($status !== 200 || !isset($data['token'])) {
            $message = is_array($data) && isset($data['error']) && is_string($data['error'])
                ? $data['error']
                : ($status === 429 ? 'Çok fazla deneme yapıldı. Biraz sonra tekrar deneyin.' : 'E-posta veya şifre hatalı.');
            throw new LoginFailed($message);
        }
        $me = $this->request('GET', '/api/auth/me', null, (string) $data['token']);
        if ($me === null || $me[0] !== 200 || !isset($me[1]['user'])) {
            throw new ApiUnavailable('Giriş doğrulanamadı.');
        }
        return ['user' => $me[1]['user'], 'tenant' => $me[1]['tenant'] ?? null];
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

        $response = $this->request('GET', $path);
        if ($response === null || !in_array($response[0], [200, 404], true)) {
            // API'ye ulaşılamadı: son bilinen yanıt yeterince yeniyse onu kullan.
            if ($cached !== null && $age < self::STALE_SECONDS) {
                return $cached['data'];
            }
            throw new ApiUnavailable('OpenSlot API yanıt vermiyor: ' . $path);
        }

        [$status, $data] = $response;
        $data = $status === 200 ? $data : null;
        $this->writeCache($file, ['at' => time(), 'status' => $status, 'data' => $data]);
        return $data;
    }

    /**
     * @param array<string,mixed>|null $body
     * @return array{0:int,1:mixed}|null Durum kodu ve çözülmüş JSON gövdesi; ağ hatasında null
     */
    private function request(string $method, string $path, ?array $body = null, ?string $token = null): ?array
    {
        $headers = ['Accept: application/json'];
        // Hız sınırı ve giriş kilidi ziyaretçinin IP'sine göre işlesin (API bu kapsayıcının ağını ters vekil olarak tanır).
        if ($this->clientIp !== null) {
            $headers[] = 'X-Forwarded-For: ' . $this->clientIp;
        }
        if ($token !== null) {
            $headers[] = 'Authorization: Bearer ' . $token;
        }
        $options = ['method' => $method, 'timeout' => 8, 'ignore_errors' => true];
        if ($body !== null) {
            $headers[] = 'Content-Type: application/json';
            $options['content'] = json_encode($body, JSON_UNESCAPED_UNICODE);
        }
        $options['header'] = implode("\r\n", $headers);

        $raw = @file_get_contents($this->baseUrl . $path, false, stream_context_create(['http' => $options]));
        if ($raw === false || !isset($http_response_header[0])
            || !preg_match('{^HTTP/\S+\s+(\d{3})}', $http_response_header[0], $m)) {
            return null;
        }
        $status = (int) $m[1];
        if ($status >= 500) {
            return null;
        }
        return [$status, $raw === '' ? null : json_decode($raw, true)];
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

final class LoginFailed extends \RuntimeException
{
}
