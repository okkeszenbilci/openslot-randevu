<?php
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
/** @var array $site @var string $csrf @var list<array> $articles @var array $sector */
$published = count(array_filter($articles, static fn(array $a) => !empty($a['published'])));
?>
<header class="page-head">
  <div>
    <h1><?= View::e($sector['articles_title']) ?></h1>
    <p class="page-sub">Yayımlanan yazılar sitenizde <strong>/<?= View::e($sector['articles_path']) ?></strong> adresinde ve ana sayfada (son üç yazı) görünür; menüye kendiliğinden eklenir.</p>
  </div>
  <a class="btn" href="/yonetim/yazilar/yeni"><?= Icons::svg('edit', 'icon') ?>Yeni yazı</a>
</header>
<?php if ($sector['articles_note'] !== null): ?>

<aside class="note">
  <?= Icons::svg('info', 'icon') ?>
  <p>Her yazının altında "<?= View::e($sector['articles_note']) ?>" notu yer alır. Sağlık alanındaki tanıtım ve bilgilendirme kurallarına uymak işletmenin sorumluluğundadır.</p>
</aside>
<?php endif ?>

<section class="card card-flush">
<?php if ($articles === []): ?>
  <div class="empty">
    <span class="empty-icon"><?= Icons::svg('file', 'icon') ?></span>
    <strong>Henüz yazı yok</strong>
    <p>Sık sorulan bir soruyu ya da randevu öncesi hazırlığı anlatan kısa bir yazıyla başlayabilirsiniz.</p>
    <a class="btn" href="/yonetim/yazilar/yeni">İlk yazınızı yazın</a>
  </div>
<?php else: ?>
  <div class="table-head">
    <span><?= count($articles) ?> yazı · <?= $published ?> yayında</span>
  </div>
  <table class="table">
    <thead><tr><th scope="col">Başlık</th><th scope="col">Durum</th><th scope="col">Tarih</th><th scope="col"><span class="sr-only">İşlemler</span></th></tr></thead>
    <tbody>
<?php foreach ($articles as $a):
    $date = (string) ($a['published'] ? ($a['published_at'] ?? $a['updated_at']) : $a['updated_at']); ?>
      <tr>
        <td class="cell-title">
          <a href="/yonetim/yazilar/<?= (int) $a['id'] ?>"><?= View::e($a['title']) ?></a>
<?php if (($a['summary'] ?? '') !== ''): ?>
          <span class="muted small"><?= View::e(mb_strimwidth((string) $a['summary'], 0, 110, '…')) ?></span>
<?php endif ?>
        </td>
        <td data-label="Durum"><?= $a['published'] ? '<span class="badge badge-success"><span class="dot"></span>Yayında</span>' : '<span class="badge"><span class="dot"></span>Taslak</span>' ?></td>
        <td data-label="Tarih" class="muted small"><?= $date !== '' ? View::e(View::longDate($date)) : '' ?></td>
        <td class="cell-actions">
<?php if ($a['published']): ?>
          <a class="icon-btn" href="/<?= View::e($sector['articles_path'] . '/' . $a['url']) ?>" target="_blank" rel="noopener" title="Sitede gör" aria-label="Sitede gör"><?= Icons::svg('external', 'icon') ?></a>
<?php endif ?>
          <a class="icon-btn" href="/yonetim/yazilar/<?= (int) $a['id'] ?>" title="Düzenle" aria-label="Düzenle"><?= Icons::svg('edit', 'icon') ?></a>
          <form method="post" action="/yonetim/yazi/sil" data-confirm="Bu yazı silinsin mi? Geri alınamaz.">
            <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
            <input type="hidden" name="id" value="<?= (int) $a['id'] ?>">
            <button class="icon-btn icon-btn-danger" type="submit" title="Sil" aria-label="Yazıyı sil"><?= Icons::svg('trash', 'icon') ?></button>
          </form>
        </td>
      </tr>
<?php endforeach ?>
    </tbody>
  </table>
<?php endif ?>
</section>
