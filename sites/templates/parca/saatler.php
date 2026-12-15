<?php
/**
 * "Önümüzdeki boş saatler" kartı (hizmet ve ekip sayfaları). Saate tıklayınca randevu formu o günle açılır (assets/sayfa.js).
 *
 * @var list<array{date:DateTimeImmutable,slots:list<DateTimeImmutable>}> $days
 * @var string $label  Hangi hizmetin saatleri olduğu.
 * @var array $profile @var DateTimeImmutable $now @var bool $preview
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
$b = $profile['business'];
?>
<aside class="slot-card" aria-labelledby="slot-card-title">
  <p class="slot-card-head"><span class="next-slot-pulse" aria-hidden="true"></span><strong id="slot-card-title">Önümüzdeki boş saatler</strong></p>
  <p class="slot-card-sub"><?= View::e($label) ?> · <?= $preview ? 'örnek saatler' : 'takvimden canlı' ?></p>
<?php if ($days === []): ?>
  <p class="slot-empty">Önümüzdeki günlerde online boş saat görünmüyor.<?= !empty($b['contactPhone']) ? ' Telefonla sorabilirsiniz: <a href="' . View::e(View::phoneLink($b['contactPhone'])) . '">' . View::e($b['contactPhone']) . '</a>' : '' ?></p>
<?php else: ?>
  <div class="slot-days">
<?php foreach ($days as $d): ?>
    <div class="slot-day">
      <span class="slot-day-name"><?= View::e(View::dayLabel($d['date'], $now)) ?></span>
      <ul class="slot-times">
<?php foreach ($d['slots'] as $t): ?>
        <li><a href="#randevu" data-date="<?= View::e($d['date']->format('Y-m-d')) ?>" aria-label="<?= View::e(View::dayLabel($d['date'], $now) . ' ' . $t->format('H:i')) ?> için randevu"><?= View::e($t->format('H:i')) ?></a></li>
<?php endforeach ?>
      </ul>
    </div>
<?php endforeach ?>
  </div>
<?php endif ?>
  <a class="slot-all" href="#randevu"><?= Icons::svg('calendar') ?>Tüm takvimi görün <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
</aside>
