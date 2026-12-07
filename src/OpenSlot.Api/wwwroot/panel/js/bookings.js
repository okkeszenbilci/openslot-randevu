// PAN-05: tarih, hizmet, kaynak, durum ve müşteriye göre filtrelenebilir rezervasyon listesi.
import { api, tenantPath, qs } from './api.js';
import { h, field } from './dom.js';
import { parseLocal, fmtTime, fmtDate, addDays, today } from './time.js';
import { openBookingDetail, openCreateBooking, statusChip, STATUS } from './booking-modals.js';

const LIMIT = 500;
const filters = { from: null, to: null, serviceId: '', resourceId: '', status: '', q: '' };

export function resetBookingFilters() {
  Object.assign(filters, { from: null, to: null, serviceId: '', resourceId: '', status: '', q: '' });
}

export async function renderBookings(main, ctx) {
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

  const summary = h('p', { class: 'muted', 'aria-live': 'polite' });
  const tableBox = h('div', { class: 'table-wrap', 'aria-busy': 'true' });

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
        main.replaceChildren();
        renderBookings(main, ctx);
      } }, 'Temizle')));

  main.append(
    h('div', { class: 'page-head' },
      h('h1', {}, 'Rezervasyonlar'),
      h('div', { class: 'toolbar' },
        h('button', { type: 'button', class: 'btn btn-primary', onClick: () => openCreateBooking(ctx, { date: filters.from }, load) }, '+ Yeni rezervasyon'))),
    form, summary, tableBox);

  async function load() {
    tableBox.setAttribute('aria-busy', 'true');
    summary.textContent = 'Yükleniyor…';
    try {
      const { data, headers } = await api(tenantPath(`/bookings${qs({ ...filters, limit: LIMIT })}`), { raw: true });
      const truncated = headers.get('X-Truncated') === 'true';
      summary.textContent = data.length
        ? `${data.length} rezervasyon${truncated ? ` (ilk ${LIMIT} gösteriliyor; aralığı daraltın)` : ''}`
        : '';
      tableBox.replaceChildren(data.length ? table(data) : h('p', { class: 'empty' }, 'Bu filtrelere uyan rezervasyon yok.'));
    } catch (ex) {
      summary.textContent = '';
      tableBox.replaceChildren(h('p', { class: 'form-error', role: 'alert' }, ex.message));
    } finally {
      tableBox.setAttribute('aria-busy', 'false');
    }
  }

  function table(rows) {
    return h('table', { class: 'table' },
      h('thead', {}, h('tr', {}, ['Tarih', 'Saat', 'Hizmet', 'Kaynaklar', 'Müşteri', 'Telefon', 'Durum', ''].map(t => h('th', { scope: 'col' }, t)))),
      h('tbody', {}, rows.map(b => {
        const s = parseLocal(b.start), e = parseLocal(b.end);
        const open = () => openBookingDetail(b, load, ctx);
        return h('tr', { class: b.status === 'Cancelled' ? 'is-cancelled' : '' },
          h('td', {}, fmtDate(s.date, { year: false })),
          h('td', { class: 'nowrap' }, `${fmtTime(s.min)}–${fmtTime(e.min)}`),
          h('td', {}, b.serviceName),
          h('td', {}, b.resources.map(r => r.resourceName).join(', ')),
          h('td', {}, b.customerName),
          h('td', { class: 'nowrap' }, b.customerPhone),
          h('td', {}, statusChip(b.status)),
          h('td', {}, h('button', { type: 'button', class: 'btn btn-ghost btn-sm', onClick: open,
            'aria-label': `${b.customerName} rezervasyonunu aç` }, 'Aç')));
      })));
  }

  await load();
}
