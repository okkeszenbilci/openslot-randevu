<?php
/**
 * Ekip sayfası (/hekim/<ad>, /ekip/<ad>, mekân sektörlerinde /alan/<ad>): kişi ya da yer, verdiği hizmetler,
 * kendi çalışma saatleri ve önümüzdeki boş saatleri. Randevu formu bu kişiyle açılır (işletme kişi seçimine izin
 * veriyorsa).
 *
 * @var array $profile @var array $content @var array $sector @var bool $preview @var array $links
 * @var string $home @var callable $to @var DateTimeImmutable $now
 * @var array $member @var list<array> $services @var ?array $main @var list<array> $days @var bool $choice
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\Pages;
use OpenSlot\Sites\View;
$b = $profile['business'];
$cta = $sector['cta'];
$typeName = $profile['team']['typeName'] ?? '';
$photo = View::imageUrl($member['photoUrl'] ?? null);
$week = View::week($member['hours'] ?? []);
$hasHours = ($member['hours'] ?? []) !== [];
$todayN = (int) $now->setTimezone(View::zone($b['timeZone'] ?? null))->format('N');
$others = array_values(array_filter($profile['team']['members'], static fn(array $m) => (int) $m['id'] !== (int) $member['id']));
$role = !empty($member['description']) ? $member['description'] : ($sector['places'] ? 'Online rezervasyona açık' : $typeName);
$workDays = array_keys(array_filter($week, static fn(array $w) => $w['open'] !== null));
$shared = ['profile' => $profile, 'sector' => $sector, 'content' => $content, 'preview' => $preview, 'to' => $to, 'home' => $home, 'blog' => $links['blog'] ?? null, 'overHero' => true];
$preset = $main !== null ? ['service' => (int) $main['id']] + ($choice ? ['resource' => (int) $member['id']] : []) : [];
?>
<?= View::render('parca/ust', $shared) ?>
<main id="top" class="page">
<?php $bannerImg = Pages::banner($banners ?? [], (int) $member['id'] + 7); ?>
<section class="page-hero page-hero-photo">
<?php if ($bannerImg !== null): ?>
  <img class="page-hero-bg" src="<?= View::e($bannerImg) ?>" alt="" fetchpriority="high">
<?php endif ?>
  <div class="wrap page-hero-grid">
    <div class="page-hero-text">
      <nav class="crumbs" aria-label="Sayfa yolu">
        <a href="<?= View::e($home) ?>">Ana sayfa</a><span aria-hidden="true">/</span><a href="<?= View::e($to('ekip')) ?>"><?= View::e($sector['nav']) ?></a><span aria-hidden="true">/</span><span aria-current="page"><?= View::e($member['name']) ?></span>
      </nav>
      <div class="person-head">
<?php if ($photo !== null): ?>
        <img class="person-photo" src="<?= View::e($photo) ?>" alt="<?= View::e($member['name']) ?>" width="132" height="132">
<?php elseif ($sector['places']): ?>
        <span class="person-photo person-mono" aria-hidden="true"><?= Icons::svg($sector['key']) ?></span>
<?php else: ?>
        <span class="person-photo person-mono" aria-hidden="true"><?= View::e(View::initials($member['name'])) ?></span>
<?php endif ?>
        <div>
          <p class="kicker"><span class="kicker-icon"><?= Icons::svg($sector['key']) ?></span><?= View::e($b['name']) ?></p>
          <h1><?= View::e($member['name']) ?></h1>
          <p class="person-role"><?= View::e($role) ?></p>
        </div>
      </div>
      <ul class="page-facts">
<?php if ($workDays !== []): ?>
        <li><?= Icons::svg('clock') ?><span><small>Çalışma günleri</small><?= View::e(View::dayRange($workDays)) ?></span></li>
<?php endif ?>
<?php if ($services !== []): ?>
        <li><?= Icons::svg('list') ?><span><small>Hizmet</small><?= count($services) ?> hizmet</span></li>
<?php endif ?>
        <li><?= Icons::svg('calendar') ?><span><small>Randevu</small>Online, üyeliksiz</span></li>
      </ul>
      <div class="hero-actions">
        <a class="btn btn-large" href="#randevu"><?= View::e($choice && !$sector['places'] ? $member['name'] . ' ile randevu' : $cta) ?> <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
      </div>
    </div>
<?php if ($choice && $main !== null): ?>
    <?= View::render('parca/saatler', ['days' => $days, 'label' => $main['name'], 'profile' => $profile, 'now' => $now, 'preview' => $preview]) ?>
<?php endif ?>
  </div>
</section>

<section class="section page-body">
  <div class="wrap page-grid">
    <div class="page-main">
<?php if ($services !== []): ?>
      <h2><?= View::e($sector['places'] ? 'Buradaki hizmetler' : 'Randevu verdiği hizmetler') ?></h2>
      <ul class="page-services">
<?php foreach ($services as $s): ?>
        <li>
          <a href="<?= View::e($links['service'][(int) $s['id']]) ?>">
            <span class="page-services-name"><strong><?= View::e($s['name']) ?></strong><?php if (!empty($s['description'])): ?><small><?= View::e($s['description']) ?></small><?php endif ?></span>
            <span class="page-services-meta"><?= View::e(View::duration((int) $s['durationMinutes'])) ?></span>
            <strong class="page-services-price"><?= View::e($s['price'] !== null ? View::price((float) $s['price'], $b['currency']) : 'Bilgi alın') ?></strong>
            <?= Icons::svg('arrow', 'icon icon-arrow') ?>
          </a>
        </li>
<?php endforeach ?>
      </ul>
<?php endif ?>
<?php if ($hasHours): ?>
      <h2>Çalışma saatleri</h2>
      <table class="hours page-hours">
<?php foreach ($week as $d => $w): ?>
        <tr class="<?= $w['open'] === null ? 'closed' : '' ?><?= $d === $todayN ? ' today' : '' ?>">
          <th scope="row"><?= View::e($w['name']) ?><?= $d === $todayN ? ' <span class="tag">Bugün</span>' : '' ?></th>
          <td><?= $w['open'] === null ? 'Randevu yok' : View::e($w['open'] . ' – ' . $w['close']) ?></td>
        </tr>
<?php endforeach ?>
      </table>
<?php endif ?>
    </div>
    <div class="page-side">
<?php if ($others !== []): ?>
      <div class="side-card">
        <h2 class="side-title"><?= View::e($sector['places'] ? 'Diğer yerler' : 'Ekibimizden') ?></h2>
        <ul class="side-links">
<?php foreach ($others as $o): ?>
          <li><a href="<?= View::e($links['person'][(int) $o['id']]) ?>"><span><?= View::e($o['name']) ?></span><small><?= View::e(!empty($o['description']) ? $o['description'] : $typeName) ?></small></a></li>
<?php endforeach ?>
        </ul>
      </div>
<?php endif ?>
      <?= View::render('parca/iletisim-kart', ['profile' => $profile, 'content' => $content, 'now' => $now]) ?>
    </div>
  </div>
</section>

<?= View::render('parca/randevu', ['profile' => $profile, 'sector' => $sector, 'preview' => $preview, 'preset' => $preset,
    'bookingLead' => $choice && !$sector['places'] ? $member['name'] . ' için gün ve saati seçin.' : null]) ?>
</main>
<?= View::render('parca/alt', $shared + ['kvkk' => $kvkk]) ?>
