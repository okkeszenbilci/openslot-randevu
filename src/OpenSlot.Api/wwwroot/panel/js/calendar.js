// PAN-01 / PAN-02: günlük (kaynaklar sütunlarda) ve haftalık (tek kaynak, günler sütunlarda) takvim.
import { api, tenantPath, qs } from './api.js';
import { h, css, toast, avatar } from './dom.js';
import { parseLocal, fmtTime, fmtDate, timeToMin, addDays, dayOfWeek, weekStart, today, nowMinutes,
  dayIndex, DAY_SHORT } from './time.js';
import { openCreateBooking, openBookingDetail, STATUS } from './booking-modals.js';

const PPM = 2;            // dakika başına piksel: 15 dk = 30 px
const SNAP = 15;          // boş alana tıklayınca saat bu adıma yuvarlanır
const REFRESH_MS = 60_000;

// Ekranlar arasında gezinince seçimler korunur.
const state = { date: null, mode: 'day', resourceId: null, showCancelled: false };

export function resetCalendar() {
  Object.assign(state, { date: null, resourceId: null });
}

export async function renderCalendar(main, ctx) {
  state.date ??= today(); // işletmenin saat dilimi bilindikten sonra
  const active = ctx.resources.filter(r => r.isActive);
  if (state.resourceId == null || !ctx.resource(state.resourceId)) state.resourceId = active[0]?.id ?? null;

  const title = h('h1', { class: 'cal-title' });
  const dateJump = h('input', { type: 'date', 'aria-label': 'Tarihe git', value: state.date });
  const modeDay = h('button', { type: 'button', class: 'seg', 'aria-pressed': 'true' }, 'Gün');
  const modeWeek = h('button', { type: 'button', class: 'seg', 'aria-pressed': 'false' }, 'Hafta');
  const resSel = h('select', { 'aria-label': 'Haftalık görünümde kaynak' },
    ctx.resources.map(r => h('option', { value: r.id }, `${r.name}${r.isActive ? '' : ' (pasif)'}`)));
  const showCancelled = h('input', { type: 'checkbox', id: 'cal-cancelled', checked: state.showCancelled });
  const body = h('div', { class: 'cal-wrap', 'aria-busy': 'true' });

  const step = () => (state.mode === 'day' ? 1 : 7);
  const go = date => { state.date = date; dateJump.value = date; load(); };

  dateJump.addEventListener('change', () => dateJump.value && go(dateJump.value));
  modeDay.addEventListener('click', () => { state.mode = 'day'; load(); });
  modeWeek.addEventListener('click', () => { state.mode = 'week'; load(); });
  resSel.addEventListener('change', () => { state.resourceId = Number(resSel.value); load(); });
  showCancelled.addEventListener('change', () => { state.showCancelled = showCancelled.checked; load(); });

  main.append(
    h('div', { class: 'page-head' },
      title,
      h('button', { type: 'button', class: 'btn btn-primary', onClick: () =>
        openCreateBooking(ctx, { date: state.date }, load) }, '+ Yeni rezervasyon')),
    h('div', { class: 'cal-bar' },
      h('div', { class: 'cal-bar-nav' },
        h('div', { class: 'btn-group' },
          h('button', { type: 'button', class: 'btn btn-ghost', 'aria-label': 'Önceki', onClick: () => go(addDays(state.date, -step())) }, '‹'),
          h('button', { type: 'button', class: 'btn btn-ghost', onClick: () => go(today()) }, 'Bugün'),
          h('button', { type: 'button', class: 'btn btn-ghost', 'aria-label': 'Sonraki', onClick: () => go(addDays(state.date, step())) }, '›')),
        dateJump,
        h('div', { class: 'segmented', role: 'group', 'aria-label': 'Görünüm' }, modeDay, modeWeek),
        resSel),
      h('label', { class: 'cal-toggle', for: 'cal-cancelled' }, showCancelled, 'İptalleri göster')),
    legend(),
    body);

  let loadSeq = 0;
  async function load() {
    const seq = ++loadSeq;
    modeDay.setAttribute('aria-pressed', String(state.mode === 'day'));
    modeWeek.setAttribute('aria-pressed', String(state.mode === 'week'));
    resSel.hidden = state.mode !== 'week';
    if (state.resourceId != null) resSel.value = String(state.resourceId);

    const from = state.mode === 'day' ? state.date : weekStart(state.date);
    const to = state.mode === 'day' ? state.date : addDays(from, 6);
    title.textContent = state.mode === 'day'
      ? fmtDate(state.date)
      : `${fmtDate(from, { weekday: false, year: false })} – ${fmtDate(to, { weekday: false })}`;

    body.setAttribute('aria-busy', 'true');
    try {
      const resourceFilter = state.mode === 'week' ? state.resourceId : '';
      const [bookingsRes, timeOffs] = await Promise.all([
        api(tenantPath(`/bookings${qs({ from, to, resourceId: resourceFilter, limit: 2000 })}`), { raw: true }),
        api(tenantPath(`/time-offs${qs({ from: `${from}T00:00:00`, to: `${addDays(to, 1)}T00:00:00` })}`))
      ]);
      if (seq !== loadSeq) return;
      if (bookingsRes.headers.get('X-Truncated')) toast('Çok fazla rezervasyon var; yalnızca ilk 2000 gösteriliyor.', 'error');
      const bookings = bookingsRes.data.filter(b => state.showCancelled || b.status !== 'Cancelled');
      draw(body, ctx, buildColumns(ctx, from, bookings), bookings, timeOffs, load);
    } catch (ex) {
      if (seq === loadSeq) body.replaceChildren(h('p', { class: 'form-error', role: 'alert' }, ex.message));
    } finally {
      if (seq === loadSeq) body.setAttribute('aria-busy', 'false');
    }
  }

  // Açık pencere yoksa takvim dakikada bir yenilenir (başka personelin eklediği rezervasyonlar görünsün).
  const timer = setInterval(() => {
    if (!body.isConnected) return clearInterval(timer);
    if (!document.querySelector('dialog[open]') && !document.hidden) load();
  }, REFRESH_MS);

  await load();
}

/** Sütunlar: gün görünümünde kaynaklar, hafta görünümünde seçili kaynağın 7 günü. */
function buildColumns(ctx, from, bookings) {
  if (state.mode === 'week') {
    const r = ctx.resource(state.resourceId);
    if (!r) return [];
    return Array.from({ length: 7 }, (_, i) => {
      const date = addDays(from, i);
      return { date, resource: r, label: `${DAY_SHORT[dayOfWeek(date)]} ${Number(date.slice(8))}`, sub: date === today() ? 'Bugün' : '' };
    });
  }
  // Pasif kaynaklar yalnızca o gün rezervasyonları varsa gösterilir.
  const used = new Set(bookings.flatMap(b => b.resources.map(x => x.resourceId)));
  return ctx.resources
    .filter(r => r.isActive || used.has(r.id))
    .map(r => ({ date: from, resource: r, label: r.name, sub: r.capacity > 1 ? `${r.type} · kapasite ${r.capacity}` : r.type }));
}

const workingIntervals = (resource, date) => resource.workingHours
  .filter(w => dayIndex(w.dayOfWeek) === dayOfWeek(date))
  .map(w => [timeToMin(w.startTime), timeToMin(w.endTime)])
  .sort((a, b) => a[0] - b[0]);

function draw(body, ctx, columns, bookings, timeOffs, reload) {
  if (!columns.length) {
    body.replaceChildren(h('p', { class: 'empty' }, 'Gösterilecek kaynak yok. Önce kaynak ekleyin.'));
    return;
  }

  // Görünür saat aralığı: çalışma saatleri ve rezervasyonları kapsayacak şekilde, tam saatlere yuvarlanmış.
  let lo = Infinity, hi = -Infinity;
  for (const c of columns) for (const [s, e] of workingIntervals(c.resource, c.date)) { lo = Math.min(lo, s); hi = Math.max(hi, e); }
  for (const b of bookings) { lo = Math.min(lo, parseLocal(b.start).min); hi = Math.max(hi, parseLocal(b.end).min || 1440); }
  if (!isFinite(lo)) { lo = 8 * 60; hi = 20 * 60; }
  lo = Math.floor(lo / 60) * 60;
  hi = Math.min(1440, Math.ceil(hi / 60) * 60);
  const y = min => `${(min - lo) * PPM}px`;

  const grid = css(h('div', { class: 'cal-grid' }), { '--cols': columns.length, '--h': `${(hi - lo) * PPM}px`, '--hour': `${60 * PPM}px` });

  // Başlık satırı
  grid.append(h('div', { class: 'cal-corner' }));
  for (const c of columns) {
    // Sütundaki (iptal edilmemiş) randevu sayısı başlıkta küçük rozet olarak görünür.
    const n = bookings.filter(b => b.status !== 'Cancelled' && b.start.slice(0, 10) === c.date
      && b.resources.some(x => x.resourceId === c.resource.id)).length;
    grid.append(h('div', { class: `cal-head${c.date === today() && state.mode === 'week' ? ' is-today' : ''}`, title: `${c.label}${c.sub ? ` · ${c.sub}` : ''}` },
      state.mode === 'day' ? avatar(c.label) : null,
      h('span', { class: 'cal-head-text' }, h('strong', {}, c.label), c.sub ? h('small', {}, c.sub) : null),
      h('span', { class: `cal-count${n ? '' : ' is-empty'}`, 'aria-label': `${n} randevu` }, String(n))));
  }

  // Saat etiketleri
  const gutter = h('div', { class: 'cal-gutter', 'aria-hidden': 'true' });
  for (let m = lo; m < hi; m += 60) gutter.append(css(h('span', {}, fmtTime(m)), { top: y(m) }));
  grid.append(gutter);

  for (const c of columns) grid.append(drawColumn(ctx, c, bookings, timeOffs, lo, hi, y, reload));
  body.replaceChildren(grid);
}

function drawColumn(ctx, c, bookings, timeOffs, lo, hi, y, reload) {
  const col = h('div', { class: 'cal-col', title: 'Boş alana tıklayarak rezervasyon ekleyin' });

  // Çalışma saati dışı: gri
  let cursor = lo;
  for (const [s, e] of [...workingIntervals(c.resource, c.date), [hi, hi]]) {
    if (s > cursor) col.append(css(h('div', { class: 'cal-off', 'aria-hidden': 'true' }), { top: y(cursor), height: `${(Math.min(s, hi) - cursor) * PPM}px` }));
    cursor = Math.max(cursor, e);
  }

  // Kapalı dönemler (kaynağa özel veya işletme geneli)
  for (const t of timeOffs) {
    if (t.resourceId != null && t.resourceId !== c.resource.id) continue;
    const s = parseLocal(t.start), e = parseLocal(t.end);
    if (s.date > c.date || e.date < c.date || (e.date === c.date && e.min === 0)) continue;
    const from = Math.max(lo, s.date < c.date ? 0 : s.min);
    const to = Math.min(hi, e.date > c.date ? 1440 : e.min);
    if (to <= from) continue;
    col.append(css(h('div', { class: 'cal-timeoff' }, h('span', {}, t.reason || (t.resourceId == null ? 'İşletme kapalı' : 'Kapalı'))),
      { top: y(from), height: `${(to - from) * PPM}px` }));
  }

  // Rezervasyonlar: üst üste binenler yan yana şeritlere yerleşir (kapasiteli kaynaklar).
  const items = bookings
    .filter(b => b.start.startsWith(c.date) && b.resources.some(r => r.resourceId === c.resource.id))
    .map(b => ({ b, s: parseLocal(b.start).min, e: parseLocal(b.end).min || 1440 }));
  layoutLanes(items);
  for (const it of items) col.append(eventBlock(it, c.resource.id, y, reload, ctx));

  // Şu an çizgisi
  if (c.date === today()) {
    const now = nowMinutes();
    if (now >= lo && now <= hi) col.append(css(h('div', { class: 'cal-now', 'aria-hidden': 'true' }), { top: y(now) }));
  }

  // Boş alana tıklayınca o saate rezervasyon ekle
  col.addEventListener('click', e => {
    if (e.target.closest('.cal-event')) return;
    const rect = col.getBoundingClientRect();
    const min = Math.floor((lo + (e.clientY - rect.top) / PPM) / SNAP) * SNAP;
    openCreateBooking(ctx, { date: c.date, min, resourceId: c.resource.id }, reload);
  });
  return col;
}

function eventBlock({ b, s, e, lane, lanes }, resourceId, y, reload, ctx) {
  const qty = b.resources.find(r => r.resourceId === resourceId)?.quantity ?? 1;
  const label = `${fmtTime(s)}–${fmtTime(e)} ${b.customerName}, ${b.serviceName}, ${STATUS[b.status]?.label ?? b.status}`;
  const height = Math.max(20, (e - s) * PPM - 2);
  // Kısa bloklarda (ör. 20 dk) üç satır sığmaz: saat, ad ve hizmet tek satırda gösterilir.
  const compact = height < 56 ? ' is-compact' : '';
  const el = h('button', { type: 'button', class: `cal-event${compact} ${STATUS[b.status]?.cls ?? ''}`, 'aria-label': label, title: label },
    h('span', { class: 'ev-time' }, `${fmtTime(s)}–${fmtTime(e)}`),
    h('span', { class: 'ev-name' }, b.customerName),
    h('span', { class: 'ev-svc' }, b.serviceName, qty > 1 ? ` · ${qty} birim` : ''));
  css(el, {
    top: y(s),
    height: `${height}px`,
    left: `calc(${(lane / lanes) * 100}% + 2px)`,
    width: `calc(${100 / lanes}% - 4px)`
  });
  el.addEventListener('click', () => openBookingDetail(b, reload, ctx));
  return el;
}

/** Çakışan rezervasyon kümelerinde her öğeye şerit (lane) atar; küme içindeki şerit sayısı genişliği belirler. */
export function layoutLanes(items) {
  items.sort((a, b) => a.s - b.s || a.e - b.e);
  let cluster = [], laneEnds = [], clusterEnd = -1;
  const flush = () => { for (const it of cluster) it.lanes = laneEnds.length; cluster = []; laneEnds = []; };
  for (const it of items) {
    if (it.s >= clusterEnd) flush();
    let lane = laneEnds.findIndex(end => end <= it.s);
    if (lane === -1) { lane = laneEnds.length; laneEnds.push(it.e); } else laneEnds[lane] = it.e;
    it.lane = lane;
    cluster.push(it);
    clusterEnd = Math.max(clusterEnd, it.e);
  }
  flush();
  return items;
}

function legend() {
  return h('ul', { class: 'legend', 'aria-label': 'Renk açıklaması' },
    Object.values(STATUS).map(s => h('li', {}, h('span', { class: `swatch ${s.cls}` }), s.label)),
    h('li', {}, h('span', { class: 'swatch sw-off' }), 'Çalışma saati dışı'),
    h('li', {}, h('span', { class: 'swatch sw-timeoff' }), 'Kapalı dönem'));
}
