<?php
use OpenSlot\Sites\Admin;
use OpenSlot\Sites\ContentStore;
use OpenSlot\Sites\View;
/** @var array $site @var string $csrf @var array $content @var array $errors */
$value = static fn(string $name): string => $name === 'whatsapp' ? Admin::phone((string) ($content['whatsapp'] ?? '')) : (string) ($content[$name] ?? '');
$field = static function (string $name, string $label, string $hint = '', bool $area = false, string $prefix = '', string $placeholder = '') use ($value, $errors): string {
    $max = ContentStore::MAX_LENGTH[$name];
    $v = View::e($value($name));
    $bad = isset($errors[$name]);
    $attrs = "id=\"f-{$name}\" name=\"{$name}\" maxlength=\"{$max}\"" . ($bad ? ' aria-invalid="true"' : '')
        . ($placeholder !== '' ? ' placeholder="' . View::e($placeholder) . '"' : '') . " aria-describedby=\"h-{$name}\"";
    $input = $area ? "<textarea {$attrs} rows=\"8\">{$v}</textarea>" : "<input type=\"text\" {$attrs} value=\"{$v}\">";
    if ($prefix !== '') {
        $input = '<span class="input-group"><span class="input-prefix">' . View::e($prefix) . '</span>' . $input . '</span>';
    }
    $counter = "<span class=\"counter\" data-count-for=\"f-{$name}\">" . mb_strlen($value($name)) . "/{$max}</span>";
    return "<div class=\"field" . ($bad ? ' has-error' : '') . "\" id=\"{$name}\">"
        . "<div class=\"field-top\"><label for=\"f-{$name}\">" . View::e($label) . "</label>{$counter}</div>{$input}"
        . ($bad ? '<p class="field-error">' . View::e($errors[$name]) . '</p>' : '')
        . "<p class=\"hint\" id=\"h-{$name}\">" . View::e($hint) . '</p></div>';
};
$seo = $value('seo_description') !== '' ? $value('seo_description') : ($value('tagline') !== '' ? $value('tagline') : 'Açıklama boşsa slogan ya da otomatik bir cümle kullanılır.');
?>
<header class="page-head">
  <div>
    <h1>Metinler</h1>
    <p class="page-sub">Sitenizde görünen tanıtım ve iletişim metinleri. Kaydettiğiniz anda sitede güncellenir.</p>
  </div>
</header>

<form method="post" action="/yonetim/icerik" class="stack" data-dirty>
  <input type="hidden" name="csrf" value="<?= View::e($csrf) ?>">

  <section class="card section">
    <div class="section-aside">
      <h2>Ana sayfa</h2>
      <p>Ziyaretçinin sitenizi açınca ilk okuduğu metinler.</p>
    </div>
    <div class="section-body">
      <?= $field('tagline', 'Slogan', 'İşletme adının altında görünür. Boş bırakılırsa sektöre uygun hazır bir cümle kullanılır.') ?>
      <?= $field('about', 'Hakkımızda', 'Hakkımızda bölümünde görünür. Paragrafları boş bir satırla ayırın.', true) ?>
    </div>
  </section>

  <section class="card section">
    <div class="section-aside">
      <h2>Arama motorları</h2>
      <p>Google gibi arama sonuçlarında sitenizin altında görünen kısa açıklama.</p>
    </div>
    <div class="section-body">
      <?= $field('seo_description', 'Arama motoru açıklaması', 'En fazla 160 karakter. İşletmenizi ve bulunduğunuz yeri bir iki cümleyle anlatın.') ?>
      <div class="serp" id="seo-preview" aria-label="Arama sonucunda görünüşü">
        <span class="serp-label">Arama sonucunda yaklaşık görünüşü</span>
        <span class="serp-title"><?= View::e($site['name']) ?><?= $value('tagline') !== '' ? ' · ' . View::e($value('tagline')) : ' · Online randevu' ?></span>
        <span class="serp-desc" data-fallback="<?= View::e($value('tagline') !== '' ? $value('tagline') : 'Açıklama boşsa slogan ya da otomatik bir cümle kullanılır.') ?>"><?= View::e($seo) ?></span>
      </div>
    </div>
  </section>

  <section class="card section">
    <div class="section-aside">
      <h2>İletişim</h2>
      <p>Doluysa sitenizin iletişim bölümünde görünür (WhatsApp ayrıca iletişim düğmesinde); boşsa gizlenir.</p>
    </div>
    <div class="section-body">
      <?= $field('instagram', 'Instagram kullanıcı adı', 'Yalnızca kullanıcı adı; bağlantıyı yapıştırırsanız ad kendiliğinden ayrılır.', false, '@', 'kullanici.adi') ?>
      <?= $field('whatsapp', 'WhatsApp numarası', 'Ziyaretçiye "Mesaj gönder" bağlantısı olarak görünür.', false, '', '0555 123 45 67') ?>
    </div>
  </section>

  <div class="form-foot">
    <button class="btn" type="submit">Değişiklikleri kaydet</button>
  </div>
  <div class="savebar" hidden>
    <span class="savebar-text"><span class="dot"></span>Kaydedilmemiş değişiklikler var</span>
    <button class="btn btn-secondary" type="reset">Vazgeç</button>
    <button class="btn" type="submit">Kaydet</button>
  </div>
</form>
