<?php
/** Canlı önizlemenin giriş sayfası: tüm sektör tasarımlarının listesi. @var array<string,string> $names */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\Sectors;
use OpenSlot\Sites\View;
?>
<main class="section preview-index">
  <div class="wrap">
    <div class="section-head">
      <p class="eyebrow">Önizleme</p>
      <h1>Sektörünüze göre hazır site tasarımları</h1>
      <p class="muted">Her tasarım örnek bir işletmeyle gösterilir. Kendi sitenizde adınız, renginiz, hizmetleriniz ve fiyatlarınız OpenSlot panelinden gelir.</p>
    </div>
    <ul class="cards">
<?php foreach ($names as $key => $name): $s = Sectors::for($key); ?>
      <li class="card-service">
        <span class="card-icon"><?= Icons::svg($key) ?></span>
        <h3><?= View::e($s['label']) ?></h3>
        <p><?= View::e($name) ?></p>
        <div class="card-foot"><a href="/<?= View::e($key) ?>">Tasarımı aç →</a></div>
      </li>
<?php endforeach ?>
    </ul>
  </div>
</main>
