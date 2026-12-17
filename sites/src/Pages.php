<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * Hizmet ve ekip sayfaları (/hizmet/goz-muayenesi, /hekim/dr-ayse-yilmaz). İçerik paneldeki kayıtlardan gelir;
 * her sayfada o hizmetin (ya da kişinin) önümüzdeki boş saatleri takvimden canlı gösterilir ve randevu formu o
 * hizmetle açılır. Arama motorları her hizmeti ayrı sayfa olarak bulur.
 */
final class Pages
{
    /**
     * Sayfa adresleri. $root önizlemede sektör önekidir ("/klinik"), gerçek sitede boştur.
     *
     * Yazı varsa "blog" listenin adresi, "article" her yazının adresidir.
     *
     * @param list<array> $articles Yayımlanmış yazılar.
     * @return array{root:string,service:array<int,string>,person:array<int,string>,blog:?string,article:array<int,string>}
     */
    public static function links(array $profile, array $sector, string $root = '', array $articles = []): array
    {
        $person = $sector['person_path'];
        $blog = "{$root}/{$sector['articles_path']}";
        return [
            'root' => $root,
            'blog' => $articles !== [] ? $blog : null,
            'article' => array_column(array_map(static fn(array $a) => ['id' => $a['id'], 'url' => "{$blog}/{$a['url']}"], $articles), 'url', 'id'),
            'service' => array_map(static fn(string $s) => "{$root}/hizmet/{$s}", View::slugs($profile['services'])),
            'person' => array_map(static fn(string $s) => "{$root}/{$person}/{$s}", View::slugs($profile['team']['members'])),
        ];
    }

    /**
     * Adres bir hizmet ya da ekip sayfasıysa o kayıt; değilse null. $path önekten arındırılmış yoldur.
     *
     * @return array{kind:'service'|'person',item:array}|null
     */
    public static function match(array $profile, array $sector, string $path): ?array
    {
        if (!preg_match('{^/(hizmet|' . preg_quote($sector['person_path'], '{') . ')/([a-z0-9-]{1,80})/?$}', $path, $m)) {
            return null;
        }
        [$kind, $list] = $m[1] === 'hizmet' ? ['service', $profile['services']] : ['person', $profile['team']['members']];
        $id = array_search($m[2], View::slugs($list), true);
        if ($id === false) {
            return null;
        }
        foreach ($list as $item) {
            if ((int) $item['id'] === $id) {
                return ['kind' => $kind, 'item' => $item];
            }
        }
        return null;
    }

    /**
     * Yazı adresleri: "/rehber" (liste) ya da "/rehber/<adres>" (yazı). Değilse null.
     *
     * @return array{kind:'articles'}|array{kind:'article',url:string}|null
     */
    public static function articleRoute(array $sector, string $path): ?array
    {
        $base = preg_quote($sector['articles_path'], '{');
        if (preg_match('{^/' . $base . '/?$}', $path)) {
            return ['kind' => 'articles'];
        }
        return preg_match('{^/' . $base . '/([a-z0-9-]{1,80})/?$}', $path, $m) ? ['kind' => 'article', 'url' => $m[1]] : null;
    }

    /**
     * İç sayfaların başlık fotoğrafları: önce işletmenin geniş, yatay fotoğrafları, sonra sektörün hazır kareleri (tekrarsız).
     *
     * @param list<array{file:string}> $gallery
     * @return list<string>
     */
    public static function banners(array $gallery, string $sectorKey): array
    {
        $ph = Sectors::photos($sectorKey, '');
        $wide = array_filter($gallery, static fn(array $g) => View::isWide($g));
        $all = array_merge(array_map(static fn(array $g) => '/medya/' . $g['file'], $wide), $ph['extra'], [$ph['inside'], $ph['cover']]);
        return array_values(array_unique(array_filter($all, static fn($u) => $u !== null)));
    }

    /**
     * Galeri görsellerinin küçük kopyaları: asıl adres → küçük kopya adresi (/medya/abc.webp → /medya/abc-k.webp).
     * Ekranda küçük gösterilen yerler (kartlar, galeri kareleri) bunu kullanır.
     *
     * @param list<array{file:string,thumb?:string}> $gallery
     * @return array<string,string>
     */
    public static function thumbs(array $gallery): array
    {
        $map = [];
        foreach ($gallery as $g) {
            if (!empty($g['thumb'])) {
                $map['/medya/' . $g['file']] = '/medya/' . $g['thumb'];
            }
        }
        return $map;
    }

    /** Sayfaya göre sabit bir başlık fotoğrafı (her açılışta aynı). */
    public static function banner(array $banners, int $seed): ?string
    {
        return $banners === [] ? null : $banners[abs($seed) % count($banners)];
    }

    /** Yazının görseli: işletmenin galerisinden (önizlemede örnek yazıların görseli yok). */
    public static function articleImage(array $article): ?string
    {
        return $article['image'] !== null ? '/medya/' . $article['image'] : null;
    }

    /**
     * Yazı listesi ya da tek yazı sayfası.
     *
     * @param list<array> $articles Yayımlanmış yazılar (yeniden eskiye).
     * @return array{title:string,description:string,body:string,head:string,image:?string}
     */
    public static function renderArticles(?array $article, array $articles, array $profile, array $content, array $sector, bool $preview,
        string $root, string $origin, ?\DateTimeImmutable $now = null, array $gallery = []): array
    {
        $b = $profile['business'];
        $links = self::links($profile, $sector, $root, $articles);
        $home = $root === '' ? '/' : $root;
        $to = static fn(string $id): string => $home . '#' . $id;
        $vars = ['profile' => $profile, 'content' => $content, 'sector' => $sector, 'preview' => $preview, 'links' => $links,
            'home' => $home, 'to' => $to, 'now' => $now ?? new \DateTimeImmutable('now'), 'kvkk' => $root . '/kvkk', 'articles' => $articles,
            'banners' => self::banners($gallery, $sector['key']), 'thumbs' => self::thumbs($gallery)];
        $crumb = [[$sector['articles_title'], (string) $links['blog']]];
        if ($article === null) {
            $title = $sector['articles_title'] . ' · ' . $b['name'];
            $description = $b['name'] . ' · ' . $sector['articles_title'] . ': ' . implode(', ', array_map(static fn($a) => $a['title'], array_slice($articles, 0, 3)));
            $body = View::render('yazilar', $vars);
            $ld = ['@type' => 'Blog', 'name' => $sector['articles_title'] . ' · ' . $b['name'], 'url' => $origin . $links['blog']];
            $image = null;
        } else {
            $url = $links['article'][$article['id']];
            $crumb[] = [$article['title'], $url];
            $title = $article['title'] . ' · ' . $b['name'];
            $description = $article['summary'] !== '' ? $article['summary']
                : trim((string) preg_replace('{\s+}u', ' ', strip_tags(View::richText($article['body']))));
            $body = View::render('yazi', $vars + ['article' => $article]);
            $image = self::articleImage($article);
            $ld = ['@type' => 'BlogPosting', 'headline' => mb_strimwidth($article['title'], 0, 110, '…'), 'url' => $origin . $url,
                'datePublished' => $article['published_at'] ?? $article['updated_at'], 'dateModified' => $article['updated_at'],
                'author' => ['@type' => 'Organization', 'name' => $b['name']], 'publisher' => ['@type' => 'Organization', 'name' => $b['name']]];
            if ($image !== null) {
                $ld['image'] = $origin . $image;
            }
        }
        return [
            'title' => mb_strimwidth($title, 0, 70, '…'),
            'description' => mb_strimwidth($description, 0, 160, '…'),
            'body' => $body,
            'head' => self::ld($b['name'], $home, $crumb, $ld, $origin),
            'image' => $image,
        ];
    }

    /** BreadcrumbList + sayfanın kendi kaydı (JSON-LD). */
    private static function ld(string $name, string $home, array $crumb, array $ld, string $origin): string
    {
        $list = [['@type' => 'ListItem', 'position' => 1, 'name' => $name, 'item' => $origin . $home]];
        foreach ($crumb as $i => [$label, $url]) {
            $list[] = ['@type' => 'ListItem', 'position' => $i + 2, 'name' => $label, 'item' => $origin . $url];
        }
        $graph = ['@context' => 'https://schema.org', '@graph' => [['@type' => 'BreadcrumbList', 'itemListElement' => $list], $ld]];
        return '<script type="application/ld+json">'
            . json_encode($graph, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_HEX_TAG | JSON_HEX_AMP) . '</script>';
    }

    /** Sayfanın küçük betiği: boş saate tıklayınca randevu formu o günle açılır. */
    public static function script(): string
    {
        return '<script src="' . View::e(View::asset('/assets/sayfa.js')) . '" defer></script>';
    }

    /** Ekipten biriyle verilen hizmetler (kişi sayfasında listelenir). */
    public static function teamServices(array $profile): array
    {
        return array_values(array_filter($profile['services'], static fn(array $s) => !empty($s['team'])));
    }

    /**
     * Sayfayı çizer.
     *
     * @param array{kind:string,item:array} $match
     * @param callable(int,?int):list<array{date:\DateTimeImmutable,slots:list<\DateTimeImmutable>}> $slotsFor
     *        Hizmet no ve isteğe bağlı kişi no için önümüzdeki boş saatler (hata olursa boş liste).
     * @return array{title:string,description:string,body:string,head:string}
     */
    public static function render(array $match, array $profile, array $content, array $sector, bool $preview, string $root,
        callable $slotsFor, string $origin, ?\DateTimeImmutable $now = null, array $articles = [], array $gallery = []): array
    {
        $b = $profile['business'];
        $links = self::links($profile, $sector, $root, $articles);
        $home = $root === '' ? '/' : $root;
        $to = static fn(string $id): string => $home . '#' . $id;
        $now ??= new \DateTimeImmutable('now');
        $item = $match['item'];
        $price = static fn(array $s) => $s['price'] !== null ? View::price((float) $s['price'], $b['currency']) : null;
        $vars = ['profile' => $profile, 'content' => $content, 'sector' => $sector, 'preview' => $preview, 'links' => $links,
            'home' => $home, 'to' => $to, 'now' => $now, 'kvkk' => $root . '/kvkk', 'banners' => self::banners($gallery, $sector['key']),
            'thumbs' => self::thumbs($gallery)];

        if ($match['kind'] === 'service') {
            $days = $slotsFor((int) $item['id'], null);
            $people = !empty($item['team']) ? $profile['team']['members'] : [];
            $title = $item['name'] . ' · ' . $b['name'];
            $p = $price($item);
            $description = !empty($item['description'])
                ? $item['name'] . ': ' . $item['description'] . '. ' . $b['name'] . ' için online randevu.'
                : $b['name'] . ' · ' . $item['name'] . ' için online randevu' . ($p !== null ? ' (' . $p . ')' : '') . '. Boş saatleri görün, hemen randevu alın.';
            $body = View::render('hizmet', $vars + ['service' => $item, 'days' => $days, 'people' => $people]);
            $crumb = [['Hizmetler', $to('hizmetler')], [$item['name'], $links['service'][(int) $item['id']]]];
            $ld = ['@type' => 'Service', 'name' => $item['name'], 'provider' => ['@type' => $sector['schema'], 'name' => $b['name']]];
            if (!empty($item['description'])) {
                $ld['description'] = $item['description'];
            }
            if ($item['price'] !== null) {
                $ld['offers'] = ['@type' => 'Offer', 'price' => (float) $item['price'], 'priceCurrency' => $b['currency']];
            }
        } else {
            $services = self::teamServices($profile);
            $choice = !empty($b['resourceChoice']);
            $main = View::slotService($services);
            // İşletme kişi seçimini kapattıysa kişiye özel boş saat gösterilmez (randevuda kişi seçilemez).
            $days = $main !== null && $choice ? $slotsFor((int) $main['id'], (int) $item['id']) : [];
            $title = $item['name'] . ' · ' . $b['name'];
            $description = $item['name'] . (!empty($item['description']) ? ', ' . $item['description'] : '') . ' · ' . $b['name']
                . '. Çalışma saatleri, hizmetler ve online randevu.';
            $body = View::render('kisi', $vars + ['member' => $item, 'services' => $services, 'main' => $main, 'days' => $days, 'choice' => $choice]);
            $crumb = [[$sector['nav'], $to('ekip')], [$item['name'], $links['person'][(int) $item['id']]]];
            $ld = ['@type' => $sector['places'] ? 'Place' : 'Person', 'name' => $item['name']];
            if (!$sector['places']) {
                $ld['worksFor'] = ['@type' => $sector['schema'], 'name' => $b['name']];
                if (!empty($item['description'])) {
                    $ld['jobTitle'] = $item['description'];
                }
            }
        }

        return [
            'title' => mb_strimwidth($title, 0, 70, '…'),
            'description' => mb_strimwidth($description, 0, 160, '…'),
            'body' => $body,
            'head' => self::ld($b['name'], $home, $crumb, $ld, $origin),
        ];
    }
}
