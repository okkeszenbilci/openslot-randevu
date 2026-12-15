<?php
/** @var string $title @var string $description @var string $body */
use OpenSlot\Sites\View;
$robots ??= null; $canonical ??= null; $head ??= ''; $theme ??= null; $sector ??= null; $brand ??= null; $image ??= null; $siteName ??= null;
?>
<!DOCTYPE html>
<html lang="tr">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title><?= View::e($title) ?></title>
<?php if ($description !== ''): ?>
  <meta name="description" content="<?= View::e($description) ?>">
<?php endif ?>
<?php if ($robots !== null): ?>
  <meta name="robots" content="<?= View::e($robots) ?>">
<?php endif ?>
<?php if ($canonical !== null): ?>
  <link rel="canonical" href="<?= View::e($canonical) ?>">
  <meta property="og:type" content="website">
  <meta property="og:url" content="<?= View::e($canonical) ?>">
  <meta property="og:title" content="<?= View::e($title) ?>">
  <meta property="og:locale" content="tr_TR">
<?php if ($siteName !== null): ?>
  <meta property="og:site_name" content="<?= View::e($siteName) ?>">
<?php endif ?>
<?php if ($description !== ''): ?>
  <meta property="og:description" content="<?= View::e($description) ?>">
<?php endif ?>
<?php if ($image !== null): ?>
  <meta property="og:image" content="<?= View::e($image) ?>">
<?php endif ?>
<?php endif ?>
<?php if ($brand !== null): ?>
  <meta name="theme-color" content="<?= View::e($brand) ?>">
<?php endif ?>
  <link rel="stylesheet" href="<?= View::e(View::asset('/assets/fonts/fonts.css')) ?>">
  <link rel="stylesheet" href="<?= View::e(View::asset('/assets/site.css')) ?>">
<?php if ($sector !== null): ?>
  <link rel="stylesheet" href="<?= View::e(View::asset('/assets/sektorler.css')) ?>">
<?php endif ?>
<?php if ($theme !== null): ?>
  <link rel="stylesheet" href="<?= View::e(View::asset('/assets/tema-' . $theme . '.css')) ?>">
<?php endif ?>
<?php if ($brand !== null && ($brandStyle = View::brandStyle($brand)) !== null): ?>
  <style><?= $brandStyle ?></style>
<?php endif ?>
  <?= $head ?>
</head>
<body class="<?= $sector !== null ? 'd-' . View::e($sector['key']) . ($sector['dark'] ? ' koyu' : '') : '' ?><?= $theme !== null ? ' tema-' . View::e($theme) : '' ?>">
<?= $body ?>
</body>
</html>
