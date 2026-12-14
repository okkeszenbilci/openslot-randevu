<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/** Gelen isteğin alan adı ve ziyaretçi IP'si (Caddy'nin ilettiği değerlerden). */
final class Request
{
    /** Host başlığı: küçük harf, port ve sondaki nokta olmadan. Geçersizse boş dize. */
    public static function host(array $server): string
    {
        $host = strtolower(trim((string) ($server['HTTP_HOST'] ?? '')));
        $host = preg_replace('{:\d+$}', '', $host) ?? '';
        $host = rtrim($host, '.');
        // Yalnızca alan adı karakterleri; başlık enjeksiyonu ve tuhaf değerler elenir.
        return preg_match('{^[a-z0-9.-]{1,253}$}', $host) ? $host : '';
    }

    /** Ziyaretçi IP'si. Caddy, FastCGI üzerinden gerçek istemci adresini REMOTE_ADDR olarak verir. */
    public static function clientIp(array $server): ?string
    {
        $ip = (string) ($server['REMOTE_ADDR'] ?? '');
        return filter_var($ip, FILTER_VALIDATE_IP) ? $ip : null;
    }

    /** Yol ve sorgu (yönlendirmede korunur). Yalnızca "/" ile başlayan göreli değer kabul edilir. */
    public static function uri(array $server): string
    {
        $uri = (string) ($server['REQUEST_URI'] ?? '/');
        return str_starts_with($uri, '/') && !str_starts_with($uri, '//') ? $uri : '/';
    }

    public static function path(array $server): string
    {
        return parse_url(self::uri($server), PHP_URL_PATH) ?: '/';
    }
}
