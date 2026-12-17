<?php
/**
 * Randevu bölümü. Alt sayfalarda form, sayfanın hizmetiyle (ve kişisiyle) açılır: $preset = ['service' => no, 'resource' => no].
 *
 * @var array $profile @var array $sector @var bool $preview
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
$b = $profile['business'];
$services = $profile['services'];
$cta = $sector['cta'];
$typeName = $profile['team']['typeName'] ?? '';
$reminders = !empty($b['reminders']);
$preset ??= [];
$bookingLead ??= null;
$priceOf = static fn(array $s) => $s['price'] !== null ? View::price((float) $s['price'], $b['currency']) : null;
$demo = isset($preset['service']) ? array_values(array_filter($services, static fn(array $s) => (int) $s['id'] === (int) $preset['service'])) : [];
?>
<section class="section booking" id="randevu">
  <div class="wrap booking-grid">
    <div class="booking-text">
      <p class="eyebrow">Online randevu</p>
      <h2><?= View::e($cta) ?></h2>
      <p><?= View::e($bookingLead ?? ($typeName !== '' && !$sector['places'] ? 'Hizmeti, ' . mb_strtolower($typeName) . ' seçimini ve saati belirleyin.' : 'Hizmeti ve saati seçin.')) ?> Takvim canlıdır: yalnızca gerçekten boş olan saatler görünür.</p>
      <ol class="steps">
        <li><span>1</span><?= $sector['places'] ? 'Hizmeti ve yeri seçin' : 'Hizmeti seçin' ?></li>
        <li><span>2</span>Gün ve saati belirleyin</li>
        <li><span>3</span>Bilgilerinizi yazın, onayı alın</li>
      </ol>
      <ul class="assure">
        <li><?= Icons::svg('check') ?>Üyelik gerekmez</li>
<?php if ($reminders): ?>
        <li><?= Icons::svg('check') ?>Randevudan önce hatırlatma mesajı</li>
<?php endif ?>
        <li><?= Icons::svg('check') ?>Saatinizi kodunuzla kendiniz değiştirin</li>
        <li><?= Icons::svg('shield') ?><span>Verileriniz <a href="/kvkk">aydınlatma metnine</a> göre işlenir</span></li>
      </ul>
    </div>
    <div class="widget-box">
<?php if ($preview): ?>
      <div class="demo-widget" aria-label="Randevu formu örneği">
        <p class="demo-step"><?= $demo !== [] ? 'Seçilen hizmet' : 'Adım 1 · Hizmet seçin' ?></p>
        <ul>
<?php foreach ($demo !== [] ? $demo : array_slice($services, 0, 4) as $i => $s): ?>
          <li<?= $i === 0 ? ' class="on"' : '' ?>><span><?= View::e($s['name']) ?><small><?= View::e(View::duration((int) $s['durationMinutes'])) ?></small></span><strong><?= View::e($priceOf($s) ?? '') ?></strong></li>
<?php endforeach ?>
        </ul>
        <span class="btn demo-next">Devam et</span>
        <p class="demo-note">Önizlemede randevu alınmaz. Gerçek sitede bu form işletmenizin takvimine bağlıdır.</p>
      </div>
<?php else: ?>
      <?php /* Form kodu (yaklaşık 120 KB) sayfayla birlikte inmez: ziyaretçi bu bölüme yaklaşınca, randevu bağlantısına
           tıklayınca ya da sayfa tamamen yüklenince sayfa.js indirir; açılış fotoğrafıyla yarışmaz. */ ?>
      <openslot-booking tenant="<?= View::e($b['slug']) ?>" lang="tr"<?php foreach ($preset as $k => $v): ?> <?= View::e($k) ?>="<?= (int) $v ?>"<?php endforeach ?> data-src="<?= View::e(View::publicUrl('/widget/openslot.js')) ?>"><p class="booking-wait">Randevu formu yükleniyor…</p></openslot-booking>
      <noscript><style>.booking-wait { display: none; }</style>Online randevu için tarayıcınızda JavaScript açık olmalı<?= !empty($b['contactPhone']) ? '; telefonla da randevu alabilirsiniz: ' . View::e($b['contactPhone']) : '' ?>.</noscript>
<?php endif ?>
    </div>
  </div>
</section>

