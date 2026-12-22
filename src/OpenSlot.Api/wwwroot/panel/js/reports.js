// Raporlar: kaynak doluluğu (RAP-01), iptal ve gelmeme oranları (RAP-02), gün × saat yoğunluğu (RAP-03),
// CSV dışa aktarım (RAP-04), ciro (RAP-05, yalnızca işletme sahibi).
// Grafikler saf HTML/CSS: boyutlar CSSOM ile atanır (CSP satır içi stile izin vermez).
import { api, tenantPath, qs, download } from './api.js';
import { h, replace, css, toast, avatar } from './dom.js';
import { today, addDays, fmtDate, fmtDateTime, DAY_SHORT, DAY_NAMES, pad } from './time.js';
import { stars } from './booking-modals.js';
import { icon } from './icons.js';
import { proNotice } from './plan.js';

const pct = new Intl.NumberFormat('tr-TR', { style: 'percent', maximumFractionDigits: 0 });
const num = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 1 });
const avg = new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const fmtPct = v => v == null ? '—' : pct.format(v);
const hours = min => num.format(min / 60);

const PRESETS = [
  ['last7', 'Son 7 gün', t => [addDays(t, -6), t]],
  ['last30', 'Son 30 gün', t => [addDays(t, -29), t]],
  ['last90', 'Son 90 gün', t => [addDays(t, -89), t]],
  ['thisMonth', 'Bu ay', t => [t.slice(0, 8) + '01', t]],
  ['lastMonth', 'Geçen ay', t => { const end = addDays(t.slice(0, 8) + '01', -1); return [end.slice(0, 8) + '01', end]; }],
  ['next14', 'Önümüzdeki 14 gün', t => [t, addDays(t, 13)]],
  ['custom', 'Özel aralık', null]
];

const EXPORTS = [
  ['resources', 'Kaynak doluluğu'],
  ['daily', 'Günlük doluluk'],
  ['services', 'İptal ve gelmeme (hizmete göre)'],
  ['revenue', 'Ciro (hizmete göre)', true],
  ['bookings', 'Rezervasyon listesi']
];

const view = { preset: 'last30', from: null, to: null, typeId: null };

/** Ücretsiz pakette: raporların yerine Pro kutusu; müşteri puanları ve kendi rezervasyon listesini indirme açık kalır. */
async function renderLocked(main, ctx) {
  const list = h('button', { class: 'btn btn-ghost', type: 'button', onClick: async () => {
    try { await download(tenantPath(`/reports/export${qs({ kind: 'bookings', from: addDays(today(), -89), to: today() })}`)); }
    catch (ex) { toast(ex.message, 'error'); }
  } }, icon('download', 'icon icon-sm'), 'Son 90 günün rezervasyonlarını indir (CSV)');
  main.append(h('div', { class: 'page-head' }, h('h1', {}, 'Raporlar'), list),
    proNotice(ctx, 'Raporlar Pro paketinde', 'Doluluk, iptal ve gelmeme oranları, yoğun saatler ve ciro Pro\'da açılır. Veriniz birikmeye devam ediyor; geçtiğinizde geçmiş dönemleri de görürsünüz.'),
    reviewSection(await api(tenantPath('/reviews?limit=30'))));
}

export async function renderReports(main, ctx) {
  if (!ctx.isPro) return renderLocked(main, ctx);
  // Ciro yalnızca işletme sahibine (ve platform yöneticisine); personel doluluk ve oranları görür.
  const showRevenue = ctx.canEdit;
  const preset = h('select', { 'aria-label': 'Tarih aralığı' }, PRESETS.map(([k, l]) => h('option', { value: k }, l)));
  preset.value = view.preset;
  const from = h('input', { type: 'date', 'aria-label': 'Başlangıç' });
  const to = h('input', { type: 'date', 'aria-label': 'Bitiş' });
  const body = h('div', { class: 'report', 'aria-live': 'polite' });

  const applyPreset = () => {
    const p = PRESETS.find(([k]) => k === view.preset);
    if (p?.[2]) [view.from, view.to] = p[2](today());
    from.value = view.from; to.value = view.to;
  };
  applyPreset();

  preset.addEventListener('change', () => { view.preset = preset.value; if (view.preset !== 'custom') { applyPreset(); load(); } });
  for (const input of [from, to]) input.addEventListener('change', () => {
    if (!from.value || !to.value) return;
    view.preset = 'custom'; preset.value = 'custom';
    view.from = from.value; view.to = to.value;
    load();
  });

  // RAP-04: seçili tarih aralığı için CSV (Excel'de doğrudan açılır).
  const exportSel = h('select', { 'aria-label': 'CSV olarak indir' },
    h('option', { value: '' }, 'CSV indir…'),
    EXPORTS.filter(([, , ownerOnly]) => showRevenue || !ownerOnly).map(([k, l]) => h('option', { value: k }, l)));
  exportSel.addEventListener('change', async () => {
    const kind = exportSel.value;
    if (!kind) return;
    exportSel.disabled = true;
    try { await download(tenantPath(`/reports/export${qs({ kind, from: view.from, to: view.to })}`)); }
    catch (ex) { toast(ex.message, 'error'); }
    finally { exportSel.value = ''; exportSel.disabled = false; }
  });

  // Sık kullanılan aralıklar tek tıkla seçilir; diğerleri (ve özel aralık) açılır listede kalır.
  const QUICK = ['last7', 'last30', 'thisMonth', 'lastMonth'];
  const chips = QUICK.map(k => h('button', { class: 'rep-chip', type: 'button', 'aria-pressed': String(view.preset === k), dataset: { key: k },
    onClick: () => { view.preset = k; preset.value = k; applyPreset(); syncChips(); load(); } }, PRESETS.find(([x]) => x === k)[1]));
  const syncChips = () => chips.forEach(c => c.setAttribute('aria-pressed', String(c.dataset.key === view.preset)));
  preset.addEventListener('change', syncChips);
  for (const input of [from, to]) input.addEventListener('change', syncChips);

  main.append(
    h('div', { class: 'page-head' }, h('h1', {}, 'Raporlar'), h('label', { class: 'rep-export' }, icon('download', 'icon icon-sm'), exportSel)),
    h('div', { class: 'rep-filter' },
      h('div', { class: 'rep-chips', role: 'group', 'aria-label': 'Hazır tarih aralıkları' }, chips),
      h('div', { class: 'rep-range' }, icon('calendar', 'icon icon-sm'), preset, from, h('span', { class: 'muted' }, '–'), to)),
    body);

  let req = 0;
  async function load() {
    const mine = ++req;
    body.setAttribute('aria-busy', 'true');
    try {
      const q = qs({ from: view.from, to: view.to });
      const [occ, act, reviews, revenue] = await Promise.all([
        api(tenantPath(`/reports/occupancy${q}`)),
        api(tenantPath(`/reports/activity${q}`)),
        api(tenantPath('/reviews?limit=30')),
        showRevenue ? api(tenantPath(`/reports/revenue${q}`)) : null]);
      if (mine !== req) return;
      replace(body, render(occ, act, reviews, revenue));
    } catch (ex) {
      if (mine === req) replace(body, h('p', { class: 'form-error' }, ex.message));
    } finally {
      if (mine === req) body.removeAttribute('aria-busy');
    }
  }

  await load();
}

function render(occ, act, reviews, revenue) {
  const t = act.totals;
  const tile = (label, value, sub, cls = '', ico = null) => h('div', { class: `stat ${cls}` },
    ico ? h('span', { class: 'stat-icon', 'aria-hidden': 'true' }, icon(ico)) : null,
    h('strong', {}, value), h('span', {}, label), sub ? h('small', {}, sub) : null);

  const kpis = h('div', { class: 'stats' },
    tile('Rezervasyon', String(t.total), t.confirmed ? `${t.confirmed} onaylı bekliyor` : null, 'stat-info', 'calendar'),
    occ.types.map(x => {
      // Kapasiteli kaynakta süre birim ile çarpılır (20 çift krampon × 1 saat = 20 birim-saat).
      const unit = occ.resources.some(r => r.typeId === x.id && r.capacity > 1) ? 'birim-saat' : 'saat';
      return tile(`${x.name} doluluğu`, fmtPct(x.rate), `${hours(x.bookedMinutes)} / ${hours(x.availableMinutes)} ${unit}`, '', 'gauge');
    }),
    tile('İptal oranı', fmtPct(t.cancelRate), `${t.cancelled} iptal`, '', 'ban'),
    tile('Gelmeme oranı', fmtPct(t.noShowRate), `${t.noShow} / ${t.completed + t.noShow} sonuçlanan`, t.noShowRate > 0.1 ? 'stat-warn' : '', 'userx'),
    tile('Müşteri puanı', reviews.average != null ? avg.format(reviews.average) : '—',
      reviews.count ? `${reviews.count} değerlendirme` : 'Henüz değerlendirme yok', '', 'star'));

  return [
    kpis,
    revenue ? revenueSection(revenue) : null,
    h('div', { class: 'report-grid' },
      h('section', { class: 'card' }, h('h2', {}, 'Kaynak doluluğu'),
        h('p', { class: 'hint' }, 'Dolu süre / çalışma süresi (kapalı dönemler düşülür). Kapasiteli kaynakta birim × saat üzerinden (20 kişilik salonda 5 kişi = %25). İptaller sayılmaz.'),
        resourceBars(occ.resources)),
      h('section', { class: 'card' }, dailyChart(occ))),
    h('section', { class: 'card' }, h('h2', {}, 'Yoğunluk: gün × saat'),
      h('p', { class: 'hint' }, 'Hücre, o gün ve saatte ortalama kaç rezervasyonun sürdüğünü gösterir. Koyu = yoğun.'),
      heatmap(act.heatmap)),
    h('section', { class: 'card' }, h('h2', {}, 'İptal ve gelmeme (hizmete göre)'),
      h('p', { class: 'hint' }, 'İptal oranı tüm rezervasyonlara, gelmeme oranı sonucu işaretlenenlere (geldi + gelmedi) göre.'),
      statusTable(act)),
    reviewSection(reviews)
  ];
}

// ---------------------------------------------------------------- RAP-05: ciro
function revenueSection(r) {
  const money = v => {
    try { return new Intl.NumberFormat('tr-TR', { style: 'currency', currency: r.currency, maximumFractionDigits: 0 }).format(v); }
    catch { return `${num.format(v)} ${r.currency}`; }
  };
  const t = r.totals;
  const change = r.change == null
    ? (r.previousTotal === 0 && t.total > 0 ? 'Önceki dönemde ciro yok' : null)
    : h('span', { class: r.change >= 0 ? 'trend-up' : 'trend-down' },
        `${r.change >= 0 ? '▲' : '▼'} ${pct.format(Math.abs(r.change))} önceki döneme göre`);
  const tile = (label, value, sub, cls = '', ico = null) => h('div', { class: `stat ${cls}` },
    ico ? h('span', { class: 'stat-icon', 'aria-hidden': 'true' }, icon(ico)) : null,
    h('strong', {}, value), h('span', {}, label), sub ? h('small', {}, sub) : null);

  const tiles = h('div', { class: 'stats revenue-stats' },
    tile('Toplam ciro', money(t.total), change, 'stat-info', 'wallet'),
    tile('Gerçekleşen randevular', money(t.realized), `${t.completedPaid} randevu${t.averageTicket != null ? ` · ort. ${money(t.averageTicket)}` : ''}`, 'stat-ok', 'check'),
    tile('Paket satışı', money(t.packageSales), t.packagesSold ? `${t.packagesSold} paket · ${t.packageSessionsUsed} seans kullanıldı` : `${t.packageSessionsUsed} seans kullanıldı`, '', 'package'),
    tile('Beklenen', money(t.expected), 'Onaylı, henüz sonuçlanmamış', '', 'hourglass'),
    tile('Gelmeme kaybı', money(t.noShowLoss), t.cancelledValue ? `İptal edilen: ${money(t.cancelledValue)}` : null, t.noShowLoss > 0 ? 'stat-warn' : '', 'userx'));

  const notes = [
    'Ciro, “Geldi” işaretlenen randevuların rezervasyon anındaki fiyatıdır. Paketten kullanılan seanslar ciroya ayrıca girmez; paketin fiyatı satıldığı gün sayılır.',
    t.completedUnpriced ? ` Fiyatı girilmemiş hizmetlerden ${t.completedUnpriced} randevu ciroya katılamadı (Hizmetler'den fiyat ekleyebilirsiniz).` : ''
  ].join('');

  return h('section', { class: 'card revenue' },
    h('div', { class: 'page-head' }, h('h2', {}, 'Ciro'), h('span', { class: 'muted' }, 'Yalnızca işletme sahibi görür')),
    tiles,
    h('p', { class: 'hint' }, notes),
    h('div', { class: 'report-grid' },
      h('div', {}, h('h3', { class: 'section-title' }, 'Günlük ciro'), revenueChart(r.daily, money)),
      h('div', {}, h('h3', { class: 'section-title' }, 'Hizmete göre'), revenueTable(r, money))));
}

function revenueChart(daily, money) {
  const value = d => d.realized + d.packageSales;
  const max = Math.max(...daily.map(d => Math.max(value(d), d.expected)), 0);
  if (!max) return h('p', { class: 'empty' }, 'Bu aralıkta ciro yok.');
  const every = Math.ceil(daily.length / 10);
  const todayStr = today();
  const cols = daily.map((d, i) => {
    const future = d.date > todayStr || (value(d) === 0 && d.expected > 0);
    const v = future ? d.expected : value(d);
    const label = `${fmtDate(d.date, { year: false })}: ${money(value(d))}` +
      (d.packageSales ? ` (paket ${money(d.packageSales)})` : '') + (d.expected ? ` · beklenen ${money(d.expected)}` : '');
    return h('div', { class: 'col', title: label, 'aria-label': label, role: 'img' },
      v ? css(h('span', { class: `col-bar${future ? ' is-future' : ''}` }), { '--v': String(v / max) }) : h('span', { class: 'col-closed' }),
      h('span', { class: 'col-x' }, i % every === 0 ? `${Number(d.date.slice(8))}.${d.date.slice(5, 7)}` : ''));
  });
  const table = h('table', { class: 'table' },
    h('thead', {}, h('tr', {}, ['Tarih', 'Ciro', 'Paket satışı', 'Beklenen'].map((x, i) => h('th', { scope: 'col', class: i ? 'num' : '' }, x)))),
    h('tbody', {}, daily.map(d => h('tr', {}, h('td', {}, fmtDate(d.date)),
      [value(d), d.packageSales, d.expected].map(v => h('td', { class: 'num' }, money(v)))))));
  return [
    h('div', { class: 'col-chart' },
      h('div', { class: 'col-y', 'aria-hidden': 'true' }, [money(max), money(max / 2), money(0)].map(x => h('span', {}, x))),
      h('div', { class: 'col-plot' }, cols)),
    h('p', { class: 'hint' }, 'Açık renkli sütunlar beklenen ciro (henüz sonuçlanmamış randevular).'),
    h('details', { class: 'table-details' }, h('summary', {}, 'Tablo olarak göster'), h('div', { class: 'table-wrap' }, table))
  ];
}

function revenueTable(r, money) {
  if (!r.services.length) return h('p', { class: 'empty' }, 'Bu aralıkta sonuçlanan randevu yok.');
  const t = r.totals;
  return h('div', { class: 'table-wrap' }, h('table', { class: 'table' },
    h('thead', {}, h('tr', {}, ['Hizmet', 'Geldi', 'Ciro', 'Gelmeme kaybı', 'Beklenen']
      .map((x, i) => h('th', { scope: 'col', class: i ? 'num' : '' }, x)))),
    h('tbody', {}, r.services.map(x => h('tr', {},
      h('td', {}, x.name, x.packageSessions ? h('small', { class: 'muted' }, ` · ${x.packageSessions} paket seansı`) : null),
      h('td', { class: 'num' }, String(x.completed)),
      h('td', { class: 'num' }, money(x.realized)),
      h('td', { class: 'num' }, x.noShowLoss ? h('span', { class: 'chip st-noshow' }, money(x.noShowLoss)) : money(0)),
      h('td', { class: 'num' }, money(x.expected))))),
    h('tfoot', {},
      t.packageSales ? h('tr', {}, h('td', {}, `Paket satışı (${t.packagesSold})`), h('td', {}), h('td', { class: 'num' }, money(t.packageSales)),
        h('td', {}), h('td', {})) : null,
      h('tr', { class: 'row-total' }, h('td', {}, h('strong', {}, 'Toplam')), h('td', { class: 'num' }, String(t.completedPaid + t.completedUnpriced)),
        h('td', { class: 'num' }, h('strong', {}, money(t.total))), h('td', { class: 'num' }, money(t.noShowLoss)),
        h('td', { class: 'num' }, money(t.expected))))));
}

// ---------------------------------------------------------------- DEĞ-01: müşteri değerlendirmeleri (tüm zamanlar)
function reviewSection(r) {
  const head = h('div', { class: 'page-head' }, h('h2', {}, 'Müşteri değerlendirmeleri'), h('span', { class: 'muted' }, 'Tüm zamanlar'));
  if (!r.count) return h('section', { class: 'card' }, head,
    h('p', { class: 'empty' }, 'Henüz değerlendirme yok. Randevu bittikten yarım saat sonra müşteriye 1–5 yıldızlık değerlendirme bağlantısı gider (Ayarlar → Bildirimler).'));
  const max = Math.max(...r.distribution, 1);
  const dist = h('div', { class: 'review-dist' }, [5, 4, 3, 2, 1].map(n => {
    const c = r.distribution[n - 1];
    return h('div', { class: 'review-dist-row' },
      h('span', { class: 'review-dist-label' }, `${n} ★`),
      h('span', { class: 'hbar-track' }, css(h('span', { class: 'hbar-fill' }), { '--v': String(c / max) })),
      h('span', { class: 'review-dist-count' }, String(c)));
  }));
  const summary = h('div', { class: 'review-summary' },
    h('div', { class: 'review-score' }, h('strong', {}, avg.format(r.average)), stars(Math.round(r.average)),
      h('span', { class: 'muted' }, `${r.count} değerlendirme`)),
    dist);
  const items = h('ul', { class: 'review-list' }, r.items.map(x => h('li', { class: 'review-item' },
    h('div', { class: 'review-item-head' }, stars(x.rating), h('strong', {}, x.customerName),
      h('span', { class: 'muted' }, `${x.serviceName} · ${fmtDateTime(x.start)}`)),
    x.comment ? h('p', {}, x.comment) : h('p', { class: 'muted' }, 'Yorum yazılmadı.'))));
  return h('section', { class: 'card' }, head, summary, h('h3', { class: 'section-title' }, 'Son yorumlar'), items);
}

// ---------------------------------------------------------------- RAP-01: kaynak başına yatay çubuk
function resourceBars(rows) {
  if (!rows.length) return h('p', { class: 'empty' }, 'Kaynak yok.');
  return h('div', { class: 'hbars rep-bars', role: 'list' }, rows.map(r => {
    const fill = css(h('span', { class: 'hbar-fill' }), { '--v': String(Math.min(1, r.rate ?? 0)) });
    return h('div', { class: `hbar${r.isActive ? '' : ' is-inactive'}`, role: 'listitem',
      title: `${r.name}: ${fmtPct(r.rate)} · ${hours(r.bookedMinutes)} / ${hours(r.availableMinutes)} ${r.capacity > 1 ? 'birim-saat' : 'saat'} dolu` },
      avatar(r.name),
      h('span', { class: 'hbar-label' }, h('strong', {}, r.name),
        h('small', {}, r.capacity > 1 ? `${r.typeName} · kapasite ${r.capacity}` : r.typeName)),
      h('span', { class: 'hbar-track' }, fill),
      h('span', { class: `hbar-value${(r.rate ?? 0) >= 0.75 ? ' is-high' : ''}` }, fmtPct(r.rate)));
  }));
}

// ---------------------------------------------------------------- RAP-01: günlük doluluk (seçilen tür)
function dailyChart(occ) {
  const wrap = h('div', {});
  if (!occ.types.length) return [h('h2', {}, 'Günlük doluluk'), h('p', { class: 'empty' }, 'Kaynak yok.')];
  if (!occ.types.some(x => x.id === view.typeId)) view.typeId = occ.types[0].id;

  const select = occ.types.length > 1
    ? h('select', { 'aria-label': 'Kaynak türü' }, occ.types.map(x => h('option', { value: x.id }, x.name)))
    : null;
  if (select) {
    select.value = String(view.typeId);
    select.addEventListener('change', () => { view.typeId = Number(select.value); draw(); });
  }

  function draw() {
    const typeName = occ.types.find(x => x.id === view.typeId)?.name ?? '';
    const points = occ.daily.map(d => ({ date: d.date, bookings: d.bookings, rate: d.types.find(x => x.typeId === view.typeId)?.rate ?? null }));
    const every = Math.ceil(points.length / 10);
    const todayStr = today();

    const cols = points.map((p, i) => {
      const label = `${fmtDate(p.date, { year: false })}: ${p.rate == null ? 'kapalı' : `${fmtPct(p.rate)} dolu`} · ${p.bookings} rezervasyon`;
      const bar = p.rate == null
        ? h('span', { class: 'col-closed' })
        : css(h('span', { class: `col-bar${p.date > todayStr ? ' is-future' : ''}` }), { '--v': String(Math.min(1, p.rate)) });
      return h('div', { class: 'col', title: label, 'aria-label': label, role: 'img' }, bar,
        h('span', { class: 'col-x' }, i % every === 0 ? `${Number(p.date.slice(8))}.${p.date.slice(5, 7)}` : ''));
    });

    const table = h('table', { class: 'table' },
      h('thead', {}, h('tr', {}, ['Tarih', `${typeName} doluluğu`, 'Rezervasyon'].map(x => h('th', { scope: 'col' }, x)))),
      h('tbody', {}, points.map(p => h('tr', {}, h('td', {}, fmtDate(p.date)), h('td', {}, p.rate == null ? 'Kapalı' : fmtPct(p.rate)),
        h('td', {}, String(p.bookings))))));

    replace(wrap,
      h('div', { class: 'col-chart' },
        h('div', { class: 'col-y', 'aria-hidden': 'true' }, ['%100', '%50', '%0'].map(x => h('span', {}, x))),
        h('div', { class: 'col-plot' }, cols)),
      h('p', { class: 'hint' }, 'Açık renkli sütunlar ileri tarih (şimdiye kadar alınan rezervasyonlar). Boş günler kapalı.'),
      h('details', { class: 'table-details' }, h('summary', {}, 'Tablo olarak göster'), h('div', { class: 'table-wrap' }, table)));
  }
  draw();

  return [h('div', { class: 'page-head' }, h('h2', {}, 'Günlük doluluk'), select), wrap];
}

// ---------------------------------------------------------------- RAP-03: ısı haritası (Pzt..Paz × saat)
function heatmap(grid) {
  const active = grid.flatMap(row => row.map((v, hIdx) => v > 0 ? hIdx : null)).filter(x => x != null);
  if (!active.length) return h('p', { class: 'empty' }, 'Bu aralıkta rezervasyon yok.');
  const first = Math.min(...active), last = Math.max(...active);
  const max = Math.max(...grid.flat());
  const hoursRange = Array.from({ length: last - first + 1 }, (_, i) => first + i);
  const dayName = i => DAY_NAMES[(i + 1) % 7];

  const head = h('div', { class: 'heat-row heat-head', 'aria-hidden': 'true' }, h('span', {}),
    hoursRange.map(hr => h('span', { class: 'heat-x' }, pad(hr))));
  const rows = grid.map((row, d) => h('div', { class: 'heat-row' },
    h('span', { class: 'heat-y' }, DAY_SHORT[(d + 1) % 7]),
    hoursRange.map(hr => {
      const v = row[hr];
      const label = `${dayName(d)} ${pad(hr)}:00–${pad(hr + 1)}:00 · ortalama ${num.format(v)} rezervasyon`;
      return css(h('span', { class: `heat-cell${v > 0 ? '' : ' is-zero'}`, title: label, 'aria-label': label, role: 'img' }),
        { '--v': String(max ? v / max : 0) });
    })));
  css(head, { '--cols': String(hoursRange.length) });
  for (const r of rows) css(r, { '--cols': String(hoursRange.length) });

  return [
    h('div', { class: 'heatmap' }, head, rows),
    h('div', { class: 'heat-legend' }, h('span', {}, 'Az'), h('span', { class: 'heat-scale', 'aria-hidden': 'true' }),
      h('span', {}, `Çok (en yoğun: ortalama ${num.format(max)})`))
  ];
}

// ---------------------------------------------------------------- RAP-02: durumlar ve oranlar
function statusTable(act) {
  const row = (c, strong = false) => h('tr', { class: strong ? 'row-total' : '' },
    h('td', {}, strong ? h('strong', {}, c.name) : c.name),
    [c.total, c.completed, c.noShow, c.cancelled, c.confirmed].map(v => h('td', { class: 'num' }, String(v))),
    h('td', { class: 'num' }, fmtPct(c.cancelRate)),
    h('td', { class: 'num' }, c.noShowRate > 0.1 ? h('span', { class: 'chip st-noshow' }, fmtPct(c.noShowRate)) : fmtPct(c.noShowRate)));
  if (!act.services.length) return h('p', { class: 'empty' }, 'Bu aralıkta rezervasyon yok.');
  return h('div', { class: 'table-wrap' }, h('table', { class: 'table' },
    h('thead', {}, h('tr', {}, ['Hizmet', 'Rezervasyon', 'Geldi', 'Gelmedi', 'İptal', 'Onaylı', 'İptal oranı', 'Gelmeme oranı']
      .map((x, i) => h('th', { scope: 'col', class: i ? 'num' : '' }, x)))),
    h('tbody', {}, act.services.map(c => row(c))),
    h('tfoot', {}, row(act.totals, true))));
}
