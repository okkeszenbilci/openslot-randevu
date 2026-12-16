<?php
/**
 * Yazı sayfası (/rehber/<adres>). Metin işletmenin site yönetiminden; HTML içeremez (View::richText).
 *
 * @var array $profile @var array $content @var array $sector @var bool $preview @var array $links
 * @var string $home @var callable $to @var string $kvkk @var list<array> $articles @var array $article @var DateTimeImmutable $now
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\Pages;
use OpenSlot\Sites\View;
$b = $profile['business'];
$shared = ['profile' => $profile, 'sector' => $sector, 'content' => $content, 'preview' => $preview, 'to' => $to, 'home' => $home, 'blog' => $links['blog'], 'overHero' => true];
$img = Pages::articleImage($article);
$when = $article['published_at'] ?? $article['updated_at'];
$others = array_slice(array_values(array_filter($articles, static fn(array $a) => $a['id'] !== $article['id'])), 0, 4);
?>
<?= View::render('parca/ust', $shared) ?>
<main id="top" class="page">
<?php $bannerImg = $img ?? Pages::banner($banners ?? [], (int) $article['id'] + 3); ?>
<section class="page-hero page-hero-slim page-hero-photo">
<?php if ($bannerImg !== null): ?>
  <img class="page-hero-bg" src="<?= View::e($bannerImg) ?>" alt="" fetchpriority="high">
<?php endif ?>
  <div class="wrap post-head">
    <nav class="crumbs" aria-label="Sayfa yolu">
      <a href="<?= View::e($home) ?>">Ana sayfa</a><span aria-hidden="true">/</span><a href="<?= View::e($links['blog']) ?>"><?= View::e($sector['articles_title']) ?></a><span aria-hidden="true">/</span><span aria-current="page"><?= View::e($article['title']) ?></span>
    </nav>
    <h1><?= View::e($article['title']) ?></h1>
<?php if ($article['summary'] !== ''): ?>
    <p class="lead"><?= View::e($article['summary']) ?></p>
<?php endif ?>
    <p class="post-meta"><?= View::e($b['name']) ?> · <time datetime="<?= View::e($when) ?>"><?= View::e(View::longDate($when, $b['timeZone'] ?? null)) ?></time> · <?= View::readMinutes($article['body']) ?> dk okuma</p>
  </div>
</section>

<section class="section page-body">
  <div class="wrap page-grid">
    <div class="page-main">
      <div class="prose">
<?= View::richText($article['body']) ?>
      </div>
<?php if ($sector['articles_note'] !== null): ?>
      <p class="post-note"><?= Icons::svg('shield') ?><span><?= View::e($sector['articles_note']) ?></span></p>
<?php endif ?>
      <div class="post-cta">
        <div>
          <strong>Randevunuzu online alın</strong>
          <span>Size uygun gün ve saati seçin; üyelik gerekmez.</span>
        </div>
        <a class="btn" href="#randevu"><?= View::e($sector['cta']) ?> <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
      </div>
    </div>
    <div class="page-side">
<?php if ($others !== []): ?>
      <div class="side-card">
        <h2 class="side-title">Diğer yazılar</h2>
        <ul class="side-links side-posts">
<?php foreach ($others as $o): ?>
          <li><a href="<?= View::e($links['article'][$o['id']]) ?>"><span><?= View::e($o['title']) ?></span></a></li>
<?php endforeach ?>
        </ul>
      </div>
<?php endif ?>
<?php if ($profile['services'] !== []): ?>
      <div class="side-card">
        <h2 class="side-title">Hizmetler</h2>
        <ul class="side-links">
<?php foreach (array_slice($profile['services'], 0, 6) as $s): ?>
          <li><a href="<?= View::e($links['service'][(int) $s['id']]) ?>"><span><?= View::e($s['name']) ?></span><small><?= View::e($s['price'] !== null ? View::price((float) $s['price'], $b['currency']) : View::duration((int) $s['durationMinutes'])) ?></small></a></li>
<?php endforeach ?>
        </ul>
      </div>
<?php endif ?>
      <?= View::render('parca/iletisim-kart', ['profile' => $profile, 'content' => $content, 'now' => $now]) ?>
    </div>
  </div>
</section>

<?= View::render('parca/randevu', ['profile' => $profile, 'sector' => $sector, 'preview' => $preview]) ?>
</main>
<?= View::render('parca/alt', $shared + ['kvkk' => $kvkk]) ?>
