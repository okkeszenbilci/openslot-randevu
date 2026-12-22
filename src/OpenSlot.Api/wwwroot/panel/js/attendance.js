// Randevu doğrulama penceresi: girişte ve panel açıkken, saati yaklaşan randevu sorulur ("Bekleniyor" / "İptal et"),
// saati gelen randevu sonuçlandırılır ("Geldi" / "Gelmedi" / "İptal et"). İşletme sahibi ve personelde çalışır.
// "Sonra sor" bu sekmede hatırlanır: bugünün randevusu 15 dk sonra, önceki günlerinki bir sonraki girişte yeniden sorulur.
import { api, tenantPath } from './api.js';
import { h, replace, toast, openModal, avatar } from './dom.js';
import { parseLocal, fmtTime, fmtDate } from './time.js';
import { icon } from './icons.js';

export const SOON_MINUTES = 10;
const TICK_MS = 60_000;
const SNOOZE_MS = 15 * 60_000;
const TYPING_MS = 15_000;
const KEY = 'openslot.attendance';

let state = null; // { onChanged, timer }
let open = null;  // { modal, draw } — açık pencere
let running = false;
let lastInput = 0;

// ------------------------------------------------------------------ Ertelenenler (sekme başına): { "due:12": zaman }
const readSnoozed = () => { try { return JSON.parse(sessionStorage.getItem(KEY)) ?? {}; } catch { return {}; } };
function snooze(items) {
  const now = Date.now();
  const all = Object.fromEntries(Object.entries(readSnoozed()).filter(([, until]) => until === 0 || until > now));
  for (const b of items) all[`${b.phase}:${b.id}`] = b.phase === 'due' && !b.oldDay ? now + SNOOZE_MS : 0; // 0: bu oturumda bir daha sorma
  sessionStorage.setItem(KEY, JSON.stringify(all));
}

const minutes = iso => Date.parse(`${iso.slice(0, 16)}:00Z`) / 60_000;

/** /today yanıtından sorulacak randevular: önce saati gelenler (en yeniler üstte), sonra yaklaşanlar. */
function collect(d) {
  const now = minutes(d.now);
  const due = [...d.inProgress, ...d.awaitingStatus]
    .sort((a, b) => minutes(b.start) - minutes(a.start) || b.id - a.id)
    .map(b => ({ ...b, phase: 'due', oldDay: b.start.slice(0, 10) !== d.date }));
  const soon = d.next.filter(b => minutes(b.start) - now <= SOON_MINUTES)
    .map(b => (minutes(b.start) > now ? { ...b, phase: 'soon', left: minutes(b.start) - now } : { ...b, phase: 'due', oldDay: false }));
  const snoozed = readSnoozed();
  return [...soon.filter(b => b.phase === 'due'), ...due, ...soon.filter(b => b.phase === 'soon')].filter(b => {
    const until = snoozed[`${b.phase}:${b.id}`];
    return until === undefined || (until !== 0 && until <= Date.now());
  });
}

/** Kullanıcının işi bölünmesin: başka pencere ya da tur açıkken, yazı yazarken ve sekme arka plandayken beklenir. */
const interrupting = () => document.hidden || document.querySelector('dialog[open], .modal-backdrop, .tour-pop')
  || Date.now() - lastInput < TYPING_MS;

export function startAttendance(ctx, { onChanged } = {}) {
  stopAttendance();
  if (!ctx.session?.tenant || ctx.session.user?.role === 'PlatformAdmin') return;
  state = { onChanged, timer: setInterval(checkAttendance, TICK_MS) };
  if (ctx.session.user.onboardedAt) checkAttendance(); // ilk girişte önce panel turu açılır; sonraki yoklamada bakılır
}

/** Çıkışta: yoklama durur, ertelenenler unutulur (sonraki girişte yeniden sorulur). */
export function stopAttendance({ forget = false } = {}) {
  if (state) clearInterval(state.timer);
  state = null;
  open?.modal.close();
  if (forget) sessionStorage.removeItem(KEY);
}

/** Hemen bak (pencere öne gelince; testler de bunu kullanır). */
export async function checkAttendance() {
  const mine = state;
  if (!mine || running || (!open && interrupting())) return;
  running = true;
  try {
    const items = collect(await api(tenantPath('/today')));
    if (state !== mine) return;
    if (open) open.draw(items);
    else if (items.length && !interrupting()) show(items);
  } catch { /* bağlantı yoksa bir sonraki yoklamada denenir */ } finally { running = false; }
}

// Yalnızca panelin içindeki yazı sayılır: giriş formuna yazılan şifre pencereyi geciktirmesin.
document.addEventListener('input', e => { if (e.target.closest?.('.shell')) lastInput = Date.now(); }, true);
document.addEventListener('visibilitychange', () => { if (!document.hidden) checkAttendance(); });

function show(first) {
  const mine = state;
  let items = first, changed = false, working = 0;
  const list = h('div', { class: 'attend' });
  // Köşe mesajı pencerenin arkasında bulanık kalır: sonuç ve hata pencerenin altında yazılır.
  const note = h('p', { class: 'attend-note spacer', role: 'status' });
  const say = (message, kind) => {
    if (!modal.dialog.open) return toast(message, kind);
    note.textContent = message;
    note.classList.toggle('is-error', kind === 'error');
  };
  const later = h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Sonra sor');
  const modal = openModal({
    title: 'Randevuları doğrulayın', cls: 'modal-attend', body: list, footer: [note, later],
    onClose: () => {
      open = null;
      if (state !== mine) return;
      snooze(items);
      if (changed) mine.onChanged?.();
    }
  });
  open = { modal, draw: fresh => {
    // Karar verilirken satırlar yerinden oynamasın.
    if (working || list.querySelector('[data-confirm]')) return;
    items = fresh;
    draw();
  } };
  draw();
  later.focus(); // Enter yanlışlıkla bir randevuyu işaretlemesin

  function draw() {
    if (!items.length) return modal.close();
    const due = items.filter(b => b.phase === 'due'), soon = items.filter(b => b.phase === 'soon');
    replace(list,
      due.length ? group('Saati gelenler', 'Müşteri geldi mi? Raporlar buna göre hesaplanır.', due) : null,
      soon.length ? group('Yaklaşanlar', 'Randevu geçerliyse "Bekleniyor" deyin. İptal ederseniz müşteriye bildirilir.', soon) : null);
  }

  function group(title, hint, rows) {
    return h('section', { class: 'attend-group' }, h('h3', {}, title), h('p', { class: 'hint' }, hint),
      h('ul', { class: 'attend-list' }, rows.map(row)));
  }

  function row(b) {
    const s = parseLocal(b.start), e = parseLocal(b.end);
    const actions = b.phase === 'due'
      ? [mark(b, 'Completed', 'Geldi', 'check', 'btn-success'), mark(b, 'NoShow', 'Gelmedi', 'userx', 'btn-warning'), cancel(b)]
      : [h('button', { class: 'btn btn-sm btn-primary', type: 'button', 'aria-label': `${b.customerName}: Bekleniyor`,
          onClick: () => { snooze([b]); remove(b); } }, icon('check', 'icon icon-sm'), 'Bekleniyor'), cancel(b)];
    return h('li', { class: `attend-row is-${b.phase}`, dataset: { booking: b.id } },
      avatar(b.customerName),
      h('div', { class: 'attend-main' },
        h('strong', {}, b.customerName),
        h('span', { class: 'muted' }, [b.serviceName, ...b.resources].join(' · ')),
        h('span', { class: 'attend-when' },
          `${b.oldDay ? `${fmtDate(s.date, { year: false })} · ` : ''}${fmtTime(s.min)} – ${fmtTime(e.min)}`,
          b.phase === 'soon' ? h('b', {}, `${b.left} dk sonra`) : null,
          b.customerPhone ? h('a', { href: `tel:${b.customerPhone.replace(/[^\d+]/g, '')}` }, b.customerPhone) : null)),
      h('div', { class: 'attend-actions', role: 'group', 'aria-label': b.customerName }, actions));
  }

  function mark(b, status, label, ic, cls) {
    return h('button', { class: `btn btn-sm ${cls}`, type: 'button', 'aria-label': `${b.customerName}: ${label}`,
      onClick: ev => send(ev.currentTarget, b, () => api(tenantPath(`/bookings/${b.id}/status`), { method: 'PATCH', body: { status } }),
        `${b.customerName}: ${label} olarak işaretlendi.`) }, icon(ic, 'icon icon-sm'), label);
  }

  // İptal iki adımlı: ilk tıklama onay ister.
  function cancel(b) {
    const btn = h('button', { class: 'btn btn-sm btn-ghost attend-cancel', type: 'button', 'aria-label': `${b.customerName}: İptal et` }, 'İptal et');
    btn.addEventListener('click', () => {
      if (!btn.dataset.confirm) {
        btn.dataset.confirm = '1';
        btn.classList.replace('btn-ghost', 'btn-danger');
        btn.textContent = 'Emin misiniz?';
        btn.setAttribute('aria-label', `${b.customerName}: iptali onayla`);
        btn.addEventListener('blur', () => { if (!btn.disabled && btn.isConnected) btn.replaceWith(cancel(b)); }, { once: true });
        return;
      }
      send(btn, b, () => api(tenantPath(`/bookings/${b.id}/cancel`), { method: 'POST' }), `${b.customerName}: randevu iptal edildi.`);
    });
    return btn;
  }

  async function send(btn, b, request, message) {
    const buttons = btn.closest('.attend-actions').querySelectorAll('button');
    if (btn.disabled) return;
    for (const x of buttons) x.disabled = true;
    working++;
    try {
      await request();
      changed = true;
      remove(b);
      say(message, 'success');
    } catch (ex) {
      for (const x of buttons) x.disabled = false;
      say(ex.message, 'error');
    } finally { working--; }
  }

  function remove(b) {
    items = items.filter(x => x.id !== b.id);
    if (!modal.dialog.open) return void (changed && state === mine && mine?.onChanged?.()); // yanıt gelmeden pencere kapatıldı
    if (!items.length) return modal.close();
    // Diğer satırlar yerinde kalır; boşalan başlık kalkar.
    const li = list.querySelector(`[data-booking="${b.id}"]`), section = li?.closest('.attend-group');
    li?.remove();
    if (section && !section.querySelector('li')) section.remove();
    later.focus();
  }
}
