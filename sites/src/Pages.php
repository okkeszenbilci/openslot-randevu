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
     * @return array{root:string,service:array<int,string>,person:array<int,string>}
     */
    public static function links(array $profile, array $sector, string $root = ''): array
    {
        $person = $sector['person_path'];
        return [
            'root' => $root,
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
        callable $slotsFor, string $origin, ?\DateTimeImmutable $now = null): array
    {
        $b = $profile['business'];
        $links = self::links($profile, $sector, $root);
        $home = $root === '' ? '/' : $root;
        $to = static fn(string $id): string => $home . '#' . $id;
        $now ??= new \DateTimeImmutable('now');
        $item = $match['item'];
        $price = static fn(array $s) => $s['price'] !== null ? View::price((float) $s['price'], $b['currency']) : null;
        $vars = ['profile' => $profile, 'content' => $content, 'sector' => $sector, 'preview' => $preview, 'links' => $links,
            'home' => $home, 'to' => $to, 'now' => $now, 'kvkk' => $root . '/kvkk'];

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

        $list = [['@type' => 'ListItem', 'position' => 1, 'name' => $b['name'], 'item' => $origin . $home]];
        foreach ($crumb as $i => [$name, $url]) {
            $list[] = ['@type' => 'ListItem', 'position' => $i + 2, 'name' => $name, 'item' => $origin . $url];
        }
        $graph = ['@context' => 'https://schema.org', '@graph' => [['@type' => 'BreadcrumbList', 'itemListElement' => $list], $ld]];
        $json = json_encode($graph, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_HEX_TAG | JSON_HEX_AMP);

        return [
            'title' => mb_strimwidth($title, 0, 70, '…'),
            'description' => mb_strimwidth($description, 0, 160, '…'),
            'body' => $body,
            'head' => '<script type="application/ld+json">' . $json . '</script>',
        ];
    }
}
