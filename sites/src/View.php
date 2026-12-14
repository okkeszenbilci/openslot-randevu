<?php
declare(strict_types=1);

use OpenSlot\Sites\Request;

/** Sayfa çizimi. Tüm değişken çıktı e() ile kaçırılır. */
final class View
{
    public static function e(string $s): string
    {
        return htmlspecialchars($s, ENT_QUOTES | ENT_SUBSTITUTE, 'UTF-8');
    }

    /** Widget betiğinin sunulduğu OpenSlot adresi (ziyaretçinin tarayıcısı buraya bağlanır). */
    private static function publicUrl(): string
    {
        return rtrim(getenv('OPENSLOT_PUBLIC_URL') ?: 'http://localhost:5080', '/');
    }

    /** @param array{slug:string,name:string} $site */
    public static function home(array $site): void
    {
        $name = self::e($site['name']);
        $widget = self::e(self::publicUrl() . '/widget/openslot.js');
        $slug = self::e($site['slug']);
        $canonical = self::e('https://' . $site['canonicalHost'] . '/');
        self::layout($site['name'], <<<HTML
            <header class="hero">
              <h1>{$name}</h1>
              <p>Online randevunuzu birkaç adımda alın.</p>
            </header>
            <main class="booking" id="randevu">
              <script src="{$widget}" data-tenant="{$slug}" data-lang="tr" async></script>
            </main>
            HTML, "<link rel=\"canonical\" href=\"{$canonical}\">");
    }

    /** @param array{name:string}|null $site */
    public static function error(int $status, string $title, string $message, ?array $site = null): void
    {
        http_response_code($status);
        $t = self::e($title);
        $m = self::e($message);
        $back = $site !== null ? '<p><a href="/">Ana sayfaya dön</a></p>' : '';
        self::layout($title, "<main class=\"notice\"><h1>{$t}</h1><p>{$m}</p>{$back}</main>", '<meta name="robots" content="noindex">');
    }

    private static function layout(string $title, string $body, string $head = ''): void
    {
        header('Content-Type: text/html; charset=utf-8');
        $t = self::e($title);
        echo <<<HTML
            <!DOCTYPE html>
            <html lang="tr">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>{$t}</title>
              {$head}
              <link rel="stylesheet" href="/assets/site.css">
            </head>
            <body>
            {$body}
            </body>
            </html>
            HTML;
    }
}
