<?php
use OpenSlot\Sites\ContentStore;
use OpenSlot\Sites\View;
/** @var array $site @var string $csrf @var ?array $flash @var array $user @var array $content @var array $errors @var array $gallery @var int $max @var string $panelUrl
 * @var list<array> $articles @var ?array $editing @var array $articleErrors @var array $sector */
$field = function (string $name, string $label, string $hint = '', bool $area = false) use ($content, $errors): string {
    $max = ContentStore::MAX_LENGTH[$name];
    $value = View::e((string) ($content[$name] ?? ''));
    $err = isset($errors[$name]) ? '<span class="field-error">' . View::e($errors[$name]) . '</span>' : '';
    $input = $area
        ? "<textarea name=\"{$name}\" rows=\"7\" maxlength=\"{$max}\">{$value}</textarea>"
        : "<input type=\"text\" name=\"{$name}\" value=\"{$value}\" maxlength=\"{$max}\">";
    $hint = $hint !== '' ? '<span class="hint">' . View::e($hint) . '</span>' : '';
    return "<label>" . View::e($label) . "{$input}{$hint}{$err}</label>";
};
?>
<header class="admin-bar">
  <strong><?= View::e($site['name']) ?> · Site yönetimi</strong>
  <span class="admin-bar-right">
    <a href="/" target="_blank" rel="noopener">Siteyi aç ↗</a>
    <span class="muted"><?= View::e($user['name']) ?></span>
    <form method="post" action="/yonetim/cikis"><input type="hidden" name="csrf" value="<?= View::e($csrf) ?>"><button class="link" type="submit">Çıkış</button></form>
  </span>
</header>
<main class="admin">
<?php if ($flash !== null): ?>
  <p class="flash flash-<?= View::e($flash['type']) ?>" role="status"><?= View::e($flash['message']) ?></p>
<?php endif ?>

  <p class="callout">İşletme adı, hizmetler ve fiyatlar, ekip, çalışma saatleri, adres ve telefon
    <a href="<?= View::e($panelUrl) ?>" target="_blank" rel="noopener">OpenSlot panelinden</a> yönetilir; site oradan otomatik güncellenir.
    Burada yalnızca siteye özgü metinler ve galeri düzenlenir.</p>

  <section class="card">
    <h2>Metinler</h2>
    <form method="post" action="/yonetim/icerik" class="form-grid">
      <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
      <?= $field('tagline', 'Slogan', 'Ana sayfada işletme adının altında görünür. Boş bırakılırsa sektöre uygun bir cümle kullanılır.') ?>
      <?= $field('about', 'Hakkımızda', 'Paragrafları boş bir satırla ayırın.', true) ?>
      <?= $field('seo_description', 'Arama motoru açıklaması', 'Google sonuçlarında başlığın altında görünen kısa açıklama (en fazla 160 karakter).') ?>
      <?= $field('instagram', 'Instagram kullanıcı adı', 'Ör. ustaberber') ?>
      <?= $field('whatsapp', 'WhatsApp numarası', 'Ör. 0555 123 45 67. "Mesaj gönder" bağlantısı olarak görünür.') ?>
      <button class="btn" type="submit">Kaydet</button>
    </form>
  </section>

  <section class="card" id="galeri">
    <h2>Galeri <span class="muted small"><?= count($gallery) ?> / <?= $max ?></span></h2>
<?php if (count($gallery) < $max): ?>
    <form method="post" action="/yonetim/galeri" enctype="multipart/form-data" class="upload">
      <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
      <label>Görsel (JPEG, PNG ya da WebP; en fazla 5 MB)<input type="file" name="image" accept="image/jpeg,image/png,image/webp" required></label>
      <label>Açıklama (isteğe bağlı)<input type="text" name="caption" maxlength="120"></label>
      <button class="btn" type="submit">Yükle</button>
    </form>
    <p class="hint">Fotoğraflardaki konum (GPS) ve cihaz bilgileri yüklenirken silinir.</p>
<?php endif ?>
<?php if ($gallery === []): ?>
    <p class="muted">Galeride henüz görsel yok. Görsel eklenince sitede "Galeri" bölümü görünür.</p>
<?php else: ?>
    <ul class="admin-gallery">
<?php foreach ($gallery as $g): ?>
      <li>
        <img src="/medya/<?= View::e($g['file']) ?>" alt="<?= View::e($g['caption']) ?>">
        <span class="small"><?= View::e($g['caption'] !== '' ? $g['caption'] : 'Açıklama yok') ?></span>
        <form method="post" action="/yonetim/galeri/sil" onsubmit="return confirm('Bu görsel silinsin mi?')">
          <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
          <input type="hidden" name="id" value="<?= (int) $g['id'] ?>">
          <button class="link link-danger" type="submit">Sil</button>
        </form>
      </li>
<?php endforeach ?>
    </ul>
<?php endif ?>
  </section>

  <section class="card" id="yazilar">
    <h2><?= View::e($sector['articles_title']) ?> <span class="muted small"><?= count($articles) ?> yazı</span></h2>
<?php if ($editing === null): ?>
    <p class="hint">Yayımlanan yazılar sitede <strong>/<?= View::e($sector['articles_path']) ?></strong> adresinde ve ana sayfada (son üç yazı) görünür; menüye kendiliğinden eklenir.
<?php if ($sector['articles_note'] !== null): ?> Her yazının altında "<?= View::e($sector['articles_note']) ?>" notu yer alır; sağlık alanındaki tanıtım ve bilgilendirme kurallarına uymak işletmenin sorumluluğundadır.<?php endif ?></p>
    <p><a class="btn" href="/yonetim?yazi=yeni#yazilar">Yeni yazı</a></p>
<?php if ($articles !== []): ?>
    <ul class="admin-posts">
<?php foreach ($articles as $a): ?>
      <li>
        <span class="admin-post-title"><strong><?= View::e($a['title']) ?></strong>
          <span class="small muted"><?= $a['published'] ? 'Yayında · ' . View::e(View::longDate((string) ($a['published_at'] ?? $a['updated_at']))) : 'Taslak' ?></span></span>
<?php if ($a['published']): ?>
        <a class="small" href="/<?= View::e($sector['articles_path'] . '/' . $a['url']) ?>" target="_blank" rel="noopener">Sitede gör ↗</a>
<?php endif ?>
        <a class="small" href="/yonetim?yazi=<?= (int) $a['id'] ?>#yazilar">Düzenle</a>
        <form method="post" action="/yonetim/yazi/sil" onsubmit="return confirm('Bu yazı silinsin mi? Geri alınamaz.')">
          <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
          <input type="hidden" name="id" value="<?= (int) $a['id'] ?>">
          <button class="link link-danger" type="submit">Sil</button>
        </form>
      </li>
<?php endforeach ?>
    </ul>
<?php else: ?>
    <p class="muted">Henüz yazı yok. Örneğin sık sorulan bir soruyu ya da randevu öncesi hazırlığı anlatan kısa bir yazıyla başlayabilirsiniz.</p>
<?php endif ?>
<?php else:
    $ae = static fn(string $f): string => isset($articleErrors[$f]) ? '<span class="field-error">' . View::e($articleErrors[$f]) . '</span>' : '';
    $L = ContentStore::ARTICLE_LENGTH; ?>
    <form method="post" action="/yonetim/yazi" class="form-grid">
      <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
<?php if ($editing['id'] !== null): ?>
      <input type="hidden" name="id" value="<?= (int) $editing['id'] ?>">
<?php endif ?>
      <label>Başlık<input type="text" name="title" value="<?= View::e($editing['title']) ?>" maxlength="<?= $L['title'] ?>" required><?= $ae('title') ?></label>
      <label>Kısa özet<input type="text" name="summary" value="<?= View::e($editing['summary']) ?>" maxlength="<?= $L['summary'] ?>">
        <span class="hint">Kartta ve Google sonuçlarında görünür. Boş bırakılırsa metnin başı kullanılır.</span><?= $ae('summary') ?></label>
      <label>Metin<textarea name="body" rows="16" maxlength="<?= $L['body'] ?>" required><?= View::e($editing['body']) ?></textarea>
        <span class="hint">Paragrafları boş satırla ayırın. Ara başlık için satıra "## " ile, madde için "- " ile, sıralı madde için "1. " ile başlayın; **kalın** yazmak için iki yıldız kullanın.</span><?= $ae('body') ?></label>
<?php if ($gallery !== []): ?>
      <fieldset class="pick-image">
        <legend>Görsel (galeriden)</legend>
        <label class="pick-none"><input type="radio" name="image" value=""<?= $editing['image'] === null ? ' checked' : '' ?>><span>Görsel yok</span></label>
<?php foreach ($gallery as $g): ?>
        <label><input type="radio" name="image" value="<?= View::e($g['file']) ?>"<?= $editing['image'] === $g['file'] ? ' checked' : '' ?>><img src="/medya/<?= View::e($g['file']) ?>" alt="<?= View::e($g['caption']) ?>"></label>
<?php endforeach ?>
        <?= $ae('image') ?>
      </fieldset>
<?php else: ?>
      <p class="hint">Yazıya görsel eklemek için önce galeriye yükleyin.</p>
<?php endif ?>
      <label class="check"><input type="checkbox" name="published" value="1"<?= $editing['published'] ? ' checked' : '' ?>> Sitede yayımla <span class="hint">(işaretli değilse taslak olarak saklanır)</span></label>
      <div class="form-actions">
        <button class="btn" type="submit">Kaydet</button>
        <a href="/yonetim#yazilar">Vazgeç</a>
      </div>
    </form>
<?php endif ?>
  </section>
</main>
