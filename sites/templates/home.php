<?php
/**
 * İşletme sitesinin ana sayfası. Tek sayfa: tanıtım, hizmetler, ekip, galeri, hakkımızda, saatler ve iletişim, randevu.
 * Veriler: $profile (OpenSlot), $content ve $gallery (sitenin kendi veritabanı), $sector (sektör ayarları).
 */
use OpenSlot\Sites\View;
/** @var array $profile @var array $content @var array $gallery @var array $sector */
$b = $profile['business'];
$services = $profile['services'];
$members = $profile['team']['members'];
$week = View::week($profile['hours']);
$rating = $sector['rating'] ? $profile['rating'] : null;
$logo = View::imageUrl($b['logoUrl'] ?? null);
$tagline = $content['tagline'] !== '' ? $content['tagline'] : $sector['tagline'];
$mapUrl = !empty($b['address']) ? 'https://www.google.com/maps/search/?api=1&query=' . rawurlencode($b['name'] . ' ' . $b['address']) : null;
?>
<header class="site-header">
  <div class="wrap header-row">
    <a class="brand" href="/">
<?php if ($logo !== null): ?>
      <img src="<?= View::e($logo) ?>" alt="" width="40" height="40">
<?php else: ?>
      <span class="brand-mark" aria-hidden="true"><?= View::e(View::initials($b['name'])) ?></span>
<?php endif ?>
      <span><?= View::e($b['name']) ?></span>
    </a>
    <nav class="nav" aria-label="Sayfa bölümleri">
<?php if ($services !== []): ?><a href="#hizmetler">Hizmetler</a><?php endif ?>
<?php if ($members !== []): ?><a href="#ekip"><?= View::e($sector['nav']) ?></a><?php endif ?>
<?php if ($gallery !== []): ?><a href="#galeri">Galeri</a><?php endif ?>
      <a href="#iletisim">İletişim</a>
    </nav>
    <a class="btn btn-small" href="#randevu"><?= View::e($sector['cta']) ?></a>
  </div>
</header>

<section class="hero">
  <div class="wrap">
    <p class="hero-kicker">Online randevu</p>
    <h1><?= View::e($b['name']) ?></h1>
    <p class="hero-lead"><?= View::e($tagline) ?></p>
    <div class="hero-actions">
      <a class="btn" href="#randevu"><?= View::e($sector['cta']) ?></a>
<?php if (!empty($b['contactPhone'])): ?>
      <a class="btn btn-ghost" href="<?= View::e(View::phoneLink($b['contactPhone'])) ?>">Ara: <?= View::e($b['contactPhone']) ?></a>
<?php endif ?>
    </div>
<?php if ($rating !== null): ?>
    <p class="hero-rating" aria-label="Müşteri puanı">
      <span class="stars" aria-hidden="true">★</span>
      <strong><?= View::e(number_format((float) $rating['average'], 1, ',', '')) ?></strong> / 5 ·
      <?= (int) $rating['count'] ?> değerlendirme
    </p>
<?php endif ?>
  </div>
</section>

<main>
<?php if ($services !== []): ?>
  <section class="section" id="hizmetler">
    <div class="wrap">
      <h2><?= View::e($sector['services']) ?></h2>
      <ul class="price-list">
<?php foreach ($services as $s): ?>
        <li>
          <div class="price-name">
            <strong><?= View::e($s['name']) ?></strong>
            <span class="muted"><?= View::e(View::duration((int) $s['durationMinutes'])) ?><?php if (!empty($s['description'])): ?> · <?= View::e($s['description']) ?><?php endif ?></span>
          </div>
          <span class="price-dots" aria-hidden="true"></span>
          <span class="price"><?= $s['price'] !== null ? View::e(View::price((float) $s['price'], $b['currency'])) : '—' ?></span>
        </li>
<?php endforeach ?>
      </ul>
    </div>
  </section>
<?php endif ?>

<?php if ($members !== []): ?>
  <section class="section section-alt" id="ekip">
    <div class="wrap">
      <h2><?= View::e($sector['team']) ?></h2>
      <ul class="team<?= $sector['places'] ? ' team-places' : '' ?>">
<?php foreach ($members as $m): $photo = View::imageUrl($m['photoUrl'] ?? null); ?>
        <li class="member">
<?php if ($sector['places'] && $photo === null): ?>
          <span class="place-mark" aria-hidden="true"><svg viewBox="0 0 24 24" width="28" height="28" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="16" rx="2"/><path d="M12 4v16M3 12h18"/></svg></span>
<?php elseif ($photo !== null): ?>
          <img src="<?= View::e($photo) ?>" alt="<?= View::e($m['name']) ?>" loading="lazy" width="160" height="160">
<?php else: ?>
          <span class="member-avatar" aria-hidden="true"><?= View::e(View::initials($m['name'])) ?></span>
<?php endif ?>
          <strong><?= View::e($m['name']) ?></strong>
<?php if (!empty($m['description'])): ?>
          <span class="muted"><?= View::e($m['description']) ?></span>
<?php endif ?>
        </li>
<?php endforeach ?>
      </ul>
    </div>
  </section>
<?php endif ?>

<?php if ($gallery !== []): ?>
  <section class="section" id="galeri">
    <div class="wrap">
      <h2><?= View::e($sector['gallery']) ?></h2>
      <ul class="gallery">
<?php foreach ($gallery as $g): ?>
        <li>
          <a href="/medya/<?= View::e($g['file']) ?>" target="_blank" rel="noopener">
            <img src="/medya/<?= View::e($g['file']) ?>" alt="<?= View::e($g['caption'] !== '' ? $g['caption'] : $b['name']) ?>" loading="lazy">
          </a>
<?php if ($g['caption'] !== ''): ?>
          <span class="muted"><?= View::e($g['caption']) ?></span>
<?php endif ?>
        </li>
<?php endforeach ?>
      </ul>
    </div>
  </section>
<?php endif ?>

<?php if ($content['about'] !== ''): ?>
  <section class="section section-alt" id="hakkimizda">
    <div class="wrap narrow">
      <h2>Hakkımızda</h2>
<?php foreach (preg_split("{\n\s*\n}", $content['about']) ?: [] as $para): ?>
      <p><?= nl2br(View::e(trim($para))) ?></p>
<?php endforeach ?>
    </div>
  </section>
<?php endif ?>

  <section class="section" id="iletisim">
    <div class="wrap contact">
      <div>
        <h2>Çalışma saatleri</h2>
        <table class="hours">
<?php foreach ($week as $d): ?>
          <tr<?= $d['open'] === null ? ' class="closed"' : '' ?>>
            <th scope="row"><?= View::e($d['name']) ?></th>
            <td><?= $d['open'] === null ? 'Kapalı' : View::e($d['open'] . ' – ' . $d['close']) ?></td>
          </tr>
<?php endforeach ?>
        </table>
      </div>
      <div>
        <h2>İletişim</h2>
        <ul class="contact-list">
<?php if (!empty($b['address'])): ?>
          <li><span class="label">Adres</span><?= View::e($b['address']) ?><?php if ($mapUrl !== null): ?><br><a href="<?= View::e($mapUrl) ?>" target="_blank" rel="noopener">Haritada göster</a><?php endif ?></li>
<?php endif ?>
<?php if (!empty($b['contactPhone'])): ?>
          <li><span class="label">Telefon</span><a href="<?= View::e(View::phoneLink($b['contactPhone'])) ?>"><?= View::e($b['contactPhone']) ?></a></li>
<?php endif ?>
<?php if ($content['whatsapp'] !== ''): ?>
          <li><span class="label">WhatsApp</span><a href="https://wa.me/<?= View::e($content['whatsapp']) ?>" target="_blank" rel="noopener">Mesaj gönder</a></li>
<?php endif ?>
<?php if (!empty($b['contactEmail'])): ?>
          <li><span class="label">E-posta</span><a href="mailto:<?= View::e($b['contactEmail']) ?>"><?= View::e($b['contactEmail']) ?></a></li>
<?php endif ?>
<?php if ($content['instagram'] !== ''): ?>
          <li><span class="label">Instagram</span><a href="https://www.instagram.com/<?= View::e($content['instagram']) ?>/" target="_blank" rel="noopener">@<?= View::e($content['instagram']) ?></a></li>
<?php endif ?>
        </ul>
      </div>
    </div>
  </section>

  <section class="section section-booking" id="randevu">
    <div class="wrap narrow">
      <h2>Online randevu</h2>
      <p class="muted">Hizmeti, <?= View::e(mb_strtolower($profile['team']['typeName'] ?? 'kişiyi')) ?> ve saati seçin; onay bilgisi telefonunuza gelsin.</p>
      <div class="widget-box">
        <script src="<?= View::e(View::publicUrl('/widget/openslot.js')) ?>" data-tenant="<?= View::e($b['slug']) ?>" data-lang="tr" async></script>
        <noscript>Online randevu için tarayıcınızda JavaScript açık olmalı.</noscript>
      </div>
    </div>
  </section>
</main>

<footer class="site-footer">
  <div class="wrap footer-row">
    <span>© <?= date('Y') ?> <?= View::e($b['name']) ?></span>
    <a href="/kvkk">Kişisel verilerin korunması</a>
    <span class="muted">Randevu altyapısı: OpenSlot</span>
  </div>
</footer>
