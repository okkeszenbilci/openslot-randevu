<?php
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
/** @var array $site @var string $csrf @var list<array> $gallery @var int $max */
$n = count($gallery);
?>
<header class="page-head">
  <div>
    <h1>Galeri</h1>
    <p class="page-sub">Yüklediğiniz fotoğraflar sitenizin açılışında, galeri bölümünde ve yazılarda kullanılır.</p>
  </div>
</header>

<section class="card">
  <div class="card-head">
    <div>
      <h2>Görseller</h2>
      <p class="card-sub"><?= $n ?> / <?= $max ?> görsel</p>
    </div>
  </div>
  <div class="progress" role="presentation"><span style="width: <?= (int) round($n * 100 / max(1, $max)) ?>%"></span></div>
<?php if ($n < $max): ?>
  <form method="post" action="/yonetim/galeri" enctype="multipart/form-data" class="upload">
    <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
    <label class="dropzone">
      <input type="file" name="image" accept="image/jpeg,image/png,image/webp" required>
      <span class="dropzone-icon"><?= Icons::svg('upload', 'icon') ?></span>
      <span class="dropzone-text"><strong>Görsel seçin</strong> ya da buraya sürükleyip bırakın</span>
      <span class="hint">JPEG, PNG ya da WebP · en fazla 5 MB</span>
      <span class="dropzone-file" hidden></span>
    </label>
    <div class="upload-side">
      <div class="field">
        <div class="field-top"><label for="f-caption">Açıklama <span class="muted">(isteğe bağlı)</span></label></div>
        <input type="text" id="f-caption" name="caption" maxlength="120" placeholder="Ör. Bekleme salonumuz">
      </div>
      <button class="btn" type="submit"><?= Icons::svg('upload', 'icon') ?>Yükle</button>
    </div>
  </form>
  <p class="hint"><?= Icons::svg('shield', 'icon icon-sm') ?> Fotoğraflardaki konum (GPS) ve cihaz bilgileri yüklenirken silinir.</p>
<?php else: ?>
  <p class="note note-warn"><?= Icons::svg('info', 'icon') ?><span>Galeri dolu. Yeni görsel eklemek için önce birini silin.</span></p>
<?php endif ?>

<?php if ($gallery === []): ?>
  <div class="empty">
    <span class="empty-icon"><?= Icons::svg('image', 'icon') ?></span>
    <strong>Galeride henüz görsel yok</strong>
    <p>Görsel eklenene kadar sitenizde sektöre uygun hazır fotoğraflar kullanılır. İlk görseli yüklediğinizde sitede "Galeri" bölümü görünür.</p>
  </div>
<?php else: ?>
  <ul class="gallery">
<?php foreach ($gallery as $g): ?>
    <li class="gallery-item">
      <img src="/medya/<?= View::e($g['file']) ?>" alt="<?= View::e($g['caption']) ?>" loading="lazy">
      <div class="gallery-meta">
        <span class="<?= $g['caption'] !== '' ? '' : 'muted' ?>"><?= View::e($g['caption'] !== '' ? $g['caption'] : 'Açıklama yok') ?></span>
        <form method="post" action="/yonetim/galeri/sil" data-confirm="Bu görsel silinsin mi? Geri alınamaz.">
          <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
          <input type="hidden" name="id" value="<?= (int) $g['id'] ?>">
          <button class="icon-btn icon-btn-danger" type="submit" title="Sil" aria-label="Görseli sil"><?= Icons::svg('trash', 'icon') ?></button>
        </form>
      </div>
    </li>
<?php endforeach ?>
  </ul>
<?php endif ?>
</section>
