<?php
/**
 * Yazı listesi (/rehber ya da /blog).
 *
 * @var array $profile @var array $content @var array $sector @var bool $preview @var array $links
 * @var string $home @var callable $to @var string $kvkk @var list<array> $articles
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\Pages;
use OpenSlot\Sites\View;
$b = $profile['business'];
$shared = ['profile' => $profile, 'sector' => $sector, 'content' => $content, 'preview' => $preview, 'to' => $to, 'home' => $home, 'blog' => $links['blog'], 'overHero' => true];
?>
<?= View::render('parca/ust', $shared) ?>
<main id="top" class="page">
<?php $bannerImg = Pages::banner($banners ?? [], 1); ?>
<section class="page-hero page-hero-slim page-hero-photo">
<?php if ($bannerImg !== null): ?>
  <img class="page-hero-bg" src="<?= View::e($bannerImg) ?>" alt="" fetchpriority="high">
<?php endif ?>
  <div class="wrap">
    <nav class="crumbs" aria-label="Sayfa yolu">
      <a href="<?= View::e($home) ?>">Ana sayfa</a><span aria-hidden="true">/</span><span aria-current="page"><?= View::e($sector['articles_title']) ?></span>
    </nav>
    <p class="kicker"><span class="kicker-icon"><?= Icons::svg($sector['key']) ?></span><?= View::e($b['name']) ?></p>
    <h1><?= View::e($sector['articles_title']) ?></h1>
    <p class="lead"><?= View::e($sector['articles_note'] !== null
        ? 'Randevunuz öncesinde ve sonrasında işinize yarayacak bilgiler; ' . $b['name'] . ' ekibinden.'
        : $b['name'] . ' ekibinden yazılar ve duyurular.') ?></p>
  </div>
</section>
<section class="section page-body">
  <div class="wrap">
    <div class="posts posts-all">
<?php foreach ($articles as $ai => $a): ?>
      <?= View::render('parca/yazi-kart', ['article' => $a, 'url' => $links['article'][$a['id']], 'sector' => $sector, 'profile' => $profile, 'i' => $ai, 'thumbs' => $thumbs ?? [], 'level' => 2]) ?>
<?php endforeach ?>
    </div>
  </div>
</section>
<?= View::render('parca/randevu', ['profile' => $profile, 'sector' => $sector, 'preview' => $preview]) ?>
</main>
<?= View::render('parca/alt', $shared + ['kvkk' => $kvkk]) ?>
