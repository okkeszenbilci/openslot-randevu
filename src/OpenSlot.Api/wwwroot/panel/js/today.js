// "Bugün" ana sayfası: günün rezervasyon sayısı, doluluk oranı, sıradaki 5 randevu, iptaller.
// Saatler işletmenin saat diliminde. Ekran açıkken 60 sn'de bir yenilenir.
import { api, tenantPath, qs } from './api.js';
import { h, replace, toast } from './dom.js';
import { parseLocal, fmtTime, fmtDate } from './time.js';
import { openCreateBooking, openBookingDetail, statusChip } from './booking-modals.js';

const fmtPct = v => v == null ? '—' : `%${Math.round(v * 100)}`;

export async function renderToday(main, ctx) {
  const body = h('div', { 'aria-live': 'polite' });
  const title = h('h1', {}, 'Bugün');
  const dateText = h('p', { class: 'muted' });
  main.append(h('div', { class: 'page-head' },
    h('div', {}, title, dateText),
    h('div', { class: 'toolbar' },
      h('a', { class: 'btn btn-ghost', href: '#/takvim' }, 'Takvime git'),
      ctx.settings?.suspendedAt ? null
        : h('button', { class: 'btn btn-primary', type: 'button', onClick: () => openCreateBooking(ctx, {}, load) }, '+ Yeni rezervasyon'))),
    body);

  async function load() {
    try {
      const d = await api(tenantPath('/today'));
      dateText.textContent = `${fmtDate(d.date)} · saat ${d.now.slice(11, 16)}`;
      replace(body, ...view(d));
    } catch (ex) {
      replace(body, h('p', { class: 'form-error', role: 'alert' }, ex.message));
    }
  }

  function view(d) {
    const c = d.counts;
    const tile = (label, value, sub, cls = '') => h('div', { class: `stat ${cls}` },
      h('strong', {}, value), h('span', {}, label), sub ? h('small', {}, sub) : null);

    const stats = h('div', { class: 'stats' },
      tile('Rezervasyon', String(c.total),
        c.total ? `${c.upcoming} sırada · ${c.inProgress} devam ediyor` : 'Bugün rezervasyon yok', 'stat-info'),
      d.occupancy.map(o => tile(`${o.name} doluluğu`, fmtPct(o.rate),
        o.availableMinutes ? `${Math.round(o.bookedMinutes / 60 * 10) / 10} / ${Math.round(o.availableMinutes / 60 * 10) / 10} saat${o.resources > 1 ? ` · ${o.resources} kaynak` : ''}` : 'Bugün kapalı',
        o.rate >= 0.85 ? 'stat-warn' : '')),
      tile('Tamamlandı', String(c.completed), null, c.completed ? 'stat-ok' : ''),
      tile('Gelmedi', String(c.noShow), null, c.noShow ? 'stat-warn' : ''),
      tile('İptal', String(c.cancelled)));

    const awaiting = d.awaitingStatus.length
      ? h('section', { class: 'callout' },
          h('strong', {}, `${d.awaitingStatus.length} rezervasyonun saati geçti; durumunu işaretleyin (Tamamlandı / Gelmedi).`),
          bookingList(d.awaitingStatus, d.date, { compact: true }))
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
          d.next.length ? bookingList(d.next, d.date) : h('p', { class: 'empty' }, 'Yaklaşan onaylı rezervasyon yok.')),
        h('div', { class: 'today-side' },
          d.inProgress.length ? h('section', { class: 'card' }, h('h2', {}, 'Şu an devam eden'), bookingList(d.inProgress, d.date, { compact: true })) : null,
          h('section', { class: 'card' },
            h('h2', {}, 'Bugünün iptalleri'),
            d.cancellations.length ? bookingList(d.cancellations, d.date, { compact: true })
              : h('p', { class: 'empty' }, 'Bugün için iptal yok.'))))
    ];
  }

  function bookingList(items, dayStr, { compact = false } = {}) {
    return h('ul', { class: `today-list${compact ? ' compact' : ''}` }, items.map(b => {
      const s = parseLocal(b.start), e = parseLocal(b.end);
      const otherDay = s.date !== dayStr;
      const li = h('li', {},
        h('button', { class: 'today-item', type: 'button', title: 'Rezervasyon detayı', onClick: () => openDetail(b) },
          h('span', { class: 'today-time' },
            h('strong', {}, fmtTime(s.min)), h('small', {}, fmtTime(e.min)),
            otherDay ? h('small', { class: 'today-day' }, fmtDate(s.date, { year: false })) : null),
          h('span', { class: 'today-main' },
            h('strong', {}, b.customerName),
            h('span', { class: 'muted' }, [b.serviceName, ...b.resources].join(' · '))),
          b.status !== 'Confirmed' ? statusChip(b.status) : null));
      return li;
    }));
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
