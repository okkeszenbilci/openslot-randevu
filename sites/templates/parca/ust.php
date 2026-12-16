<?php
/**
 * İşletme sitesinin üst şeridi (ana sayfa ve hizmet/ekip sayfaları ortak).
 *
 * @var array $profile @var array $sector @var array $content @var bool $preview
 * @var callable(string):string $to  Ana sayfadaki bölümün adresi (ana sayfada "#hizmetler", alt sayfalarda "/#hizmetler").
 * @var string $home  Ana sayfanın adresi.
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
$b = $profile['business'];
$logo = View::imageUrl($b['logoUrl'] ?? null);
$overHero ??= false;
$blog ??= null;
?>
<?php if ($preview): ?>
<div class="preview-bar" role="note">
  <span><strong>Önizleme</strong> · <?= View::e($sector['label']) ?> tasarımı. İşletme, kişiler ve boş saat örnektir; randevu alınmaz.</span>
  <a href="<?= View::e(View::publicUrl('/panel/#/kayit?paket=temel')) ?>" target="_top">Bu tasarımla başlayın →</a>
</div>
<?php endif ?>
<?php if (!empty($sector['pro']) && !$overHero):
    $st = View::status($profile['hours'], $b['timeZone'] ?? null);
    $todayRow = View::today($profile['hours'], $b['timeZone'] ?? null); ?>
<div class="util-bar">
  <div class="wrap util-row">
<?php if (!empty($b['address'])): ?>
    <span class="util-item util-address"><?= Icons::svg('pin') ?><?= View::e($b['address']) ?></span>
<?php endif ?>
    <span class="util-item"><?= Icons::svg('clock') ?><?= $todayRow['open'] !== null ? 'Bugün ' . View::e($todayRow['open'] . ' – ' . $todayRow['close']) : 'Bugün kapalı' ?><?= $st !== null && $st['open'] ? ' <b class="util-open">· Açık</b>' : '' ?></span>
    <span class="util-links">
<?php if ($content['whatsapp'] !== ''): ?>
      <a href="https://wa.me/<?= View::e($content['whatsapp']) ?>" target="_blank" rel="noopener" aria-label="WhatsApp"><?= Icons::svg('whatsapp') ?><span>WhatsApp</span></a>
<?php endif ?>
<?php if ($content['instagram'] !== ''): ?>
      <a href="https://www.instagram.com/<?= View::e($content['instagram']) ?>/" target="_blank" rel="noopener" aria-label="Instagram"><?= Icons::svg('instagram') ?><span>Instagram</span></a>
<?php endif ?>
<?php if (!empty($b['contactEmail'])): ?>
      <a href="mailto:<?= View::e($b['contactEmail']) ?>"><?= Icons::svg('mail') ?><span><?= View::e($b['contactEmail']) ?></span></a>
<?php endif ?>
    </span>
  </div>
</div>
<?php endif ?>
<header class="site-header<?= $overHero ? ' over' : '' ?>">
  <div class="wrap header-row">
    <a class="brand" href="<?= View::e($home) ?>">
<?php if ($logo !== null): ?>
      <img src="<?= View::e($logo) ?>" alt="" width="40" height="40">
<?php else: ?>
      <span class="brand-mark" aria-hidden="true"><?= View::e(View::initials($b['name'])) ?></span>
<?php endif ?>
      <span class="brand-name"><?= View::e($b['name']) ?></span>
    </a>
    <nav class="nav" aria-label="Sayfa bölümleri">
<?php if ($profile['services'] !== []): ?>      <a href="<?= View::e($to('hizmetler')) ?>">Hizmetler</a>
<?php endif ?>
<?php if ($profile['team']['members'] !== []): ?>      <a href="<?= View::e($to('ekip')) ?>"><?= View::e($sector['nav']) ?></a>
<?php endif ?>
<?php if ($content['about'] !== ''): ?>      <a href="<?= View::e($to('hakkimizda')) ?>">Hakkımızda</a>
<?php endif ?>
<?php if ($blog !== null): ?>      <a href="<?= View::e($blog) ?>"><?= View::e($sector['articles_title']) ?></a>
<?php endif ?>
      <a href="<?= View::e($to('iletisim')) ?>">İletişim</a>
    </nav>
<?php if (!empty($b['contactPhone'])): ?>
    <a class="header-phone" href="<?= View::e(View::phoneLink($b['contactPhone'])) ?>" aria-label="Ara: <?= View::e($b['contactPhone']) ?>"><?= Icons::svg('phone') ?><span><?= View::e($b['contactPhone']) ?></span></a>
<?php endif ?>
    <a class="btn btn-small" href="#randevu"><?= View::e($sector['cta']) ?></a>
  </div>
</header>

