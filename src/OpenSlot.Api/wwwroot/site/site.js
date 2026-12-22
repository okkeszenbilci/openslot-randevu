// OpenSlot tanıtım sayfası: ikonlar, mobil menü, sektöre bürünen ürün sahnesi ve kaydırınca beliren bölümler.
// İkonlar panelle aynı modülden gelir; satır içi stil yok (CSP), renk ve konumlar CSSOM ile verilir.
import { icon } from '/panel/js/icons.js';

document.documentElement.classList.add('js');
for (const el of document.querySelectorAll('[data-icon]')) el.replaceChildren(icon(el.dataset.icon));

// ── Üst menü: kaydırınca koyulaşır, mobilde aç/kapa.
const top = document.querySelector('.top');
const onScroll = () => top.classList.toggle('is-scrolled', scrollY > 8);
addEventListener('scroll', onScroll, { passive: true });
onScroll();

const menuBtn = document.querySelector('.menu-btn');
const nav = document.getElementById('top-nav');
const setMenu = open => {
  nav.classList.toggle('is-open', open);
  menuBtn.setAttribute('aria-expanded', String(open));
  menuBtn.setAttribute('aria-label', open ? 'Menüyü kapat' : 'Menüyü aç');
  menuBtn.replaceChildren(icon(open ? 'close' : 'menu'));
};
menuBtn.addEventListener('click', () => setMenu(!nav.classList.contains('is-open')));
nav.addEventListener('click', e => { if (e.target.closest('a')) setMenu(false); });
addEventListener('keydown', e => { if (e.key === 'Escape') setMenu(false); });

// ── Sektörler: hizmet adları (svc) ve müşteriler (who). Takvim yerleşimi hepsinde aynıdır.
const SECTORS = [
  { theme: 'berber', label: 'Berber', color: '#b45309', name: 'Usta Berber', svc: ['Saç kesimi', 'Sakal tıraşı', 'Saç + sakal', 'Çocuk tıraşı', 'Cilt bakımı'] },
  { theme: 'kuafor', label: 'Kadın kuaförü', color: '#9a4a34', name: 'Bukle Kuaför', svc: ['Kesim ve fön', 'Dip boya', 'Ombre / röfle', 'Fön', 'Gelin saçı'] },
  { theme: 'klinik', label: 'Klinik', color: '#0f766e', name: 'Şehir Polikliniği', svc: ['Dahiliye', 'Kontrol', 'Kardiyoloji', 'Göz muayenesi', 'Tahlil'] },
  { theme: 'dis', label: 'Diş kliniği', color: '#0369a1', name: 'Dentiva Diş Kliniği', svc: ['Diş taşı temizliği', 'Dolgu', 'Kanal tedavisi', 'Muayene', 'Beyazlatma'] },
  { theme: 'halisaha', label: 'Halı saha', color: '#15803d', name: 'Yıldız Halı Saha', svc: ['Saha 1 · 60 dk', 'Saha 2 · 60 dk', 'Saha 1 · 90 dk', 'Turnuva', 'Okul maçı'] },
  { theme: 'spor', label: 'Spor salonu', color: '#4d7c0f', name: 'FitLife Spor Salonu', svc: ['Pilates', 'PT seansı', 'Spinning', 'Kickboks', 'Yoga'] },
  { theme: 'veteriner', label: 'Veteriner', color: '#c2410c', name: 'Pati Veteriner', svc: ['Aşı', 'Genel muayene', 'Kısırlaştırma', 'Tırnak bakımı', 'Ultrason'] },
  { theme: 'diyetisyen', label: 'Diyetisyen', color: '#4d7c0f', name: 'Yeşil Tabak Beslenme', svc: ['İlk görüşme', 'Kontrol', 'Vücut analizi', 'Online görüşme', 'Sporcu beslenmesi'] },
  { theme: 'fizyoterapi', label: 'Fizyoterapi', color: '#0369a1', name: 'Hareket Fizyoterapi', svc: ['Fizik tedavi', 'Değerlendirme', 'Manuel terapi', 'Online egzersiz', 'Kinesio bant'] },
  { theme: 'danisman', label: 'Psikolog', color: '#4338ca', name: 'Denge Danışmanlık', svc: ['Bireysel terapi', 'Çift terapisi', 'Online görüşme', 'İlk görüşme', 'Aile terapisi'] },
  { theme: 'guzellik', label: 'Güzellik', color: '#be185d', name: 'Lâl Güzellik', svc: ['Cilt bakımı', 'Manikür', 'Lazer epilasyon', 'Kaş tasarımı', 'Kalıcı oje'] },
  { theme: 'spa', label: 'Spa & masaj', color: '#0e7490', name: 'Ada Spa & Masaj', svc: ['Klasik masaj', 'Hamam + kese', 'Çift masajı', 'Aromaterapi', 'Refleksoloji'] },
  { theme: 'kort', label: 'Tenis & padel', color: '#65a30d', name: 'Set Tenis Kulübü', svc: ['Kort 1 · Tekler', 'Padel · Çiftler', 'Özel ders', 'Kort 3 · Çiftler', 'Grup dersi'] },
  { theme: 'dovme', label: 'Dövme', color: '#b91c1c', name: 'Mürekkep Dövme', svc: ['Ön görüşme', 'Dövme · 3 saat', 'Piercing', 'Rötuş', 'Tasarım'] },
  { theme: 'foto', label: 'Fotoğraf', color: '#7c3aed', name: 'Kare Fotoğraf Stüdyosu', svc: ['Vesikalık', 'Ürün çekimi', 'Aile çekimi', 'Portre', 'Mezuniyet'] },
  { theme: 'oto', label: 'Oto servis', color: '#c2410c', name: 'Hızlı Oto Servis', svc: ['Periyodik bakım', 'İç-dış yıkama', 'Lastik değişimi', 'Fren kontrolü', 'Ekspertiz'] },
  { theme: 'egitim', label: 'Eğitim', color: '#1d4ed8', name: 'Bilgi Etüt Merkezi', svc: ['Matematik', 'İngilizce', 'Fizik', 'Piyano dersi', 'Deneme sınavı'] },
  { theme: 'hukuk', label: 'Avukat', color: '#1e3a5f', name: 'Meridyen Hukuk Bürosu', svc: ['Ön görüşme', 'Hukuki danışma', 'Dosya görüşmesi', 'Online görüşme', 'Belge teslimi'] },
  { theme: 'musavir', label: 'Mali müşavir', color: '#1f6650', name: 'Denk Mali Müşavirlik', svc: ['Tanışma görüşmesi', 'Şirket kuruluşu', 'Vergi görüşmesi', 'Online görüşme', 'Belge teslimi'] },
  { theme: 'ofis', label: 'Toplantı odası', color: '#334155', name: 'Merkez Ortak Ofis', svc: ['Toplantı odası A', 'Sabit masa', 'Etkinlik salonu', 'Toplantı odası B', 'Podcast odası'] }
];
const WHO = ['Emre T.', 'Selin B.', 'Can Y.', 'Zeynep A.', 'Murat Ö.', 'Elif S.', 'Burak K.', 'Deniz A.', 'Hakan D.', 'İrem S.', 'Okan Ç.', 'Ece D.', 'Kerem İ.', 'Nil A.'];

// [gün 0–4, başlangıç (09:00'dan itibaren yarım saat), uzunluk (yarım saat), hizmet, tür]
const EVENTS = [
  [0, 0, 2, 0], [0, 3, 3, 2, 'alt'], [0, 8, 2, 1], [0, 13, 2, 3],
  [1, 1, 2, 1], [1, 5, 2, 0], [1, 9, 3, 4, 'wait'], [1, 14, 2, 0, 'alt'],
  [2, 0, 3, 2], [2, 4, 2, 0, 'alt'], [2, 11, 2, 0, 'new'], [2, 15, 2, 1],
  [3, 2, 2, 3], [3, 6, 4, 2, 'alt'], [3, 12, 2, 1],
  [4, 0, 2, 0], [4, 3, 2, 1, 'wait'], [4, 7, 3, 4], [4, 13, 3, 2, 'alt']
];
const DAYS = [['Pzt', 14], ['Sal', 15], ['Çar', 16], ['Per', 17], ['Cum', 18]];
const time = half => `${String(9 + Math.floor(half / 2)).padStart(2, '0')}:${half % 2 ? '30' : '00'}`;

function el(tag, cls, ...children) {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  e.append(...children);
  return e;
}
const place = (e, col, row, span = 1) => { e.style.gridColumn = String(col); e.style.gridRow = `${row} / span ${span}`; return e; };

const cal = document.querySelector('[data-cal]');
function drawCalendar(s) {
  const nodes = [];
  DAYS.forEach(([d, n], i) => {
    nodes.push(place(el('div', `cal-day${i === 2 ? ' today' : ''}`, d, el('b', '', String(n))), i + 2, 1));
    nodes.push(place(el('div', 'cal-col'), i + 2, 2, 18));
  });
  for (let h = 0; h < 18; h += 2) nodes.push(place(el('div', 'cal-hour', time(h)), 1, h + 2));
  EVENTS.forEach(([day, start, len, svc, kind], i) => {
    const ev = el('div', `ev${kind ? ' ' + kind : ''}`, el('b', '', s.svc[svc]), el('span', '', `${time(start)} · ${WHO[(i + s.svc[0].length) % WHO.length]}`));
    ev.style.animationDelay = kind === 'new' ? '' : `${(i % 8) * 40}ms`;
    nodes.push(place(ev, day + 2, start + 2, len));
  });
  const now = place(el('div', 'now'), 2, 9);
  now.style.gridColumn = '2 / -1';
  now.style.marginTop = 'calc(var(--row) * .6)';
  nodes.push(now);
  cal.replaceChildren(...nodes);
}

const root = document.documentElement;
const row = document.querySelector('[data-sectors]');
const q = s => document.querySelector(s);

function show(s, focus = false) {
  root.style.setProperty('--s', s.color);
  drawCalendar(s);
  q('[data-mock-icon]').replaceChildren(icon(s.theme));
  q('[data-phone-icon]').replaceChildren(icon(s.theme));
  q('[data-mock-name]').textContent = s.name;
  q('[data-phone-biz]').textContent = s.name;
  q('[data-phone-title]').textContent = s.svc[0];
  q('[data-toast-text]').textContent = `${WHO[(10 + s.svc[0].length) % WHO.length]} · Çar 14:30 · ${s.svc[0]}`;
  for (const b of row.children) {
    const on = b.dataset.theme === s.theme;
    b.setAttribute('aria-selected', String(on));
    b.tabIndex = on ? 0 : -1;
    if (on && focus) b.focus();
  }
}

// Açılış sahnesi yalnızca tanıtım sayfasında var (geliştirici sayfası aynı betiği kullanır).
if (row && cal) {
  row.append(...SECTORS.map(s => {
    const b = el('button', 'sector-chip', el('span', 'ic', icon(s.theme)), s.label);
    b.type = 'button';
    b.setAttribute('role', 'tab');
    b.dataset.theme = s.theme;
    b.style.setProperty('--c', s.color);
    b.addEventListener('click', () => { stopAuto(); show(s); });
    return b;
  }));
  row.addEventListener('keydown', e => {
    const i = SECTORS.findIndex(s => s.theme === document.activeElement?.dataset.theme);
    if (i < 0 || !['ArrowRight', 'ArrowLeft'].includes(e.key)) return;
    e.preventDefault();
    stopAuto();
    show(SECTORS[(i + (e.key === 'ArrowRight' ? 1 : SECTORS.length - 1)) % SECTORS.length], true);
  });
  show(SECTORS[0]);

  // Kullanıcı dokunana kadar ilk birkaç sektör kendiliğinden döner (hareket azaltma tercihine saygı).
  let timer = null, idx = 0;
  var stopAuto = () => { clearInterval(timer); timer = null; };
  if (!matchMedia('(prefers-reduced-motion: reduce)').matches) {
    timer = setInterval(() => {
      if (document.hidden) return;
      idx = (idx + 1) % 6;
      show(SECTORS[idx]);
    }, 4200);
  }
  q('.stage').addEventListener('pointerenter', stopAuto);
}

// ── Rapor kartındaki yoğunluk haritası (7 gün × 12 saat, öğle ve akşam yoğun).
const heat = q('[data-heat]');
if (heat) {
  const cells = [];
  for (let d = 0; d < 7; d++) for (let h = 0; h < 12; h++) {
    const peak = Math.exp(-((h - 3) ** 2) / 4) * .8 + Math.exp(-((h - 9) ** 2) / 3) + (d >= 5 ? .35 : 0) - (d === 6 && h < 3 ? .6 : 0);
    const level = Math.max(0, Math.min(4, Math.round(peak * 3 + ((d * 7 + h * 3) % 5) / 6)));
    cells.push(el('i', `l${level}`));
  }
  heat.replaceChildren(...cells);
}

// ── Kullanım videosu: kapakta oynat düğmesi; kontroller video başlayınca gelir (JS yoksa HTML'deki controls kalır).
const video = document.getElementById('tutorial-video');
if (video) {
  const player = video.closest('.player');
  video.controls = false;
  player.querySelector('.player-start').addEventListener('click', () => { video.play().catch(() => {}); video.focus({ preventScroll: true }); });
  video.addEventListener('play', () => { player.classList.add('is-playing'); video.controls = true; });
  const showDuration = () => {
    if (!Number.isFinite(video.duration)) return;
    const n = Math.round(video.duration), m = Math.floor(n / 60), r = n % 60;
    for (const e of document.querySelectorAll('[data-duration]')) e.textContent = r ? `${m} dk ${r} sn` : `${m} dakika`;
  };
  video.addEventListener('loadedmetadata', showDuration);
  if (video.readyState >= 1) showDuration(); // bilgi betikten önce yüklenmiş olabilir
  // Kapak (138 KB) ve video bilgisi sayfanın aşağısındadır: ilk açılışta stil dosyasıyla aynı anda inip sayfanın
  // görünmesini geciktirmesin diye video bölümüne yaklaşınca yüklenir.
  const loadPoster = () => {
    if (video.poster) return;
    video.poster = video.dataset.poster;
    video.preload = 'metadata';
  };
  if ('IntersectionObserver' in window) {
    const near = new IntersectionObserver(entries => {
      if (entries.some(e => e.isIntersecting)) { loadPoster(); near.disconnect(); }
    }, { rootMargin: '800px 0px' });
    near.observe(video);
  } else loadPoster();
  video.addEventListener('play', loadPoster);
}

// ── Web sitesi paketleri: fiyat ayardan (/api/pricing); girilmemişse "Bilgi alın" kalır. Paket düğmeleri kayıt formunu
// o paket seçili açar (paket kayıt sırasında seçilir, talep platform yöneticisine düşer).
// Aynı cevapta canlı önizlemenin adresi gelir; yoksa (site alan adı ayarlanmamış) sabit görseller kalır.
const plans = document.querySelector('[data-plans]');
if (plans) {
  fetch('/api/pricing').then(r => r.ok ? r.json() : null).then(p => {
    if (!p) return;
    if (p.previewUrl) livePreview(p.previewUrl);
    const money = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: p.currency, maximumFractionDigits: 0 });
    for (const [key, value] of [['basic', p.basicMonthly], ['professional', p.professionalMonthly]]) {
      const el = plans.querySelector(`[data-price="${key}"]`);
      if (el && value != null) el.replaceChildren(money.format(value), ' ', Object.assign(document.createElement('small'), { textContent: '/ ay' }));
    }
  }).catch(() => {});
}

// ── Site tasarımlarının canlı önizlemesi: sektör seçilir, örnek işletmenin sitesi çerçevede açılır.
// Bilgisayar görünümünde 1280 piksellik sayfa kutuya sığacak kadar küçültülür; telefon görünümü 390 piksel genişliktedir.
function livePreview(origin) {
  const root = document.querySelector('[data-live]');
  if (!root) return;
  const frame = root.querySelector('[data-live-frame]');
  const stage = root.querySelector('[data-live-stage]');
  const address = root.querySelector('[data-live-address]');
  const open = root.querySelector('[data-live-open]');
  let device = 'desktop';
  const fit = () => {
    const w = stage.clientWidth;
    const [fw, fh] = device === 'desktop' ? [1280, 800] : [390, 760];
    const scale = Math.min(1, w / fw);
    frame.style.width = fw + 'px';
    frame.style.height = fh + 'px';
    frame.style.transform = `scale(${scale})`;
    frame.style.left = device === 'desktop' ? '0' : Math.max(0, (w - fw * scale) / 2) + 'px';
    stage.style.height = fh * scale + 'px';
    stage.dataset.device = device;
  };
  const show = key => {
    const url = `${origin}/${key}`;
    frame.src = url;
    open.href = url;
    address.textContent = url.replace(/^https?:\/\//, '');
    for (const b of root.querySelectorAll('[data-sector]')) b.setAttribute('aria-pressed', String(b.dataset.sector === key));
  };
  root.addEventListener('click', e => {
    const chip = e.target.closest('[data-sector]');
    if (chip) show(chip.dataset.sector);
    const dev = e.target.closest('[data-device]');
    if (dev) {
      device = dev.dataset.device;
      for (const b of root.querySelectorAll('[data-device]')) b.setAttribute('aria-pressed', String(b === dev));
      fit();
    }
  });
  new ResizeObserver(fit).observe(stage);
  root.hidden = false;
  document.querySelector('[data-live-fallback]')?.remove();
  if (window.innerWidth < 720) device = 'phone', root.querySelector('[data-device="phone"]').click();
  show('berber');
  fit();
}

// ── Bölümler kaydırınca belirir.
const io = new IntersectionObserver(entries => {
  for (const e of entries) if (e.isIntersecting) { e.target.classList.add('is-in'); io.unobserve(e.target); }
}, { rootMargin: '0px 0px -8% 0px' });
for (const e of document.querySelectorAll('.section-head, .tile, .split-card, .step, .site-preview, .plan, .player, .code-card, .faq details, .cta-inner')) {
  e.classList.add('reveal');
  io.observe(e);
}
