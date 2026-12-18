// Masaüstü bildirimleri: panel açıkken (küçültülmüş ya da arka planda olabilir) müşterinin kendi işlemlerini
// (yeni randevu, onay talebi, iptal, saat değişikliği) 30 saniyede bir sunucudan yoklar ve bilgisayarın bildirimi
// olarak gösterir. Pencere öndeyse bildirim yerine panelin köşe mesajı çıkar. Ayar bilgisayar başınadır.
// Pencere kapalıyken bildirim GELMEZ (Web Push yok); açılışta kaçırılanlar için tek özet gösterilir.
import { api, tenantPath } from './api.js';
import { h, toast } from './dom.js';
import { parseLocal, fmtDate, fmtTime } from './time.js';

const PREF = 'openslot.notify'; // 'on' | 'off' (yoksa henüz sorulmadı)
const INTERVAL_MS = 30_000;
const ICON = '/panel/icons/icon-192.png';

const TITLES = {
  BookingCreated: 'Yeni randevu',
  BookingPending: 'Onay bekleyen talep',
  BookingCancelled: 'Randevu iptal edildi',
  BookingRescheduled: 'Randevu saati değişti'
};

export const isNotifySupported = () => 'Notification' in window;
const pref = () => localStorage.getItem(PREF);
const setPref = v => localStorage.setItem(PREF, v);

/** Bu bilgisayarda işletim sistemi bildirimi gösterilecek mi? */
export const notifyEnabled = () => isNotifySupported() && pref() !== 'off' && Notification.permission === 'granted';

// Son görülen olay, işletme başına ve bu bilgisayardaki tüm pencerelerde ortak: aynı olay iki pencerede gösterilmez.
const lastKey = slug => `openslot.notify.last.${slug}`;
const hasLast = slug => localStorage.getItem(lastKey(slug)) !== null;
const getLast = slug => Number(localStorage.getItem(lastKey(slug))) || 0;
const setLast = (slug, id) => { if (!hasLast(slug) || id > getLast(slug)) localStorage.setItem(lastKey(slug), String(id)); };

let state = null;

/** İşletmeye girildiğinde başlar (işletme sahibi ve personel). Önceki yoklama varsa durdurulur. */
export async function startEventPolling(ctx, { onEvents } = {}) {
  stopEventPolling();
  const slug = ctx.session?.tenant?.slug;
  if (!slug || ctx.session.user?.role === 'PlatformAdmin') return;
  const mine = state = { slug, onEvents, timer: null, ready: null };
  mine.ready = (async () => {
    // İlk kez bu bilgisayarda: başlangıç noktası alınır, geçmiş bildirilmez. Daha önce açıldıysa kaçırılanlar özetlenir.
    if (!hasLast(slug)) setLast(slug, (await api(tenantPath('/events'))).lastId);
    else await poll({ summary: true, initial: true });
  })().catch(() => {});
  await mine.ready;
  if (state === mine) mine.timer = setInterval(() => poll().catch(() => {}), INTERVAL_MS);
}

export function stopEventPolling() {
  if (state?.timer) clearInterval(state.timer);
  state = null;
}

/** Hemen yokla (ör. pencere yeniden öne gelince). Testler de bunu kullanır. */
export const pollNow = () => poll().catch(() => {});

// Pencere yeniden öne gelince beklemeden yokla.
addEventListener('focus', () => { if (state) pollNow(); });

async function poll({ summary = false, initial = false } = {}) {
  const s = state;
  if (!s) return;
  if (!initial) await s.ready;
  if (!hasLast(s.slug)) return; // başlangıç noktası alınamadı (bağlantı yok): geçmişi bildirmemek için bekle
  const res = await api(tenantPath(`/events?after=${getLast(s.slug)}`));
  if (state !== s) return; // bu arada işletmeden çıkıldı
  // Başka bir pencere aynı olayları bu arada göstermiş olabilir: yalnızca hâlâ yeni olanlar.
  const fresh = res.items.filter(e => e.id > getLast(s.slug));
  setLast(s.slug, res.lastId);
  if (!fresh.length) return;
  if (summary && fresh.length > 1)
    show(`Siz yokken ${fresh.length} yeni işlem`, 'Rezervasyonlar ekranından bakabilirsiniz.', `openslot-ozet-${res.lastId}`);
  else
    for (const e of fresh) show(TITLES[e.kind] ?? 'Rezervasyon', describe(e), `openslot-${e.id}`);
  s.onEvents?.(fresh);
}

function describe(e) {
  const p = parseLocal(e.start);
  return `${e.customerName} · ${e.serviceName} · ${fmtDate(p.date, { year: false })} ${fmtTime(p.min)}`;
}

function show(title, body, tag) {
  // Panel öndeyse kendi köşe mesajı yeter; değilse (ve izin varsa) bilgisayarın bildirimi.
  if (document.visibilityState === 'visible' && document.hasFocus()) return void toast(`${title}: ${body}`, 'info');
  if (!notifyEnabled()) return void toast(`${title}: ${body}`, 'info');
  const n = new Notification(title, { body, tag, icon: ICON });
  n.onclick = () => {
    window.focus();
    location.hash = '#/rezervasyonlar';
    n.close();
  };
}

async function askPermission() {
  const result = await Notification.requestPermission();
  if (result === 'granted') setPref('on');
  return result;
}

/** İçerik üstündeki çağrı: izin henüz sorulmadıysa ve "Şimdi değil" denmediyse görünür. */
export function notifyBanner() {
  if (!isNotifySupported() || Notification.permission !== 'default' || pref() === 'off') return null;
  const el = h('div', { class: 'notify-banner', role: 'region', 'aria-label': 'Masaüstü bildirimleri' },
    h('span', {}, 'Yeni randevularda bu bilgisayarda bildirim göster'),
    h('button', { class: 'btn btn-primary btn-sm', type: 'button', onClick: async () => {
      const result = await askPermission();
      el.remove();
      if (result === 'granted') toast('Masaüstü bildirimleri açıldı.', 'success');
      else if (result === 'denied') toast('Tarayıcı bildirim iznini engelledi. Ayarlar → Bildirimler\'den yeniden açabilirsiniz.', 'error');
    } }, 'Aç'),
    h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => { setPref('off'); el.remove(); } }, 'Şimdi değil'));
  return el;
}

/** Ayarlar → Bildirimler: bu bilgisayar için aç/kapa. */
export function notifySettingsCard() {
  const box = h('input', { type: 'checkbox', checked: notifyEnabled() });
  const note = h('p', { class: 'hint' });
  const explain = () => {
    note.textContent = !isNotifySupported()
      ? 'Bu tarayıcı masaüstü bildirimlerini desteklemiyor.'
      : Notification.permission === 'denied'
        ? 'Tarayıcı bu site için bildirimleri engellemiş. Adres çubuğundaki site ayarlarından (kilit simgesi) bildirimlere izin verin, sonra bu kutuyu işaretleyin.'
        : 'Müşteri siteden ya da widget\'tan randevu aldığında, onay talebi gönderdiğinde, randevusunu iptal ettiğinde veya saatini değiştirdiğinde gelir. OpenSlot açık olmalıdır (küçültülmüş olabilir); kapalıyken bildirim gelmez.';
  };
  box.disabled = !isNotifySupported();
  box.addEventListener('change', async () => {
    if (!box.checked) { setPref('off'); explain(); return; }
    const result = Notification.permission === 'granted' ? 'granted' : await askPermission();
    if (result === 'granted') { setPref('on'); toast('Masaüstü bildirimleri açıldı.', 'success'); }
    else box.checked = false;
    explain();
  });
  explain();
  return h('section', { class: 'card card-narrow' },
    h('h2', {}, 'Masaüstü bildirimleri'),
    h('label', { class: 'check' }, box, 'Bu bilgisayarda masaüstü bildirimi göster'),
    note);
}
