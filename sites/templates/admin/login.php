<?php use OpenSlot\Sites\View; /** @var array $site @var string $csrf @var string $email */ ?>
<div class="login">
  <div class="login-brand">
    <span class="brand-mark" aria-hidden="true">O</span>
    <span class="brand-text"><strong>OpenSlot</strong><small>Site yönetimi</small></span>
  </div>
  <section class="card login-card">
    <h1><?= View::e($site['name']) ?></h1>
    <p class="page-sub">Sitenizin metinlerini, galerisini ve yazılarını düzenlemek için OpenSlot hesabınızla giriş yapın.</p>
    <form method="post" action="/yonetim/giris" class="stack-sm">
      <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
      <div class="field">
        <div class="field-top"><label for="f-email">E-posta</label></div>
        <input type="email" id="f-email" name="email" value="<?= View::e($email) ?>" autocomplete="username" required autofocus>
      </div>
      <div class="field">
        <div class="field-top"><label for="f-password">Şifre</label></div>
        <span class="input-group">
          <input type="password" id="f-password" name="password" autocomplete="current-password" required>
          <button class="input-suffix" type="button" data-reveal="f-password" hidden>Göster</button>
        </span>
      </div>
      <button class="btn btn-block" type="submit">Giriş yap</button>
    </form>
  </section>
  <p class="muted small login-foot">Yalnızca işletme sahibi giriş yapabilir. Şifrenizi unuttuysanız OpenSlot panelindeki "Şifremi unuttum" bağlantısını kullanın.</p>
</div>
