<?php
/**
 * Canlı önizlemenin giriş sayfası: tüm sektör tasarımlarının vitrini. Her kart, o sektörün kendi renkleri ve
 * başlık yazı tipiyle (sektorler.css, .d-<sektör>) ve atmosfer fotoğrafıyla çizilir.
 *
 * @var array<string,string> $names
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\Samples;
use OpenSlot\Sites\Sectors;
use OpenSlot\Sites\View;
$home = View::publicUrl('/');
$signup = View::publicUrl('/panel/#/kayit');
?>
<div class="pv">
  <header class="pv-hero">
    <div class="wrap">
      <nav class="pv-top" aria-label="OpenSlot">
        <a class="pv-brand" href="<?= View::e($home) ?>"><span class="pv-mark" aria-hidden="true"><?= Icons::svg('calendar') ?></span> OpenSlot</a>
        <span class="pv-top-links">
          <a href="<?= View::e(View::publicUrl('/#paketler')) ?>">Paketler</a>
          <a class="pv-btn pv-btn-light" href="<?= View::e($signup) ?>">Ücretsiz kayıt ol</a>
        </span>
      </nav>
      <div class="pv-intro">
        <p class="pv-eyebrow">Site tasarımları · canlı önizleme</p>
        <h1>Her sektöre kendi karakterinde, <em>randevuya hazır</em> bir site.</h1>
        <p class="pv-lead">Tasarımlar örnek işletmelerle gösterilir. Kendi sitenizde adınız, renginiz, hizmetleriniz,
          fiyatlarınız ve çalışma saatleriniz OpenSlot panelinizden kendiliğinden gelir.</p>
        <ul class="pv-facts">
          <li><b><?= count($names) ?></b> sektör tasarımı</li>
          <li>Sayfada online randevu</li>
          <li>Panelden kendiliğinden güncellenir</li>
          <li>Barındırma ve https dahil</li>
        </ul>
      </div>
    </div>
  </header>

  <main class="pv-main wrap" id="tasarimlar">
    <ul class="pv-grid">
<?php foreach ($names as $key => $name):
    $s = Sectors::for($key); $c = Samples::card($key); $photo = Sectors::thumb($key); ?>
      <li class="pv-card d-<?= View::e($key) ?>" style="--pv-brand: <?= View::e($c['color']) ?>">
        <a href="/<?= View::e($key) ?>" aria-label="<?= View::e($s['label'] . ' tasarımını aç: ' . $c['name']) ?>">
          <span class="pv-photo">
<?php if ($photo !== null): ?>
            <img src="<?= View::e($photo) ?>" alt="" loading="lazy" decoding="async" width="720" height="480">
<?php endif ?>
            <span class="pv-chip"><span class="pv-ico" aria-hidden="true"><?= Icons::svg($key) ?></span><?= View::e($s['label']) ?></span>
          </span>
          <span class="pv-body">
            <span class="pv-name"><?= View::e($c['name']) ?></span>
            <span class="pv-tag"><?= View::e($c['tagline']) ?></span>
            <span class="pv-foot">
              <span class="pv-meta"><span class="pv-dot" aria-hidden="true"></span><?= $s['dark'] ? 'Koyu tasarım' : 'Açık tasarım' ?> · <?= View::e($c['place']) ?></span>
              <span class="pv-go">Önizle <span aria-hidden="true">→</span></span>
            </span>
          </span>
        </a>
      </li>
<?php endforeach ?>
    </ul>
    <p class="pv-note">Önizlemedeki işletmeler ve kişiler örnektir; bu sayfalardan randevu alınmaz.</p>
  </main>

  <section class="pv-cta">
    <div class="wrap"><div class="pv-cta-inner">
      <div>
        <h2>Sitenizi kurmak için tasarımcı beklemeyin.</h2>
        <p>Randevu sistemi ücretsiz. Web sitesi paketini kayıtta ya da daha sonra panelden seçersiniz.</p>
      </div>
      <span class="pv-cta-actions">
        <a class="pv-btn pv-btn-grad" href="<?= View::e($signup) ?>">Ücretsiz kayıt ol</a>
        <a class="pv-btn pv-btn-ghost" href="<?= View::e(View::publicUrl('/#web-sitesi')) ?>">Siteler nasıl çalışır?</a>
      </span>
    </div></div>
  </section>
</div>
