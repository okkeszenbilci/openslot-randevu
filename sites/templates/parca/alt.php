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
  <div class="wrap"><p class="footer-mark" aria-hidden="true"><?= View::e($b['name']) ?></p></div>
</footer>
<?php
// Tek iletişim düğmesi: telefon, WhatsApp ve yol tarifi bir menüde (birbirinin üstüne binen ayrı düğmeler yerine).
// Mobilde yanında randevu düğmesi; randevu bölümü ekrandayken o düğme gizlenir (sayfa.js).
$phone = !empty($b['contactPhone']) ? $b['contactPhone'] : null;
$wa = $content['whatsapp'] !== '' ? $content['whatsapp'] : null;
$route = !empty($b['address']) ? 'https://www.google.com/maps/dir/?api=1&destination=' . rawurlencode($b['name'] . ' ' . $b['address']) : null;
$st = View::status($profile['hours'], $b['timeZone'] ?? null);
?>
<div class="dock">
  <a class="btn dock-book" href="#randevu"><?= Icons::svg('calendar') ?><?= View::e($cta) ?></a>
<?php if ($phone !== null || $wa !== null || $route !== null): ?>
  <details class="fab">
    <summary aria-label="Bize ulaşın"><span class="fab-open"><?= Icons::svg('chat') ?></span><span class="fab-close"><?= Icons::svg('close') ?></span></summary>
    <div class="fab-menu">
      <p class="fab-head"><strong>Bize ulaşın</strong><?php if ($st !== null): ?><span class="status <?= $st['open'] ? 'is-open' : 'is-closed' ?>"><span class="status-dot" aria-hidden="true"></span><?= View::e($st['text']) ?> · <?= View::e($st['detail']) ?></span><?php endif ?></p>
      <a class="fab-item fab-primary" href="#randevu"><?= Icons::svg('calendar') ?><span><strong><?= View::e($cta) ?></strong><small>Boş saatleri görün, online alın</small></span></a>
<?php if ($phone !== null): ?>
      <a class="fab-item" href="<?= View::e(View::phoneLink($phone)) ?>"><?= Icons::svg('phone') ?><span><strong>Arayın</strong><small><?= View::e($phone) ?></small></span></a>
<?php endif ?>
<?php if ($wa !== null): ?>
      <a class="fab-item" href="https://wa.me/<?= View::e($wa) ?>" target="_blank" rel="noopener"><?= Icons::svg('whatsapp') ?><span><strong>WhatsApp</strong><small>Mesaj gönderin</small></span></a>
<?php endif ?>
<?php if ($route !== null): ?>
      <a class="fab-item" href="<?= View::e($route) ?>" target="_blank" rel="noopener"><?= Icons::svg('route') ?><span><strong>Yol tarifi</strong><small><?= View::e($b['address']) ?></small></span></a>
<?php endif ?>
    </div>
  </details>
<?php endif ?>
</div>
