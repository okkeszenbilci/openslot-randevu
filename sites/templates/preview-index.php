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
// Vitrin filtresi için sektör grupları (yalnızca sunum; bir sektör burada yoksa "Tümü" altında yine görünür).
$groups = [
    'saglik' => ['Sağlık', ['klinik', 'dis', 'diyetisyen', 'fizyoterapi', 'danisman', 'veteriner']],
    'bakim' => ['Güzellik ve bakım', ['berber', 'kuafor', 'guzellik', 'spa', 'dovme']],
    'spor' => ['Spor ve kiralama', ['spor', 'halisaha', 'kort']],
    'hizmet' => ['Danışmanlık, eğitim ve hizmet', ['hukuk', 'musavir', 'egitim', 'foto', 'ofis', 'oto']],
];
$groupOf = [];
foreach ($groups as $g => [, $keys]) {
    foreach ($keys as $k) { $groupOf[$k] = $g; }
}
// Her sitede gerçekten olan özellikler (abartı yok; ürün ne yapıyorsa o).
$features = [
    ['calendar', 'Sayfada online randevu', 'Ziyaretçi hizmeti, kişiyi ve boş saati seçer; randevu takviminize düşer.'],
    ['users', 'Hizmet ve ekip sayfaları', 'Her hizmetin ve her çalışanın kendi sayfası; oradan doğrudan randevu.'],
    ['list', 'Yazılar ve rehber', 'Panelden yazı eklersiniz; site içinde liste ve yazı sayfaları oluşur.'],
    ['chat', 'Tek dokunuşla iletişim', 'Arama, WhatsApp ve yol tarifi tek bir düğmede; telefonda da kolay.'],
    ['clock', 'Saatler ve açık/kapalı', 'Çalışma saatleriniz panelden gelir; o an açık olup olmadığınız görünür.'],
    ['globe', 'Kendi alan adınız', 'Siteniz kendi alan adınızda, https ile açılır; barındırma dahildir.'],
];
// Açılıştaki canlı örnekler: gerçek tasarım sayfaları, küçültülmüş çerçevede.
$showDesk = 'klinik'; $showPhone = 'berber';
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
      <div class="pv-stage" aria-hidden="true">
        <div class="pv-desk">
          <span class="pv-desk-bar"><i></i><i></i><i></i><span>Örnek · <?= View::e(Samples::card($showDesk)['name']) ?></span></span>
          <span class="pv-screen pv-screen-desk"><iframe src="/<?= View::e($showDesk) ?>" title="" tabindex="-1" loading="lazy" scrolling="no"></iframe></span>
        </div>
        <div class="pv-phone">
          <span class="pv-screen pv-screen-phone"><iframe src="/<?= View::e($showPhone) ?>" title="" tabindex="-1" loading="lazy" scrolling="no"></iframe></span>
        </div>
      </div>
    </div>
  </header>

  <main class="pv-main wrap" id="tasarimlar">
    <div class="pv-filter" role="group" aria-label="Sektöre göre süz" hidden>
      <button type="button" data-group="" aria-pressed="true">Tümü <span><?= count($names) ?></span></button>
<?php foreach ($groups as $g => [$label, $keys]):
    $n = count(array_intersect($keys, array_keys($names))); if ($n === 0) { continue; } ?>
      <button type="button" data-group="<?= View::e($g) ?>" aria-pressed="false"><?= View::e($label) ?> <span><?= $n ?></span></button>
<?php endforeach ?>
    </div>
    <ul class="pv-grid">
<?php foreach ($names as $key => $name):
    $s = Sectors::for($key); $c = Samples::card($key); $photo = Sectors::thumb($key); ?>
      <li class="pv-card d-<?= View::e($key) ?>" data-group="<?= View::e($groupOf[$key] ?? '') ?>" style="--pv-brand: <?= View::e($c['color']) ?>">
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
              <span class="pv-go">Önizle <?= Icons::svg('arrow') ?></span>
            </span>
          </span>
        </a>
      </li>
<?php endforeach ?>
      <li class="pv-card pv-card-own" data-group="*">
        <a href="<?= View::e($signup) ?>">
          <span class="pv-own-ico" aria-hidden="true"><?= Icons::svg('sparkle') ?></span>
          <span class="pv-own-title">Kendi işletmenizle görün</span>
          <span class="pv-own-text">Ücretsiz kayıt olun, hizmetlerinizi ve saatlerinizi girin; sitenizi panelden açtığınızda bu tasarımlar sizin bilgilerinizle çalışır.</span>
          <span class="pv-go">Ücretsiz kayıt ol <?= Icons::svg('arrow') ?></span>
        </a>
      </li>
    </ul>
    <p class="pv-note">Önizlemedeki işletmeler ve kişiler örnektir; bu sayfalardan randevu alınmaz.</p>
  </main>

  <section class="pv-feat wrap" aria-labelledby="pv-feat-title">
    <h2 id="pv-feat-title">Her tasarımda aynı güçlü altyapı</h2>
    <p class="pv-feat-lead">Görünüm sektörünüze göre değişir; randevu ve içerik özellikleri her sitede vardır.</p>
    <ul class="pv-feat-grid">
<?php foreach ($features as [$ico, $title, $text]): ?>
      <li><span class="pv-feat-ico" aria-hidden="true"><?= Icons::svg($ico) ?></span><b><?= View::e($title) ?></b><span><?= View::e($text) ?></span></li>
<?php endforeach ?>
    </ul>
  </section>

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
<script src="<?= View::e(View::asset('/assets/onizleme.js')) ?>" defer></script>
