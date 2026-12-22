// "Bugün" ana sayfası: günün rezervasyon sayısı, doluluk oranı, sıradaki 5 randevu, iptaller.
// Saatler işletmenin saat diliminde. Ekran açıkken 60 sn'de bir yenilenir.
import { api, tenantPath, qs } from './api.js';
import { h, replace, toast, avatar } from './dom.js';
import { parseLocal, fmtTime, fmtDate } from './time.js';
import { openCreateBooking, openBookingDetail, statusChip } from './booking-modals.js';
import { icon, SECTOR_LABELS } from './icons.js';

/** Karşılama alanında sektöre göre kısa bir satır. */
export const TAGLINES = {
  modern: 'Gününüz bir bakışta.',
  klinik: 'Bugünün muayeneleri ve hasta akışı.',
  dis: 'Bugünün tedavi ve kontrol randevuları.',
  veteriner: 'Bugün gelecek patili misafirleriniz.',
  danisman: 'Bugünün seansları, sakin ve planlı.',
  diyetisyen: 'Bugünün danışanları ve kontrolleri.',
  fizyoterapi: 'Bugünün seansları; adım adım iyileşme.',
  berber: 'Koltuklar hazır; sıradaki müşteriler burada.',
  guzellik: 'Bugünün bakım ve güzellik randevuları.',
  spa: 'Bugünün terapileri. Acele yok.',
  spor: 'Bugünün dersleri ve antrenmanları.',
  halisaha: 'Bugünün maçları ve saha doluluğu.',
  kort: 'Bugünün kort rezervasyonları.',
  dovme: 'Bugünün seansları ve tasarım görüşmeleri.',
  foto: 'Bugünün çekimleri.',
  oto: 'Bugün servise girecek araçlar.',
  egitim: 'Bugünün dersleri ve etütleri.',
  ofis: 'Bugünün toplantıları ve oda doluluğu.',
  kuafor: 'Bugünün kesim, renk ve bakım randevuları.',
  hukuk: 'Bugünün görüşmeleri ve müvekkil randevuları.',
  musavir: 'Bugünün görüşmeleri; belgeler ve beyannameler.'
};

const greeting = hour => hour < 6 ? 'İyi geceler' : hour < 12 ? 'Günaydın' : hour < 18 ? 'İyi günler' : 'İyi akşamlar';

/** "2025-01-01T10:00" ile başlangıç arasındaki süre: "25 dk sonra", "1 sa 10 dk sonra", "yarın". */
function untilText(now, start) {
  const a = parseLocal(now), b = parseLocal(start);
  if (a.date !== b.date) return null;
  const diff = b.min - a.min;
  if (diff <= 0) return 'şimdi';
  const hh = Math.floor(diff / 60), mm = diff % 60;
  return `${hh ? `${hh} sa ` : ''}${mm ? `${mm} dk ` : ''}sonra`;
}

const fmtPct = v => v == null ? '—' : `%${Math.round(v * 100)}`;

export async function renderToday(main, ctx) {
  const body = h('div', { 'aria-live': 'polite' });
  const theme = document.documentElement.dataset.theme in TAGLINES ? document.documentElement.dataset.theme : 'modern';
  // Platform yöneticisi başka işletmenin panelindeyken adıyla selamlanmaz.
  const firstName = ctx.session?.user?.role === 'PlatformAdmin' ? '' : (ctx.session?.user?.name ?? '').split(/\s+/)[0];
  const kicker = h('p', { class: 'hero-kicker' }, SECTOR_LABELS[theme]);
  const dateText = h('p', { class: 'hero-date' });
  main.append(h('section', { class: 'hero', 'aria-labelledby': 'hero-title' },
    h('span', { class: 'hero-emblem', 'aria-hidden': 'true' }, icon(theme)),
    h('div', { class: 'hero-text' },
      kicker,
      h('h1', { id: 'hero-title' }, 'Bugün'),
      dateText,
      h('p', { class: 'hero-tagline' }, TAGLINES[theme])),
    h('div', { class: 'toolbar' },
      h('a', { class: 'btn btn-ghost', href: '#/takvim' }, 'Takvime git'),
      ctx.settings?.suspendedAt ? null
        : h('button', { class: 'btn btn-primary', type: 'button', onClick: () => openCreateBooking(ctx, {}, load) }, '+ Yeni rezervasyon'))),
    body);

  async function load() {
    try {
      const d = await api(tenantPath('/today'));
      dateText.textContent = `${fmtDate(d.date)} · saat ${d.now.slice(11, 16)}`;
      kicker.textContent = `${greeting(Number(d.now.slice(11, 13)))}${firstName ? `, ${firstName}` : ''} · ${SECTOR_LABELS[theme]}`;
      replace(body, ...view(d));
    } catch (ex) {
      replace(body, h('p', { class: 'form-error', role: 'alert' }, ex.message));
    }
  }

  function view(d) {
    const c = d.counts;
    const tile = (label, value, sub, cls = '', ico = null) => h('div', { class: `stat ${cls}` },
      ico ? h('span', { class: 'stat-icon', 'aria-hidden': 'true' }, icon(ico)) : null,
      h('strong', {}, value), h('span', {}, label), sub ? h('small', {}, sub) : null);

    const stats = h('div', { class: 'stats today-stats' },
      tile('Rezervasyon', String(c.total),
        c.total ? `${c.upcoming} sırada · ${c.inProgress} devam ediyor` : 'Bugün rezervasyon yok', 'stat-info', 'calendar'),
      d.occupancy.map(o => tile(`${o.name} doluluğu`, fmtPct(o.rate),
        o.availableMinutes ? `${Math.round(o.bookedMinutes / 60 * 10) / 10} / ${Math.round(o.availableMinutes / 60 * 10) / 10} saat${o.resources > 1 ? ` · ${o.resources} kaynak` : ''}` : 'Bugün kapalı',
        o.rate >= 0.85 ? 'stat-warn' : '', 'gauge')),
      tile('Tamamlandı', String(c.completed), null, c.completed ? 'stat-ok' : '', 'check'),
      tile('Gelmedi', String(c.noShow), null, c.noShow ? 'stat-warn' : '', 'userx'),
      tile('İptal', String(c.cancelled), null, '', 'ban'));

    const awaiting = d.awaitingStatus.length
      ? h('section', { class: 'today-panel today-await' },
          h('div', { class: 'today-panel-head' }, h('span', { class: 'today-panel-ic', 'aria-hidden': 'true' }, icon('hourglass')),
            h('div', {}, h('h2', {}, `${c.awaitingStatus} randevunun saati geçti`),
              h('p', { class: 'muted' }, 'Müşteri geldiyse "Geldi", gelmediyse "Gelmedi" olarak işaretleyin; raporlar buna göre hesaplanır.'))),
          bookingList(d.awaitingStatus, d.date, { compact: true, quick: true }),
          c.awaitingStatus > d.awaitingStatus.length
            ? h('p', { class: 'today-more' }, h('span', { class: 'muted' }, `En yeni ${d.awaitingStatus.length} randevu gösteriliyor. `),
                h('a', { href: `#/rezervasyonlar?status=Confirmed&from=${d.awaitingFrom}` }, 'Tümünü listede gör →'))
            : null)
      : null;

    // HİZ-07: karar bekleyen talepler en üstte.
    const pending = c.pendingApproval
      ? h('section', { class: 'callout callout-pending' },
          h('strong', {}, `${c.pendingApproval} rezervasyon talebi onayınızı bekliyor.`),
          c.pendingApproval > d.pendingApproval.length ? h('span', { class: 'muted' }, ` İlk ${d.pendingApproval.length} tanesi:`) : null,
          bookingList(d.pendingApproval, d.date, { compact: true }),
          c.pendingApproval > d.pendingApproval.length ? h('a', { href: '#/rezervasyonlar?status=Pending' }, 'Tümünü listede gör →') : null)
      : null;

    return [
      stats,
      pending,
      awaiting,
      h('div', { class: 'today-grid' },
        h('section', { class: 'card' },
          h('h2', {}, 'Sıradaki randevular'),
          d.next.length ? bookingList(d.next, d.date, { now: d.now }) : h('p', { class: 'empty' }, 'Yaklaşan onaylı rezervasyon yok.')),
        h('div', { class: 'today-side' },
          d.inProgress.length ? h('section', { class: 'card' }, h('h2', {}, 'Şu an devam eden'), bookingList(d.inProgress, d.date, { compact: true })) : null,
          h('section', { class: 'card' },
            h('h2', {}, 'Bugünün iptalleri'),
            d.cancellations.length ? bookingList(d.cancellations, d.date, { compact: true })
              : h('p', { class: 'empty' }, 'Bugün için iptal yok.'))))
    ];
  }

  function bookingList(items, dayStr, { compact = false, quick = false, now = null } = {}) {
    return h('ul', { class: `today-list${compact ? ' compact' : ''}` }, items.map((b, i) => {
      const s = parseLocal(b.start), e = parseLocal(b.end);
      const otherDay = s.date !== dayStr;
      const soon = now && i === 0 ? untilText(now, b.start) : null;
      const li = h('li', { class: quick ? 'has-quick' : (soon ? 'is-next' : '') },
        h('button', { class: 'today-item', type: 'button', title: 'Rezervasyon detayı', 'aria-label': `${b.customerName}, ${fmtTime(s.min)}: rezervasyon detayı`, onClick: () => openDetail(b) },
          h('span', { class: 'today-time' },
            h('strong', {}, fmtTime(s.min)), h('small', {}, fmtTime(e.min)),
            otherDay ? h('small', { class: 'today-day' }, fmtDate(s.date, { year: false })) : null),
          compact ? null : avatar(b.customerName),
          h('span', { class: 'today-main' },
            h('strong', {}, b.customerName, soon ? h('span', { class: 'today-soon' }, soon) : null),
            h('span', { class: 'muted' }, [b.serviceName, ...b.resources].join(' · '))),
          b.status !== 'Confirmed' ? statusChip(b.status) : null),
        quick ? h('div', { class: 'today-quick' },
          quickButton(b, 'Completed', 'Geldi', 'check'),
          quickButton(b, 'NoShow', 'Gelmedi', 'userx')) : null);
      return li;
    }));
  }

  // Saati geçen randevu tek tıkla işaretlenir (ayrıntı penceresindeki düğmelerle aynı istek).
  function quickButton(b, status, label, ic) {
    const btn = h('button', { class: `btn btn-sm ${status === 'Completed' ? 'btn-success' : 'btn-warning'}`, type: 'button',
      'aria-label': `${b.customerName}: ${label}`, onClick: async () => {
        btn.disabled = true;
        try {
          await api(tenantPath(`/bookings/${b.id}/status`), { method: 'PATCH', body: { status } });
          toast(`${b.customerName}: ${label} olarak işaretlendi.`, 'success');
          load();
        } catch (ex) { btn.disabled = false; toast(ex.message, 'error'); }
      } }, icon(ic, 'icon icon-sm'), label);
    return btn;
  }

  // Ayrıntı penceresi listedeki tam kaydı ister: o günün listesinden alınır.
  async function openDetail(b) {
    try {
      const date = b.start.slice(0, 10);
      const list = await api(tenantPath(`/bookings${qs({ date })}`));
      const full = list.find(x => x.id === b.id);
      if (full) openBookingDetail(full, load, ctx);
      else toast('Rezervasyon bulunamadı.', 'error');
    } catch (ex) { toast(ex.message, 'error'); }
  }

  await load();
  // Ekran açık kaldıkça dakikada bir yenile; başka sayfaya geçilince durur.
  const timer = setInterval(() => {
    if (!body.isConnected) { clearInterval(timer); return; }
    if (!document.hidden && !document.querySelector('.modal-backdrop, dialog[open]')) load();
  }, 60_000);
}
