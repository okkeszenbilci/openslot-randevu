<?php
use OpenSlot\Sites\ContentStore;
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
/** @var array $site @var string $csrf @var array $editing @var array $articleErrors @var list<array> $gallery @var array $sector */
$L = ContentStore::ARTICLE_LENGTH;
$err = static fn(string $f): string => isset($articleErrors[$f]) ? '<p class="field-error">' . View::e($articleErrors[$f]) . '</p>' : '';
$bad = static fn(string $f): string => isset($articleErrors[$f]) ? ' has-error' : '';
$count = static fn(string $f, string $v): string => '<span class="counter" data-count-for="f-' . $f . '">' . mb_strlen($v) . '/' . $L[$f] . '</span>';
$isNew = $editing['id'] === null;
?>
<a class="back" href="/yonetim/yazilar">← <?= View::e($sector['articles_title']) ?></a>
<header class="page-head">
  <div>
    <h1><?= $isNew ? 'Yeni yazı' : 'Yazıyı düzenle' ?></h1>
    <p class="page-sub"><?= $isNew ? 'Başlığı ve metni yazın; yayımlamak ya da taslak olarak saklamak sağdaki kutudan seçilir.' : View::e($editing['title']) ?></p>
  </div>
</header>

<form method="post" action="/yonetim/yazi" class="editor" data-dirty>
  <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">
<?php if (!$isNew): ?>
  <input type="hidden" name="id" value="<?= (int) $editing['id'] ?>">
<?php endif ?>
  <div class="editor-main card">
    <div class="field<?= $bad('title') ?>">
      <div class="field-top"><label for="f-title">Başlık</label><?= $count('title', (string) $editing['title']) ?></div>
      <input type="text" id="f-title" name="title" value="<?= View::e($editing['title']) ?>" maxlength="<?= $L['title'] ?>" required class="input-lg">
      <?= $err('title') ?>
    </div>
    <div class="field<?= $bad('summary') ?>">
      <div class="field-top"><label for="f-summary">Kısa özet</label><?= $count('summary', (string) $editing['summary']) ?></div>
      <input type="text" id="f-summary" name="summary" value="<?= View::e($editing['summary']) ?>" maxlength="<?= $L['summary'] ?>">
      <?= $err('summary') ?>
      <p class="hint">Yazı kartında ve Google sonuçlarında görünür. Boş bırakılırsa metnin başı kullanılır.</p>
    </div>
    <div class="field<?= $bad('body') ?>">
      <div class="field-top"><label for="f-body">Metin</label><?= $count('body', (string) $editing['body']) ?></div>
      <div class="md-toolbar" role="toolbar" aria-label="Biçimlendirme" aria-controls="f-body" hidden>
        <button type="button" data-md="h2" title="Ara başlık"><strong>Başlık</strong></button>
        <button type="button" data-md="ul" title="Madde işaretli liste">• Madde</button>
        <button type="button" data-md="ol" title="Numaralı liste">1. Numaralı</button>
        <button type="button" data-md="bold" title="Kalın"><strong>K</strong> Kalın</button>
      </div>
      <textarea id="f-body" name="body" rows="18" maxlength="<?= $L['body'] ?>" required><?= View::e($editing['body']) ?></textarea>
      <?= $err('body') ?>
      <p class="hint">Paragrafları boş satırla ayırın. Ara başlık için satırın başına "## ", madde için "- ", numaralı madde için "1. " yazın; **kalın** için iki yıldız kullanın. Üstteki düğmeler bunları sizin yerinize ekler.</p>
    </div>
  </div>

  <aside class="editor-side">
    <section class="card">
      <h2 class="card-title">Yayın</h2>
      <label class="switch">
        <input type="checkbox" name="published" value="1"<?= $editing['published'] ? ' checked' : '' ?>>
        <span class="switch-track" aria-hidden="true"></span>
        <span><strong>Sitede yayımla</strong><span class="hint">Kapalıysa taslak olarak saklanır, sitede görünmez.</span></span>
      </label>
      <button class="btn btn-block" type="submit">Kaydet</button>
      <a class="btn btn-ghost btn-block" href="/yonetim/yazilar">Vazgeç</a>
    </section>
    <section class="card">
      <h2 class="card-title">Görsel</h2>
<?php if ($gallery !== []): ?>
      <fieldset class="pick<?= $bad('image') ?>">
        <legend class="sr-only">Yazının görseli (galeriden)</legend>
        <label class="pick-none"><input type="radio" name="image" value=""<?= $editing['image'] === null ? ' checked' : '' ?>><span>Görsel yok</span></label>
<?php foreach ($gallery as $g): ?>
        <label><input type="radio" name="image" value="<?= View::e($g['file']) ?>"<?= $editing['image'] === $g['file'] ? ' checked' : '' ?>><img src="/medya/<?= View::e($g['file']) ?>" alt="<?= View::e($g['caption'] !== '' ? $g['caption'] : 'Galeri görseli') ?>" loading="lazy"></label>
<?php endforeach ?>
      </fieldset>
      <?= $err('image') ?>
<?php else: ?>
      <p class="hint">Yazıya görsel eklemek için önce <a href="/yonetim/galeri">galeriye</a> yükleyin.</p>
<?php endif ?>
    </section>
  </aside>
  <div class="savebar" hidden>
    <span class="savebar-text"><span class="dot"></span>Kaydedilmemiş değişiklikler var</span>
    <button class="btn btn-secondary" type="reset">Vazgeç</button>
    <button class="btn" type="submit">Kaydet</button>
  </div>
</form>
