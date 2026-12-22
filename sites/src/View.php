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

    /**
     * public/ altındaki dosyanın sürümlü adresi (/assets/site.css?v=<değişme zamanı>). Dosya değişince adres de değişir;
     * böylece tarayıcı önbellekteki eski stil dosyasını yeni sayfayla birlikte kullanmaz.
     */
    public static function asset(string $path): string
    {
        $file = dirname(__DIR__) . '/public' . $path;
        $mtime = is_file($file) ? filemtime($file) : false;
        return $mtime === false ? $path : $path . '?v=' . base_convert((string) $mtime, 10, 36);
    }

    /** OpenSlot'taki göreli görsel adresi (/api/images/...) tam adrese çevrilir. */
    /**
     * Görsel tam ekran açılışa ya da sayfa başlığına uygun mu: en az 1200 piksel genişlikte ve belirgin biçimde yatay.
     * Boyutu bilinmeyen görsel uygun sayılır (önizleme ve eski kayıtlar).
     *
     * @param array{w?:int,h?:int} $image
     */
    public static function isWide(array $image): bool
    {
        if (!isset($image['w'], $image['h'])) {
            return true;
        }
        return $image['w'] >= 1200 && $image['h'] > 0 && $image['w'] / $image['h'] >= 1.25;
    }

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

    private const MONTHS = [1 => 'Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];

    public static function zone(?string $timeZone): \DateTimeZone
    {
        try {
            return new \DateTimeZone($timeZone ?: 'Europe/Istanbul');
        } catch (\Exception) {
            return new \DateTimeZone('Europe/Istanbul');
        }
    }

    /**
     * İşletme şu an açık mı; değilse ne zaman açılır. Saat girilmemişse null.
     *
     * @return array{open:bool,text:string,detail:string}|null
     */
    public static function status(array $hours, ?string $timeZone, ?\DateTimeImmutable $now = null): ?array
    {
        $week = self::week($hours);
        $now = ($now ?? new \DateTimeImmutable('now'))->setTimezone(self::zone($timeZone));
        $day = (int) $now->format('N');
        $time = $now->format('H:i');
        $t = $week[$day];
        if ($t['open'] !== null && $time >= $t['open'] && $time < $t['close']) {
            return ['open' => true, 'text' => 'Şu an açık', 'detail' => 'Kapanış ' . $t['close']];
        }
        if ($t['open'] !== null && $time < $t['open']) {
            return ['open' => false, 'text' => 'Şu an kapalı', 'detail' => 'Bugün ' . $t['open'] . ' açılış'];
        }
        for ($i = 1; $i <= 7; $i++) {
            $d = ($day + $i - 1) % 7 + 1;
            if ($week[$d]['open'] !== null) {
                return ['open' => false, 'text' => 'Şu an kapalı', 'detail' => ($i === 1 ? 'Yarın' : $week[$d]['name']) . ' ' . $week[$d]['open'] . ' açılış'];
            }
        }
        return null;
    }

    /** Randevu saatinin okunur hâli: "Bugün 15:30", "Yarın 10:00", "Perşembe 18 Aralık, 10:00". */
    public static function when(\DateTimeImmutable $at, \DateTimeImmutable $now): string
    {
        $now = $now->setTimezone($at->getTimezone());
        $days = (int) $now->setTime(0, 0)->diff($at->setTime(0, 0))->format('%r%a');
        $clock = $at->format('H:i');
        return match ($days) {
            0 => 'Bugün ' . $clock,
            1 => 'Yarın ' . $clock,
            default => self::DAYS[(int) $at->format('N')] . ' ' . $at->format('j') . ' ' . self::MONTHS[(int) $at->format('n')] . ', ' . $clock,
        };
    }

    /**
     * Önizleme için örnek "en yakın boş saat": çalışma saatleri içinde, şu andan en az bir saat sonraki ilk yarım saat.
     * Gerçek sitede bu değer randevu takviminden gelir (OpenSlotClient::nextSlot).
     */
    public static function sampleSlot(array $hours, ?string $timeZone, ?\DateTimeImmutable $now = null): ?\DateTimeImmutable
    {
        $week = self::week($hours);
        $now = ($now ?? new \DateTimeImmutable('now'))->setTimezone(self::zone($timeZone));
        $soon = $now->modify('+60 minutes');
        $soon = $soon->setTime((int) $soon->format('H'), (int) $soon->format('i') < 30 ? 30 : 0);
        if ((int) $soon->format('i') === 0) {
            $soon = $soon->modify('+1 hour');
        }
        for ($i = 0; $i <= 7; $i++) {
            $date = $now->modify("+{$i} days");
            $w = $week[(int) $date->format('N')];
            if ($w['open'] === null) {
                continue;
            }
            [$oh, $om] = array_map('intval', explode(':', $w['open']));
            [$ch, $cm] = array_map('intval', explode(':', $w['close']));
            $open = $date->setTime($oh, $om);
            $last = $date->setTime($ch, $cm)->modify('-60 minutes');
            $at = $i === 0 ? max($open, $soon) : $open;
            if ($at <= $last) {
                return $at;
            }
        }
        return null;
    }

    /** "En yakın boş saat" için hizmet: en kısa süreli olan (boş saati en sık olan, çoğu zaman en çok alınanı). */
    /** Sayfa adresi için ad: "Göz muayenesi" → "goz-muayenesi" (Türkçe harfler sadeleşir). */
    /** Hizmetin adından simge: bilinen sözcük yoksa sektörün simgesi. */
    public static function serviceIcon(string $name, string $fallback): string
    {
        $n = mb_strtolower($name);
        foreach ([
            'eye' => ['göz', 'görme'],
            'heart' => ['kardiyo', 'kalp', 'tansiyon', 'ekg'],
            'pulse' => ['check-up', 'checkup', 'tahlil', 'kontrol', 'takip'],
            'dis' => ['diş', 'implant', 'dolgu', 'kanal', 'ortodonti', 'protez'],
            'sparkle' => ['beyazlatma', 'estetik', 'temizlik', 'bakım'],
            'veteriner' => ['aşı', 'kedi', 'köpek', 'kısırlaştırma'],
            'diyetisyen' => ['diyet', 'beslenme', 'kilo'],
            'users' => ['aile', 'çift', 'grup', 'çocuk'],
        ] as $icon => $words) {
            foreach ($words as $w) {
                // Yalnızca sözcük başında: "taşınmaz" içindeki "aşı" veteriner simgesi getirmesin.
                if (preg_match('/(?<!\pL)' . preg_quote($w, '/') . '/u', $n)) {
                    return $icon;
                }
            }
        }
        return $fallback;
    }

    public static function slugify(string $text): string
    {
        $map = ['ç' => 'c', 'Ç' => 'c', 'ğ' => 'g', 'Ğ' => 'g', 'ı' => 'i', 'I' => 'i', 'İ' => 'i', 'ö' => 'o', 'Ö' => 'o',
            'ş' => 's', 'Ş' => 's', 'ü' => 'u', 'Ü' => 'u', 'â' => 'a', 'Â' => 'a', 'î' => 'i', 'û' => 'u', '&' => ' ve '];
        $s = mb_strtolower(strtr($text, $map), 'UTF-8');
        $s = trim((string) preg_replace('{[^a-z0-9]+}', '-', $s), '-');
        return $s !== '' ? mb_substr($s, 0, 60) : 'sayfa';
    }

    /**
     * Hizmet ya da ekip listesinin sayfa adresleri: [id => ad]. Aynı ada denk gelen ikincisine numarası eklenir,
     * böylece adres hiçbir zaman iki kayda gitmez.
     *
     * @param list<array{id:int,name:string}> $items
     * @return array<int,string>
     */
    public static function slugs(array $items): array
    {
        $out = [];
        foreach ($items as $it) {
            $slug = self::slugify((string) $it['name']);
            $out[(int) $it['id']] = in_array($slug, $out, true) ? $slug . '-' . (int) $it['id'] : $slug;
        }
        return $out;
    }

    private const SHORT_DAYS = [1 => 'Pzt', 2 => 'Sal', 3 => 'Çar', 4 => 'Per', 5 => 'Cum', 6 => 'Cmt', 7 => 'Paz'];

    /** Çalışılan günlerin kısa yazımı: [1,2,3,4,5] → "Pzt – Cum", [1,3,5] → "Pzt, Çar, Cum". */
    public static function dayRange(array $days): string
    {
        sort($days);
        $days = array_values(array_unique(array_map('intval', $days)));
        if ($days === []) {
            return '';
        }
        $consecutive = count($days) >= 3 && $days[count($days) - 1] - $days[0] === count($days) - 1;
        return $consecutive ? self::SHORT_DAYS[$days[0]] . ' – ' . self::SHORT_DAYS[$days[count($days) - 1]]
            : implode(', ', array_map(static fn(int $d) => self::SHORT_DAYS[$d], $days));
    }

    /** "15 Aralık 2026" (yazı tarihleri). */
    public static function longDate(string $iso, ?string $timeZone = null): string
    {
        $d = (new \DateTimeImmutable($iso))->setTimezone(self::zone($timeZone));
        return $d->format('j') . ' ' . self::MONTHS[(int) $d->format('n')] . ' ' . $d->format('Y');
    }

    /** Okuma süresi (dakika, en az 1). */
    public static function readMinutes(string $text): int
    {
        return max(1, (int) ceil(count(preg_split('{\s+}u', trim($text), -1, PREG_SPLIT_NO_EMPTY) ?: []) / 200));
    }

    /**
     * Yazı metni → HTML. HTML yazılamaz (her şey kaçırılır); yalnızca sade biçim tanınır:
     * boş satır paragraf ayırır, "## " ara başlık, "- " madde, "1. " sıralı madde, **kalın**.
     */
    public static function richText(string $text): string
    {
        $inline = static fn(string $t): string => (string) preg_replace('{\*\*(.+?)\*\*}u', '<strong>$1</strong>', self::e($t));
        $out = '';
        foreach (preg_split('{\n\s*\n}u', trim(str_replace("\r\n", "\n", $text))) ?: [] as $block) {
            $lines = array_values(array_filter(array_map('trim', explode("\n", $block)), static fn($l) => $l !== ''));
            if ($lines === []) {
                continue;
            }
            if (count($lines) === 1 && preg_match('{^(#{2,3})\s+(.+)$}u', $lines[0], $m)) {
                $h = strlen($m[1]);
                $out .= "<h{$h}>" . $inline($m[2]) . "</h{$h}>\n";
                continue;
            }
            foreach (['ul' => '{^[-*•]\s+(.+)$}u', 'ol' => '{^\d+[.)]\s+(.+)$}u'] as $tag => $re) {
                $items = array_map(static fn($l) => preg_match($re, $l, $m) ? $m[1] : null, $lines);
                if (!in_array(null, $items, true)) {
                    $out .= "<{$tag}>" . implode('', array_map(static fn($i) => '<li>' . $inline($i) . '</li>', $items)) . "</{$tag}>\n";
                    continue 2;
                }
            }
            $out .= '<p>' . implode('<br>', array_map($inline, $lines)) . "</p>\n";
        }
        return $out;
    }

    /** "2026-12-17" → "Bugün", "Yarın" ya da "Perşembe 17 Aralık". */
    public static function dayLabel(\DateTimeImmutable $day, \DateTimeImmutable $now): string
    {
        $diff = (int) $now->setTimezone($day->getTimezone())->setTime(0, 0)->diff($day->setTime(0, 0))->format('%r%a');
        return match ($diff) {
            0 => 'Bugün',
            1 => 'Yarın',
            default => self::DAYS[(int) $day->format('N')] . ' ' . $day->format('j') . ' ' . self::MONTHS[(int) $day->format('n')],
        };
    }

    /**
     * Önizleme için örnek boş saatler: çalışma saatleri içinde, bazıları dolu görünecek biçimde (her açılışta aynı).
     *
     * @return list<array{date:\DateTimeImmutable,slots:list<\DateTimeImmutable>}>
     */
    public static function sampleDays(array $hours, ?string $timeZone, int $days = 3, int $perDay = 6, ?\DateTimeImmutable $now = null): array
    {
        $first = self::sampleSlot($hours, $timeZone, $now);
        if ($first === null) {
            return [];
        }
        $week = self::week($hours);
        $out = [];
        for ($i = 0, $date = $first; $i < 14 && count($out) < $days; $i++, $date = $date->modify('+1 day')) {
            $w = $week[(int) $date->format('N')];
            if ($w['open'] === null) {
                continue;
            }
            [$oh, $om] = array_map('intval', explode(':', $w['open']));
            [$ch, $cm] = array_map('intval', explode(':', $w['close']));
            $at = $out === [] ? $first : $date->setTime($oh, $om);
            $end = $date->setTime($ch, $cm)->modify('-30 minutes');
            $slots = [];
            for ($k = 0; $at <= $end && count($slots) < $perDay; $k++, $at = $at->modify('+30 minutes')) {
                if (($k + (int) $date->format('j')) % 3 !== 1) {
                    $slots[] = $at;
                }
            }
            if ($slots !== []) {
                $out[] = ['date' => $date->setTime(0, 0), 'slots' => $slots];
            }
        }
        return $out;
    }

    public static function slotService(array $services): ?array
    {
        $best = null;
        foreach ($services as $s) {
            if ($best === null || (int) $s['durationMinutes'] < (int) $best['durationMinutes']) {
                $best = $s;
            }
        }
        return $best;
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

    /**
     * Bugünün çalışma saati, işletmenin saat diliminde: ['name' => 'Salı', 'open' => '10:00', 'close' => '20:00', 'day' => 2]
     * ya da kapalıysa open/close null. Gece yarısını geçen saatler (09:00–01:00) olduğu gibi gösterilir.
     *
     * @param list<array{day:int,open:string,close:string}> $hours
     * @return array{day:int,name:string,open:?string,close:?string}
     */
    public static function today(array $hours, ?string $timeZone, ?\DateTimeImmutable $now = null): array
    {
        $day = (int) ($now ?? new \DateTimeImmutable('now'))->setTimezone(self::zone($timeZone))->format('N');
        return ['day' => $day] + self::week($hours)[$day];
    }

    public static function initials(string $name): string
    {
        $parts = preg_split('{\s+}u', trim($name)) ?: [];
        // Unvanlar ("Dr.", "Dt.", "Psk.", "Uzm.") baş harfe katılmaz; ad yalnızca unvansa olduğu gibi kalır.
        $named = array_values(array_filter($parts, static fn(string $p) => !str_ends_with($p, '.')));
        $parts = $named !== [] ? $named : $parts;
        $letters = array_map(static fn(string $p) => mb_strtoupper(mb_substr($p, 0, 1)), array_slice($parts, 0, 2));
        return implode('', $letters);
    }

    /**
     * İşletmenin ana rengi için CSS değişkenleri: --brand, üstündeki yazı rengi (--on-brand) ve açık zeminde okunur
     * metin/bağlantı rengi (--brand-ink). Açık renklerde (ör. limon yeşili) beyaz yazı okunmaz; en az 4,5:1 kontrast aranır
     * (tonlu bölüm zeminleri dahil).
     */
    public static function brandStyle(?string $hex): ?string
    {
        if ($hex === null || !preg_match('{^#[0-9a-fA-F]{6}$}', $hex)) {
            return null;
        }
        $rgb = array_map(static fn(string $c) => hexdec($c), str_split(substr($hex, 1), 2));
        $onBrand = self::contrast($rgb, [255, 255, 255]) >= self::contrast($rgb, [17, 17, 17]) ? '#ffffff' : '#111111';
        // Bölümlerin çoğu beyaz değil, hafif tonlu zeminlidir (kartlar, ara bölümler); bu yüzden hedef zemin beyaz
        // yerine tasarımlardaki en koyu açık zemin (#e8e8e8 dolayı) alınır, böylece her bölümde 4,5:1 sağlanır.
        $ink = $rgb;
        for ($i = 0; $i < 20 && self::contrast($ink, [232, 232, 232]) < 4.5; $i++) {
            $ink = array_map(static fn(float|int $c) => $c * 0.9, $ink);
        }
        // Koyu zeminli tasarımlar için: koyu renkler açılarak koyu bölümlerin en açığında (#282828 dolayı) okunur hale getirilir.
        $glow = $rgb;
        for ($i = 0; $i < 20 && self::contrast($glow, [40, 40, 40]) < 4.5; $i++) {
            $glow = array_map(static fn(float|int $c) => $c + (255 - $c) * 0.15, $glow);
        }
        $toHex = static fn(array $c) => sprintf('#%02x%02x%02x', ...array_map(static fn(float|int $v) => (int) round($v), $c));
        return ':root { --brand: ' . strtolower($hex) . '; --on-brand: ' . $onBrand . '; --brand-ink: ' . $toHex($ink)
            . '; --brand-glow: ' . $toHex($glow) . '; }';
    }

    /** @param array<int,float|int> $a @param array<int,float|int> $b WCAG kontrast oranı. */
    public static function contrast(array $a, array $b): float
    {
        $lum = static function (array $c): float {
            $l = array_map(static function (float|int $v): float {
                $v /= 255;
                return $v <= 0.03928 ? $v / 12.92 : (($v + 0.055) / 1.055) ** 2.4;
            }, $c);
            return 0.2126 * $l[0] + 0.7152 * $l[1] + 0.0722 * $l[2];
        };
        [$x, $y] = [$lum($a), $lum($b)];
        return (max($x, $y) + 0.05) / (min($x, $y) + 0.05);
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
