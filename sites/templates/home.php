<?php
/**
 * İşletme sitesinin ana sayfası (tek sayfa). Düzen sektöre göre değişir (Sectors): açılış (hero), hizmet listesi biçimi,
 * ekip ya da mekân kartları. Renk ve yazı tipi sektörün stilinden (assets/sektorler.css, .d-<sektör>) ve işletmenin
 * ana renginden gelir.
 * Veriler: $profile (OpenSlot), $content ve $gallery (sitenin kendi veritabanı), $sector, $photos (sektörün hazır
 * fotoğrafları), $preview (canlı önizleme: randevu formu yerine örnek gösterilir).
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
/** @var array $profile @var array $content @var array $gallery @var array $sector @var array $photos @var bool $preview */
$preview ??= false;
$b = $profile['business'];
$services = $profile['services'];
$members = $profile['team']['members'];
$week = View::week($profile['hours']);
$today = View::today($profile['hours'], $b['timeZone'] ?? null);
$rating = $sector['rating'] && !empty($profile['rating']['count']) ? $profile['rating'] : null;
$logo = View::imageUrl($b['logoUrl'] ?? null);
$tagline = $content['tagline'] !== '' ? $content['tagline'] : $sector['tagline'];
$mapUrl = !empty($b['address']) ? 'https://www.google.com/maps/search/?api=1&query=' . rawurlencode($b['name'] . ' ' . $b['address']) : null;
$own = static fn(int $i) => isset($gallery[$i]) ? '/medya/' . $gallery[$i]['file'] : null;
$heroImg = $own(0) ?? $photos['cover'];
$aboutImg = $own(1) ?? $photos['inside'] ?? $photos['cover'];
$icon = $sector['key'];
$cta = $sector['cta'];
$hero = $sector['hero'];
$todayText = $today['open'] === null ? 'Bugün kapalı' : 'Bugün ' . $today['open'] . ' – ' . $today['close'];
$priceOf = static fn(array $s) => $s['price'] !== null ? View::price((float) $s['price'], $b['currency']) : null;
$typeName = $profile['team']['typeName'] ?? '';
?>
<?php if ($preview): ?>
<div class="preview-bar" role="note">
  <span><strong>Önizleme</strong> · <?= View::e($sector['label']) ?> tasarımı. İşletme ve kişiler örnektir; randevu alınmaz.</span>
  <a href="<?= View::e(View::publicUrl('/panel/#/kayit')) ?>" target="_top">Bu tasarımla başlayın →</a>
</div>
<?php endif ?>
<header class="site-header<?= $hero === 'cover' ? ' over' : '' ?>">
  <div class="wrap header-row">
    <a class="brand" href="#top">
<?php if ($logo !== null): ?>
      <img src="<?= View::e($logo) ?>" alt="" width="40" height="40">
<?php else: ?>
      <span class="brand-mark" aria-hidden="true"><?= View::e(View::initials($b['name'])) ?></span>
<?php endif ?>
      <span class="brand-name"><?= View::e($b['name']) ?></span>
    </a>
    <nav class="nav" aria-label="Sayfa bölümleri">
<?php if ($services !== []): ?>      <a href="#hizmetler">Hizmetler</a>
<?php endif ?>
<?php if ($members !== []): ?>      <a href="#ekip"><?= View::e($sector['nav']) ?></a>
<?php endif ?>
<?php if ($content['about'] !== ''): ?>      <a href="#hakkimizda">Hakkımızda</a>
<?php endif ?>
      <a href="#iletisim">İletişim</a>
    </nav>
<?php if (!empty($b['contactPhone'])): ?>
    <a class="header-phone" href="<?= View::e(View::phoneLink($b['contactPhone'])) ?>" aria-label="Ara: <?= View::e($b['contactPhone']) ?>"><?= Icons::svg('phone') ?><span><?= View::e($b['contactPhone']) ?></span></a>
<?php endif ?>
    <a class="btn btn-small" href="#randevu"><?= View::e($cta) ?></a>
  </div>
</header>

<main id="top">
<section class="hero hero-<?= View::e($hero) ?>">
<?php if ($hero === 'cover' && $heroImg !== null): ?>
  <img class="hero-bg" src="<?= View::e($heroImg) ?>" alt="" fetchpriority="high">
<?php endif ?>
  <div class="wrap hero-grid">
    <div class="hero-text">
      <p class="kicker"><span class="kicker-icon"><?= Icons::svg($icon) ?></span><?= View::e($sector['label']) ?></p>
      <h1><?= View::e($b['name']) ?></h1>
      <p class="lead"><?= View::e($tagline) ?></p>
      <div class="hero-actions">
        <a class="btn btn-large" href="#randevu"><?= View::e($cta) ?> <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
<?php if ($services !== []): ?>
        <a class="btn btn-ghost btn-large" href="#hizmetler"><?= $sector['services'] === 'menu' ? 'Fiyatlar' : 'Hizmetler' ?></a>
<?php endif ?>
      </div>
      <ul class="hero-facts">
        <li><?= Icons::svg('clock') ?><?= View::e($todayText) ?></li>
<?php if ($rating !== null): ?>
        <li><?= Icons::svg('star') ?><strong><?= View::e(number_format((float) $rating['average'], 1, ',', '')) ?></strong>&nbsp;/ 5 · <?= (int) $rating['count'] ?> değerlendirme</li>
<?php endif ?>
<?php if (!empty($b['address'])): ?>
        <li class="hero-address"><?= Icons::svg('pin') ?><?= View::e($b['address']) ?></li>
<?php endif ?>
      </ul>
    </div>
<?php if ($hero !== 'cover' && $heroImg !== null): ?>
    <figure class="hero-media">
      <img src="<?= View::e($heroImg) ?>" alt="<?= View::e($b['name']) ?>" fetchpriority="high">
    </figure>
<?php endif ?>
  </div>
</section>

<?php if ($services !== []): ?>
<section class="section" id="hizmetler">
  <div class="wrap">
    <div class="section-head">
      <p class="eyebrow">Hizmetler</p>
      <h2><?= View::e($sector['services_title']) ?></h2>
    </div>
<?php if ($sector['services'] === 'menu'): ?>
    <ul class="menu">
<?php foreach ($services as $s): ?>
      <li>
        <div class="menu-line">
          <span class="menu-name"><?= View::e($s['name']) ?></span>
          <span class="menu-dots" aria-hidden="true"></span>
          <span class="menu-price"><?= View::e($priceOf($s) ?? 'Bilgi alın') ?></span>
        </div>
        <p class="menu-meta"><?= View::e(View::duration((int) $s['durationMinutes'])) ?><?= !empty($s['description']) ? ' · ' . View::e($s['description']) : '' ?></p>
      </li>
<?php endforeach ?>
    </ul>
<?php elseif ($sector['services'] === 'rows'): ?>
    <ol class="rows">
<?php foreach ($services as $i => $s): ?>
      <li>
        <span class="row-no"><?= sprintf('%02d', $i + 1) ?></span>
        <div class="row-main">
          <h3><?= View::e($s['name']) ?></h3>
<?php if (!empty($s['description'])): ?>
          <p><?= View::e($s['description']) ?></p>
<?php endif ?>
        </div>
        <span class="row-time"><?= Icons::svg('clock') ?><?= View::e(View::duration((int) $s['durationMinutes'])) ?></span>
        <span class="row-price"><?= View::e($priceOf($s) ?? 'Bilgi alın') ?></span>
        <a class="row-go" href="#randevu" aria-label="<?= View::e($s['name']) ?>: <?= View::e($cta) ?>"><?= Icons::svg('arrow') ?></a>
      </li>
<?php endforeach ?>
    </ol>
<?php else: ?>
    <ul class="cards">
<?php foreach ($services as $s): ?>
      <li class="card-service">
        <span class="card-icon"><?= Icons::svg($icon) ?></span>
        <h3><?= View::e($s['name']) ?></h3>
<?php if (!empty($s['description'])): ?>
        <p><?= View::e($s['description']) ?></p>
<?php endif ?>
        <div class="card-foot">
          <span><?= Icons::svg('clock') ?><?= View::e(View::duration((int) $s['durationMinutes'])) ?></span>
          <strong><?= View::e($priceOf($s) ?? 'Bilgi alın') ?></strong>
        </div>
      </li>
<?php endforeach ?>
    </ul>
<?php endif ?>
  </div>
</section>
<?php endif ?>

<?php if ($content['about'] !== '' || $aboutImg !== null): ?>
<section class="section section-alt about" id="hakkimizda">
  <div class="wrap about-grid<?= $aboutImg === null ? ' no-media' : '' ?>">
<?php if ($aboutImg !== null): ?>
    <figure class="about-media"><img src="<?= View::e($aboutImg) ?>" alt="" loading="lazy"></figure>
<?php endif ?>
    <div class="about-text">
      <p class="eyebrow">Hakkımızda</p>
      <h2><?= View::e($b['name']) ?></h2>
<?php foreach ($content['about'] !== '' ? (preg_split("{\n\s*\n}", $content['about']) ?: []) : [$tagline] as $para): ?>
      <p><?= nl2br(View::e(trim($para))) ?></p>
<?php endforeach ?>
      <ul class="about-points">
        <li><?= Icons::svg('calendar') ?>Online randevu, 7/24</li>
        <li><?= Icons::svg('check') ?>Onay ve hatırlatma mesajı</li>
<?php if (!empty($b['contactPhone'])): ?>
        <li><?= Icons::svg('phone') ?><?= View::e($b['contactPhone']) ?></li>
<?php endif ?>
      </ul>
    </div>
  </div>
</section>
<?php endif ?>

<?php if ($members !== []): ?>
<section class="section" id="ekip">
  <div class="wrap">
    <div class="section-head">
      <p class="eyebrow"><?= View::e($sector['nav']) ?></p>
      <h2><?= View::e($sector['team']) ?></h2>
    </div>
    <ul class="team<?= $sector['places'] ? ' team-places' : '' ?>">
<?php foreach ($members as $m): $photo = View::imageUrl($m['photoUrl'] ?? null); ?>
      <li class="member">
<?php if ($photo !== null): ?>
        <img class="member-photo" src="<?= View::e($photo) ?>" alt="<?= View::e($m['name']) ?>" loading="lazy" width="320" height="320">
<?php elseif ($sector['places']): ?>
        <span class="member-place" aria-hidden="true"><?= Icons::svg($icon) ?></span>
<?php else: ?>
        <span class="member-avatar" aria-hidden="true"><?= View::e(View::initials($m['name'])) ?></span>
<?php endif ?>
        <div class="member-text">
          <h3><?= View::e($m['name']) ?></h3>
<?php if (!empty($m['description'])): ?>
          <p><?= View::e($m['description']) ?></p>
<?php endif ?>
        </div>
      </li>
<?php endforeach ?>
    </ul>
  </div>
</section>
<?php endif ?>

<?php if ($gallery !== []): ?>
<section class="section section-alt" id="galeri">
  <div class="wrap">
    <div class="section-head">
      <p class="eyebrow">Galeri</p>
      <h2><?= View::e($sector['gallery']) ?></h2>
    </div>
    <ul class="gallery">
<?php foreach ($gallery as $g): ?>
      <li>
        <a href="/medya/<?= View::e($g['file']) ?>" target="_blank" rel="noopener">
          <img src="/medya/<?= View::e($g['file']) ?>" alt="<?= View::e($g['caption'] !== '' ? $g['caption'] : $b['name']) ?>" loading="lazy">
        </a>
<?php if ($g['caption'] !== ''): ?>
        <span><?= View::e($g['caption']) ?></span>
<?php endif ?>
      </li>
<?php endforeach ?>
    </ul>
  </div>
</section>
<?php endif ?>

<section class="section booking" id="randevu">
  <div class="wrap booking-grid">
    <div class="booking-text">
      <p class="eyebrow">Online randevu</p>
      <h2><?= View::e($cta) ?></h2>
      <p><?= View::e($typeName !== '' ? 'Hizmeti, ' . mb_strtolower($typeName) . ' seçimini ve saati belirleyin.' : 'Hizmeti ve saati seçin.') ?> Onay bilgisi telefonunuza gelir; randevunuzu aynı bağlantıdan değiştirebilirsiniz.</p>
      <ol class="steps">
        <li><span>1</span><?= $sector['places'] ? 'Hizmeti ve yeri seçin' : 'Hizmeti seçin' ?></li>
        <li><span>2</span>Gün ve saati belirleyin</li>
        <li><span>3</span>Bilgilerinizi yazın, onayı alın</li>
      </ol>
    </div>
    <div class="widget-box">
<?php if ($preview): ?>
      <div class="demo-widget" aria-label="Randevu formu örneği">
        <p class="demo-step">Adım 1 · Hizmet seçin</p>
        <ul>
<?php foreach (array_slice($services, 0, 4) as $i => $s): ?>
          <li<?= $i === 0 ? ' class="on"' : '' ?>><span><?= View::e($s['name']) ?><small><?= View::e(View::duration((int) $s['durationMinutes'])) ?></small></span><strong><?= View::e($priceOf($s) ?? '') ?></strong></li>
<?php endforeach ?>
        </ul>
        <span class="btn demo-next">Devam et</span>
        <p class="demo-note">Önizlemede randevu alınmaz. Gerçek sitede bu form işletmenizin takvimine bağlıdır.</p>
      </div>
<?php else: ?>
      <script src="<?= View::e(View::publicUrl('/widget/openslot.js')) ?>" data-tenant="<?= View::e($b['slug']) ?>" data-lang="tr" async></script>
      <noscript>Online randevu için tarayıcınızda JavaScript açık olmalı<?= !empty($b['contactPhone']) ? '; telefonla da randevu alabilirsiniz: ' . View::e($b['contactPhone']) : '' ?>.</noscript>
<?php endif ?>
    </div>
  </div>
</section>

<section class="section section-alt" id="iletisim">
  <div class="wrap contact-grid">
    <div>
      <p class="eyebrow">Çalışma saatleri</p>
      <h2>Ne zaman açığız?</h2>
      <table class="hours">
<?php foreach ($week as $d => $w): ?>
        <tr class="<?= $w['open'] === null ? 'closed' : '' ?><?= $d === $today['day'] ? ' today' : '' ?>">
          <th scope="row"><?= View::e($w['name']) ?><?= $d === $today['day'] ? ' <span class="tag">Bugün</span>' : '' ?></th>
          <td><?= $w['open'] === null ? 'Kapalı' : View::e($w['open'] . ' – ' . $w['close']) ?></td>
        </tr>
<?php endforeach ?>
      </table>
    </div>
    <div>
      <p class="eyebrow">İletişim</p>
      <h2>Bize ulaşın</h2>
      <ul class="contact-list">
<?php if (!empty($b['address'])): ?>
        <li><?= Icons::svg('pin') ?><div><span class="label">Adres</span><?= View::e($b['address']) ?><?php if ($mapUrl !== null): ?><br><a href="<?= View::e($mapUrl) ?>" target="_blank" rel="noopener">Haritada göster</a><?php endif ?></div></li>
<?php endif ?>
<?php if (!empty($b['contactPhone'])): ?>
        <li><?= Icons::svg('phone') ?><div><span class="label">Telefon</span><a href="<?= View::e(View::phoneLink($b['contactPhone'])) ?>"><?= View::e($b['contactPhone']) ?></a></div></li>
<?php endif ?>
<?php if ($content['whatsapp'] !== ''): ?>
        <li><?= Icons::svg('whatsapp') ?><div><span class="label">WhatsApp</span><a href="https://wa.me/<?= View::e($content['whatsapp']) ?>" target="_blank" rel="noopener">Mesaj gönderin</a></div></li>
<?php endif ?>
<?php if (!empty($b['contactEmail'])): ?>
        <li><?= Icons::svg('mail') ?><div><span class="label">E-posta</span><a href="mailto:<?= View::e($b['contactEmail']) ?>"><?= View::e($b['contactEmail']) ?></a></div></li>
<?php endif ?>
<?php if ($content['instagram'] !== ''): ?>
        <li><?= Icons::svg('instagram') ?><div><span class="label">Instagram</span><a href="https://www.instagram.com/<?= View::e($content['instagram']) ?>/" target="_blank" rel="noopener">@<?= View::e($content['instagram']) ?></a></div></li>
<?php endif ?>
      </ul>
    </div>
  </div>
</section>
</main>

<footer class="site-footer">
  <div class="wrap footer-row">
    <span class="footer-brand"><?= View::e($b['name']) ?></span>
    <span>© <?= date('Y') ?></span>
    <a href="/kvkk">Kişisel verilerin korunması</a>
    <span class="footer-note">Randevu altyapısı: OpenSlot</span>
  </div>
</footer>
<a class="mobile-cta btn" href="#randevu"><?= Icons::svg('calendar') ?><?= View::e($cta) ?></a>
