<?php
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
/** Site yönetimi çerçevesi: sol menü (giriş yapılmışsa), sayfa gövdesi, bildirim.
 * @var string $title @var array $site @var ?array $user @var string $csrf @var ?array $flash @var ?string $active
 * @var array $counts @var ?array $sector @var string $panelUrl @var string $body */
$nav = [
    'genel' => ['/yonetim', 'Genel bakış', 'home', null],
    'metinler' => ['/yonetim/metinler', 'Metinler', 'text', null],
    'galeri' => ['/yonetim/galeri', 'Galeri', 'image', isset($counts['gallery']) ? $counts['gallery'] . '/' . $counts['max'] : null],
    'yazilar' => ['/yonetim/yazilar', $sector['articles_title'] ?? 'Yazılar', 'file', isset($counts['articles']) ? (string) $counts['articles'] : null],
];
$current = $active === 'yazi' ? 'yazilar' : $active;
$menu = static function () use ($nav, $current): string {
    $out = '';
    foreach ($nav as $key => [$href, $label, $icon, $badge]) {
        $out .= '<a class="nav-link" href="' . $href . '"' . ($key === $current ? ' aria-current="page"' : '') . '>'
            . Icons::svg($icon, 'icon') . '<span>' . View::e($label) . '</span>'
            . ($badge !== null ? '<span class="nav-badge">' . View::e($badge) . '</span>' : '') . '</a>';
    }
    return $out;
};
$brand = '<span class="brand-mark" aria-hidden="true">O</span><span class="brand-text"><strong>OpenSlot</strong><small>Site yönetimi</small></span>';
?>
<!DOCTYPE html>
<html lang="tr">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <meta name="robots" content="noindex">
  <meta name="theme-color" content="#6d28d9">
  <title><?= View::e($title) ?></title>
  <link rel="stylesheet" href="<?= View::e(View::asset('/assets/yonetim.css')) ?>">
  <script src="<?= View::e(View::asset('/assets/yonetim.js')) ?>" defer></script>
</head>
<body class="yn<?= $user === null ? ' yn-login' : '' ?>">
<?php if ($user !== null): ?>
<aside class="side" aria-label="Site yönetimi menüsü">
  <div class="brand"><?= $brand ?></div>
  <p class="side-site"><span class="muted">İşletme</span><strong><?= View::e($site['name']) ?></strong></p>
  <nav class="nav"><?= $menu() ?></nav>
  <div class="side-foot">
    <a class="nav-link" href="/" target="_blank" rel="noopener"><?= Icons::svg('globe', 'icon') ?><span>Siteyi görüntüle</span><?= Icons::svg('external', 'icon icon-sm') ?></a>
    <a class="nav-link" href="<?= View::e($panelUrl) ?>" target="_blank" rel="noopener"><?= Icons::svg('calendar', 'icon') ?><span>OpenSlot paneli</span><?= Icons::svg('external', 'icon icon-sm') ?></a>
    <a class="nav-link" href="<?= View::e($panelUrl . '#/destek') ?>" target="_blank" rel="noopener"><?= Icons::svg('info', 'icon') ?><span>Destek</span><?= Icons::svg('external', 'icon icon-sm') ?></a>
    <div class="side-user">
      <span class="avatar" aria-hidden="true"><?= View::e(View::initials((string) $user['name'])) ?></span>
      <span class="side-user-name"><?= View::e($user['name']) ?></span>
      <form method="post" action="/yonetim/cikis"><input type="hidden" name="csrf" value="<?= View::e($csrf) ?>"><button class="icon-btn" type="submit" title="Çıkış yap" aria-label="Çıkış yap"><?= Icons::svg('logout', 'icon') ?></button></form>
    </div>
  </div>
</aside>
<header class="topbar">
  <div class="brand"><?= $brand ?></div>
  <details class="nav-mobile">
    <summary><?= Icons::svg('menu', 'icon') ?><span>Menü</span></summary>
    <div class="nav-mobile-panel">
      <p class="side-site"><span class="muted">İşletme</span><strong><?= View::e($site['name']) ?></strong></p>
      <nav class="nav"><?= $menu() ?></nav>
      <a class="nav-link" href="/" target="_blank" rel="noopener"><?= Icons::svg('globe', 'icon') ?><span>Siteyi görüntüle</span></a>
      <a class="nav-link" href="<?= View::e($panelUrl) ?>" target="_blank" rel="noopener"><?= Icons::svg('calendar', 'icon') ?><span>OpenSlot paneli</span></a>
      <a class="nav-link" href="<?= View::e($panelUrl . '#/destek') ?>" target="_blank" rel="noopener"><?= Icons::svg('info', 'icon') ?><span>Destek</span></a>
      <form method="post" action="/yonetim/cikis"><input type="hidden" name="csrf" value="<?= View::e($csrf) ?>"><button class="nav-link" type="submit"><?= Icons::svg('logout', 'icon') ?><span>Çıkış yap</span></button></form>
    </div>
  </details>
</header>
<?php endif ?>
<main class="main" id="icerik">
<?php if ($flash !== null): ?>
  <div class="flash flash-<?= $flash['type'] === 'success' ? 'success' : 'error' ?>" role="<?= $flash['type'] === 'success' ? 'status' : 'alert' ?>">
    <?= Icons::svg($flash['type'] === 'success' ? 'check' : 'alert', 'icon') ?>
    <span><?= View::e($flash['message']) ?></span>
    <button class="icon-btn" type="button" data-close aria-label="Kapat"><?= Icons::svg('close', 'icon icon-sm') ?></button>
  </div>
<?php endif ?>
<?= $body ?>
</main>
</body>
</html>
