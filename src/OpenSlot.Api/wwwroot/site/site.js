// OpenSlot tanıtım sayfası: ikonlar, mobil menü, sektör seçici ve kaydırınca beliren bölümler.
// İkonlar panelle aynı modülden gelir; satır içi stil yok (CSP), renkler CSS değişkeniyle verilir.
import { icon } from '/panel/js/icons.js';

document.documentElement.classList.add('js');

for (const el of document.querySelectorAll('[data-icon]')) el.replaceChildren(icon(el.dataset.icon));

// Üst menü: kaydırınca alt çizgi, mobilde aç/kapa.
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

// Sektörler: tıklanınca panel maketi o sektörün rengine, adına ve hizmetlerine bürünür.
const SECTORS = [
  { theme: 'berber', label: 'Berber', color: '#b45309', name: 'Usta Berber', items: [['10:00', 'Saç kesimi', 'Emre T.'], ['11:00', 'Sakal tıraşı', 'Can Y.'], ['14:30', 'Saç + sakal', 'Ayşe K.'], ['16:00', 'Çocuk tıraşı', 'Deniz A.']] },
  { theme: 'klinik', label: 'Klinik', color: '#0f766e', name: 'Şehir Polikliniği', items: [['09:00', 'Dahiliye muayenesi', 'Murat Ö.'], ['09:30', 'Kontrol', 'Selin B.'], ['10:15', 'Kardiyoloji', 'Hakan D.', true], ['11:00', 'Göz muayenesi', 'Elif S.']] },
  { theme: 'dis', label: 'Diş kliniği', color: '#0369a1', name: 'Dentiva Diş Kliniği', items: [['09:30', 'Diş taşı temizliği', 'Zeynep A.'], ['10:30', 'Dolgu', 'Burak K.'], ['13:00', 'Kanal tedavisi', 'Nihan E.', true], ['15:00', 'Muayene', 'Okan Ç.']] },
  { theme: 'halisaha', label: 'Halı saha', color: '#15803d', name: 'Yıldız Halı Saha', items: [['19:00', 'Saha 1 · 60 dk', 'Kartallar FK'], ['20:00', 'Saha 2 · 60 dk', 'Ofis Ligi'], ['21:00', 'Saha 1 · 90 dk', 'Mahalle Spor'], ['22:30', 'Saha 2 · 60 dk', 'Gece Takımı']] },
  { theme: 'spor', label: 'Spor salonu', color: '#4d7c0f', name: 'FitLife Spor Salonu', items: [['07:00', 'Pilates · 8/12', 'Grup dersi'], ['09:00', 'PT seansı', 'Gökhan Y.'], ['18:30', 'Spinning · 14/16', 'Grup dersi'], ['20:00', 'Kickboks', 'Melis T.']] },
  { theme: 'veteriner', label: 'Veteriner', color: '#c2410c', name: 'Pati Veteriner', items: [['10:00', 'Aşı · Boncuk', 'Seda Ç.'], ['11:30', 'Genel muayene · Max', 'Ali R.'], ['14:00', 'Kısırlaştırma', 'Duygu P.', true], ['16:30', 'Tırnak bakımı', 'Kerem İ.']] },
  { theme: 'danisman', label: 'Psikolog', color: '#4338ca', name: 'Denge Danışmanlık', items: [['10:00', 'Bireysel terapi', 'M. A.'], ['12:00', 'Çift terapisi', 'S. & K.'], ['15:00', 'Online görüşme', 'B. T.'], ['17:00', 'İlk görüşme', 'E. Y.', true]] },
  { theme: 'guzellik', label: 'Güzellik', color: '#be185d', name: 'Lâl Güzellik', items: [['10:00', 'Cilt bakımı', 'Pınar G.'], ['11:30', 'Manikür', 'Ece D.'], ['13:00', 'Lazer epilasyon', 'İrem S.'], ['15:30', 'Kaş tasarımı', 'Buse N.']] },
  { theme: 'spa', label: 'Spa & masaj', color: '#0e7490', name: 'Ada Spa & Masaj', items: [['11:00', 'Klasik masaj · 60 dk', 'Gizem K.'], ['13:00', 'Hamam + kese', 'Tolga B.'], ['15:00', 'Çift masajı', 'Arda & Ece'], ['18:00', 'Aromaterapi', 'Nazlı V.']] },
  { theme: 'kort', label: 'Tenis & padel', color: '#65a30d', name: 'Set Tenis Kulübü', items: [['08:00', 'Kort 1 · Tekler', 'Kaan Ö.'], ['10:00', 'Padel 2 · Çiftler', 'Ece & Mert'], ['18:00', 'Özel ders', 'Yağmur L.'], ['20:00', 'Kort 3 · Çiftler', 'Ofis maçı']] },
  { theme: 'dovme', label: 'Dövme', color: '#b91c1c', name: 'Mürekkep Dövme Stüdyosu', items: [['12:00', 'Ön görüşme', 'Deniz K.'], ['14:00', 'Dövme · 3 saat', 'Barış E.', true], ['17:30', 'Piercing', 'Nil A.'], ['19:00', 'Rötuş', 'Umut S.']] },
  { theme: 'foto', label: 'Fotoğraf', color: '#7c3aed', name: 'Kare Fotoğraf Stüdyosu', items: [['10:00', 'Vesikalık', 'Hande Y.'], ['11:00', 'Ürün çekimi', 'Moda Butik'], ['14:00', 'Aile çekimi', 'Kaya ailesi'], ['17:00', 'Portre', 'Efe M.']] },
  { theme: 'oto', label: 'Oto servis', color: '#c2410c', name: 'Hızlı Oto Servis', items: [['08:30', 'Periyodik bakım', '34 ABC 123'], ['10:00', 'İç-dış yıkama', '06 KL 456'], ['13:00', 'Lastik değişimi', '35 MN 789'], ['15:30', 'Fren kontrolü', '16 PR 321']] },
  { theme: 'egitim', label: 'Eğitim', color: '#1d4ed8', name: 'Bilgi Etüt Merkezi', items: [['15:00', 'Matematik · LGS', 'Ahmet B.'], ['16:00', 'İngilizce konuşma', 'Grup · 4/6'], ['17:00', 'Fizik · YKS', 'Sena O.'], ['19:00', 'Piyano dersi', 'Ada T.']] },
  { theme: 'ofis', label: 'Toplantı odası', color: '#334155', name: 'Merkez Ortak Ofis', items: [['09:00', 'Toplantı odası A', 'Nova Yazılım'], ['11:00', 'Sabit masa · gün', 'Cem F.'], ['14:00', 'Etkinlik salonu', 'Girişim Buluşması', true], ['16:00', 'Toplantı odası B', 'Ada Hukuk']] }
];

const root = document.documentElement;
const row = document.querySelector('[data-sectors]');
const list = document.querySelector('[data-mock-list]');
const mockIcon = document.querySelector('[data-mock-icon]');
const mockName = document.querySelector('[data-mock-name]');
const mockCount = document.querySelector('[data-mock-count]');
const phoneTitle = document.querySelector('[data-phone-title]');
const toastText = document.querySelector('[data-toast-text]');

function el(tag, cls, ...children) {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  e.append(...children);
  return e;
}

function show(s, focus = false) {
  root.style.setProperty('--s', s.color);
  mockIcon.replaceChildren(icon(s.theme));
  mockName.textContent = s.name;
  mockCount.textContent = `${s.items.length + 3} randevu`;
  list.replaceChildren(...s.items.map(([time, what, who, waiting]) =>
    el('li', '', el('time', '', time), el('span', '', el('b', '', what), el('small', '', who)),
      el('em', waiting ? 'is-wait' : '', waiting ? 'Onay bekliyor' : 'Onaylı'))));
  const picked = s.items.find(i => i[0] === '14:30') ?? s.items[2];
  phoneTitle.textContent = picked[1];
  toastText.textContent = `${picked[2]} · ${picked[0]} · ${picked[1]}`;
  for (const b of row.children) {
    const on = b.dataset.theme === s.theme;
    b.setAttribute('aria-selected', String(on));
    b.tabIndex = on ? 0 : -1;
    if (on && focus) b.focus();
  }
}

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

// Kullanıcı dokunana kadar sektörler kendiliğinden döner (hareket azaltma tercihine saygı).
let timer = null, idx = 0;
const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;
function stopAuto() { clearInterval(timer); timer = null; }
if (!reduce) {
  timer = setInterval(() => {
    if (document.hidden) return;
    idx = (idx + 1) % 5; // ilk beş örnek arasında döner
    show(SECTORS[idx]);
  }, 3800);
}
document.querySelector('.hero-visual').addEventListener('pointerenter', stopAuto);

// Bölümler kaydırınca belirir.
const io = new IntersectionObserver(entries => {
  for (const e of entries) if (e.isIntersecting) { e.target.classList.add('is-in'); io.unobserve(e.target); }
}, { rootMargin: '0px 0px -8% 0px' });
for (const e of document.querySelectorAll('.section-head, .feature, .split-card, .step, .code-card, .faq details, .cta-inner, .facts-grid > div')) {
  e.classList.add('reveal');
  io.observe(e);
}
