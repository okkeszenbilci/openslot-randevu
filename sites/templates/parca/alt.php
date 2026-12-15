<?php
/**
 * Sitenin alt bilgisi ve mobilde sabit randevu düğmesi.
 *
 * @var array $profile @var array $sector @var array $content @var callable(string):string $to
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
$b = $profile['business'];
$cta = $sector['cta'];
$tagline = $content['tagline'] !== '' ? $content['tagline'] : $sector['tagline'];
$kvkk ??= '/kvkk';
$blog ??= null;
?>
<footer class="site-footer">
  <div class="wrap footer-grid">
    <div class="footer-about">
      <span class="footer-brand"><?= View::e($b['name']) ?></span>
      <p><?= View::e($tagline) ?></p>
    </div>
    <nav class="footer-links" aria-label="Alt bağlantılar">
<?php if ($profile['services'] !== []): ?>      <a href="<?= View::e($to('hizmetler')) ?>">Hizmetler</a>
<?php endif ?>
<?php if ($profile['team']['members'] !== []): ?>      <a href="<?= View::e($to('ekip')) ?>"><?= View::e($sector['nav']) ?></a>
<?php endif ?>
<?php if ($blog !== null): ?>      <a href="<?= View::e($blog) ?>"><?= View::e($sector['articles_title']) ?></a>
<?php endif ?>
      <a href="#randevu"><?= View::e($cta) ?></a>
      <a href="<?= View::e($to('iletisim')) ?>">İletişim</a>
    </nav>
  </div>
  <div class="wrap footer-row">
    <span>© <?= date('Y') ?> <?= View::e($b['name']) ?></span>
    <a href="<?= View::e($kvkk) ?>">Kişisel verilerin korunması</a>
    <span class="footer-note">Randevu altyapısı: OpenSlot</span>
  </div>
</footer>
<a class="mobile-cta btn" href="#randevu"><?= Icons::svg('calendar') ?><?= View::e($cta) ?></a>
