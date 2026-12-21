<?php
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
/** @var array $site @var list<array{key:string,label:string,ok:bool,text:string,href:string}> $rows @var string $url @var bool $suspended @var string $updatedAt @var string $panelUrl @var array $sector */
$filled = count(array_filter($rows, static fn(array $r) => $r['ok']));
$host = (string) (parse_url($url, PHP_URL_HOST) ?: $url);
?>
<header class="page-head">
  <div>
    <h1>Genel bakış</h1>
    <p class="page-sub">Sitenizde neyin dolu olduğunu buradan görün; eksik alanlara tek tıkla gidin.</p>
  </div>
  <a class="btn btn-secondary" href="/" target="_blank" rel="noopener"><?= Icons::svg('external', 'icon') ?>Siteyi görüntüle</a>
</header>

<section class="card site-card">
  <span class="site-card-icon"><?= Icons::svg('globe', 'icon') ?></span>
  <div class="site-card-body">
    <span class="muted small">Site adresiniz</span>
    <a class="site-card-url" href="<?= View::e($url) ?>" target="_blank" rel="noopener"><?= View::e($host) ?></a>
  </div>
<?php if ($suspended): ?>
  <span class="badge badge-warn"><span class="dot"></span>Geçici olarak kapalı</span>
<?php else: ?>
  <span class="badge badge-success"><span class="dot"></span>Yayında</span>
<?php endif ?>
</section>

<section class="card">
  <div class="card-head">
    <div>
      <h2>Sitenizde görünenler</h2>
      <p class="card-sub"><?= $filled ?> / <?= count($rows) ?> bölüm dolu<?php if ($updatedAt !== ''): ?> · Metinler son kez <?= View::e(View::longDate($updatedAt)) ?> tarihinde kaydedildi<?php endif ?></p>
    </div>
  </div>
  <div class="progress" role="presentation"><span style="width: <?= (int) round($filled * 100 / max(1, count($rows))) ?>%"></span></div>
  <ul class="checklist">
<?php foreach ($rows as $r): ?>
    <li>
      <span class="check-state <?= $r['ok'] ? 'is-ok' : 'is-empty' ?>" aria-hidden="true"><?= $r['ok'] ? Icons::svg('check', 'icon icon-sm') : '' ?></span>
      <span class="check-body">
        <strong><?= View::e($r['key'] === 'articles' ? $sector['articles_title'] : $r['label']) ?></strong>
        <span class="<?= $r['ok'] ? 'check-value' : 'muted' ?>"><?= View::e($r['text']) ?></span>
      </span>
      <a class="btn btn-ghost btn-sm" href="<?= View::e($r['href']) ?>"><?= $r['ok'] ? 'Düzenle' : 'Ekle' ?></a>
    </li>
<?php endforeach ?>
  </ul>
</section>

<aside class="note">
  <?= Icons::svg('info', 'icon') ?>
  <p>İşletme adı, hizmetler ve fiyatlar, ekip, çalışma saatleri, adres ve telefon
    <a href="<?= View::e($panelUrl) ?>" target="_blank" rel="noopener">OpenSlot panelinden</a> yönetilir; site oradan kendiliğinden güncellenir.
    Burada yalnızca siteye özgü metinler, galeri ve yazılar düzenlenir.</p>
</aside>
