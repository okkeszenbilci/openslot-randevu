// PAN-05: tarih, hizmet, kaynak, durum ve müşteriye göre filtrelenebilir rezervasyon listesi.
import { api, tenantPath, qs } from './api.js';
import { h, field, replace, openModal, toast, busy, confirmButton, avatar } from './dom.js';
import { parseLocal, fmtTime, fmtDate, addDays, today } from './time.js';
import { openBookingDetail, openCreateBooking, statusChip, STATUS } from './booking-modals.js';
import { icon } from './icons.js';

const LIMIT = 500;
const filters = { from: null, to: null, serviceId: '', resourceId: '', status: '', q: '' };

export function resetBookingFilters() {
  Object.assign(filters, { from: null, to: null, serviceId: '', resourceId: '', status: '', q: '' });
}

export async function renderBookings(main, ctx) {
  // "Bugün" ekranındaki "Tümünü listede gör" bağlantısı: #/rezervasyonlar?status=Pending (önümüzdeki 90 gün).
  const params = new URLSearchParams(location.hash.split('?')[1] ?? '');
  if (params.get('status') === 'Pending') {
    Object.assign(filters, { from: today(), to: addDays(today(), 90), serviceId: '', resourceId: '', status: 'Pending', q: '' });
    history.replaceState(null, '', '#/rezervasyonlar');
  }
  // Durumu işaretlenmemiş geçmiş randevular: #/rezervasyonlar?status=Confirmed&from=2026-11-22 (bugüne kadar).
  if (params.get('status') === 'Confirmed' && /^\d{4}-\d{2}-\d{2}$/.test(params.get('from') ?? '')) {
    Object.assign(filters, { from: params.get('from'), to: today(), serviceId: '', resourceId: '', status: 'Confirmed', q: '' });
    history.replaceState(null, '', '#/rezervasyonlar');
  }
  if (!filters.from) Object.assign(filters, { from: today(), to: addDays(today(), 6) });
  const from = h('input', { type: 'date', value: filters.from, required: true });
  const to = h('input', { type: 'date', value: filters.to, required: true });
  const service = h('select', {}, h('option', { value: '' }, 'Tümü'),
    ctx.services.map(s => h('option', { value: s.id }, s.isActive ? s.name : `${s.name} (pasif)`)));
  service.value = filters.serviceId;
  const resource = h('select', {}, h('option', { value: '' }, 'Tümü'),
    ctx.resources.map(r => h('option', { value: r.id }, `${r.name} — ${r.type}`)));
  resource.value = filters.resourceId;
  const status = h('select', {}, h('option', { value: '' }, 'Tümü'),
    Object.entries(STATUS).map(([k, v]) => h('option', { value: k }, v.label)));
  status.value = filters.status;
  const q = h('input', { type: 'search', placeholder: 'Ad veya telefon', value: filters.q, maxlength: 100 });

  const summary = h('div', { class: 'summary-bar', 'aria-live': 'polite' });
  const tableBox = h('div', { class: 'agenda-wrap', 'aria-busy': 'true' });

  const form = h('form', { class: 'filters', onSubmit: e => {
    e.preventDefault();
    Object.assign(filters, { from: from.value, to: to.value, serviceId: service.value, resourceId: resource.value, status: status.value, q: q.value.trim() });
    load();
  } },
    field('Başlangıç', from), field('Bitiş', to), field('Hizmet', service), field('Kaynak', resource),
    field('Durum', status), field('Müşteri', q),
    h('div', { class: 'filter-actions' },
      h('button', { class: 'btn btn-primary', type: 'submit' }, 'Filtrele'),
      h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => {
        Object.assign(filters, { from: today(), to: addDays(today(), 6), serviceId: '', resourceId: '', status: '', q: '' });
        replace(main);
        renderBookings(main, ctx);
      } }, 'Temizle')));

  // Dar ekranda filtre formu katlanır; düğme etkin süzgeçleri özetler.
  const filterCount = h('span', { class: 'filter-count' });
  const filterToggle = h('button', { type: 'button', class: 'btn btn-ghost filter-toggle', 'aria-expanded': 'false', onClick: () => {
    const open = form.classList.toggle('is-open');
    filterToggle.setAttribute('aria-expanded', String(open));
  } }, icon('filter'), h('span', {}, 'Filtreler'), filterCount);
  const syncToggle = () => {
    const n = [filters.serviceId, filters.resourceId, filters.status, filters.q].filter(Boolean).length;
    filterCount.textContent = `${fmtDate(filters.from, { weekday: false, year: false })} – ${fmtDate(filters.to, { weekday: false, year: false })}${n ? ` · ${n} süzgeç` : ''}`;
  };
  form.addEventListener('submit', () => {
    form.classList.remove('is-open');
    filterToggle.setAttribute('aria-expanded', 'false');
  });

  main.append(
    h('div', { class: 'page-head' },
      h('h1', {}, 'Rezervasyonlar'),
      h('div', { class: 'toolbar' },
        h('button', { type: 'button', class: 'btn btn-ghost', onClick: () => openWaitlist() }, 'Bekleme listesi'),
        h('button', { type: 'button', class: 'btn btn-primary', onClick: () => openCreateBooking(ctx, { date: filters.from }, load) }, '+ Yeni rezervasyon'))),
    filterToggle, form, summary, tableBox);

  async function load() {
    syncToggle();
    tableBox.setAttribute('aria-busy', 'true');
    summary.textContent = 'Yükleniyor…';
    try {
      const { data, headers } = await api(tenantPath(`/bookings${qs({ ...filters, limit: LIMIT })}`), { raw: true });
      const truncated = headers.get('X-Truncated') === 'true';
      replace(summary, data.length ? summaryBar(data, truncated) : null);
      replace(tableBox, data.length ? table(data) : h('p', { class: 'empty' }, 'Bu filtrelere uyan rezervasyon yok.'));
    } catch (ex) {
      summary.textContent = '';
      replace(tableBox, h('p', { class: 'form-error', role: 'alert' }, ex.message));
    } finally {
      tableBox.setAttribute('aria-busy', 'false');
    }
  }

  // Durumlara göre sayılar; birine tıklamak listeyi o duruma süzer (tekrar tıklamak süzgeci kaldırır).
  function summaryBar(rows, truncated) {
    const counts = {};
    for (const b of rows) counts[b.status] = (counts[b.status] ?? 0) + 1;
    return [
      h('strong', { class: 'summary-total' }, `${rows.length} rezervasyon`),
      truncated ? h('span', { class: 'muted' }, `(ilk ${LIMIT} gösteriliyor; aralığı daraltın)`) : null,
      Object.entries(STATUS).filter(([k]) => counts[k]).map(([k, v]) => h('button', {
        type: 'button', class: `chip summary-chip ${v.cls}`, 'aria-pressed': String(filters.status === k),
        title: filters.status === k ? 'Süzgeci kaldır' : `Yalnızca "${v.label}"`,
        onClick: () => { filters.status = filters.status === k ? '' : k; status.value = filters.status; load(); }
      }, `${v.label} · ${counts[k]}`))
    ];
  }

  // Günlere göre gruplanmış ajanda: gün başlığı (rezervasyon sayısıyla) ve altında saat sırasıyla kartlar.
  function table(rows) {
    const days = new Map();
    for (const b of rows) {
      const d = b.start.slice(0, 10);
      if (!days.has(d)) days.set(d, []);
      days.get(d).push(b);
    }
    const t = today();
    return h('div', { class: 'agenda' }, [...days].map(([date, list]) => {
      const active = list.filter(b => b.status !== 'Cancelled').length;
      const rel = date === t ? 'Bugün' : date === addDays(t, 1) ? 'Yarın' : date === addDays(t, -1) ? 'Dün' : null;
      return h('section', { class: `agenda-day${date === t ? ' is-today' : ''}`, 'aria-label': fmtDate(date) },
        h('header', { class: 'agenda-head' }, dateBadge(date),
          h('div', {}, h('h2', {}, rel ? `${rel} · ${fmtDate(date, { year: false })}` : fmtDate(date, { year: false })),
            h('span', { class: 'muted' }, `${active} rezervasyon${list.length > active ? ` · ${list.length - active} iptal` : ''}`))),
        h('ul', { class: 'agenda-list' }, list.map(b => {
          const s = parseLocal(b.start), e = parseLocal(b.end);
          const open = () => openBookingDetail(b, load, ctx);
          return h('li', { class: `agenda-item ${STATUS[b.status]?.cls ?? ''}-row${b.status === 'Cancelled' ? ' is-cancelled' : ''}` },
            h('div', { class: 'agenda-time' }, h('strong', {}, fmtTime(s.min)), h('small', {}, fmtTime(e.min))),
            h('div', { class: 'agenda-main' },
              h('strong', { class: 'agenda-service' }, b.serviceName),
              h('div', { class: 'agenda-res' }, b.resources.map(r => h('span', { class: 'tag' }, r.resourceName)))),
            h('div', { class: 'agenda-cust' }, avatar(b.customerName),
              h('div', {}, h('strong', {}, b.customerName),
                h('a', { class: 'muted', href: `tel:${(b.customerPhone ?? '').replace(/[^\d+]/g, '')}` }, b.customerPhone))),
            h('div', { class: 'agenda-end' }, statusChip(b.status),
              h('button', { type: 'button', class: 'btn btn-ghost btn-sm', onClick: open,
                'aria-label': `${b.customerName} rezervasyonunu aç` }, 'Aç')));
        })));
    }));
  }

  await load();
}

/** 2026-12-10 → [10 | Ara · Per] */
function dateBadge(date) {
  const d = new Date(`${date}T12:00:00`);
  const month = d.toLocaleDateString('tr-TR', { month: 'short' });
  const weekday = d.toLocaleDateString('tr-TR', { weekday: 'short' });
  return h('span', { class: `date-badge${date === today() ? ' is-today' : ''}`, title: fmtDate(date) },
    h('strong', {}, String(d.getDate())), h('span', {}, h('small', {}, month), h('small', {}, weekday)));
}

// REZ-11: dolu günler için bekleme listesi. Yer açılınca (iptal, ret, saat değişikliği) bekleyenlere bir kez mesaj gider.
const WAIT_STATUS = {
  Waiting: { label: 'Bekliyor', cls: 'st-pending' },
  Notified: { label: 'Haber verildi', cls: 'st-confirmed' },
  Offered: { label: 'Yer ayrıldı', cls: 'st-confirmed' },
  Expired: { label: 'Süre doldu', cls: 'st-noshow' },
  Booked: { label: 'Rezervasyon yaptı', cls: 'st-completed' }
};

// Son onay anı UTC gelir; panelde tarayıcının saatiyle gösterilir (işletme ile aynı saat dilimi varsayılır).
const holdDeadline = utc => utc ? new Date(utc.endsWith('Z') ? utc : utc + 'Z').toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' }) : '';

function openWaitlist() {
  const box = h('div', { class: 'table-wrap', 'aria-busy': 'true' }, h('p', { class: 'muted' }, 'Yükleniyor…'));
  async function load() {
    try {
      const rows = await api(tenantPath('/waitlist'));
      replace(box, rows.length ? h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, ['Tarih', 'Hizmet', 'Müşteri', 'Durum', ''].map(t => h('th', { scope: 'col' }, t)))),
        h('tbody', {}, rows.map(w => h('tr', {},
          h('td', { class: 'nowrap' }, fmtDate(w.date)),
          h('td', {}, w.serviceName),
          h('td', {}, w.customerName, h('span', { class: 'sub' },
            h('a', { href: `tel:${w.customerPhone.replace(/[^\d+]/g, '')}` }, w.customerPhone), w.customerEmail ? ` · ${w.customerEmail}` : '')),
          h('td', {}, h('span', { class: `chip ${WAIT_STATUS[w.status]?.cls ?? ''}` }, WAIT_STATUS[w.status]?.label ?? w.status),
            w.holdStart ? h('span', { class: 'sub' }, `${fmtTime(parseLocal(w.holdStart).min)} ayrıldı · onay için son ${holdDeadline(w.holdUntil)}`) : null),
          h('td', {}, h('div', { class: 'row-actions' }, confirmButton('Kaldır', 'Emin misiniz?', async btn => {
            await busy(btn, async () => {
              try {
                await api(tenantPath(`/waitlist/${w.id}`), { method: 'DELETE' });
                toast('Bekleme kaydı kaldırıldı.', 'success');
                load();
              } catch (ex) { toast(ex.message, 'error'); }
            });
          }, 'btn-ghost btn-sm')))))))
        : h('p', { class: 'empty' }, 'Bekleyen kimse yok.'));
    } catch (ex) {
      replace(box, h('p', { class: 'form-error', role: 'alert' }, ex.message));
    } finally { box.setAttribute('aria-busy', 'false'); }
  }
  const modal = openModal({
    title: 'Bekleme listesi',
    wide: true,
    body: [h('p', { class: 'muted' }, 'Müşteriler widget\'ta dolu günlere bekleme listesi bırakır. O gün yer açılınca ilk boş saat kayıt sırasıyla sıradaki kişiye süreli olarak ayrılır ve ona onay bağlantısı gider; ayrılan saat başkasına dolu görünür. Süresinde onaylanmazsa yer bir sonrakine geçer. Rezervasyon yapan otomatik olarak "Rezervasyon yaptı" olur.'), box],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Kapat')]
  });
  load();
}
