<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/** Şablon çizimi. Şablonlar düz PHP dosyalarıdır; tüm değişken çıktı e() ile kaçırılır. */
final class View
{
    private const DAYS = [1 => 'Pazartesi', 2 => 'Salı', 3 => 'Çarşamba', 4 => 'Perşembe', 5 => 'Cuma', 6 => 'Cumartesi', 7 => 'Pazar'];
    private const SCHEMA_DAYS = [1 => 'Monday', 2 => 'Tuesday', 3 => 'Wednesday', 4 => 'Thursday', 5 => 'Friday', 6 => 'Saturday', 7 => 'Sunday'];

    public static function e(?string $s): string
    {
        return htmlspecialchars($s ?? '', ENT_QUOTES | ENT_SUBSTITUTE, 'UTF-8');
    }

    /** @param array<string,mixed> $vars */
    public static function render(string $template, array $vars = []): string
    {
        $file = dirname(__DIR__) . '/templates/' . $template . '.php';
        extract($vars, EXTR_SKIP);
        ob_start();
        try {
            require $file;
            return (string) ob_get_clean();
        } catch (\Throwable $e) {
            ob_end_clean();
            throw $e;
        }
    }

    /** @param array<string,mixed> $vars */
    public static function send(int $status, string $template, array $vars = []): void
    {
        $html = self::render($template, $vars);
        http_response_code($status);
        header('Content-Type: text/html; charset=utf-8');
        echo $html;
    }

    public static function error(int $status, string $title, string $message, bool $home = false): void
    {
        self::send($status, 'layout', [
            'title' => $title, 'description' => '', 'robots' => 'noindex',
            'body' => self::render('error', ['title' => $title, 'message' => $message, 'home' => $home]),
        ]);
    }

    /** Ziyaretçinin tarayıcısının bağlandığı OpenSlot adresi (widget betiği, görseller). */
    public static function publicUrl(string $path = ''): string
    {
        return rtrim(getenv('OPENSLOT_PUBLIC_URL') ?: 'http://localhost:5080', '/') . $path;
    }

    /** OpenSlot'taki göreli görsel adresi (/api/images/...) tam adrese çevrilir. */
    public static function imageUrl(?string $url): ?string
    {
        if ($url === null || $url === '') {
            return null;
        }
        return str_starts_with($url, '/') ? self::publicUrl($url) : $url;
    }

    public static function price(float $amount, string $currency): string
    {
        $n = number_format($amount, fmod($amount, 1.0) === 0.0 ? 0 : 2, ',', '.');
        return $currency === 'TRY' ? '₺' . $n : $n . ' ' . $currency;
    }

    public static function duration(int $minutes): string
    {
        if ($minutes < 60) {
            return $minutes . ' dk';
        }
        $h = intdiv($minutes, 60);
        $m = $minutes % 60;
        return $m === 0 ? $h . ' sa' : $h . ' sa ' . $m . ' dk';
    }

    public static function dayName(int $day): string
    {
        return self::DAYS[$day] ?? '';
    }

    /**
     * Haftanın 7 günü; kapalı günler null.
     *
     * @param list<array{day:int,open:string,close:string}> $hours
     * @return array<int,array{name:string,open:?string,close:?string}>
     */
    public static function week(array $hours): array
    {
        $byDay = [];
        foreach ($hours as $h) {
            $byDay[(int) $h['day']] = $h;
        }
        $week = [];
        foreach (self::DAYS as $d => $name) {
            $week[$d] = ['name' => $name, 'open' => $byDay[$d]['open'] ?? null, 'close' => $byDay[$d]['close'] ?? null];
        }
        return $week;
    }

    public static function initials(string $name): string
    {
        $parts = preg_split('{\s+}u', trim($name)) ?: [];
        $letters = array_map(static fn(string $p) => mb_strtoupper(mb_substr($p, 0, 1)), array_slice($parts, 0, 2));
        return implode('', $letters);
    }

    public static function phoneLink(string $phone): string
    {
        $digits = preg_replace('{[^\d+]}', '', $phone) ?? '';
        return 'tel:' . $digits;
    }

    /** Arama motorları için yapılandırılmış veri (schema.org). */
    public static function jsonLd(array $profile, array $content, array $sector, string $canonical, ?string $image): string
    {
        $b = $profile['business'];
        $data = [
            '@context' => 'https://schema.org',
            '@type' => $sector['schema'],
            'name' => $b['name'],
            'url' => $canonical,
        ];
        if ($content['seo_description'] !== '' || $content['tagline'] !== '') {
            $data['description'] = $content['seo_description'] ?: $content['tagline'];
        }
        if (!empty($b['contactPhone'])) {
            $data['telephone'] = $b['contactPhone'];
        }
        if (!empty($b['address'])) {
            $data['address'] = ['@type' => 'PostalAddress', 'streetAddress' => $b['address'], 'addressCountry' => 'TR'];
        }
        if ($image !== null) {
            $data['image'] = $image;
        }
        $spec = [];
        foreach ($profile['hours'] as $h) {
            $spec[] = ['@type' => 'OpeningHoursSpecification', 'dayOfWeek' => self::SCHEMA_DAYS[(int) $h['day']], 'opens' => $h['open'], 'closes' => $h['close']];
        }
        if ($spec !== []) {
            $data['openingHoursSpecification'] = $spec;
        }
        if ($content['instagram'] !== '') {
            $data['sameAs'] = ['https://www.instagram.com/' . $content['instagram'] . '/'];
        }
        $json = json_encode($data, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_HEX_TAG | JSON_HEX_AMP);
        return '<script type="application/ld+json">' . $json . '</script>';
    }

    /** Widget'ın varsayılan aydınlatma metniyle aynı (işletme kendi metnini OpenSlot panelinden yazabilir). */
    public static function defaultNotice(string $business): string
    {
        return $business . ' olarak, rezervasyonunuzu oluşturmak, yönetmek ve randevunuzla ilgili sizinle iletişim kurmak amacıyla '
            . 'adınızı, telefon numaranızı, isteğe bağlı e-posta adresinizi ve notunuzu işliyoruz. Bu bilgiler yalnızca bu amaçla '
            . 'kullanılır ve üçüncü kişilerle paylaşılmaz. Kişisel verilerinizin silinmesini veya düzeltilmesini işletmeden talep edebilirsiniz.';
    }
}
