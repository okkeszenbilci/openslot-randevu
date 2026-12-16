<?php
/**
 * Hizmet sayfası (/hizmet/<ad>): açıklama, süre ve ücret paneldeki kayıttan; önümüzdeki boş saatler takvimden;
 * randevu formu bu hizmetle açılır.
 *
 * @var array $profile @var array $content @var array $sector @var bool $preview @var array $links
 * @var string $home @var callable $to @var DateTimeImmutable $now
 * @var array $service @var list<array> $people @var list<array> $days
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\Pages;
use OpenSlot\Sites\View;
$b = $profile['business'];
$cta = $sector['cta'];
$price = $service['price'] !== null ? View::price((float) $service['price'], $b['currency']) : null;
$others = array_values(array_filter($profile['services'], static fn(array $s) => (int) $s['id'] !== (int) $service['id']));
$typeName = $profile['team']['typeName'] ?? '';
$shared = ['profile' => $profile, 'sector' => $sector, 'content' => $content, 'preview' => $preview, 'to' => $to, 'home' => $home, 'blog' => $links['blog'] ?? null, 'overHero' => true];
?>
<?= View::render('parca/ust', $shared) ?>
<main id="top" class="page">
<?php $bannerImg = Pages::banner($banners ?? [], (int) $service['id']); ?>
<section class="page-hero page-hero-photo">
<?php if ($bannerImg !== null): ?>
  <img class="page-hero-bg" src="<?= View::e($bannerImg) ?>" alt="" fetchpriority="high">
<?php endif ?>
  <div class="wrap page-hero-grid">
    <div class="page-hero-text">
      <nav class="crumbs" aria-label="Sayfa yolu">
        <a href="<?= View::e($home) ?>">Ana sayfa</a><span aria-hidden="true">/</span><a href="<?= View::e($to('hizmetler')) ?>">Hizmetler</a><span aria-hidden="true">/</span><span aria-current="page"><?= View::e($service['name']) ?></span>
      </nav>
      <p class="kicker"><span class="kicker-icon"><?= Icons::svg($sector['key']) ?></span><?= View::e($b['name']) ?></p>
      <h1><?= View::e($service['name']) ?></h1>
      <p class="lead"><?= View::e(!empty($service['description']) ? $service['description'] : $sector['tagline']) ?></p>
      <ul class="page-facts">
        <li><?= Icons::svg('clock') ?><span><small>Süre</small><?= View::e(View::duration((int) $service['durationMinutes'])) ?></span></li>
        <li><?= Icons::svg('tag') ?><span><small>Ücret</small><?= View::e($price ?? 'Bilgi alın') ?></span></li>
        <li><?= Icons::svg('calendar') ?><span><small>Randevu</small>Online, üyeliksiz</span></li>
      </ul>
      <div class="hero-actions">
        <a class="btn btn-large" href="#randevu"><?= View::e($cta) ?> <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
<?php if (!empty($b['contactPhone'])): ?>
        <a class="btn btn-ghost btn-large" href="<?= View::e(View::phoneLink($b['contactPhone'])) ?>"><?= Icons::svg('phone') ?>Arayın</a>
<?php endif ?>
      </div>
    </div>
    <?= View::render('parca/saatler', ['days' => $days, 'label' => $service['name'], 'profile' => $profile, 'now' => $now, 'preview' => $preview]) ?>
  </div>
</section>

<section class="section page-body">
  <div class="wrap page-grid">
    <div class="page-main">
      <h2>Randevu nasıl işler?</h2>
      <ol class="page-steps">
        <li><span>1</span><div><strong>Gün ve saati seçin</strong><p>Takvimde yalnızca gerçekten boş olan saatler görünür<?= $people !== [] && !empty($b['resourceChoice']) && !$sector['places'] ? '; dilerseniz ' . View::e(mb_strtolower($typeName !== '' ? $typeName : 'kişi')) . ' de seçebilirsiniz' : '' ?>.</p></div></li>
        <li><span>2</span><div><strong>Adınızı ve telefonunuzu yazın</strong><p>Üyelik gerekmez. Randevunuz takvime hemen işlenir<?= !empty($b['reminders']) ? ', saatinizden önce hatırlatma mesajı gelir' : '' ?>.</p></div></li>
        <li><span>3</span><div><strong>Gerekirse değiştirin</strong><p>Size verilen kod ve telefon numaranızla saatinizi kendiniz değiştirebilir ya da iptal edebilirsiniz.</p></div></li>
      </ol>
<?php if ($people !== []): ?>
      <h2><?= View::e($sector['places'] ? 'Bu hizmetin verildiği yerler' : 'Bu hizmeti veren ' . mb_strtolower($sector['team'])) ?></h2>
      <ul class="page-people">
<?php foreach ($people as $m): $photo = View::imageUrl($m['photoUrl'] ?? null); ?>
        <li>
          <a href="<?= View::e($links['person'][(int) $m['id']]) ?>">
<?php if ($photo !== null): ?>
            <img class="member-thumb" src="<?= View::e($photo) ?>" alt="" loading="lazy" width="56" height="56">
<?php elseif ($sector['places']): ?>
            <span class="member-thumb member-place" aria-hidden="true"><?= Icons::svg($sector['key']) ?></span>
<?php else: ?>
            <span class="member-thumb member-mono" aria-hidden="true"><?= View::e(View::initials($m['name'])) ?></span>
<?php endif ?>
            <span class="page-people-text"><strong><?= View::e($m['name']) ?></strong><small><?= View::e(!empty($m['description']) ? $m['description'] : $typeName) ?></small></span>
            <?= Icons::svg('arrow', 'icon icon-arrow') ?>
          </a>
        </li>
<?php endforeach ?>
      </ul>
<?php endif ?>
    </div>
    <div class="page-side">
<?php if ($others !== []): ?>
      <div class="side-card">
        <h2 class="side-title">Diğer hizmetler</h2>
        <ul class="side-links">
<?php foreach ($others as $o): ?>
          <li><a href="<?= View::e($links['service'][(int) $o['id']]) ?>"><span><?= View::e($o['name']) ?></span><small><?= View::e($o['price'] !== null ? View::price((float) $o['price'], $b['currency']) : View::duration((int) $o['durationMinutes'])) ?></small></a></li>
<?php endforeach ?>
        </ul>
      </div>
<?php endif ?>
      <?= View::render('parca/iletisim-kart', ['profile' => $profile, 'content' => $content, 'now' => $now]) ?>
    </div>
  </div>
</section>

<?= View::render('parca/randevu', ['profile' => $profile, 'sector' => $sector, 'preview' => $preview, 'preset' => ['service' => (int) $service['id']],
    'bookingLead' => $service['name'] . ' için gün ve saati seçin.']) ?>
</main>
<?= View::render('parca/alt', $shared + ['kvkk' => $kvkk]) ?>
