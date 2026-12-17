<?php
/**
 * Yazı kartı (ana sayfa, yazı listesi, "diğer yazılar").
 *
 * Yazının kendi görseli yoksa sektörün hazır karelerinden biri (sıraya göre) kullanılır.
 *
 * @var array $article @var string $url @var array $sector @var array $profile @var int $i
 * @var array<string,string> $thumbs galeri görsellerinin küçük kopyaları (Pages::thumbs)
 * @var int $level başlık düzeyi: ana sayfada bölüm başlığının altında 3, yazı listesinde doğrudan sayfa başlığının altında 2
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\Pages;
use OpenSlot\Sites\Sectors;
use OpenSlot\Sites\View;
$i ??= 0;
$h = 'h' . (($level ?? 3) === 2 ? 2 : 3);
$img = Pages::articleImage($article);
$img = $img !== null ? (($thumbs ?? [])[$img] ?? $img) : null;
if ($img === null) {
    $stock = Sectors::photos($sector['key'], '')['extra'];
    $img = $stock !== [] ? $stock[($i + 1) % count($stock)] : null;
}
$tz = $profile['business']['timeZone'] ?? null;
$when = $article['published_at'] ?? $article['updated_at'];
?>
<article class="post-card">
  <div class="post-media<?= $img === null ? ' no-photo' : '' ?>">
<?php if ($img !== null): ?>
    <img src="<?= View::e($img) ?>" alt="" loading="lazy">
<?php else: ?>
    <span aria-hidden="true"><?= Icons::svg($sector['key']) ?></span>
<?php endif ?>
  </div>
  <div class="post-text">
    <p class="post-meta"><time datetime="<?= View::e($when) ?>"><?= View::e(View::longDate($when, $tz)) ?></time> · <?= View::readMinutes($article['body']) ?> dk okuma</p>
    <<?= $h ?>><a class="card-link" href="<?= View::e($url) ?>"><?= View::e($article['title']) ?></a></<?= $h ?>>
<?php if ($article['summary'] !== ''): ?>
    <p><?= View::e($article['summary']) ?></p>
<?php endif ?>
    <span class="post-go" aria-hidden="true">Devamını okuyun <?= Icons::svg('arrow', 'icon icon-arrow') ?></span>
  </div>
</article>
