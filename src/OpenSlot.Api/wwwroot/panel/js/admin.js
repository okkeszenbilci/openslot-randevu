// Platform konsolu: yalnızca platform yöneticisi. Tüm işletmeler, kullanıcılar, bekleyen kayıtlar ve denetim kaydı;
// herhangi bir işletmenin paneline tek tıkla girilir. İşletme paneline bağımlı işlevler (giriş, çıkış, işletme açma)
// app.js'ten parametre olarak gelir (döngüsel içe aktarma olmasın).
import { api, getSession } from './api.js';
import { h, css, toast, busy, openModal, field, errorBox, confirmButton } from './dom.js';
import { icon, SECTOR_LABELS } from './icons.js';
import { fmtUtc } from './time.js';

const ROUTES = [
  ['', 'Genel bakış', 'chart', renderOverview],
  ['isletmeler', 'İşletmeler', 'building', renderTenants],
  ['kullanicilar', 'Kullanıcılar', 'users', renderUsers],
  ['kayitlar', 'Kayıt istekleri', 'inbox', renderSignups],
  ['denetim', 'Denetim kaydı', 'shield', renderAudit]
];
const ROLE_LABELS = { Owner: 'İşletme sahibi', Staff: 'Personel', PlatformAdmin: 'Platform yöneticisi' };
const num = new Intl.NumberFormat('tr-TR');
const dayFmt = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'short' });
const sectorOf = theme => SECTOR_LABELS[theme] ?? 'Genel';

let app, main, navEl, pendingBadge;

/** Konsolu çizer. deps: { root, logout, enterTenant(tenant), openCreateTenant() } */
export function renderAdmin(deps) {
  app = deps;
  const s = getSession();
  document.documentElement.dataset.theme = 'modern';
  const initials = s.user.name.split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0].toLocaleUpperCase('tr')).join('');
  pendingBadge = h('span', { class: 'nav-badge', hidden: true });
  navEl = h('nav', { class: 'nav', 'aria-label': 'Konsol menüsü' },
    h('div', { class: 'nav-group' },
      h('p', { class: 'nav-title' }, 'Platform'),
      ROUTES.map(([key, title, ic]) => h('a', { href: `#/admin${key ? `/${key}` : ''}`, dataset: { route: key }, onClick: closeDrawer },
        icon(ic), h('span', {}, title), key === 'kayitlar' ? pendingBadge : null))));

  const sidebar = h('aside', { class: 'sidebar admin-side', id: 'sidebar' },
    h('div', { class: 'side-head' },
      h('div', { class: 'brand' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('button', { class: 'side-action side-close', type: 'button', 'aria-label': 'Menüyü kapat', onClick: closeDrawer }, icon('close'))),
    h('div', { class: 'side-tenant admin-badge' },
      h('span', { class: 'tenant-emblem', 'aria-hidden': 'true' }, icon('shield')),
      h('span', { class: 'side-tenant-text' }, h('strong', { class: 'tenant-name' }, 'Platform konsolu'), h('small', { class: 'tenant-sector' }, 'Tüm işletmeler'))),
    navEl,
    h('div', { class: 'side-user' },
      h('span', { class: 'avatar', 'aria-hidden': 'true' }, initials || '?'),
      h('span', { class: 'user-name' }, h('strong', {}, s.user.name), h('small', {}, 'Platform yöneticisi')),
      h('button', { class: 'side-action', type: 'button', title: 'Çıkış yap', 'aria-label': 'Çıkış yap', onClick: app.logout }, icon('logout'))));

  const menuBtn = h('button', { class: 'side-action', type: 'button', 'aria-label': 'Menüyü aç', 'aria-controls': 'sidebar', onClick: () => document.body.classList.add('nav-open') }, icon('menu'));
  main = h('main', { class: 'content admin-content', id: 'main', tabindex: '-1' });
  app.root.replaceChildren(
    h('a', { class: 'skip-link', href: '#main' }, 'İçeriğe geç'),
    h('div', { class: 'shell' }, sidebar, h('div', { class: 'scrim', onClick: closeDrawer }),
      h('div', { class: 'main-col' },
        h('header', { class: 'mobile-bar' }, menuBtn, h('div', { class: 'brand' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
          h('span', { class: 'tenant-name' }, 'Platform konsolu')),
        main)));
  sidebar.addEventListener('keydown', e => { if (e.key === 'Escape') closeDrawer(); });
  if (!location.hash.startsWith('#/admin')) history.replaceState(null, '', '#/admin');
  refreshPendingBadge();
  adminRoute();
}

function closeDrawer() { document.body.classList.remove('nav-open'); }

/** #/admin[/sayfa[/id]] adresini çözer. Konsol çizilmemişse false döner. */
export function adminRoute() {
  if (!main?.isConnected) return false;
  const [, , page = '', arg] = location.hash.split('?')[0].split('/');
  const params = new URLSearchParams(location.hash.split('?')[1] ?? '');
  const navKey = page === 'isletme' ? 'isletmeler' : page;
  for (const a of navEl.querySelectorAll('a')) {
    if (a.dataset.route === navKey) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current');
  }
  const entry = ROUTES.find(r => r[0] === page);
  const render = page === 'isletme' && arg ? () => renderTenantDetail(Number(arg)) : (entry?.[3] ?? renderOverview);
  document.title = `${page === 'isletme' ? 'İşletme' : entry?.[1] ?? 'Genel bakış'} · Platform konsolu · OpenSlot`;
  main.replaceChildren(h('div', { class: 'admin-loading', 'aria-busy': 'true' }, 'Yükleniyor…'));
  Promise.resolve(render(params)).catch(ex => {
    main.replaceChildren(h('div', { class: 'callout callout-danger', role: 'alert' }, ex.message));
  });
  main.focus({ preventScroll: true });
  scrollTo(0, 0);
  return true;
}

async function refreshPendingBadge() {
  try {
    const list = await api('/api/admin/signups');
    pendingBadge.textContent = String(list.length);
    pendingBadge.hidden = list.length === 0;
  } catch { /* rozet isteğe bağlı */ }
}

// ------------------------------------------------------------------ Ortak parçalar

const go = hash => { location.hash = hash; };

function pageHead(title, sub, ...actions) {
  return h('div', { class: 'page-head admin-head' },
    h('div', {}, h('h1', {}, title), sub ? h('p', { class: 'muted page-sub' }, sub) : null),
    actions.length ? h('div', { class: 'toolbar' }, actions) : null);
}

const newTenantBtn = () => h('button', { class: 'btn btn-primary', type: 'button', onClick: () => app.openCreateTenant() }, icon('plus', 'icon icon-sm'), 'Yeni işletme');

function stat(label, value, sub, cls = '') {
  return h('div', { class: `stat ${cls}` }, h('strong', {}, value), h('span', {}, label), sub ? h('small', {}, sub) : null);
}

/** Sektör amblemi: kutu kendi data-theme'ini taşır, böylece her işletme kendi renginde görünür. */
const emblem = (theme, size = '') => h('span', { class: `admin-emblem ${size}`, dataset: { theme: theme || 'modern' }, 'aria-hidden': 'true' },
  h('span', { class: 'tenant-emblem' }, icon(theme || 'modern')));

function rel(s) {
  if (!s) return 'hiç';
  const d = new Date(/[zZ]|[+-]\d\d:\d\d$/.test(s) ? s : `${s}Z`);
  const min = Math.round((Date.now() - d) / 60000);
  if (min < 1) return 'az önce';
  if (min < 60) return `${min} dk önce`;
  const hr = Math.round(min / 60);
  if (hr < 24) return `${hr} saat önce`;
  const day = Math.round(hr / 24);
  if (day < 30) return `${day} gün önce`;
  return fmtUtc(s).split(' ').slice(0, 3).join(' ');
}

function statusChip(t) {
  return t.suspendedAt ? h('span', { class: 'chip chip-locked', title: t.suspensionReason ?? '' }, 'Askıda') : h('span', { class: 'chip chip-active' }, 'Aktif');
}

function enterBtn(t, cls = 'btn-sm') {
  return h('button', { class: `btn btn-primary ${cls}`, type: 'button', title: `${t.name} paneline gir`, onClick: e => {
    e.stopPropagation();
    app.enterTenant({ id: t.id, name: t.name, slug: t.slug });
  } }, icon('login', 'icon icon-sm'), 'Panele gir');
}

function emptyRow(cols, text) {
  return h('tr', {}, h('td', { colspan: cols, class: 'empty' }, text));
}

function debounce(fn, ms = 250) {
  let t;
  return (...a) => { clearTimeout(t); t = setTimeout(() => fn(...a), ms); };
}

/** Kullanıcı işlemleri: kilit açma, sıfırlama bağlantısı, etkin/pasif. Bittiğinde onDone çağrılır. */
function userActions(u, onDone) {
  const me = getSession().user.id;
  const wrap = h('div', { class: 'btn-group admin-actions' });
  if (u.lockedUntil) wrap.append(h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: e => busy(e.currentTarget, async () => {
    try { await api(`/api/admin/users/${u.id}/unlock`, { method: 'POST' }); toast(`${u.name} hesabının kilidi açıldı.`, 'success'); onDone(); }
    catch (ex) { toast(ex.message, 'error'); }
  }) }, 'Kilidi aç'));
  if (u.isActive) wrap.append(h('button', { class: 'btn btn-ghost btn-sm', type: 'button', title: 'Kullanıcının e-postasına şifre sıfırlama bağlantısı gönderir',
    onClick: e => busy(e.currentTarget, async () => {
      try { const r = await api(`/api/admin/users/${u.id}/send-reset`, { method: 'POST' }); toast(`Sıfırlama bağlantısı ${r.email} adresine gönderildi.`, 'success'); }
      catch (ex) { toast(ex.message, 'error'); }
    }) }, 'Şifre bağlantısı'));
  if (u.id !== me) {
    const setActive = async (b, isActive) => busy(b, async () => {
      try { await api(`/api/admin/users/${u.id}/active`, { method: 'POST', body: { isActive } }); toast(isActive ? 'Kullanıcı etkinleştirildi.' : 'Kullanıcı pasifleştirildi; artık giriş yapamaz.', 'success'); onDone(); }
      catch (ex) { toast(ex.message, 'error'); }
    });
    wrap.append(u.isActive
      ? confirmButton('Pasifleştir', 'Emin misiniz?', b => setActive(b, false), 'btn-ghost btn-sm')
      : h('button', { class: 'btn btn-success btn-sm', type: 'button', onClick: e => setActive(e.currentTarget, true) }, 'Etkinleştir'));
  }
  return wrap;
}

function userState(u) {
  return h('span', { class: 'chips' },
    u.isActive ? h('span', { class: 'chip chip-active' }, 'Aktif') : h('span', { class: 'chip chip-inactive' }, 'Pasif'),
    u.lockedUntil ? h('span', { class: 'chip chip-locked', title: `Kilit bitişi: ${fmtUtc(u.lockedUntil)}` }, 'Kilitli') : null);
}

function activityList(items, { showTenant = true } = {}) {
  if (!items.length) return h('p', { class: 'empty' }, 'Henüz kayıtlı olay yok.');
  return h('ol', { class: 'activity' }, items.map(a => h('li', {},
    h('span', { class: `activity-dot${a.statusCode === 403 ? ' is-warn' : ''}`, 'aria-hidden': 'true' }),
    h('div', {},
      h('p', {}, h('strong', {}, a.label), showTenant && a.tenant ? h('span', { class: 'muted' }, ` · ${a.tenant}`) : null),
      h('small', { class: 'muted' }, `${a.actor || 'Sistem'} · ${rel(a.createdAt)}`)))));
}

// ------------------------------------------------------------------ Genel bakış

async function renderOverview() {
  const o = await api('/api/admin/overview');
  const active = o.tenants.total - o.tenants.suspended;

  const stats = h('div', { class: 'stats' },
    stat('İşletme', num.format(o.tenants.total), `${num.format(active)} aktif · ${num.format(o.tenants.suspended)} askıda`, 'stat-info'),
    stat('Yeni işletme (30 gün)', num.format(o.tenants.new30), 'kendi kaydı ve yönetici açtıkları'),
    stat('Rezervasyon (30 gün)', num.format(o.bookings.last30), `toplam ${num.format(o.bookings.total)}`, 'stat-ok'),
    stat('Aktif kullanıcı (30 gün)', num.format(o.users.active30), `toplam ${num.format(o.users.total)} panel kullanıcısı`),
    stat('Bekleyen kayıt', num.format(o.pendingSignups), 'e-posta doğrulaması bekliyor', o.pendingSignups ? 'stat-warn' : ''),
    stat('Kilitli hesap', num.format(o.users.locked), 'hatalı şifre denemesi', o.users.locked ? 'stat-warn' : ''));

  const maxSector = Math.max(1, ...o.sectors.map(x => x.count));
  const sectors = h('ul', { class: 'hbars' }, o.sectors.map(x => {
    const bar = h('span', { class: 'hbar-fill' });
    css(bar, { width: `${(x.count / maxSector) * 100}%` });
    return h('li', {}, emblem(x.theme, 'is-sm'), h('span', { class: 'hbar-label' }, sectorOf(x.theme)),
      h('span', { class: 'hbar-track' }, bar), h('strong', {}, num.format(x.count)));
  }));

  const tenantRow = (t, right) => h('li', {}, h('button', { class: 'rank-row', type: 'button', onClick: () => go(`#/admin/isletme/${t.id}`) },
    emblem(t.theme, 'is-sm'), h('span', { class: 'rank-name' }, t.name), right));

  main.replaceChildren(
    pageHead('Genel bakış', 'Platformdaki tüm işletmelerin özeti.', newTenantBtn()),
    stats,
    h('div', { class: 'admin-grid' },
      h('section', { class: 'card admin-span-2' },
        h('h2', { class: 'card-title' }, 'Günlük yeni rezervasyon', h('small', { class: 'muted' }, 'son 30 gün, tüm işletmeler')),
        barChart(o.bookings.daily)),
      h('section', { class: 'card' }, h('h2', { class: 'card-title' }, 'Sektörlere göre işletmeler'),
        o.sectors.length ? sectors : h('p', { class: 'empty' }, 'Henüz işletme yok.')),
      h('section', { class: 'card' }, h('h2', { class: 'card-title' }, 'En hareketli işletmeler', h('small', { class: 'muted' }, '30 gün')),
        o.topTenants.length ? h('ol', { class: 'rank' }, o.topTenants.map(t => tenantRow(t, h('strong', {}, `${num.format(t.count)} rez.`))))
          : h('p', { class: 'empty' }, 'Son 30 günde rezervasyon yok.')),
      h('section', { class: 'card' }, h('h2', { class: 'card-title' }, 'En yeni işletmeler'),
        h('ol', { class: 'rank' }, o.newestTenants.map(t => tenantRow(t, h('small', { class: 'muted' }, rel(t.createdAt)))))),
      h('section', { class: 'card admin-span-3' },
        h('div', { class: 'card-title-row' }, h('h2', { class: 'card-title' }, 'Son olaylar'), h('a', { href: '#/admin/denetim', class: 'label-link' }, 'Tümünü gör')),
        activityList(o.recentActivity))));
}

/** Tek seri sütun grafiği: ince çubuklar, üzerine gelince değer; ekran okuyucu için tablo. */
function barChart(days) {
  const max = Math.max(...days.map(d => d.count));
  const top = Math.max(4, Math.ceil(max / 4) * 4);
  const tip = h('div', { class: 'chart-tip', role: 'presentation', hidden: true });
  const bars = h('div', { class: 'chart-bars' }, days.map(d => {
    const label = `${dayFmt.format(new Date(d.date))}: ${num.format(d.count)} rezervasyon`;
    const fill = h('span', { class: 'chart-fill' });
    css(fill, { height: `${(d.count / top) * 100}%` });
    const col = h('span', { class: `chart-col${d.count ? '' : ' is-zero'}`, tabindex: '0', 'aria-label': label }, fill);
    const show = () => {
      tip.textContent = label;
      tip.hidden = false;
      const r = col.getBoundingClientRect(), p = bars.getBoundingClientRect();
      css(tip, { left: `${r.left - p.left + r.width / 2}px`, top: `${r.bottom - p.top - fill.offsetHeight - 8}px` });
    };
    col.addEventListener('mouseenter', show);
    col.addEventListener('focus', show);
    col.addEventListener('mouseleave', () => { tip.hidden = true; });
    col.addEventListener('blur', () => { tip.hidden = true; });
    return col;
  }), tip);
  const grid = h('div', { class: 'chart-grid', 'aria-hidden': 'true' }, [top, top / 2, 0].map(v => h('span', {}, num.format(v))));
  const axis = h('div', { class: 'chart-axis', 'aria-hidden': 'true' },
    [days[0], days[Math.floor(days.length / 2)], days.at(-1)].map(d => h('span', {}, dayFmt.format(new Date(d.date)))));
  const table = h('table', { class: 'sr-only' }, h('caption', {}, 'Günlük yeni rezervasyon, son 30 gün'),
    h('thead', {}, h('tr', {}, h('th', {}, 'Gün'), h('th', {}, 'Rezervasyon'))),
    h('tbody', {}, days.map(d => h('tr', {}, h('td', {}, dayFmt.format(new Date(d.date))), h('td', {}, String(d.count))))));
  return h('div', { class: 'chart' }, h('div', { class: 'chart-plot' }, grid, bars), axis, table);
}

// ------------------------------------------------------------------ İşletmeler

const tenantView = { q: '', status: 'all', sort: 'name' };

async function renderTenants() {
  const all = await api('/api/admin/tenants');
  const search = h('input', { type: 'search', placeholder: 'İşletme, kısa ad ya da sahip ara', value: tenantView.q, 'aria-label': 'İşletme ara' });
  const segs = [['all', 'Tümü'], ['active', 'Aktif'], ['suspended', 'Askıda']].map(([k, label]) =>
    h('button', { class: 'seg', type: 'button', 'aria-pressed': String(tenantView.status === k), onClick: () => { tenantView.status = k; segs.forEach(b => b.setAttribute('aria-pressed', String(b === segs.find(x => x.dataset.k === k)))); draw(); }, dataset: { k } }, label));
  const sort = h('select', { 'aria-label': 'Sırala', onChange: () => { tenantView.sort = sort.value; draw(); } },
    [['name', 'Ada göre'], ['newest', 'En yeni'], ['busy', 'En hareketli'], ['login', 'Son giriş']].map(([v, l]) => h('option', { value: v, selected: tenantView.sort === v }, l)));
  search.addEventListener('input', debounce(() => { tenantView.q = search.value.trim(); draw(); }, 150));

  const tbody = h('tbody');
  const count = h('p', { class: 'muted admin-count', 'aria-live': 'polite' });
  const counts = { all: all.length, active: all.filter(t => !t.suspendedAt).length, suspended: all.filter(t => t.suspendedAt).length };
  segs.forEach(b => b.append(h('span', { class: 'seg-count' }, String(counts[b.dataset.k]))));

  function draw() {
    const q = tenantView.q.toLocaleLowerCase('tr');
    let rows = all.filter(t => tenantView.status === 'all' || (tenantView.status === 'active') === !t.suspendedAt)
      .filter(t => !q || [t.name, t.slug, t.owner?.name, t.owner?.email, sectorOf(t.theme)].some(v => v?.toLocaleLowerCase('tr').includes(q)));
    const by = { name: (a, b) => a.name.localeCompare(b.name, 'tr'), newest: (a, b) => b.createdAt.localeCompare(a.createdAt),
      busy: (a, b) => b.bookings30 - a.bookings30, login: (a, b) => (b.lastLoginAt ?? '').localeCompare(a.lastLoginAt ?? '') };
    rows = rows.sort(by[tenantView.sort]);
    count.textContent = `${rows.length} işletme gösteriliyor`;
    tbody.replaceChildren(...(rows.length ? rows.map(t => {
      const tr = h('tr', { class: `clickable${t.suspendedAt ? ' is-muted' : ''}`, tabindex: '0', onClick: () => go(`#/admin/isletme/${t.id}`),
        onKeydown: e => { if (e.key === 'Enter' && e.target === tr) go(`#/admin/isletme/${t.id}`); } },
        h('td', {}, h('div', { class: 'tenant-cell' }, emblem(t.theme), h('div', {}, h('strong', {}, t.name), h('small', { class: 'muted mono' }, `/${t.slug}`)))),
        h('td', {}, sectorOf(t.theme)),
        h('td', {}, t.owner ? h('div', { class: 'stack' }, h('span', {}, t.owner.name), h('small', { class: 'muted' }, t.owner.email)) : h('span', { class: 'muted' }, 'Sahip yok')),
        h('td', { class: 'num' }, num.format(t.userCount)),
        h('td', { class: 'num' }, h('strong', {}, num.format(t.bookings30)), h('small', { class: 'muted' }, ` / ${num.format(t.bookingCount)}`)),
        h('td', {}, h('span', { title: t.lastLoginAt ? fmtUtc(t.lastLoginAt) : '' }, rel(t.lastLoginAt))),
        h('td', {}, statusChip(t)),
        h('td', { class: 'actions' }, enterBtn(t)));
      return tr;
    }) : [emptyRow(8, all.length ? 'Aramaya uyan işletme yok.' : 'Henüz işletme yok.')]));
  }

  main.replaceChildren(
    pageHead('İşletmeler', 'Kayıtlı tüm işletmeler. Bir satıra tıklayarak ayrıntıları açın; "Panele gir" ile işletmenin panelini yönetin.', newTenantBtn()),
    h('div', { class: 'toolbar admin-toolbar' },
      h('label', { class: 'search-box' }, icon('search'), search),
      h('div', { class: 'segmented', role: 'group', 'aria-label': 'Durum' }, segs), sort),
    count,
    h('div', { class: 'table-wrap' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['İşletme', 'Sektör', 'Sahip', 'Kullanıcı', 'Rez. 30 gün / toplam', 'Son giriş', 'Durum', ''].map(c => h('th', {}, c)))),
      tbody)));
  draw();
  if (tenantView.q) search.focus();
}

// ------------------------------------------------------------------ İşletme ayrıntısı

async function renderTenantDetail(id) {
  const t = await api(`/api/admin/tenants/${id}`);
  document.title = `${t.name} · Platform konsolu · OpenSlot`;
  const reload = () => adminRoute();

  const suspend = h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => openSuspend(t, reload) }, 'Askıya al');
  const resume = h('button', { class: 'btn btn-success', type: 'button', onClick: e => busy(e.currentTarget, async () => {
    try { await api(`/api/tenants/${t.id}/resume`, { method: 'POST' }); toast(`"${t.name}" yeniden etkin.`, 'success'); reload(); }
    catch (ex) { toast(ex.message, 'error'); }
  }) }, 'Yeniden etkinleştir');
  const del = h('button', { class: 'btn btn-danger', type: 'button', onClick: () => openDelete(t) }, 'Sil');

  const kv = (k, v) => [h('dt', {}, k), h('dd', {}, v ?? h('span', { class: 'muted' }, '—'))];
  const users = h('tbody', {}, t.users.length ? t.users.map(u => h('tr', {},
    h('td', {}, h('div', { class: 'stack' }, h('strong', {}, u.name), h('small', { class: 'muted' }, u.email))),
    h('td', {}, ROLE_LABELS[u.role] ?? u.role),
    h('td', {}, h('span', { title: u.lastLoginAt ? fmtUtc(u.lastLoginAt) : '' }, rel(u.lastLoginAt))),
    h('td', {}, userState(u)),
    h('td', { class: 'actions' }, userActions(u, reload)))) : [emptyRow(5, 'Bu işletmenin kullanıcısı yok.')]);

  main.replaceChildren(
    h('a', { class: 'back-link', href: '#/admin/isletmeler' }, icon('back', 'icon icon-sm'), 'İşletmeler'),
    h('section', { class: 'tenant-hero', dataset: { theme: t.theme } },
      h('span', { class: 'tenant-emblem tenant-hero-emblem', 'aria-hidden': 'true' }, icon(t.theme)),
      h('div', { class: 'tenant-hero-text' },
        h('p', { class: 'hero-kicker' }, `${sectorOf(t.theme)} · /${t.slug}`),
        h('h1', {}, t.name),
        h('p', { class: 'tenant-hero-meta' }, `${fmtUtc(t.createdAt)} tarihinde açıldı`, ' · ', t.suspendedAt ? 'Askıda' : 'Aktif')),
      h('div', { class: 'toolbar tenant-hero-actions' }, enterBtn(t, ''), t.suspendedAt ? resume : suspend, t.suspendedAt ? del : null)),
    t.suspendedAt ? h('div', { class: 'callout callout-danger', role: 'status' },
      h('strong', {}, 'İşletme askıda. '), 'Widget ve panel yeni rezervasyon kabul etmiyor.',
      t.suspensionReason ? h('span', { class: 'sub' }, `Gerekçe: ${t.suspensionReason}`) : null,
      h('span', { class: 'sub' }, 'Kalıcı silmek için "Sil" düğmesini kullanın; işletmenin tüm verisi geri alınamaz biçimde silinir.')) :'',
    h('div', { class: 'stats' },
      stat('Rezervasyon (30 gün)', num.format(t.stats.bookings30), `toplam ${num.format(t.stats.bookings)}`, 'stat-info'),
      stat('İptal (30 gün)', num.format(t.stats.cancelled30), t.stats.bookings30 ? `%${Math.round(t.stats.cancelled30 / t.stats.bookings30 * 100)} oran` : null),
      stat('Müşteri', num.format(t.stats.customers)),
      stat('Kaynak', num.format(t.stats.resources)),
      stat('Hizmet', num.format(t.stats.services)),
      stat('Kullanıcı', num.format(t.users.length))),
    h('div', { class: 'admin-grid' },
      h('section', { class: 'card' }, h('h2', { class: 'card-title' }, 'Bilgiler'),
        h('dl', { class: 'kv' },
          kv('E-posta', t.contactEmail), kv('Telefon', t.contactPhone), kv('Adres', t.address),
          kv('Saat dilimi', t.timeZone), kv('Para birimi', t.currency),
          kv('Bildirimler', t.notificationsEnabled ? 'Açık' : 'Kapalı'),
          kv('KVKK saklama', t.dataRetentionMonths ? `${t.dataRetentionMonths} ay` : 'Kapalı (elle)'),
          kv('Entegrasyon', `${t.stats.apiKeys} API anahtarı · ${t.stats.webhooks} webhook`))),
      h('section', { class: 'card admin-span-2' }, h('h2', { class: 'card-title' }, 'Kullanıcılar'),
        h('div', { class: 'table-wrap table-flat' }, h('table', { class: 'table admin-table' },
          h('thead', {}, h('tr', {}, ['Kullanıcı', 'Rol', 'Son giriş', 'Durum', ''].map(c => h('th', {}, c)))), users))),
      h('section', { class: 'card admin-span-3' },
        h('div', { class: 'card-title-row' }, h('h2', { class: 'card-title' }, 'Son olaylar'),
          h('a', { href: `#/admin/denetim?tenant=${t.id}`, class: 'label-link' }, 'Tümünü gör')),
        activityList(t.activity, { showTenant: false }))));
}

function openSuspend(t, done) {
  const reason = h('textarea', { rows: 3, maxlength: 500, placeholder: 'Örn. ödeme alınamadı, kullanım koşulları ihlali…' });
  const err = errorBox();
  const save = h('button', { class: 'btn btn-danger', type: 'button', onClick: () => busy(save, async () => {
    try { await api(`/api/tenants/${t.id}/suspend`, { method: 'POST', body: { reason: reason.value.trim() || null } }); m.close(); toast(`"${t.name}" askıya alındı.`, 'success'); done(); }
    catch (ex) { err.show(ex.message); }
  }) }, 'Askıya al');
  const m = openModal({ title: `"${t.name}" askıya alınsın mı?`, body: [
    h('p', {}, 'Askıdaki işletme widget ve panelden yeni rezervasyon alamaz. Mevcut rezervasyonlar, girişler ve kayıtlar etkilenmez; istediğiniz zaman yeniden etkinleştirebilirsiniz.'),
    field('Gerekçe (isteğe bağlı, işletme panelinde görünür)', reason), err.el],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => m.close() }, 'Vazgeç'), save] });
  reason.focus();
}

function openDelete(t) {
  const confirm = h('input', { type: 'text', autocomplete: 'off', spellcheck: 'false', placeholder: t.slug });
  const err = errorBox();
  const save = h('button', { class: 'btn btn-danger', type: 'button', disabled: true, onClick: () => busy(save, async () => {
    try {
      await api(`/api/tenants/${t.id}?confirm=${encodeURIComponent(confirm.value.trim())}`, { method: 'DELETE' });
      m.close(); toast(`"${t.name}" ve tüm verisi silindi.`, 'success');  go('#/admin/isletmeler');
    } catch (ex) { err.show(ex.message); }
  }) }, 'Kalıcı olarak sil');
  confirm.addEventListener('input', () => { save.disabled = confirm.value.trim() !== t.slug; });
  const m = openModal({ title: `"${t.name}" kalıcı olarak silinsin mi?`, body: [
    h('p', {}, 'İşletmenin kaynakları, hizmetleri, rezervasyonları, müşterileri ve kullanıcıları ', h('strong', {}, 'geri alınamaz biçimde'), ' silinir.'),
    field(`Onaylamak için kısa adı yazın: ${t.slug}`, confirm), err.el],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => m.close() }, 'Vazgeç'), save] });
  confirm.focus();
}

// ------------------------------------------------------------------ Kullanıcılar

const userView = { q: '', role: '', status: '' };

async function renderUsers() {
  const search = h('input', { type: 'search', placeholder: 'Ad, e-posta ya da işletme ara', value: userView.q, 'aria-label': 'Kullanıcı ara' });
  const role = h('select', { 'aria-label': 'Rol' }, [['', 'Tüm roller'], ['Owner', 'İşletme sahibi'], ['Staff', 'Personel'], ['PlatformAdmin', 'Platform yöneticisi']]
    .map(([v, l]) => h('option', { value: v, selected: userView.role === v }, l)));
  const status = h('select', { 'aria-label': 'Durum' }, [['', 'Tüm durumlar'], ['locked', 'Kilitli'], ['inactive', 'Pasif'], ['never', 'Hiç giriş yapmamış']]
    .map(([v, l]) => h('option', { value: v, selected: userView.status === v }, l)));
  const tbody = h('tbody');
  const count = h('p', { class: 'muted admin-count', 'aria-live': 'polite' });

  async function load() {
    userView.q = search.value.trim(); userView.role = role.value; userView.status = status.value;
    const qs = new URLSearchParams(Object.entries(userView).filter(([, v]) => v));
    const res = await api(`/api/admin/users?${qs}`);
    count.textContent = res.total > res.items.length ? `${res.total} kullanıcıdan ${res.items.length} tanesi gösteriliyor` : `${res.total} kullanıcı`;
    tbody.replaceChildren(...(res.items.length ? res.items.map(u => h('tr', {},
      h('td', {}, h('div', { class: 'tenant-cell' }, h('span', { class: 'avatar', 'aria-hidden': 'true' }, initialsOf(u.name)),
        h('div', { class: 'stack' }, h('strong', {}, u.name), h('small', { class: 'muted' }, u.email)))),
      h('td', {}, u.tenant ? h('a', { href: `#/admin/isletme/${u.tenantId}`, class: 'tenant-link' }, emblem(u.tenant.theme, 'is-xs'), u.tenant.name) : h('span', { class: 'muted' }, 'Platform')),
      h('td', {}, ROLE_LABELS[u.role] ?? u.role),
      h('td', {}, h('span', { title: u.lastLoginAt ? fmtUtc(u.lastLoginAt) : '' }, rel(u.lastLoginAt))),
      h('td', {}, userState(u)),
      h('td', { class: 'actions' }, userActions(u, load)))) : [emptyRow(6, 'Bu ölçütlere uyan kullanıcı yok.')]));
  }
  search.addEventListener('input', debounce(() => load().catch(ex => toast(ex.message, 'error'))));
  role.addEventListener('change', () => load());
  status.addEventListener('change', () => load());

  main.replaceChildren(
    pageHead('Kullanıcılar', 'Tüm işletmelerin panel kullanıcıları. Kilitli hesapları açabilir, şifre sıfırlama bağlantısı gönderebilir, erişimi kapatabilirsiniz.'),
    h('div', { class: 'toolbar admin-toolbar' }, h('label', { class: 'search-box' }, icon('search'), search), role, status),
    count,
    h('div', { class: 'table-wrap' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['Kullanıcı', 'İşletme', 'Rol', 'Son giriş', 'Durum', ''].map(c => h('th', {}, c)))), tbody)));
  await load();
}

const initialsOf = name => name.split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0].toLocaleUpperCase('tr')).join('') || '?';

// ------------------------------------------------------------------ Kayıt istekleri

async function renderSignups() {
  const [list, templates] = await Promise.all([api('/api/admin/signups'), api('/api/tenants/templates').catch(() => [])]);
  const tpl = Object.fromEntries(templates.map(t => [t.key, t]));
  const reload = () => { refreshPendingBadge(); adminRoute(); };
  main.replaceChildren(
    pageHead('Kayıt istekleri', 'Kendi kendine kaydolan ve e-postasını henüz doğrulamamış işletmeler. Bağlantı açılınca işletme kendiliğinden oluşur.'),
    h('div', { class: 'table-wrap' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['İşletme', 'Sektör şablonu', 'Başvuran', 'İstendi', 'Geçerlilik', ''].map(c => h('th', {}, c)))),
      h('tbody', {}, list.length ? list.map(r => h('tr', {},
        h('td', {}, h('div', { class: 'tenant-cell' }, emblem(tpl[r.template]?.theme ?? 'modern'),
          h('div', {}, h('strong', {}, r.businessName), h('small', { class: 'muted mono' }, `/${r.slug}`)))),
        h('td', {}, tpl[r.template]?.name ?? 'Boş işletme'),
        h('td', {}, h('div', { class: 'stack' }, h('span', {}, r.ownerName), h('small', { class: 'muted' }, r.email))),
        h('td', {}, rel(r.createdAt)),
        h('td', {}, `${fmtUtc(r.expiresAt)}'e kadar`),
        h('td', { class: 'actions' }, confirmButton('Sil', 'Emin misiniz?', b => busy(b, async () => {
          try { await api(`/api/admin/signups/${r.id}`, { method: 'DELETE' }); toast('Kayıt isteği silindi; bağlantı artık çalışmaz.', 'success'); reload(); }
          catch (ex) { toast(ex.message, 'error'); }
        }), 'btn-ghost btn-sm')))) : [emptyRow(6, 'Doğrulama bekleyen kayıt yok.')]))));
}

// ------------------------------------------------------------------ Denetim kaydı

async function renderAudit(params) {
  const tenants = await api('/api/tenants');
  let page = 1;
  const search = h('input', { type: 'search', placeholder: 'Kişi, adres ya da IP ara', 'aria-label': 'Denetim kaydında ara' });
  const tenant = h('select', { 'aria-label': 'İşletme' }, h('option', { value: '' }, 'Tüm işletmeler'),
    tenants.map(t => h('option', { value: t.id, selected: params.get('tenant') === String(t.id) }, t.name)));
  const tbody = h('tbody');
  const info = h('span', { class: 'muted' });
  const prev = h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => { page--; load(); } }, 'Önceki');
  const next = h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => { page++; load(); } }, 'Sonraki');

  async function load() {
    const qs = new URLSearchParams({ page });
    if (search.value.trim()) qs.set('q', search.value.trim());
    if (tenant.value) qs.set('tenantId', tenant.value);
    const res = await api(`/api/admin/audit?${qs}`);
    const pages = Math.max(1, Math.ceil(res.total / res.pageSize));
    info.textContent = `${num.format(res.total)} kayıt · sayfa ${res.page} / ${pages}`;
    prev.disabled = res.page <= 1; next.disabled = res.page >= pages;
    tbody.replaceChildren(...(res.items.length ? res.items.map(a => h('tr', { class: a.statusCode === 403 ? 'is-warn' : '' },
      h('td', { class: 'nowrap' }, fmtUtc(a.createdAt)),
      h('td', {}, a.tenant ? h('a', { href: `#/admin/isletme/${a.tenantId}`, class: 'tenant-link' }, a.tenant)
        : h('span', { class: 'muted' }, a.tenantId ? `Silinmiş işletme #${a.tenantId}` : 'Platform')),
      h('td', {}, a.actor || 'Sistem'),
      h('td', {}, h('strong', {}, a.label), h('small', { class: 'muted mono block' }, a.path)),
      h('td', { class: 'mono' }, a.ipAddress ?? '—'))) : [emptyRow(5, 'Kayıt bulunamadı.')]));
  }
  search.addEventListener('input', debounce(() => { page = 1; load(); }, 300));
  tenant.addEventListener('change', () => { page = 1; load(); });

  main.replaceChildren(
    pageHead('Denetim kaydı', 'Tüm işletmelerdeki girişler, değişiklikler ve yetkisiz denemeler.'),
    h('div', { class: 'toolbar admin-toolbar' }, h('label', { class: 'search-box' }, icon('search'), search), tenant),
    h('div', { class: 'table-wrap' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['Zaman', 'İşletme', 'Kim', 'Ne', 'IP'].map(c => h('th', {}, c)))), tbody)),
    h('div', { class: 'pager' }, prev, info, next));
  await load();
}
