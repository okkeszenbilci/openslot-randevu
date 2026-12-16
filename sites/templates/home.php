<?php
/**
 * İşletme sitesinin ana sayfası (tek sayfa). Düzen sektöre göre değişir (Sectors): açılış (hero), hizmet listesi biçimi,
 * ekip ya da mekân kartları. Renk ve yazı tipi sektörün stilinden (assets/sektorler.css, .d-<sektör>) ve işletmenin
 * ana renginden gelir.
 *
 * Sayfa randevu sistemine bağlıdır: hizmetler, fiyatlar, ekip ve saatler panelden okunur; "şu an açık mı" ve
 * "en yakın boş saat" her açılışta güncellenir (kısa önbellekle). Tek seferlik bir sitenin yapamadığı budur.
 *
 * Veriler: $profile (OpenSlot), $content ve $gallery (sitenin kendi veritabanı), $sector, $photos (sektörün hazır
 * fotoğrafları), $nextSlot (en yakın boş saat ya da null), $preview (canlı önizleme: randevu formu yerine örnek).
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
/** @var array $profile @var array $content @var array $gallery @var array $sector @var array $photos @var bool $preview */
$slotService ??= null;
$to ??= static fn(string $id): string => '#' . $id;
$home ??= '#top';
$links ??= ['service' => [], 'person' => [], 'root' => '', 'blog' => null, 'article' => []];
$articles ??= [];
$preview ??= false;
$nextSlot ??= null;
$now ??= new DateTimeImmutable('now');
$b = $profile['business'];
$services = $profile['services'];
$members = $profile['team']['members'];
$week = View::week($profile['hours']);
$today = View::today($profile['hours'], $b['timeZone'] ?? null, $now);
$status = View::status($profile['hours'], $b['timeZone'] ?? null, $now);
$rating = $sector['rating'] && !empty($profile['rating']['count']) ? $profile['rating'] : null;
$logo = View::imageUrl($b['logoUrl'] ?? null);
$tagline = $content['tagline'] !== '' ? $content['tagline'] : $sector['tagline'];
$mapUrl = !empty($b['address']) ? 'https://www.google.com/maps/search/?api=1&query=' . rawurlencode($b['name'] . ' ' . $b['address']) : null;
$own = static fn(int $i) => isset($gallery[$i]) ? '/medya/' . $gallery[$i]['file'] : null;
$heroImg = $own(0) ?? $photos['cover'];
$aboutImg = $own(1) ?? $photos['inside'] ?? $photos['cover'];

// Fotoğraf havuzu: önce işletmenin kendi galerisi, sonra sektörün hazır kareleri (tekrarsız). Mozaik, kolaj, bant ve
// kartlar buradan sırayla alır; hazır kareler "galeri" diye sunulmaz, yalnızca atmosfer için kullanılır.
$pool = [];
foreach (array_merge(array_map(static fn(array $g) => '/medya/' . $g['file'], array_slice($gallery, 2)), $photos['extra'] ?? [], [$photos['inside'] ?? null]) as $pp) {
    if ($pp !== null && $pp !== $heroImg && $pp !== $aboutImg && !in_array($pp, $pool, true)) { $pool[] = $pp; }
}
$pic = static fn(int $i): ?string => $pool === [] ? null : $pool[$i % count($pool)];
$band = array_values(array_unique(array_filter(array_merge([$heroImg, $aboutImg], $pool))));
$icon = $sector['key'];
$featImg = $pic(2);
$cta = $sector['cta'];
$hero = $sector['hero'];
$priceOf = static fn(array $s) => $s['price'] !== null ? View::price((float) $s['price'], $b['currency']) : null;
$typeName = $profile['team']['typeName'] ?? '';
$num = static fn(float $v) => number_format($v, 1, ',', '');
$photosOfTeam = array_filter($members, static fn(array $m) => View::imageUrl($m['photoUrl'] ?? null) !== null);
$portraits = !$sector['places'] && $members !== [] && count($photosOfTeam) === count($members);
$prices = array_values(array_filter(array_map(static fn(array $s) => $s['price'], $services), static fn($p) => $p !== null && (float) $p > 0));
$from = $prices !== [] ? View::price((float) min($prices), $b['currency']) : null;
$reminders = !empty($b['reminders']);
$slotFor = $slotService['name'] ?? null;
// pro: kurumsal öğeler (bilgi şeridi, ekip satırı, şehir); fotoğraf üstü kartlar yalnızca bölünmüş açılışta.
$pro = !empty($sector['pro']);
$proMedia = $pro && $hero === 'split';
$city = !empty($b['address']) && str_contains($b['address'], ',') ? trim((string) substr(strrchr($b['address'], ','), 1)) : null;
$workDays = View::dayRange(array_keys(array_filter($week, static fn(array $w) => $w['open'] !== null)));
// Hizmet ve ekip sayfaları (yoksa randevu bölümüne gider).
$svcUrl = static fn(array $s): string => $links['service'][(int) $s['id']] ?? '#randevu';
$personUrl = static fn(array $m): ?string => $links['person'][(int) $m['id']] ?? null;

// Sık sorulanlar: yalnızca sistemin gerçekten yaptığı şeyler ve işletmenin kendi verdiği bilgiler.
$faq = [
    ['Randevuyu nasıl alırım?', 'Bu sayfadaki formdan hizmeti' . ($typeName !== '' && !$sector['places'] ? ', ' . mb_strtolower($typeName) . ' seçimini' : '')
        . ' ve size uygun saati seçin; adınızı ve telefonunuzu yazmanız yeterli. Üyelik gerekmez.'],
    ['Randevumu değiştirebilir ya da iptal edebilir miyim?', 'Evet. Randevu sonunda verilen kod ve telefon numaranızla, bu sayfadaki formda "Rezervasyonumu yönet" bölümünden saatinizi değiştirebilir ya da iptal edebilirsiniz.'],
];
if ($reminders) {
    $faq[] = ['Randevumu unutursam?', 'Unutmazsınız: randevu saatinizden önce size hatırlatma mesajı gönderilir.'];
}
if (!empty($b['contactPhone'])) {
    $faq[] = ['Telefonla da randevu alabilir miyim?', 'Elbette. ' . $b['contactPhone'] . ' numarasından bize ulaşabilirsiniz; online randevu ise gece gündüz açıktır.'];
}
if (!empty($b['address'])) {
    $faq[] = ['Nerede bulunuyorsunuz?', $b['address'] . '. Sayfanın altındaki "Haritada göster" bağlantısıyla yol tarifi alabilirsiniz.'];
}
?>
<?= View::render('parca/ust', ['profile' => $profile, 'sector' => $sector, 'content' => $content, 'preview' => $preview, 'to' => $to, 'home' => $home, 'overHero' => in_array($hero, ['cover', 'stage'], true), 'blog' => $links['blog'] ?? null]) ?>
<main id="top">
<?php if ($hero === 'stage'):
    // Sahne açılışı: ekranı kaplayan fotoğraf, çok iri işletme adı (kelime kelime belirir), fotoğrafın içinde canlı bilgi kartı.
    $words = preg_split('/\s+/u', trim($b['name'])) ?: [$b['name']]; ?>
<section class="hero hero-stage">
<?php if ($heroImg !== null): ?>
  <img class="stage-bg" src="<?= View::e($heroImg) ?>" alt="" fetchpriority="high">
<?php endif ?>
  <div class="wrap stage-inner">
    <p class="kicker stage-kicker"><span class="kicker-icon"><?= Icons::svg($icon) ?></span><span><?= View::e($sector['label']) ?><?php if ($city !== null): ?> · <span class="kicker-city"><?= View::e($city) ?></span><?php endif ?></span></p>
    <h1 class="stage-name"><?php foreach ($words as $wi => $w): ?><span class="w"><span style="--i:<?= $wi ?>"><?= View::e($w) ?></span></span> <?php endforeach ?></h1>
    <div class="stage-foot">
      <div class="stage-lead">
        <p class="lead"><?= View::e($tagline) ?></p>
        <div class="hero-actions">
          <a class="btn btn-large" href="#randevu"><?= View::e($cta) ?> <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
<?php if ($services !== []): ?>
          <a class="btn btn-ghost btn-large" href="#hizmetler"><?= $sector['services'] === 'menu' ? 'Fiyatlar' : 'Hizmetler' ?></a>
<?php endif ?>
        </div>
      </div>
<?php if ($nextSlot !== null || $status !== null): ?>
      <aside class="stage-card" aria-label="Bugün">
<?php if ($status !== null): ?>
        <p class="status <?= $status['open'] ? 'is-open' : 'is-closed' ?>"><span class="status-dot" aria-hidden="true"></span><span><strong><?= View::e($status['text']) ?></strong> · <?= View::e($status['detail']) ?></span></p>
<?php endif ?>
<?php if ($nextSlot !== null): ?>
        <a class="stage-slot" href="#randevu">
          <span class="stage-slot-label">En yakın boş saat<?= $slotFor !== null ? ' · ' . View::e($slotFor) : '' ?></span>
          <strong><?= View::e(View::when($nextSlot, $now)) ?></strong>
          <span class="stage-slot-go">Bu saati al <?= Icons::svg('arrow', 'icon icon-arrow') ?></span>
        </a>
<?php endif ?>
      </aside>
<?php endif ?>
    </div>
  </div>
  <div class="stage-strip">
    <ul class="wrap stage-strip-row">
<?php if ($members !== []): ?>
      <li><a href="#ekip"><span class="hero-team-faces" aria-hidden="true">
<?php foreach (array_slice($members, 0, 3) as $m): $mp = View::imageUrl($m['photoUrl'] ?? null); ?>
        <?= $mp !== null ? '<img src="' . View::e($mp) . '" alt="" width="32" height="32">' : '<span>' . ($sector['places'] ? Icons::svg($icon) : View::e(View::initials($m['name']))) . '</span>' ?>
<?php endforeach ?>
      </span><span><strong><?= count($members) ?> <?= View::e(mb_strtolower($typeName !== '' ? $typeName : 'uzman')) ?></strong><?= $workDays !== '' ? ' · ' . View::e($workDays) : '' ?></span></a></li>
<?php endif ?>
      <li><?= Icons::svg('clock') ?><span><?= $today['open'] !== null ? 'Bugün <strong>' . View::e($today['open'] . ' – ' . $today['close']) . '</strong>' : 'Bugün kapalı' ?></span></li>
<?php if ($rating !== null): ?>
      <li><?= Icons::svg('star') ?><span><strong><?= View::e($num((float) $rating['average'])) ?></strong> / 5 · <?= (int) $rating['count'] ?> değerlendirme</span></li>
<?php endif ?>
<?php if (!empty($b['address'])): ?>
      <li class="stage-address"><?= Icons::svg('pin') ?><span><?= View::e($b['address']) ?></span></li>
<?php endif ?>
      <li class="stage-scroll" aria-hidden="true"><span></span></li>
    </ul>
  </div>
</section>
<?php else: ?>
<section class="hero hero-<?= View::e($hero) ?><?= $proMedia ? ' hero-pro' : '' ?><?= $pro ? ' hero-util' : '' ?>">
<?php if ($hero === 'cover' && $heroImg !== null): ?>
  <img class="hero-bg" src="<?= View::e($heroImg) ?>" alt="" fetchpriority="high">
<?php endif ?>
  <div class="wrap hero-grid">
    <div class="hero-text">
      <p class="kicker"><span class="kicker-icon"><?= Icons::svg($icon) ?></span><span><?= View::e($sector['label']) ?><?php if ($pro && $city !== null): ?> · <span class="kicker-city"><?= View::e($city) ?></span><?php endif ?></span></p>
      <h1><?= View::e($b['name']) ?></h1>
      <p class="lead"><?= View::e($tagline) ?></p>
      <div class="hero-actions">
        <a class="btn btn-large" href="#randevu"><?= View::e($cta) ?> <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
<?php if ($services !== []): ?>
        <a class="btn btn-ghost btn-large" href="#hizmetler"><?= $sector['services'] === 'menu' ? 'Fiyatlar' : 'Hizmetler' ?></a>
<?php endif ?>
      </div>
<?php if ($pro && $members !== []): ?>
      <a class="hero-team" href="#ekip">
        <span class="hero-team-faces" aria-hidden="true">
<?php foreach (array_slice($members, 0, 4) as $m): $mp = View::imageUrl($m['photoUrl'] ?? null); ?>
          <?= $mp !== null ? '<img src="' . View::e($mp) . '" alt="" width="40" height="40">' : '<span>' . ($sector['places'] ? Icons::svg($icon) : View::e(View::initials($m['name']))) . '</span>' ?>
<?php endforeach ?>
        </span>
        <span class="hero-team-text"><strong><?= count($members) ?> <?= View::e(mb_strtolower($typeName !== '' ? $typeName : 'uzman')) ?></strong><?php if ($workDays !== ''): ?><small><?= View::e($workDays) ?> · randevuyla</small><?php endif ?></span>
      </a>
<?php endif ?>
<?php if ($nextSlot !== null && !($proMedia && $heroImg !== null)): ?>
      <a class="next-slot" href="#randevu">
        <span class="next-slot-pulse" aria-hidden="true"></span>
        <span class="next-slot-text">
          <span class="next-slot-label">En yakın boş saat<?= $slotFor !== null ? ' · ' . View::e($slotFor) : '' ?></span>
          <strong><?= View::e(View::when($nextSlot, $now)) ?></strong>
        </span>
        <span class="next-slot-go">Bu saati al <?= Icons::svg('arrow', 'icon icon-arrow') ?></span>
      </a>
<?php endif ?>
      <ul class="hero-facts">
<?php if ($status !== null && !($proMedia && $heroImg !== null)): ?>
        <li class="status <?= $status['open'] ? 'is-open' : 'is-closed' ?>"><span class="status-dot" aria-hidden="true"></span><span><strong><?= View::e($status['text']) ?></strong> · <?= View::e($status['detail']) ?></span></li>
<?php endif ?>
<?php if ($rating !== null): ?>
        <li><?= Icons::svg('star') ?><span><strong><?= View::e($num((float) $rating['average'])) ?></strong> / 5 · <?= (int) $rating['count'] ?> değerlendirme</span></li>
<?php endif ?>
<?php if (!empty($b['address'])): ?>
        <li class="hero-address"><?= Icons::svg('pin') ?><?= View::e($b['address']) ?></li>
<?php endif ?>
      </ul>
    </div>
<?php if ($hero !== 'cover' && $heroImg !== null): ?>
<?php $mosaic = in_array($hero, ['center', 'editorial'], true) && $pic(1) !== null; ?>
    <figure class="hero-media<?= $mosaic ? ' hero-mosaic' : '' ?>">
<?php if ($mosaic && $hero === 'center'): ?>
      <img class="mosaic-side" src="<?= View::e((string) $pic(0)) ?>" alt="" decoding="async">
<?php endif ?>
      <img class="hero-main" src="<?= View::e($heroImg) ?>" alt="<?= View::e($b['name']) ?>" fetchpriority="high">
<?php if ($mosaic): ?>
      <img class="mosaic-side" src="<?= View::e((string) $pic($hero === 'center' ? 1 : 0)) ?>" alt="" decoding="async">
<?php if ($hero === 'editorial'): ?>
      <img class="mosaic-side" src="<?= View::e((string) $pic(1)) ?>" alt="" decoding="async">
<?php endif ?>
<?php elseif ($hero === 'split' && $pic(0) !== null): ?>
      <img class="hero-inset" src="<?= View::e((string) $pic(0)) ?>" alt="" decoding="async">
<?php endif ?>
<?php if ($proMedia && $status !== null): ?>
      <p class="hero-chip status <?= $status['open'] ? 'is-open' : 'is-closed' ?>"><span class="status-dot" aria-hidden="true"></span><span><strong><?= View::e($status['text']) ?></strong> · <?= View::e($status['detail']) ?></span></p>
<?php endif ?>
<?php if ($proMedia && $nextSlot !== null): ?>
      <a class="next-slot hero-float" href="#randevu">
        <span class="next-slot-pulse" aria-hidden="true"></span>
        <span class="next-slot-text">
          <span class="next-slot-label">En yakın boş saat<?= $slotFor !== null ? ' · ' . View::e($slotFor) : '' ?></span>
          <strong><?= View::e(View::when($nextSlot, $now)) ?></strong>
        </span>
        <span class="next-slot-go">Bu saati al <?= Icons::svg('arrow', 'icon icon-arrow') ?></span>
      </a>
<?php endif ?>
    </figure>
<?php endif ?>
  </div>
</section>
<?php endif ?>

<?php if ($services !== []):
    // Kayan hizmet bandı (süs; hizmetler aşağıda ayrıca listelenir). Az hizmette liste tekrarlanır ki bant boş kalmasın.
    $tick = array_column($services, 'name');
    while (count($tick) < 8) { $tick = array_merge($tick, array_column($services, 'name')); } ?>
<div class="ticker" aria-hidden="true">
  <div class="ticker-track">
<?php for ($t = 0; $t < 2; $t++): ?>
    <ul>
<?php foreach ($tick as $tn): ?>
      <li><?= View::e($tn) ?></li><li class="ticker-sep"><?= Icons::svg($icon) ?></li>
<?php endforeach ?>
    </ul>
<?php endfor ?>
  </div>
</div>
<?php endif ?>

<?php if ($services !== []): ?>
<section class="section" id="hizmetler">
  <div class="wrap">
    <div class="section-head section-head-split">
      <div>
        <p class="eyebrow">Hizmetler</p>
        <h2><?= View::e($sector['services_title']) ?></h2>
      </div>
      <p class="section-note"><?= count($services) ?> hizmet<?= $from !== null ? ' · en düşük ücret ' . View::e($from) : '' ?>. Hepsi online randevuya açık.</p>
    </div>
<?php if ($sector['services'] === 'menu'): ?>
    <div class="menu-wrap<?= $pic(0) !== null ? '' : ' no-photo' ?>">
<?php if ($pic(0) !== null): ?>
    <figure class="menu-photo"><img src="<?= View::e((string) $pic(0)) ?>" alt="" loading="lazy"></figure>
<?php endif ?>
    <ul class="menu">
<?php foreach ($services as $s): ?>
      <li>
        <a class="menu-link" href="<?= View::e($svcUrl($s)) ?>">
          <span class="menu-line">
            <span class="menu-name"><?= View::e($s['name']) ?></span>
            <span class="menu-dots" aria-hidden="true"></span>
            <span class="menu-price"><?= View::e($priceOf($s) ?? 'Bilgi alın') ?></span>
          </span>
          <span class="menu-meta"><?= View::e(View::duration((int) $s['durationMinutes'])) ?><?= !empty($s['description']) ? ' · ' . View::e($s['description']) : '' ?></span>
        </a>
      </li>
<?php endforeach ?>
    </ul>
    </div>
<?php elseif ($sector['services'] === 'rows'): ?>
    <ol class="rows">
<?php foreach ($services as $i => $s): ?>
      <li<?= $pic($i) !== null ? ' data-img="' . View::e((string) $pic($i)) . '"' : '' ?>>
        <span class="row-no"><?= sprintf('%02d', $i + 1) ?></span>
        <div class="row-main">
          <h3><a href="<?= View::e($svcUrl($s)) ?>"><?= View::e($s['name']) ?></a></h3>
<?php if (!empty($s['description'])): ?>
          <p><?= View::e($s['description']) ?></p>
<?php endif ?>
        </div>
        <span class="row-time"><?= Icons::svg('clock') ?><?= View::e(View::duration((int) $s['durationMinutes'])) ?></span>
        <span class="row-price"><?= View::e($priceOf($s) ?? 'Bilgi alın') ?></span>
        <a class="row-go" href="<?= View::e($svcUrl($s)) ?>" aria-label="<?= View::e($s['name']) ?>: ayrıntılar ve boş saatler"><?= Icons::svg('arrow') ?></a>
      </li>
<?php endforeach ?>
    </ol>
<?php else: ?>
<?php
    // İlk hizmet öne çıkar; boyu hizmet sayısına göre seçilir ki 3 sütunda son satırda tek kart kalmasın.
    $feat = count($services) === 2 ? 'two' : ['big', 'wide', 'tall'][count($services) % 3];
?>
    <ul class="cards cards-feat feat-<?= $feat ?>">
<?php foreach ($services as $i => $s): ?>
      <li class="card-service<?= $i === 0 ? ' card-feature' . ($featImg !== null ? ' has-photo' : '') : '' ?>">
<?php if ($i === 0 && $featImg !== null): ?>
        <img class="card-photo" src="<?= View::e($featImg) ?>" alt="" loading="lazy">
<?php elseif ($i === 0): ?>
        <span class="card-mark" aria-hidden="true"><?= Icons::svg(View::serviceIcon($s['name'], $icon)) ?></span>
<?php endif ?>
        <span class="card-top"><span class="card-icon"><?= Icons::svg(View::serviceIcon($s['name'], $icon)) ?></span><span class="card-no"><?= sprintf('%02d', $i + 1) ?></span></span>
<?php if ($i === 0): ?>
        <span class="card-badge"><?= !empty($s['team']) && $members !== [] ? count($members) . ' ' . View::e(mb_strtolower($typeName !== '' ? $typeName : 'uzman')) . ' · ' : '' ?>Online randevu</span>
<?php endif ?>
        <h3><a class="card-link" href="<?= View::e($svcUrl($s)) ?>"><?= View::e($s['name']) ?></a></h3>
<?php if (!empty($s['description'])): ?>
        <p><?= View::e($s['description']) ?></p>
<?php endif ?>
        <div class="card-foot">
          <span><?= Icons::svg('clock') ?><?= View::e(View::duration((int) $s['durationMinutes'])) ?></span>
          <strong><?= View::e($priceOf($s) ?? 'Bilgi alın') ?></strong>
        </div>
        <span class="card-go" aria-hidden="true">Ayrıntılar ve boş saatler <?= Icons::svg('arrow', 'icon icon-arrow') ?></span>
      </li>
<?php endforeach ?>
    </ul>
<?php endif ?>
  </div>
</section>
<?php endif ?>

<?php if ($content['about'] !== '' || $aboutImg !== null):
    $paras = $content['about'] !== '' ? array_values(array_filter(array_map('trim', preg_split("{\n\s*\n}", $content['about']) ?: []))) : [];
    $aboutSide = $pic(1); ?>
<section class="section section-alt about" id="hakkimizda">
  <div class="wrap">
    <div class="about-top">
      <p class="eyebrow">Hakkımızda</p>
      <h2 class="about-statement"><?= View::e($tagline) ?></h2>
    </div>
    <div class="about-grid<?= $aboutImg === null ? ' no-media' : '' ?>">
<?php if ($aboutImg !== null): ?>
      <div class="about-collage<?= $aboutSide !== null ? ' has-two' : '' ?>">
        <figure class="about-media"><img src="<?= View::e($aboutImg) ?>" alt="" loading="lazy"></figure>
<?php if ($aboutSide !== null): ?>
        <figure class="about-media about-media-2"><img src="<?= View::e($aboutSide) ?>" alt="" loading="lazy"></figure>
<?php endif ?>
      </div>
<?php endif ?>
      <div class="about-text">
        <h3 class="about-name"><?= View::e($b['name']) ?></h3>
<?php foreach ($paras as $para): ?>
        <p><?= nl2br(View::e($para)) ?></p>
<?php endforeach ?>
        <dl class="stats">
<?php if ($rating !== null): ?>
          <div><dt>Müşteri puanı</dt><dd><?= View::e($num((float) $rating['average'])) ?><small>/5</small></dd></div>
<?php endif ?>
<?php if ($services !== []): ?>
          <div><dt>Hizmet</dt><dd data-count="<?= count($services) ?>"><?= count($services) ?></dd></div>
<?php endif ?>
<?php if ($members !== []): ?>
          <div><dt><?= View::e($sector['places'] ? $sector['nav'] : ($typeName !== '' ? $typeName : 'Ekip')) ?></dt><dd data-count="<?= count($members) ?>"><?= count($members) ?></dd></div>
<?php endif ?>
          <div><dt>Online randevu</dt><dd>7/24</dd></div>
        </dl>
        <a class="btn about-cta" href="#randevu"><?= View::e($cta) ?> <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
      </div>
    </div>
  </div>
</section>
<?php endif ?>

<?php if (count($band) >= 3): ?>
<div class="photo-band" aria-hidden="true">
  <div class="photo-track">
<?php for ($t = 0; $t < 2; $t++): foreach ($band as $bi => $bp): ?>
    <img src="<?= View::e($bp) ?>" alt="" loading="lazy" decoding="async" class="pb-<?= $bi % 3 ?>">
<?php endforeach; endfor ?>
  </div>
</div>
<?php endif ?>

<?php if ($members !== []): ?>
<section class="section" id="ekip">
  <div class="wrap">
    <div class="section-head section-head-split">
      <div>
        <p class="eyebrow"><?= View::e($sector['nav']) ?></p>
        <h2><?= View::e($sector['team']) ?></h2>
      </div>
<?php if ($workDays !== ''): ?>
      <p class="section-note"><?= count($members) ?> <?= View::e(mb_strtolower($sector['places'] ? $sector['nav'] : ($typeName !== '' ? $typeName : 'uzman'))) ?> · <?= View::e($workDays) ?> · online randevuya açık.</p>
<?php endif ?>
    </div>
<?php if ($portraits): ?>
    <ul class="team team-portraits">
<?php foreach ($members as $m): ?>
      <li class="member">
        <img class="member-photo" src="<?= View::e((string) View::imageUrl($m['photoUrl'] ?? null)) ?>" alt="<?= View::e($m['name']) ?>" loading="lazy" width="320" height="400">
        <h3><?php if ($personUrl($m) !== null): ?><a href="<?= View::e($personUrl($m)) ?>"><?= View::e($m['name']) ?></a><?php else: ?><?= View::e($m['name']) ?><?php endif ?></h3>
<?php if (!empty($m['description'])): ?>
        <p><?= View::e($m['description']) ?></p>
<?php endif ?>
      </li>
<?php endforeach ?>
    </ul>
<?php elseif (!$sector['places']): ?>
    <ol class="roster">
<?php foreach ($members as $mi => $m):
    $photo = View::imageUrl($m['photoUrl'] ?? null);
    $mDays = View::dayRange(array_column($m['hours'] ?? [], 'day')); ?>
      <li class="roster-row">
        <span class="roster-no" aria-hidden="true"><?= sprintf('%02d', $mi + 1) ?></span>
<?php if ($photo !== null): ?>
        <img class="roster-face" src="<?= View::e($photo) ?>" alt="" loading="lazy" width="72" height="72">
<?php else: ?>
        <span class="roster-face" aria-hidden="true"><?= View::e(View::initials($m['name'])) ?></span>
<?php endif ?>
        <div class="roster-main">
          <h3><a class="card-link" href="<?= View::e($personUrl($m) ?? '#randevu') ?>"><?= View::e($m['name']) ?></a></h3>
          <p><?= View::e(!empty($m['description']) ? $m['description'] : $typeName) ?></p>
        </div>
<?php if ($mDays !== ''): ?>
        <small class="member-days roster-days"><?= Icons::svg('clock') ?><?= View::e($mDays) ?></small>
<?php endif ?>
        <span class="roster-go" aria-hidden="true"><?= $personUrl($m) !== null ? 'Profil' : 'Randevu al' ?> <?= Icons::svg('arrow') ?></span>
      </li>
<?php endforeach ?>
    </ol>
<?php else: ?>
    <ul class="team team-tiles<?= $sector['places'] ? ' team-places' : '' ?>">
<?php foreach ($members as $mi => $m):
    $photo = View::imageUrl($m['photoUrl'] ?? null);
    $tileImg = $photo ?? ($sector['places'] ? $pic($mi + 1) : null);
    $mDays = View::dayRange(array_column($m['hours'] ?? [], 'day')); ?>
      <li class="tile<?= $tileImg !== null ? ' has-photo' : '' ?>">
<?php if ($tileImg !== null): ?>
        <img class="tile-photo" src="<?= View::e($tileImg) ?>" alt="" loading="lazy">
<?php else: ?>
        <span class="tile-mono" aria-hidden="true"><?= View::e(View::initials($m['name'])) ?></span>
<?php endif ?>
        <div class="tile-text">
          <h3><a class="card-link" href="<?= View::e($personUrl($m) ?? '#randevu') ?>"><?= View::e($m['name']) ?></a></h3>
          <p><?= View::e(!empty($m['description']) ? $m['description'] : ($sector['places'] ? 'Online rezervasyona açık' : $typeName)) ?></p>
<?php if ($mDays !== ''): ?>
          <small class="member-days"><?= Icons::svg('clock') ?><?= View::e($mDays) ?></small>
<?php endif ?>
        </div>
        <span class="tile-go" aria-hidden="true"><?= Icons::svg('arrow') ?></span>
      </li>
<?php endforeach ?>
    </ul>
<?php endif ?>
  </div>
</section>
<?php endif ?>

<?php if ($gallery !== []): ?>
<section class="section section-alt" id="galeri">
  <div class="wrap">
    <div class="section-head">
      <p class="eyebrow">Galeri</p>
      <h2><?= View::e($sector['gallery']) ?></h2>
    </div>
    <ul class="gallery">
<?php foreach ($gallery as $g): ?>
      <li>
        <a href="/medya/<?= View::e($g['file']) ?>" target="_blank" rel="noopener">
          <img src="/medya/<?= View::e($g['file']) ?>" alt="<?= View::e($g['caption'] !== '' ? $g['caption'] : $b['name']) ?>" loading="lazy">
        </a>
<?php if ($g['caption'] !== ''): ?>
        <span><?= View::e($g['caption']) ?></span>
<?php endif ?>
      </li>
<?php endforeach ?>
    </ul>
  </div>
</section>
<?php endif ?>

<?php if ($articles !== [] && ($links['blog'] ?? null) !== null): ?>
<section class="section" id="yazilar">
  <div class="wrap">
    <div class="section-head section-head-split">
      <div>
        <p class="eyebrow"><?= View::e($sector['articles_title']) ?></p>
        <h2><?= View::e($sector['articles_note'] !== null ? 'Bilmeniz gerekenler' : 'Son yazılar') ?></h2>
      </div>
      <a class="section-more" href="<?= View::e($links['blog']) ?>">Tüm yazılar <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
    </div>
    <div class="posts">
<?php foreach (array_slice($articles, 0, 3) as $ai => $a): ?>
      <?= View::render('parca/yazi-kart', ['article' => $a, 'url' => $links['article'][$a['id']], 'sector' => $sector, 'profile' => $profile, 'i' => $ai]) ?>
<?php endforeach ?>
    </div>
  </div>
</section>
<?php endif ?>

<?= View::render('parca/randevu', ['profile' => $profile, 'sector' => $sector, 'preview' => $preview]) ?>

<section class="section" id="sss">
  <div class="wrap faq-grid">
    <div class="section-head">
      <p class="eyebrow">Sık sorulanlar</p>
      <h2>Merak edilenler</h2>
      <p class="muted">Aradığınızı bulamadıysanız bize yazın ya da arayın.</p>
<?php if (!empty($b['contactPhone']) || $content['whatsapp'] !== ''): ?>
      <div class="faq-help">
        <p class="faq-help-title">Sorunuzu doğrudan sorun</p>
        <div class="faq-help-links">
<?php if (!empty($b['contactPhone'])): ?>
          <a class="btn" href="<?= View::e(View::phoneLink($b['contactPhone'])) ?>"><?= Icons::svg('phone') ?> <?= View::e($b['contactPhone']) ?></a>
<?php endif ?>
<?php if ($content['whatsapp'] !== ''): ?>
          <a class="btn btn-ghost" href="https://wa.me/<?= View::e($content['whatsapp']) ?>" target="_blank" rel="noopener"><?= Icons::svg('whatsapp') ?> WhatsApp</a>
<?php endif ?>
        </div>
      </div>
<?php endif ?>
    </div>
    <div class="faq">
<?php foreach ($faq as $i => [$q, $a]): ?>
      <details<?= $i === 0 ? ' open' : '' ?>>
        <summary><?= View::e($q) ?></summary>
        <p><?= View::e($a) ?></p>
      </details>
<?php endforeach ?>
    </div>
  </div>
</section>

<section class="section contact" id="iletisim">
  <div class="wrap">
    <div class="contact-panel">
      <div class="contact-main">
        <p class="eyebrow">İletişim</p>
        <h2>Bize ulaşın</h2>
<?php if (!empty($b['address'])): ?>
        <p class="contact-address"><?= View::e($b['address']) ?></p>
<?php endif ?>
        <ul class="contact-links">
<?php if (!empty($b['contactPhone'])): ?>
          <li><a href="<?= View::e(View::phoneLink($b['contactPhone'])) ?>"><?= Icons::svg('phone') ?><span><small>Telefon</small><?= View::e($b['contactPhone']) ?></span></a></li>
<?php endif ?>
<?php if ($content['whatsapp'] !== ''): ?>
          <li><a href="https://wa.me/<?= View::e($content['whatsapp']) ?>" target="_blank" rel="noopener"><?= Icons::svg('whatsapp') ?><span><small>WhatsApp</small>Mesaj gönderin</span></a></li>
<?php endif ?>
<?php if (!empty($b['contactEmail'])): ?>
          <li><a href="mailto:<?= View::e($b['contactEmail']) ?>"><?= Icons::svg('mail') ?><span><small>E-posta</small><?= View::e($b['contactEmail']) ?></span></a></li>
<?php endif ?>
<?php if ($content['instagram'] !== ''): ?>
          <li><a href="https://www.instagram.com/<?= View::e($content['instagram']) ?>/" target="_blank" rel="noopener"><?= Icons::svg('instagram') ?><span><small>Instagram</small>@<?= View::e($content['instagram']) ?></span></a></li>
<?php endif ?>
<?php if ($mapUrl !== null): ?>
          <li><a href="<?= View::e($mapUrl) ?>" target="_blank" rel="noopener"><?= Icons::svg('route') ?><span><small>Yol tarifi</small>Haritada göster</span></a></li>
<?php endif ?>
        </ul>
        <a class="btn btn-large contact-cta" href="#randevu"><?= Icons::svg('calendar') ?><?= View::e($cta) ?></a>
      </div>
      <div class="contact-hours">
        <h3>Çalışma saatleri</h3>
<?php if ($status !== null): ?>
        <p class="status <?= $status['open'] ? 'is-open' : 'is-closed' ?>"><span class="status-dot" aria-hidden="true"></span><span><strong><?= View::e($status['text']) ?></strong> · <?= View::e($status['detail']) ?></span></p>
<?php endif ?>
        <table class="hours">
<?php foreach ($week as $d => $w): ?>
          <tr class="<?= $w['open'] === null ? 'closed' : '' ?><?= $d === $today['day'] ? ' today' : '' ?>">
            <th scope="row"><?= View::e($w['name']) ?><?= $d === $today['day'] ? ' <span class="tag">Bugün</span>' : '' ?></th>
            <td><?= $w['open'] === null ? 'Kapalı' : View::e($w['open'] . ' – ' . $w['close']) ?></td>
          </tr>
<?php endforeach ?>
        </table>
      </div>
    </div>
  </div>
</section>
</main>

<?= View::render('parca/alt', ['profile' => $profile, 'sector' => $sector, 'content' => $content, 'preview' => $preview, 'to' => $to, 'home' => $home, 'blog' => $links['blog'] ?? null]) ?>
