<?php use OpenSlot\Sites\View; /** @var array $site @var string $csrf @var ?array $flash @var string $email */ ?>
<main class="admin admin-login">
  <h1>Site yönetimi</h1>
  <p class="muted"><?= View::e($site['name']) ?> sitesinin metinlerini ve galerisini düzenlemek için OpenSlot hesabınızla giriş yapın.</p>
<?php if ($flash !== null): ?>
  <p class="flash flash-<?= View::e($flash['type']) ?>" role="status"><?= View::e($flash['message']) ?></p>
<?php endif ?>
  <form method="post" action="/yonetim/giris" class="card">
    <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
    <label>E-posta<input type="email" name="email" value="<?= View::e($email) ?>" autocomplete="username" required autofocus></label>
    <label>Şifre<input type="password" name="password" autocomplete="current-password" required></label>
    <button class="btn" type="submit">Giriş yap</button>
  </form>
  <p class="muted small">Şifrenizi mi unuttunuz? OpenSlot panelindeki "Şifremi unuttum" bağlantısını kullanın.</p>
</main>
