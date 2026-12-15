<?php
/**
 * İşletme sitesinin ana sayfası (tek sayfa). Düzen sektöre göre değişir (Sectors): açılış (hero), hizmet listesi biçimi,
 * ekip ya da mekân kartları. Renk ve yazı tipi sektörün stilinden (assets/sektorler.css, .d-<sektör>) ve işletmenin
 * ana renginden gelir.
 *
 * Sayfa randevu sistemine bağlıdır: hizmetler, fiyatlar, ekip ve saatler panelden okunur; "şu an açık mı" ve
 * "en yakın boş saat" her açılışta güncellenir (kısa önbellekle). Tek seferlik bir sitenin yapamadığı budur.
 *
 * Veriler: $profile (OpenSlot), $content ve $gallery (sitenin kendi veritabanı), $sector, $photos (sektörün hazır
 * fotoğrafları), $nextSlot (en yakın boş saat ya da null), $preview (canlı önizleme: randevu formu yerine örnek).
 */
use OpenSlot\Sites\Icons;
use OpenSlot\Sites\View;
/** @var array $profile @var array $content @var array $gallery @var array $sector @var array $photos @var bool $preview */
$slotService ??= null;
$preview ??= false;
$nextSlot ??= null;
$now ??= new DateTimeImmutable('now');
$b = $profile['business'];
$services = $profile['services'];
$members = $profile['team']['members'];
$week = View::week($profile['hours']);
$today = View::today($profile['hours'], $b['timeZone'] ?? null, $now);
$status = View::status($profile['hours'], $b['timeZone'] ?? null, $now);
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
$priceOf = static fn(array $s) => $s['price'] !== null ? View::price((float) $s['price'], $b['currency']) : null;
$typeName = $profile['team']['typeName'] ?? '';
$num = static fn(float $v) => number_format($v, 1, ',', '');
$photosOfTeam = array_filter($members, static fn(array $m) => View::imageUrl($m['photoUrl'] ?? null) !== null);
$portraits = !$sector['places'] && $members !== [] && count($photosOfTeam) === count($members);
$prices = array_values(array_filter(array_map(static fn(array $s) => $s['price'], $services), static fn($p) => $p !== null && (float) $p > 0));
$from = $prices !== [] ? View::price((float) min($prices), $b['currency']) : null;
$reminders = !empty($b['reminders']);
$slotFor = $slotService['name'] ?? null;

// Sık sorulanlar: yalnızca sistemin gerçekten yaptığı şeyler ve işletmenin kendi verdiği bilgiler.
$faq = [
    ['Randevuyu nasıl alırım?', 'Bu sayfadaki formdan hizmeti' . ($typeName !== '' && !$sector['places'] ? ', ' . mb_strtolower($typeName) . ' seçimini' : '')
        . ' ve size uygun saati seçin; adınızı ve telefonunuzu yazmanız yeterli. Üyelik gerekmez.'],
    ['Randevumu değiştirebilir ya da iptal edebilir miyim?', 'Evet. Randevu sonunda verilen kod ve telefon numaranızla, bu sayfadaki formda "Rezervasyonumu yönet" bölümünden saatinizi değiştirebilir ya da iptal edebilirsiniz.'],
];
if ($reminders) {
    $faq[] = ['Randevumu unutursam?', 'Unutmazsınız: randevu saatinizden önce size hatırlatma mesajı gönderilir.'];
}
if (!empty($b['contactPhone'])) {
    $faq[] = ['Telefonla da randevu alabilir miyim?', 'Elbette. ' . $b['contactPhone'] . ' numarasından bize ulaşabilirsiniz; online randevu ise gece gündüz açıktır.'];
}
if (!empty($b['address'])) {
    $faq[] = ['Nerede bulunuyorsunuz?', $b['address'] . '. Sayfanın altındaki "Haritada göster" bağlantısıyla yol tarifi alabilirsiniz.'];
}
?>
<?php if ($preview): ?>
<div class="preview-bar" role="note">
  <span><strong>Önizleme</strong> · <?= View::e($sector['label']) ?> tasarımı. İşletme, kişiler ve boş saat örnektir; randevu alınmaz.</span>
  <a href="<?= View::e(View::publicUrl('/panel/#/kayit?paket=temel')) ?>" target="_top">Bu tasarımla başlayın →</a>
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
<?php if ($nextSlot !== null): ?>
      <a class="next-slot" href="#randevu">
        <span class="next-slot-pulse" aria-hidden="true"></span>
        <span class="next-slot-text">
          <span class="next-slot-label">En yakın boş saat<?= $slotFor !== null ? ' · ' . View::e($slotFor) : '' ?></span>
          <strong><?= View::e(View::when($nextSlot, $now)) ?></strong>
        </span>
        <span class="next-slot-go">Bu saati al <?= Icons::svg('arrow', 'icon icon-arrow') ?></span>
      </a>
<?php endif ?>
      <ul class="hero-facts">
<?php if ($status !== null): ?>
        <li class="status <?= $status['open'] ? 'is-open' : 'is-closed' ?>"><span class="status-dot" aria-hidden="true"></span><span><strong><?= View::e($status['text']) ?></strong> · <?= View::e($status['detail']) ?></span></li>
<?php endif ?>
<?php if ($rating !== null): ?>
        <li><?= Icons::svg('star') ?><span><strong><?= View::e($num((float) $rating['average'])) ?></strong> / 5 · <?= (int) $rating['count'] ?> değerlendirme</span></li>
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

<section class="perks" aria-label="Online randevunun kolaylıkları">
  <ul class="wrap perks-row">
    <li><span class="perk-icon"><?= Icons::svg('calendar') ?></span><div><strong>7/24 online randevu</strong><span>Telefon beklemeden, gece de</span></div></li>
    <li><span class="perk-icon"><?= Icons::svg('check') ?></span><div><strong>Canlı takvim</strong><span>Yalnızca gerçekten boş saatler</span></div></li>
    <li><span class="perk-icon"><?= Icons::svg('clock') ?></span><div><strong><?= $reminders ? 'Hatırlatma mesajı' : 'Kolay değişiklik' ?></strong><span><?= $reminders ? 'Randevunuzu unutmazsınız' : 'Saatinizi kendiniz değiştirin' ?></span></div></li>
<?php if ($rating !== null): ?>
    <li><span class="perk-icon"><?= Icons::svg('star') ?></span><div><strong><?= View::e($num((float) $rating['average'])) ?> / 5 puan</strong><span><?= (int) $rating['count'] ?> müşteri değerlendirmesi</span></div></li>
<?php elseif ($from !== null): ?>
    <li><span class="perk-icon"><?= Icons::svg('tag') ?></span><div><strong>Açık fiyatlar</strong><span>Tüm hizmetler ve ücretleri burada</span></div></li>
<?php endif ?>
  </ul>
</section>

<?php if ($services !== []): ?>
<section class="section" id="hizmetler">
  <div class="wrap">
    <div class="section-head section-head-split">
      <div>
        <p class="eyebrow">Hizmetler</p>
        <h2><?= View::e($sector['services_title']) ?></h2>
      </div>
      <p class="section-note"><?= count($services) ?> hizmet<?= $from !== null ? ' · en düşük ücret ' . View::e($from) : '' ?>. Hepsi online randevuya açık.</p>
    </div>
<?php if ($sector['services'] === 'menu'): ?>
    <ul class="menu">
<?php foreach ($services as $s): ?>
      <li>
        <a class="menu-link" href="#randevu" aria-label="<?= View::e($s['name']) ?>: <?= View::e($cta) ?>">
          <span class="menu-line">
            <span class="menu-name"><?= View::e($s['name']) ?></span>
            <span class="menu-dots" aria-hidden="true"></span>
            <span class="menu-price"><?= View::e($priceOf($s) ?? 'Bilgi alın') ?></span>
          </span>
          <span class="menu-meta"><?= View::e(View::duration((int) $s['durationMinutes'])) ?><?= !empty($s['description']) ? ' · ' . View::e($s['description']) : '' ?></span>
        </a>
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
        <a class="card-go" href="#randevu" aria-label="<?= View::e($s['name']) ?>: <?= View::e($cta) ?>"><?= View::e($cta) ?> <?= Icons::svg('arrow', 'icon icon-arrow') ?></a>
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
      <dl class="stats">
<?php if ($rating !== null): ?>
        <div><dt>Müşteri puanı</dt><dd><?= View::e($num((float) $rating['average'])) ?><small>/5</small></dd></div>
<?php endif ?>
<?php if ($services !== []): ?>
        <div><dt>Hizmet</dt><dd><?= count($services) ?></dd></div>
<?php endif ?>
<?php if ($members !== []): ?>
        <div><dt><?= View::e($sector['places'] ? $sector['nav'] : ($typeName !== '' ? $typeName : 'Ekip')) ?></dt><dd><?= count($members) ?></dd></div>
<?php endif ?>
        <div><dt>Online randevu</dt><dd>7/24</dd></div>
      </dl>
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
<?php if ($portraits): ?>
    <ul class="team team-portraits">
<?php foreach ($members as $m): ?>
      <li class="member">
        <img class="member-photo" src="<?= View::e((string) View::imageUrl($m['photoUrl'] ?? null)) ?>" alt="<?= View::e($m['name']) ?>" loading="lazy" width="320" height="400">
        <h3><?= View::e($m['name']) ?></h3>
<?php if (!empty($m['description'])): ?>
        <p><?= View::e($m['description']) ?></p>
<?php endif ?>
      </li>
<?php endforeach ?>
    </ul>
<?php else: ?>
    <ul class="team team-cards<?= $sector['places'] ? ' team-places' : '' ?>">
<?php foreach ($members as $m): $photo = View::imageUrl($m['photoUrl'] ?? null); ?>
      <li class="member-card">
<?php if ($photo !== null): ?>
        <img class="member-thumb" src="<?= View::e($photo) ?>" alt="" loading="lazy" width="64" height="64">
<?php elseif ($sector['places']): ?>
        <span class="member-thumb member-place" aria-hidden="true"><?= Icons::svg($icon) ?></span>
<?php else: ?>
        <span class="member-thumb member-mono" aria-hidden="true"><?= View::e(View::initials($m['name'])) ?></span>
<?php endif ?>
        <div class="member-text">
          <h3><?= View::e($m['name']) ?></h3>
          <p><?= View::e(!empty($m['description']) ? $m['description'] : ($sector['places'] ? 'Online rezervasyona açık' : $typeName)) ?></p>
        </div>
        <a class="member-go" href="#randevu" aria-label="<?= View::e($m['name']) ?>: <?= View::e($cta) ?>"><?= Icons::svg('arrow') ?></a>
      </li>
<?php endforeach ?>
    </ul>
<?php endif ?>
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
      <p><?= View::e($typeName !== '' && !$sector['places'] ? 'Hizmeti, ' . mb_strtolower($typeName) . ' seçimini ve saati belirleyin.' : 'Hizmeti ve saati seçin.') ?> Takvim canlıdır: yalnızca gerçekten boş olan saatler görünür.</p>
      <ol class="steps">
        <li><span>1</span><?= $sector['places'] ? 'Hizmeti ve yeri seçin' : 'Hizmeti seçin' ?></li>
        <li><span>2</span>Gün ve saati belirleyin</li>
        <li><span>3</span>Bilgilerinizi yazın, onayı alın</li>
      </ol>
      <ul class="assure">
        <li><?= Icons::svg('check') ?>Üyelik gerekmez</li>
<?php if ($reminders): ?>
        <li><?= Icons::svg('check') ?>Randevudan önce hatırlatma mesajı</li>
<?php endif ?>
        <li><?= Icons::svg('check') ?>Saatinizi kodunuzla kendiniz değiştirin</li>
        <li><?= Icons::svg('shield') ?><span>Verileriniz <a href="/kvkk">aydınlatma metnine</a> göre işlenir</span></li>
      </ul>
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

<section class="section" id="sss">
  <div class="wrap faq-grid">
    <div class="section-head">
      <p class="eyebrow">Sık sorulanlar</p>
      <h2>Merak edilenler</h2>
      <p class="muted">Aradığınızı bulamadıysanız bize yazın ya da arayın.</p>
    </div>
    <div class="faq">
<?php foreach ($faq as $i => [$q, $a]): ?>
      <details<?= $i === 0 ? ' open' : '' ?>>
        <summary><?= View::e($q) ?></summary>
        <p><?= View::e($a) ?></p>
      </details>
<?php endforeach ?>
    </div>
  </div>
</section>

<section class="section section-alt" id="iletisim">
  <div class="wrap contact-grid">
    <div class="contact-card">
      <p class="eyebrow">Çalışma saatleri</p>
      <h2>Ne zaman açığız?</h2>
<?php if ($status !== null): ?>
      <p class="status <?= $status['open'] ? 'is-open' : 'is-closed' ?>"><span class="status-dot" aria-hidden="true"></span><span><strong><?= View::e($status['text']) ?></strong> · <?= View::e($status['detail']) ?></span></p>
<?php endif ?>
      <table class="hours">
<?php foreach ($week as $d => $w): ?>
        <tr class="<?= $w['open'] === null ? 'closed' : '' ?><?= $d === $today['day'] ? ' today' : '' ?>">
          <th scope="row"><?= View::e($w['name']) ?><?= $d === $today['day'] ? ' <span class="tag">Bugün</span>' : '' ?></th>
          <td><?= $w['open'] === null ? 'Kapalı' : View::e($w['open'] . ' – ' . $w['close']) ?></td>
        </tr>
<?php endforeach ?>
      </table>
    </div>
    <div class="contact-card">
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
      <a class="btn contact-cta" href="#randevu"><?= Icons::svg('calendar') ?><?= View::e($cta) ?></a>
    </div>
  </div>
</section>
</main>

<footer class="site-footer">
  <div class="wrap footer-grid">
    <div class="footer-about">
      <span class="footer-brand"><?= View::e($b['name']) ?></span>
      <p><?= View::e($tagline) ?></p>
    </div>
    <nav class="footer-links" aria-label="Alt bağlantılar">
<?php if ($services !== []): ?>      <a href="#hizmetler">Hizmetler</a>
<?php endif ?>
<?php if ($members !== []): ?>      <a href="#ekip"><?= View::e($sector['nav']) ?></a>
<?php endif ?>
      <a href="#randevu"><?= View::e($cta) ?></a>
      <a href="#iletisim">İletişim</a>
    </nav>
  </div>
  <div class="wrap footer-row">
    <span>© <?= date('Y') ?> <?= View::e($b['name']) ?></span>
    <a href="/kvkk">Kişisel verilerin korunması</a>
    <span class="footer-note">Randevu altyapısı: OpenSlot</span>
  </div>
</footer>
<a class="mobile-cta btn" href="#randevu"><?= Icons::svg('calendar') ?><?= View::e($cta) ?></a>
