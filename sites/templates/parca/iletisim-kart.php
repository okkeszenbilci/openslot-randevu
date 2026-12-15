<?php
/**
 * Alt sayfaların yan sütunundaki iletişim kartı: şu an açık mı, telefon, WhatsApp, adres.
 *
 * @var array $profile @var array $content @var DateTimeImmutable $now
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
$b = $profile['business'];
$status = View::status($profile['hours'], $b['timeZone'] ?? null, $now);
$mapUrl = !empty($b['address']) ? 'https://www.google.com/maps/search/?api=1&query=' . rawurlencode($b['name'] . ' ' . $b['address']) : null;
?>
<div class="side-card">
  <h2 class="side-title">İletişim</h2>
<?php if ($status !== null): ?>
  <p class="status <?= $status['open'] ? 'is-open' : 'is-closed' ?>"><span class="status-dot" aria-hidden="true"></span><span><strong><?= View::e($status['text']) ?></strong> · <?= View::e($status['detail']) ?></span></p>
<?php endif ?>
  <ul class="side-contact">
<?php if (!empty($b['contactPhone'])): ?>
    <li><?= Icons::svg('phone') ?><a href="<?= View::e(View::phoneLink($b['contactPhone'])) ?>"><?= View::e($b['contactPhone']) ?></a></li>
<?php endif ?>
<?php if ($content['whatsapp'] !== ''): ?>
    <li><?= Icons::svg('whatsapp') ?><a href="https://wa.me/<?= View::e($content['whatsapp']) ?>" target="_blank" rel="noopener">WhatsApp'tan yazın</a></li>
<?php endif ?>
<?php if (!empty($b['address'])): ?>
    <li><?= Icons::svg('pin') ?><span><?= View::e($b['address']) ?><?php if ($mapUrl !== null): ?><br><a href="<?= View::e($mapUrl) ?>" target="_blank" rel="noopener">Haritada göster</a><?php endif ?></span></li>
<?php endif ?>
  </ul>
</div>
