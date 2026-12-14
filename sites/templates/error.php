<?php use OpenSlot\Sites\View; /** @var string $title @var string $message @var bool $home */ ?>
<main class="notice">
  <h1><?= View::e($title) ?></h1>
  <p><?= View::e($message) ?></p>
<?php if ($home): ?>
  <p><a href="/">Ana sayfaya dön</a></p>
<?php endif ?>
</main>
