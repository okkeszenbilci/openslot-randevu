<?php use OpenSlot\Sites\View; /** @var array $profile */ $b = $profile['business']; $notice = $b['privacyNotice'] ?: View::defaultNotice($b['name']); ?>
<header class="site-header">
  <div class="wrap header-row">
    <a class="brand" href="/"><span><?= View::e($b['name']) ?></span></a>
    <a class="btn btn-small" href="/#randevu">Randevu al</a>
  </div>
</header>
<main class="section">
  <div class="wrap narrow prose">
    <h1>Kişisel verilerin korunması</h1>
    <h2>Aydınlatma metni</h2>
<?php foreach (preg_split("{\n\s*\n}", $notice) ?: [] as $para): ?>
    <p><?= nl2br(View::e(trim($para))) ?></p>
<?php endforeach ?>
    <h2>Çerezler</h2>
    <p>Bu site ziyaretçileri izlemek için çerez kullanmaz. Online randevu formu yalnızca randevunuzu oluşturmak için gereken bilgileri ister.</p>
<?php if (!empty($b['contactEmail']) || !empty($b['contactPhone'])): ?>
    <h2>Başvuru</h2>
    <p>Kişisel verilerinizle ilgili taleplerinizi
      <?php if (!empty($b['contactEmail'])): ?><a href="mailto:<?= View::e($b['contactEmail']) ?>"><?= View::e($b['contactEmail']) ?></a><?php endif ?>
      <?php if (!empty($b['contactEmail']) && !empty($b['contactPhone'])): ?> ya da <?php endif ?>
      <?php if (!empty($b['contactPhone'])): ?><?= View::e($b['contactPhone']) ?><?php endif ?>
      üzerinden iletebilirsiniz.</p>
<?php endif ?>
    <p><a href="/">← Ana sayfa</a></p>
  </div>
</main>
