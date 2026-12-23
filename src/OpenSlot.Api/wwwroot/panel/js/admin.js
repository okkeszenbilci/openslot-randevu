// Platform konsolu: yalnızca platform yöneticisi. Tüm işletmeler, kullanıcılar, bekleyen kayıtlar ve denetim kaydı;
// herhangi bir işletmenin paneline tek tıkla girilir. İşletme paneline bağımlı işlevler (giriş, çıkış, işletme açma)
// app.js'ten parametre olarak gelir (döngüsel içe aktarma olmasın).
import { api, getSession } from './api.js';
import { h, css, replace, toast, busy, openModal, field, errorBox, confirmButton } from './dom.js';
import { icon, SECTOR_LABELS } from './icons.js';
import { fmtUtc } from './time.js';
import { openTemplateEditor } from './template-editor.js';
import { salesCard } from './admin-sales.js';
import { renderTelegram } from './admin-telegram.js';
import { renderWhatsApp } from './admin-whatsapp.js';
import { dnsHelp, openAddDomain } from './domains-ui.js';
import { statusChip as supportChip, thread as supportThread, sendOnCtrlEnter, attachPicker } from './support.js';

const ROUTES = [
  ['', 'Genel bakış', 'chart', renderOverview],
  ['isletmeler', 'İşletmeler', 'building', renderTenants],
  ['kullanicilar', 'Kullanıcılar', 'users', renderUsers],
  ['kayitlar', 'Kayıt istekleri', 'inbox', renderSignups],
  ['destek', 'Destek talepleri', 'support', renderSupportAdmin],
  ['epostalar', 'E-postalar', 'mail', renderEmails],
  ['bildirimler', 'Bildirimler', 'send', renderAlerts],
  ['whatsapp', 'WhatsApp', 'phone', renderWhatsAppPage],
  ['yasal', 'Yasal bilgiler', 'list', renderLegal],
  ['denetim', 'Denetim kaydı', 'shield', renderAudit]
];
const ROLE_LABELS = { Owner: 'İşletme sahibi', Staff: 'Personel', PlatformAdmin: 'Platform yöneticisi' };
const num = new Intl.NumberFormat('tr-TR');
const dayFmt = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'short' });
const sectorOf = theme => SECTOR_LABELS[theme] ?? 'Genel';

let app, main, navEl, pendingBadge, supportBadge, pageIcon = 'chart';

/** Konsolu çizer. deps: { root, logout, enterTenant(tenant), openCreateTenant() } */
export function renderAdmin(deps) {
  app = deps;
  const s = getSession();
  document.documentElement.dataset.theme = 'modern';
  const initials = s.user.name.split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0].toLocaleUpperCase('tr')).join('');
  pendingBadge = h('span', { class: 'nav-badge', hidden: true });
  supportBadge = h('span', { class: 'nav-badge', hidden: true });
  navEl = h('nav', { class: 'nav', 'aria-label': 'Konsol menüsü' },
    h('div', { class: 'nav-group' },
      h('p', { class: 'nav-title' }, 'Platform'),
      ROUTES.map(([key, title, ic]) => h('a', { href: `#/admin${key ? `/${key}` : ''}`, dataset: { route: key }, onClick: closeDrawer },
        icon(ic), h('span', {}, title), key === 'kayitlar' ? pendingBadge : key === 'destek' ? supportBadge : null))));

  const sidebar = h('aside', { class: 'sidebar admin-side', id: 'sidebar' },
    h('div', { class: 'side-head' },
      h('div', { class: 'brand' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('button', { class: 'side-action side-close', type: 'button', 'aria-label': 'Menüyü kapat', onClick: closeDrawer }, icon('close'))),
    h('div', { class: 'side-tenant admin-badge' },
      h('span', { class: 'tenant-emblem', 'aria-hidden': 'true' }, icon('shield')),
      h('span', { class: 'side-tenant-text' }, h('strong', { class: 'tenant-name' }, 'Platform konsolu'), h('small', { class: 'tenant-sector' }, 'Tüm işletmeler'))),
    navEl,
    h('a', { class: 'side-site-link', href: '/', target: '_blank', rel: 'noopener' }, icon('home'), h('span', {}, 'Tanıtım sayfası'), icon('arrow', 'icon icon-sm')),
    h('div', { class: 'side-user' },
      h('span', { class: 'avatar', 'aria-hidden': 'true' }, initials || '?'),
      h('span', { class: 'user-name' }, h('strong', {}, s.user.name), h('small', {}, 'Platform yöneticisi')),
      h('button', { class: 'side-action', type: 'button', title: 'Çıkış yap', 'aria-label': 'Çıkış yap', onClick: app.logout }, icon('logout'))));

  const menuBtn = h('button', { class: 'side-action', type: 'button', 'aria-label': 'Menüyü aç', 'aria-controls': 'sidebar', onClick: () => document.body.classList.add('nav-open') }, icon('menu'));
  main = h('main', { class: 'content admin-content', id: 'main', tabindex: '-1' });
  replace(app.root, 
    h('a', { class: 'skip-link', href: '#main' }, 'İçeriğe geç'),
    h('div', { class: 'shell admin-shell' }, sidebar, h('div', { class: 'scrim', onClick: closeDrawer }),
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
  pageIcon = entry?.[2] ?? 'building';
  const render = page === 'isletme' && arg ? () => renderTenantDetail(Number(arg)) : (entry?.[3] ?? renderOverview);
  document.title = `${page === 'isletme' ? 'İşletme' : entry?.[1] ?? 'Genel bakış'} · Platform konsolu · OpenSlot`;
  replace(main, h('div', { class: 'admin-loading', 'aria-busy': 'true' }, 'Yükleniyor…'));
  Promise.resolve(render(params, arg)).catch(ex => {
    replace(main, h('div', { class: 'callout callout-danger', role: 'alert' }, ex.message));
  });
  main.focus({ preventScroll: true });
  scrollTo(0, 0);
  return true;
}

async function refreshSupportBadge() {
  try {
    const { count } = await api('/api/admin/support/open-count');
    supportBadge.textContent = String(count);
    supportBadge.hidden = count === 0;
  } catch { /* rozet isteğe bağlı */ }
}

async function refreshPendingBadge() {
  refreshSupportBadge();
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
    h('span', { class: 'admin-head-icon', 'aria-hidden': 'true' }, icon(pageIcon)),
    h('div', { class: 'admin-head-text' }, h('h1', {}, title), sub ? h('p', { class: 'muted page-sub' }, sub) : null),
    actions.length ? h('div', { class: 'toolbar' }, actions) : null);
}

const newTenantBtn = () => h('button', { class: 'btn btn-primary', type: 'button', onClick: () => app.openCreateTenant() }, icon('plus', 'icon icon-sm'), 'Yeni işletme');

/** Sayı kutusu: ikon rozeti, büyük değer, etiket, açıklama ve isteğe bağlı küçük grafik. */
function stat(label, value, sub, { ic = 'chart', tone = 'violet', warn = false, extra = null } = {}) {
  return h('div', { class: `kpi kpi-${tone}${warn ? ' is-warn' : ''}` },
    h('div', { class: 'kpi-top' }, h('span', { class: 'kpi-ic', 'aria-hidden': 'true' }, icon(ic)), h('span', { class: 'kpi-label' }, label)),
    h('strong', { class: 'kpi-value' }, value),
    sub ? h('small', { class: 'kpi-sub' }, sub) : null,
    extra);
}

/** Küçük çubuk grafik (yalnızca görsel; değerler yanındaki sayıda ve ana grafikte). */
function spark(values) {
  const max = Math.max(1, ...values);
  return h('span', { class: 'spark', 'aria-hidden': 'true' }, values.map(v => {
    const i = h('i');
    css(i, { height: `${Math.max(6, (v / max) * 100)}%` });
    return i;
  }));
}

/** Son 7 günü önceki 7 günle karşılaştırır. */
function trend(days) {
  const sum = a => a.reduce((x, d) => x + d.count, 0);
  const last = sum(days.slice(-7)), prev = sum(days.slice(-14, -7));
  if (!prev) return null;
  const pct = Math.round(((last - prev) / prev) * 100);
  return h('span', { class: `trend ${pct >= 0 ? 'is-up' : 'is-down'}`, title: `Son 7 gün ${num.format(last)}, önceki 7 gün ${num.format(prev)}` },
    `${pct >= 0 ? '▲' : '▼'} %${Math.abs(pct)}`, h('small', {}, ' son 7 gün'));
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

const ownerOf = t => t.users?.find(u => u.role === 'Owner') ?? null;
/** Kayıtta alınan sahip telefonu: aranabilir bağlantı (yalnızca konsolda görünür). */
const telLink = (phone, cls = 'label-link') => phone ? h('a', { href: `tel:${phone.replace(/[^0-9+]/g, '')}`, class: cls }, phone) : null;
/** Kayıtta istenen alan adının durumu (kayıt anındaki kontrol). */
const DOMAIN_STATUS = {
  available: ['chip-pending', 'Satın alınmamış', 'Kayıt anında alınmamıştı; işletmeyle satın almayı konuşun'],
  registered: ['chip-active', 'Kayıtlı', 'Kayıt anında alınmış bir alan adıydı (işletmenin olduğu varsayılır)'],
  unknown: ['chip-inactive', 'Kontrol edilemedi', 'Otomatik kontrol yapılamadı; elle kontrol edin']
};
function domainStatusChip(status) {
  const [cls, label, title] = DOMAIN_STATUS[status] ?? DOMAIN_STATUS.unknown;
  return h('span', { class: `chip ${cls}`, title }, label);
}
const PLAN_LABEL = { none: 'Kapalı', basic: 'Temel', professional: 'Profesyonel', pro: 'Pro', prosite: 'Pro + Site' };

/** İşletmenin paketi, okunur adıyla (liste ve ayrıntı). */
function planLabel(t) {
  if (t.plan === 'pro') return t.sitePlan === 'none' ? 'Pro' : 'Pro + Site';
  if (t.plan === 'legacy') return t.sitePlan === 'none' ? 'Eski koşullar' : `Eski koşullar · ${PLAN_LABEL[t.sitePlan]} site`;
  if (t.plan === 'trial') return t.isPro ? 'Pro denemesi' : 'Ücretsiz (deneme bitti)';
  return 'Ücretsiz';
}

/** Paket; işletme başka bir paket istiyorsa talep vurgulanır (ödeme alınınca yönetici açar). */
function planCell(t) {
  return h('div', { class: 'stack plan-cell' },
    h('span', {}, planLabel(t)),
    t.planUntil && (t.plan === 'legacy' || t.isPro) ? h('small', { class: 'muted' }, `Son gün ${fmtDay(t.planUntil)}`) : null,
    t.overFreeLimit ? h('span', { class: 'chip chip-pending', title: 'Ücretsiz paket ayda 30 randevu içindir' }, `Bu ay ${num.format(t.bookingsThisMonth)} randevu`) : null,
    t.siteRequest ? h('span', { class: 'chip chip-pending', title: t.siteRequestedAt ? `${fmtUtc(t.siteRequestedAt)} tarihinde istendi` : '' },
      `${PLAN_LABEL[t.siteRequest]} istiyor`) : null,
    t.sitePayment !== 'none' ? paymentChip(t.sitePayment, t.sitePaidUntil) : null);
}

const payDayFmt = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });
/** "2027-01-14" → "14 Ocak 2027" (yalnızca tarih; saat dilimi kaydırmaz). */
const fmtDay = d => d ? payDayFmt.format(new Date(`${d}T00:00:00Z`)) : '';
const tl = v => new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY', maximumFractionDigits: 2 }).format(v);

/** Ücretli paketin ödeme durumu (listede ve işletme sayfasında). */
function paymentChip(status, until) {
  const map = {
    overdue: ['chip-locked', `Ödeme gecikti · ${fmtDay(until)}`],
    expiring: ['chip-pending', `${fmtDay(until)} bitiyor`],
    paid: ['chip-active', `Ödendi · bitiş ${fmtDay(until)}`],
    unrecorded: ['chip-inactive', 'Ödeme kaydı yok']
  }[status];
  return map ? h('span', { class: `chip ${map[0]}` }, map[1]) : null;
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

function activityList(items, { showTenant = true, compact = false } = {}) {
  if (!items.length) return h('p', { class: 'empty' }, 'Henüz kayıtlı olay yok.');
  return h('ol', { class: `activity${compact ? ' is-compact' : ''}` }, items.map(a => h('li', {},
    h('span', { class: `activity-dot${a.statusCode === 403 ? ' is-warn' : ''}`, 'aria-hidden': 'true' }),
    h('div', {},
      h('p', {}, h('strong', {}, a.label), showTenant && a.tenant ? h('span', { class: 'muted' }, ` · ${a.tenant}`) : null),
      h('small', { class: 'muted' }, `${a.actor || 'Sistem'} · ${rel(a.createdAt)}`)))));
}

// ------------------------------------------------------------------ Genel bakış

async function renderOverview() {
  const o = await api('/api/admin/overview');
  const active = o.tenants.total - o.tenants.suspended;

  const stats = h('div', { class: 'kpis' },
    stat('İşletme', num.format(o.tenants.total), `${num.format(active)} aktif · ${num.format(o.tenants.suspended)} askıda`, { ic: 'building', tone: 'violet' }),
    stat('Rezervasyon', num.format(o.bookings.last30), `son 30 gün · toplam ${num.format(o.bookings.total)}`,
      { ic: 'calendar', tone: 'pink', extra: spark(o.bookings.daily.map(d => d.count)) }),
    stat('Aktif kullanıcı', num.format(o.users.active30), `son 30 günde giriş · toplam ${num.format(o.users.total)}`, { ic: 'users', tone: 'teal' }),
    stat('Yeni işletme', num.format(o.tenants.new30), 'son 30 günde açılan', { ic: 'plus', tone: 'sky' }),
    stat('Bekleyen kayıt', num.format(o.pendingSignups), 'doğrulama ya da onay bekliyor', { ic: 'inbox', tone: 'amber', warn: o.pendingSignups > 0 }),
    stat('Kilitli hesap', num.format(o.users.locked), 'hatalı şifre denemesi', { ic: 'shield', tone: 'rose', warn: o.users.locked > 0 }));

  const first = getSession().user.name.split(/\s+/)[0];
  const name = first && first !== 'Platform' ? `, ${first}` : '';
  const today = new Intl.DateTimeFormat('tr-TR', { weekday: 'long', day: 'numeric', month: 'long' }).format(new Date());
  const hero = h('section', { class: 'console-hero' },
    h('div', { class: 'console-hero-text' },
      h('p', { class: 'console-kicker' }, today),
      h('h1', {}, `Tekrar hoş geldiniz${name}.`),
      h('p', {}, `${num.format(active)} aktif işletme son 30 günde ${num.format(o.bookings.last30)} rezervasyon aldı.`,
        o.pendingSignups ? ` ${num.format(o.pendingSignups)} kayıt doğrulama ya da onayınızı bekliyor.` : '',
        o.pendingSiteRequests ? [' ', h('a', { href: '#/admin/isletmeler', class: 'console-hero-link',
          onClick: () => { tenantView.status = 'request'; } }, `${num.format(o.pendingSiteRequests)} işletme paket istiyor.`)] : null,
        o.sitePayments && (o.sitePayments.overdue + o.sitePayments.expiring) ? [' ', h('a', { href: '#/admin/isletmeler', class: 'console-hero-link',
          onClick: () => { tenantView.status = 'payment'; } },
          [o.sitePayments.overdue ? `${num.format(o.sitePayments.overdue)} işletmenin ödemesi gecikti` : null,
           o.sitePayments.expiring ? `${num.format(o.sitePayments.expiring)} işletmenin ödenen süresi bu hafta bitiyor` : null].filter(Boolean).join(', ') + '.')] : null)),
    h('div', { class: 'console-hero-actions' },
      h('button', { class: 'btn btn-white', type: 'button', onClick: () => app.openCreateTenant() }, icon('plus', 'icon icon-sm'), 'Yeni işletme'),
      h('a', { class: 'btn btn-glass', href: '#/admin/isletmeler' }, icon('building', 'icon icon-sm'), 'İşletmeler')));

  const maxSector = Math.max(1, ...o.sectors.map(x => x.count));
  const topSectors = [...o.sectors].sort((a, b) => b.count - a.count).slice(0, 8);
  const restSectors = o.sectors.length - topSectors.length;
  const sectors = h('ul', { class: 'hbars' }, topSectors.map(x => {
    const bar = h('span', { class: 'hbar-fill' });
    css(bar, { width: `${(x.count / maxSector) * 100}%` });
    return h('li', {}, emblem(x.theme, 'is-sm'), h('span', { class: 'hbar-label' }, sectorOf(x.theme)),
      h('span', { class: 'hbar-track' }, bar), h('strong', {}, num.format(x.count)));
  }));

  const tenantRow = (t, right) => h('li', {}, h('button', { class: 'rank-row', type: 'button', onClick: () => go(`#/admin/isletme/${t.id}`) },
    emblem(t.theme, 'is-sm'), h('span', { class: 'rank-name' }, t.name), right));

  const legal = o.legalMissing?.length ? h('div', { class: 'callout', role: 'status' },
    h('strong', {}, 'Yasal metinlerde satıcı bilgisi eksik: '), o.legalMissing.join(', '), '. ',
    'Ücretli paket satmadan önce doldurun. ',
    h('a', { href: '#/admin/yasal', class: 'label-link' }, 'Yasal bilgileri düzenle')) : null;
  replace(main, 
    legal,
    hero,
    stats,
    h('div', { class: 'admin-grid' },
      h('section', { class: 'card admin-span-2' },
        h('div', { class: 'chart-head' },
          h('div', {}, h('h2', { class: 'card-title' }, 'Günlük yeni rezervasyon', h('small', { class: 'muted' }, 'son 30 gün, tüm işletmeler')),
            h('p', { class: 'chart-total' }, num.format(o.bookings.last30), h('small', {}, ' rezervasyon'))),
          trend(o.bookings.daily)),
        barChart(o.bookings.daily)),
      h('section', { class: 'card' }, h('h2', { class: 'card-title' }, 'Sektörlere göre işletmeler', h('small', { class: 'muted' }, `${o.sectors.length} sektör`)),
        o.sectors.length ? sectors : h('p', { class: 'empty' }, 'Henüz işletme yok.'),
        restSectors > 0 ? h('p', { class: 'muted hbars-more' }, `ve ${restSectors} sektör daha`) : ''),
      h('section', { class: 'card' }, h('h2', { class: 'card-title' }, 'En hareketli işletmeler', h('small', { class: 'muted' }, '30 gün')),
        o.topTenants.length ? h('ol', { class: 'rank' }, o.topTenants.map(t => tenantRow(t, h('strong', {}, `${num.format(t.count)} rez.`))))
          : h('p', { class: 'empty' }, 'Son 30 günde rezervasyon yok.')),
      h('section', { class: 'card' }, h('h2', { class: 'card-title' }, 'En yeni işletmeler'),
        h('ol', { class: 'rank' }, o.newestTenants.map(t => tenantRow(t, h('small', { class: 'muted' }, rel(t.createdAt)))))),
      h('section', { class: 'card' },
        h('div', { class: 'card-title-row' }, h('h2', { class: 'card-title' }, 'Son olaylar'), h('a', { href: '#/admin/denetim', class: 'label-link' }, 'Tümünü gör')),
        activityList(o.recentActivity.slice(0, 5), { compact: true }))));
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

/** Ödemesi gecikmiş ya da ödenen süresi bir hafta içinde bitecek işletme. */
const dueSoon = t => t.sitePayment === 'overdue' || t.sitePayment === 'expiring';

const tenantView = { q: '', status: 'all', sort: 'name' };

async function renderTenants() {
  const all = await api('/api/admin/tenants');
  const search = h('input', { type: 'search', placeholder: 'İşletme, kısa ad ya da sahip ara', value: tenantView.q, 'aria-label': 'İşletme ara' });
  const segs = [['all', 'Tümü'], ['active', 'Aktif'], ['suspended', 'Askıda'], ['request', 'Paket talebi'], ['payment', 'Ödeme']].map(([k, label]) =>
    h('button', { class: 'seg', type: 'button', 'aria-pressed': String(tenantView.status === k), onClick: () => { tenantView.status = k; segs.forEach(b => b.setAttribute('aria-pressed', String(b === segs.find(x => x.dataset.k === k)))); draw(); }, dataset: { k } }, label));
  const sort = h('select', { 'aria-label': 'Sırala', onChange: () => { tenantView.sort = sort.value; draw(); } },
    [['name', 'Ada göre'], ['newest', 'En yeni'], ['busy', 'En hareketli'], ['login', 'Son giriş']].map(([v, l]) => h('option', { value: v, selected: tenantView.sort === v }, l)));
  search.addEventListener('input', debounce(() => { tenantView.q = search.value.trim(); draw(); }, 150));

  const tbody = h('tbody');
  const count = h('p', { class: 'muted admin-count', 'aria-live': 'polite' });
  const counts = { all: all.length, active: all.filter(t => !t.suspendedAt).length, suspended: all.filter(t => t.suspendedAt).length,
    request: all.filter(t => t.siteRequest).length, payment: all.filter(dueSoon).length };
  segs.forEach(b => b.append(h('span', { class: 'seg-count' }, String(counts[b.dataset.k]))));

  function draw() {
    const q = tenantView.q.toLocaleLowerCase('tr');
    const match = { all: () => true, active: t => !t.suspendedAt, suspended: t => !!t.suspendedAt, request: t => !!t.siteRequest, payment: dueSoon };
    let rows = all.filter(match[tenantView.status] ?? match.all)
      .filter(t => !q || [t.name, t.slug, t.owner?.name, t.owner?.email, t.owner?.phone, sectorOf(t.theme)].some(v => v?.toLocaleLowerCase('tr').includes(q)));
    const by = { name: (a, b) => a.name.localeCompare(b.name, 'tr'), newest: (a, b) => b.createdAt.localeCompare(a.createdAt),
      busy: (a, b) => b.bookings30 - a.bookings30, login: (a, b) => (b.lastLoginAt ?? '').localeCompare(a.lastLoginAt ?? '') };
    rows = rows.sort(by[tenantView.sort]);
    count.textContent = `${rows.length} işletme gösteriliyor`;
    tbody.replaceChildren(...(rows.length ? rows.map(t => {
      const tr = h('tr', { class: `clickable${t.suspendedAt ? ' is-muted' : ''}`, tabindex: '0', onClick: () => go(`#/admin/isletme/${t.id}`),
        onKeydown: e => { if (e.key === 'Enter' && e.target === tr) go(`#/admin/isletme/${t.id}`); } },
        h('td', {}, h('div', { class: 'tenant-cell' }, emblem(t.theme), h('div', {}, h('strong', {}, t.name), h('small', { class: 'muted mono' }, `/${t.slug}`)))),
        h('td', {}, sectorOf(t.theme)),
        h('td', {}, t.owner ? h('div', { class: 'stack' }, h('span', {}, t.owner.name), h('small', { class: 'muted' }, t.owner.email),
          t.owner.phone ? h('small', {}, telLink(t.owner.phone)) : null) : h('span', { class: 'muted' }, 'Sahip yok')),
        h('td', { class: 'num' }, num.format(t.userCount)),
        h('td', { class: 'num' }, h('strong', {}, num.format(t.bookings30)), h('small', { class: 'muted' }, ` / ${num.format(t.bookingCount)}`)),
        h('td', {}, h('span', { title: t.lastLoginAt ? fmtUtc(t.lastLoginAt) : '' }, rel(t.lastLoginAt))),
        h('td', {}, planCell(t)),
        h('td', {}, statusChip(t)),
        h('td', { class: 'actions' }, enterBtn(t)));
      return tr;
    }) : [emptyRow(9, all.length ? 'Aramaya uyan işletme yok.' : 'Henüz işletme yok.')]));
  }

  replace(main, 
    pageHead('İşletmeler', 'Kayıtlı tüm işletmeler. Bir satıra tıklayarak ayrıntıları açın; "Panele gir" ile işletmenin panelini yönetin.', newTenantBtn()),
    h('div', { class: 'toolbar admin-toolbar' },
      h('label', { class: 'search-box' }, icon('search'), search),
      h('div', { class: 'segmented', role: 'group', 'aria-label': 'Durum' }, segs), sort),
    count,
    h('div', { class: 'table-wrap' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['İşletme', 'Sektör', 'Sahip', 'Kullanıcı', 'Rez. 30 gün / toplam', 'Son giriş', 'Paket', 'Durum', ''].map(c => h('th', {}, c)))),
      tbody)));
  draw();
  if (tenantView.q) search.focus();
}

// ------------------------------------------------------------------ İşletme ayrıntısı

async function renderTenantDetail(id) {
  const [t, domains, payments] = await Promise.all([api(`/api/admin/tenants/${id}`), api(`/api/admin/tenants/${id}/domains`),
    api(`/api/admin/tenants/${id}/site-payments`)]);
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
    h('td', {}, h('div', { class: 'stack' }, h('strong', {}, u.name), h('small', { class: 'muted' }, u.email),
      u.phone ? h('small', {}, telLink(u.phone)) : null)),
    h('td', {}, ROLE_LABELS[u.role] ?? u.role),
    h('td', {}, h('span', { title: u.lastLoginAt ? fmtUtc(u.lastLoginAt) : '' }, rel(u.lastLoginAt))),
    h('td', {}, userState(u)),
    h('td', { class: 'actions' }, userActions(u, reload)))) : [emptyRow(5, 'Bu işletmenin kullanıcısı yok.')]);

  replace(main, 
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
    h('div', { class: 'kpis' },
      stat('Rezervasyon', num.format(t.stats.bookings30), `son 30 gün · toplam ${num.format(t.stats.bookings)}`, { ic: 'calendar', tone: 'pink' }),
      stat('İptal', num.format(t.stats.cancelled30), t.stats.bookings30 ? `son 30 gün · %${Math.round(t.stats.cancelled30 / t.stats.bookings30 * 100)} oran` : 'son 30 günde iptal yok', { ic: 'close', tone: 'rose' }),
      stat('Müşteri', num.format(t.stats.customers), 'kayıtlı müşteri', { ic: 'users', tone: 'teal' }),
      stat('Kaynak', num.format(t.stats.resources), 'personel, oda, saha…', { ic: 'layers', tone: 'violet' }),
      stat('Hizmet', num.format(t.stats.services), 'tanımlı hizmet', { ic: 'tag', tone: 'sky' }),
      stat('Kullanıcı', num.format(t.users.length), 'panel erişimi olan', { ic: 'login', tone: 'amber' })),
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
      planCard(t, domains, reload),
      domainCard(t, domains, reload),
      paymentCard(t, payments, reload),
      h('section', { class: 'card admin-span-3' },
        h('div', { class: 'card-title-row' }, h('h2', { class: 'card-title' }, 'Son olaylar'),
          h('a', { href: `#/admin/denetim?tenant=${t.id}`, class: 'label-link' }, 'Tümünü gör')),
        activityList(t.activity, { showTenant: false }))));
}

// ------------------------------------------------------------------ Alan adları (işletme sitesi)

/** İşletme sitesinin alan adları: ekle, DNS'i denetle, sil. Müşteriye verilecek DNS talimatı da burada. */
function domainCard(t, { plan, domains, setup }, reload) {
  const siteUrl = host => setup.urlTemplate.replace('{host}', host);
  const rows = domains.length ? domains.map(d => h('tr', {},
    h('td', {}, h('div', { class: 'stack' },
      d.status === 'active'
        ? h('a', { href: siteUrl(d.host), target: '_blank', rel: 'noopener', class: 'label-link' }, d.display)
        : h('strong', {}, d.display),
      d.display !== d.host ? h('small', { class: 'muted mono' }, d.host) : null)),
    h('td', {}, d.status === 'active'
      ? h('span', { class: 'chip chip-active', title: d.verifiedAt ? `${fmtUtc(d.verifiedAt)} tarihinde doğrulandı` : '' }, 'Yayında')
      : h('span', { class: 'chip chip-pending' }, 'DNS bekleniyor')),
    h('td', {}, h('div', { class: 'stack' },
      h('span', { title: d.lastCheckedAt ? fmtUtc(d.lastCheckedAt) : '' }, d.lastCheckedAt ? rel(d.lastCheckedAt) : '—'),
      d.lastError ? h('small', { class: d.status === 'active' ? 'muted' : 'text-danger' }, d.lastError) : null)),
    h('td', { class: 'actions' },
      h('button', { class: 'btn btn-ghost btn-sm', type: 'button', 'aria-label': `${d.display} DNS kaydını denetle`,
        onClick: e => busy(e.currentTarget, async () => {
          try {
            const r = await api(`/api/admin/domains/${d.id}/verify`, { method: 'POST' });
            if (r.status === 'active' && !r.lastError) toast(d.status === 'active' ? `${r.display} doğru sunucuyu gösteriyor.` : `${r.display} doğrulandı; site bu adreste yayında.`, 'success');
            else toast(r.lastError ?? 'DNS kaydı henüz doğru değil.', 'warning');
            reload();
          } catch (ex) { toast(ex.message, 'error'); }
        }) }, 'Denetle'),
      confirmButton('Sil', 'Emin misiniz?', b => busy(b, async () => {
        try { await api(`/api/admin/domains/${d.id}`, { method: 'DELETE' }); toast(`${d.display} kaldırıldı; site bu adreste artık açılmaz.`, 'success'); reload(); }
        catch (ex) { toast(ex.message, 'error'); }
      }), 'btn-ghost btn-sm'))))
    : [emptyRow(4, 'Henüz alan adı eklenmedi. İşletme kendi alan adını (ör. berberali.com) kullanmak istiyorsa ekleyin.')];

  const basic = plan !== 'professional';
  const add = h('button', { class: 'btn btn-primary btn-sm', type: 'button', disabled: basic || domains.length >= setup.maxDomains,
    title: basic ? 'Kendi alan adı Pro + Site (eski koşullarda Profesyonel) pakette kullanılabilir' : domains.length >= setup.maxDomains ? `En fazla ${setup.maxDomains} alan adı eklenebilir` : '',
    onClick: () => openAddDomain({ title: `"${t.name}" için alan adı ekle`, postUrl: `/api/admin/tenants/${t.id}/domains`, setup, reload }) }, icon('plus', 'icon icon-sm'), 'Alan adı ekle');

  return h('section', { class: 'card admin-span-3' },
    h('div', { class: 'card-title-row' }, h('h2', { class: 'card-title' }, 'Web sitesi ve alan adları'),
      h('div', { class: 'toolbar' },
        setup.siteUrl ? h('a', { href: setup.siteUrl, target: '_blank', rel: 'noopener', class: 'btn btn-ghost btn-sm' }, 'Siteyi aç ↗') : null,
        setup.adminUrl ? h('a', { href: setup.adminUrl, target: '_blank', rel: 'noopener', class: 'btn btn-ghost btn-sm' }, 'Site yönetimi ↗') : null,
        add)),
    t.requestedDomain ? h('p', { class: 'hint' }, 'Kayıtta istenen alan adı: ', h('strong', { class: 'mono' }, t.requestedDomain), ' ',
      domainStatusChip(t.requestedDomainStatus)) : null,
    // Yeni paketlerde siteyi Pro + Site açar; ayrı site paketi yalnızca eski koşullarda (ya da açık kalmış sitede) görünür.
    t.plan === 'legacy' || (t.plan !== 'pro' && plan !== 'none') ? planRow(t, plan, domains.length, reload)
      : plan === 'none' ? h('p', { class: 'muted' }, 'Site kapalı. "Pro + Site" paketiyle açılır.') : null,
    setup.subdomain && plan !== 'none' ? h('p', { class: 'hint' }, 'Kendiliğinden verilen adres: ',
      h('a', { href: siteUrl(setup.subdomain), target: '_blank', rel: 'noopener', class: 'mono label-link' }, setup.subdomain),
      '. Kendi alan adı eklenip doğrulanınca site o adreste yayınlanır.') : null,
    setup.addresses.length ? null : h('div', { class: 'callout', role: 'status' }, h('strong', {}, 'Sunucu adresi ayarlanmamış. '),
      'Alan adları eklenebilir ama doğrulanamaz. Sunucunun genel IP adresini Sites__ServerAddresses (canlıda SERVER_IP) ayarına yazın.'),
    h('div', { class: 'table-wrap table-flat' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['Alan adı', 'Durum', 'Son denetim', ''].map(c => h('th', {}, c)))), h('tbody', {}, rows))),
    dnsHelp(setup));
}

/** Randevu paketi: Ücretsiz / deneme / Pro / Pro + Site / eski koşullar. Ödeme sistem dışında alınır, ayrıca kaydedilir. */
function planCard(t, { requested, requestedAt }, reload) {
  const current = t.plan === 'pro' && t.sitePlan !== 'none' ? 'prosite' : t.plan;
  const select = h('select', { 'aria-label': 'Paket' }, [['free', 'Ücretsiz'], ['trial', 'Pro denemesi'], ['pro', 'Pro'], ['prosite', 'Pro + Site'], ['legacy', 'Eski koşullar (sınırsız)']]
    .map(([v, l]) => h('option', { value: v }, l)));
  select.value = current;
  const until = h('input', { type: 'date', value: t.planUntil ?? '' });
  const untilField = field('Son gün', until, 'Boş bırakılırsa deneme 14 gün, eski koşullar 1 yıl sayılır.');
  const note = h('p', { class: 'hint', 'aria-live': 'polite' });
  const NOTES = {
    free: 'Her türden bir kaynak yeni randevu alır; hatırlatma, SMS ve raporlar kapanır, web sitesi yayından kalkar. Kayıt silinmez.',
    trial: 'Son günden sonra kendiliğinden Ücretsiz olur.',
    pro: 'Sınırsız randevu sistemi; web sitesi kapalıdır. Süresi geçse de kendiliğinden kapanmaz.',
    prosite: 'Pro ve web sitesi; işletme kendi alan adını ekleyebilir. Site en geç bir dakika içinde açılır.',
    legacy: 'Sınırsız kullanım; site paketi eski fiyatlarla aşağıdan ayrıca seçilir. Kendiliğinden kapanmaz.'
  };
  const sync = () => { untilField.hidden = !['trial', 'legacy'].includes(select.value); note.textContent = NOTES[select.value]; };
  select.addEventListener('change', () => { until.value = select.value === t.plan ? t.planUntil ?? '' : ''; sync(); });
  sync();
  const err = errorBox();
  const owner = ownerOf(t);
  return h('section', { class: 'card admin-span-3' },
    h('div', { class: 'card-title-row' }, h('h2', { class: 'card-title' }, 'Paket'),
      h('span', { class: `chip ${t.isPro ? 'chip-active' : 'chip-inactive'}` }, planLabel(t), t.planUntil ? ` · ${fmtDay(t.planUntil)}` : '')),
    requested ? h('div', { class: 'callout', role: 'status' },
      h('strong', {}, `İşletme ${PLAN_LABEL[requested]} paket istiyor`), requestedAt ? ` (${rel(requestedAt)}). ` : '. ',
      owner ? ['Sahibi: ', h('a', { href: `mailto:${owner.email}`, class: 'label-link' }, `${owner.name} <${owner.email}>`),
        owner.phone ? [', ', telLink(owner.phone)] : null, '. '] : null,
      'Ödemeyi aldıktan sonra paketi buradan açın; talep o anda kapanır.') : null,
    h('form', { class: 'plan-form', onSubmit: e => {
      e.preventDefault();
      busy(e.submitter, async () => {
        err.hide();
        try {
          await api(`/api/admin/tenants/${t.id}/plan`, { method: 'PUT', body: { plan: select.value, until: untilField.hidden ? null : until.value || null } });
          toast(`${t.name}: paket ${select.selectedOptions[0].textContent} olarak kaydedildi.`, 'success');
          reload();
        } catch (ex) { err.show(ex.message); }
      });
    } }, h('div', { class: 'payment-fields' }, field('Paket', select), untilField), note, err.el,
      h('button', { class: 'btn btn-primary', type: 'submit' }, icon('check', 'icon icon-sm'), 'Paketi kaydet')));
}

/** Eski koşullardaki işletmenin site paketi: Kapalı / Temel (alt alan adı) / Profesyonel (kendi alan adı). Ödeme sistem dışında alınır. */
const PLAN_VALUE = { none: 'None', basic: 'Basic', professional: 'Professional' };
/** Paketin elle kaydedilen ödemeleri: durum, yeni ödeme, geçmiş. Süre geçince paket kendiliğinden kapanmaz. */
function paymentCard(t, pay, reload) {
  const head = h('div', { class: 'card-title-row' }, h('h2', { class: 'card-title' }, 'Ödemeler'),
    pay.plan !== 'none' ? paymentChip(pay.status, pay.paidUntil) : null);
  if (pay.plan === 'none' && !pay.payments.length) {
    return h('section', { class: 'card admin-span-3' }, head,
      h('p', { class: 'muted' }, 'Ücretli paket yok. Paketi yukarıdan açtıktan sonra aldığınız ödemeyi buraya kaydedin; geçerlilik tarihi buradan izlenir.'));
  }
  const months = h('select', { 'aria-label': 'Süre' }, [1, 3, 6, 12].map(m => h('option', { value: m }, `${m} ay`)));
  const amount = h('input', { type: 'number', min: '0', step: '0.01', inputmode: 'decimal', required: true, 'aria-label': 'Tutar' });
  const today = new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10);
  const paidOn = h('input', { type: 'date', value: today, max: today, 'aria-label': 'Ödeme tarihi' });
  const note = h('input', { type: 'text', maxlength: '300', placeholder: 'ör. havale, dekont no', 'aria-label': 'Not' });
  const period = h('p', { class: 'hint', 'aria-live': 'polite' });
  const sync = (fromMonths = true) => {
    const m = Number(months.value);
    if (fromMonths && pay.monthlyPrice != null) amount.value = String(pay.monthlyPrice * m);
    const from = new Date(`${pay.nextFrom}T00:00:00Z`);
    const until = new Date(from); until.setUTCMonth(until.getUTCMonth() + m); until.setUTCDate(until.getUTCDate() - 1);
    period.textContent = `Bu ödeme ${fmtDay(pay.nextFrom)} – ${fmtDay(until.toISOString().slice(0, 10))} dönemini kapsar.`;
  };
  months.addEventListener('change', () => sync());
  sync();
  const err = errorBox();
  const form = h('form', { class: 'payment-form', onSubmit: e => {
    e.preventDefault();
    busy(e.submitter, async () => {
      err.hide();
      try {
        const res = await api(`/api/admin/tenants/${t.id}/site-payments`, { method: 'POST',
          body: { amount: Number(amount.value), months: Number(months.value), paidOn: paidOn.value || null, note: note.value.trim() || null } });
        toast(`Ödeme kaydedildi; paket ${fmtDay(res.paidUntil)} tarihine kadar ödenmiş.`, 'success');
        reload();
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('div', { class: 'payment-fields' }, field('Süre', months), field('Tutar (₺)', amount), field('Ödeme tarihi', paidOn), field('Not', note)),
    period, err.el,
    h('button', { class: 'btn btn-primary', type: 'submit', disabled: pay.plan === 'none' }, icon('check', 'icon icon-sm'), 'Ödemeyi kaydet'));
  const rows = pay.payments.length ? pay.payments.map(p => h('tr', {},
    h('td', {}, fmtDay(p.paidOn)),
    h('td', {}, PLAN_LABEL[p.plan]),
    h('td', { class: 'num' }, tl(p.amount)),
    h('td', {}, `${fmtDay(p.validFrom)} – ${fmtDay(p.validUntil)}`),
    h('td', { class: 'muted' }, p.note ?? ''),
    h('td', { class: 'actions' }, confirmButton('Sil', 'Silinsin mi?', b => busy(b, async () => {
      try { await api(`/api/admin/site-payments/${p.id}`, { method: 'DELETE' }); toast('Ödeme kaydı silindi.', 'success'); reload(); }
      catch (ex) { toast(ex.message, 'error'); }
    }), 'btn-ghost btn-sm')))) : [emptyRow(6, 'Henüz ödeme kaydı yok.')];
  return h('section', { class: 'card admin-span-3' }, head,
    h('p', { class: 'muted' }, 'Online ödeme yok: aldığınız ödemeyi buraya kaydedin. Yeni dönem, önceki dönemin bitişinden başlar. ',
      ['pro', 'prosite'].includes(pay.plan) ? 'Önerilen tutar KDV hariçtir. ' : null,
      'Süresi geçen paket kendiliğinden kapanmaz; İşletmeler listesindeki "Ödeme" süzgecinden takip edin.'),
    pay.plan === 'none' ? h('div', { class: 'callout' }, 'Şu an ücretli paket yok; yeni ödeme kaydetmek için önce paketi açın.') : form,
    h('div', { class: 'table-wrap table-flat' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['Ödeme tarihi', 'Paket', 'Tutar', 'Dönem', 'Not', ''].map(c => h('th', {}, c)))),
      h('tbody', {}, rows))));
}

function planRow(t, plan, domainCount, reload) {
  const select = h('select', { 'aria-label': 'Site paketi' },
    h('option', { value: 'None' }, 'Kapalı · site yayında değil'),
    h('option', { value: 'Basic' }, 'Temel · alt alan adı'),
    h('option', { value: 'Professional' }, 'Profesyonel · kendi alan adı'));
  select.value = PLAN_VALUE[plan] ?? 'Basic';
  select.addEventListener('change', async () => {
    select.disabled = true;
    try {
      await api(`/api/admin/tenants/${t.id}/site-plan`, { method: 'PUT', body: { plan: select.value } });
      toast({
        Professional: `${t.name} Profesyonel pakete geçti; işletme sahibi kendi alan adını ekleyebilir.`,
        Basic: `${t.name} Temel pakete geçti; site en geç bir dakika içinde alt alan adında açılır.`,
        None: `${t.name} işletmesinin sitesi kapatıldı; en geç bir dakika içinde erişilemez olur.`
      }[select.value], 'success');
      reload();
    } catch (ex) {
      toast(ex.message, 'error');
      select.value = PLAN_VALUE[plan] ?? 'Basic';
      select.disabled = false;
    }
  });
  return h('div', { class: 'inline-form plan-row' }, field('Site paketi', select),
    plan === 'professional' && domainCount ? h('small', { class: 'hint' }, 'Temel pakete geçmek ya da siteyi kapatmak için önce kendi alan adlarını silin.') : null,
    plan === 'none' ? h('small', { class: 'hint' }, 'Site kapalı. Paket satıldığında buradan açın.') : null);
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

  replace(main, 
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
  replace(main, 
    pageHead('Kayıt istekleri', 'Kendi kendine kaydolan ve e-postasını henüz doğrulamamış işletmeler. Bağlantı açılınca işletme kendiliğinden oluşur; '
      + 'e-posta ulaşmadıysa ya da başvuranı tanıyorsanız buradan onaylayabilirsiniz.'),
    h('div', { class: 'table-wrap' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['İşletme', 'Sektör şablonu', 'Paket', 'Alan adı', 'Başvuran', 'İstendi', 'Geçerlilik', ''].map(c => h('th', {}, c)))),
      h('tbody', {}, list.length ? list.map(r => h('tr', {},
        h('td', {}, h('div', { class: 'tenant-cell' }, emblem(tpl[r.template]?.theme ?? 'modern'),
          h('div', {}, h('strong', {}, r.businessName), h('small', { class: 'muted mono' }, `/${r.slug}`)))),
        h('td', {}, tpl[r.template]?.name ?? 'Boş işletme'),
        h('td', {}, r.sitePlan ? h('span', { class: 'chip chip-pending' }, PLAN_LABEL[r.sitePlan]) : 'Ücretsiz'),
        h('td', {}, r.domain ? h('div', { class: 'stack' }, h('span', { class: 'mono' }, r.domain), h('span', {}, domainStatusChip(r.domainStatus)))
          : h('span', { class: 'muted' }, '—')),
        h('td', {}, h('div', { class: 'stack' }, h('span', {}, r.ownerName), h('small', { class: 'muted' }, r.email),
          r.phone ? h('small', {}, telLink(r.phone)) : null)),
        h('td', {}, rel(r.createdAt)),
        h('td', {}, `${fmtUtc(r.expiresAt)}'e kadar`),
        h('td', { class: 'actions' },
          h('button', { class: 'btn btn-primary btn-sm', type: 'button', 'aria-label': `${r.businessName} kaydını onayla`,
            onClick: () => approveSignup(r, tpl[r.template]?.name ?? 'Boş işletme', reload) }, icon('check', 'icon icon-sm'), 'Onayla'),
          confirmButton('Sil', 'Emin misiniz?', b => busy(b, async () => {
            try { await api(`/api/admin/signups/${r.id}`, { method: 'DELETE' }); toast('Kayıt isteği silindi; bağlantı artık çalışmaz.', 'success'); reload(); }
            catch (ex) { toast(ex.message, 'error'); }
          }), 'btn-ghost btn-sm')))) : [emptyRow(8, 'Doğrulama ya da onay bekleyen kayıt yok.')]))));
}

// ------------------------------------------------------------------ E-postalar
/** OpenSlot'un kendi e-postaları (kayıt doğrulama, şifre sıfırlama ...): metin, önizleme, deneme. */
async function renderEmails() {
  const { items } = await api('/api/admin/email-templates');
  replace(main, 
    pageHead('E-postalar', 'OpenSlot\'un kendi gönderdiği e-postalar. Konu ve metni değiştirebilir, örnek verilerle önizleyebilir ve '
      + 'kendinize deneme gönderebilirsiniz. Tasarım sabittir; işletmelerin müşterilerine giden e-postalar işletme panelinden düzenlenir.'),
    h('div', { class: 'table-wrap' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['E-posta', 'Konu', 'Durum', ''].map(c => h('th', {}, c)))),
      h('tbody', {}, items.map(item => h('tr', {},
        h('td', {}, h('strong', {}, item.label)),
        h('td', { class: 'template-snippet' }, item.subject),
        h('td', {}, h('span', { class: `chip ${item.custom ? 'chip-active' : 'chip-inactive'}` },
          item.custom ? `Özel · ${rel(item.updatedAt)}` : 'Varsayılan')),
        h('td', { class: 'actions' }, h('button', { class: 'btn btn-ghost btn-sm', type: 'button', 'aria-label': `${item.label} e-postasını düzenle`,
          onClick: () => openTemplateEditor({
            title: `${item.label} e-postası`, isEmail: true, subject: item.subject, body: item.body, maxLength: item.maxLength,
            placeholders: item.placeholders, custom: item.custom,
            preview: d => api('/api/admin/email-templates/preview', { method: 'POST', body: { key: item.key, ...d } }),
            test: d => api('/api/admin/email-templates/test', { method: 'POST', body: { key: item.key, ...d } }),
            save: d => api(`/api/admin/email-templates/${item.key}`, { method: 'PUT', body: d }),
            reset: () => api(`/api/admin/email-templates/${item.key}`, { method: 'DELETE' }),
            onSaved: () => adminRoute()
          }) }, 'Düzenle'))))))));
}

/** E-posta doğrulaması olmadan onay: önce hangi işletmenin, kimin adına açılacağı gösterilir. */
function approveSignup(r, templateName, reload) {
  const err = errorBox();
  const save = h('button', { class: 'btn btn-primary', type: 'button', onClick: () => busy(save, async () => {
    err.hide();
    try {
      const res = await api(`/api/admin/signups/${r.id}/approve`, { method: 'POST' });
      m.close();
      toast(`"${res.name}" açıldı. ${res.notified
        ? 'Başvurana "işletmeniz açıldı" e-postası gönderildi.'
        : 'Bilgi e-postası gönderilemedi; başvurana kayıtta belirlediği şifreyle giriş yapabileceğini siz bildirin.'}`,
        res.notified ? 'success' : 'warning');
      reload();
    } catch (ex) {
      err.show(ex.message);
      if ([400, 404, 409].includes(ex.status)) refreshPendingBadge();
    }
  }) }, 'Onayla ve işletmeyi aç');
  const m = openModal({ title: `"${r.businessName}" onaylansın mı?`, body: [
    h('p', {}, h('strong', {}, r.businessName), h('span', { class: 'mono' }, ` /${r.slug}`), ' işletmesi ',
      h('strong', {}, templateName.toLocaleLowerCase('tr')), ' şablonuyla açılır; ', h('strong', {}, r.ownerName), ` (${r.email}) işletme sahibi olur.`),
    h('p', {}, 'Başvuran, kayıt sırasında belirlediği şifreyle giriş yapar. E-posta gönderilebiliyorsa "işletmeniz açıldı" bildirimi gider.'),
    h('p', { class: 'hint' }, 'E-posta adresi doğrulanmadan açılır. Yalnızca başvuranı tanıyorsanız ya da e-postanın ulaşmadığını '
      + 'başka yoldan teyit ettiyseniz onaylayın.'),
    err.el],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => m.close() }, 'Vazgeç'), save] });
  save.focus();
}

// ------------------------------------------------------------------ Yasal bilgiler

/** Yasal metinlerin sonundaki "Hizmet sağlayıcı" bölümü: OpenSlot'u işleten şirketin bilgileri. */
/** Yöneticinin Telegram bildirimleri ve satış e-postası. */
async function renderAlerts() {
  const body = h('div');
  const [sales] = await Promise.all([salesCard(), renderTelegram(body)]);
  replace(main, pageHead('Bildirimler', 'Yeni üyelik, destek talebi ve paket isteği olunca Telegram\'ınıza mesaj gelir; paket istekleri satış e-postanıza da düşer.'),
    h('div', { class: 'tg-stack' }, body, sales));
}

/** Bütün işletmelerin ortak WhatsApp numarası. */
async function renderWhatsAppPage() {
  const body = h('div');
  await renderWhatsApp(body);
  replace(main, pageHead('WhatsApp', 'Müşterilere randevu onayı, hatırlatma, saat değişikliği ve iptal mesajları tek OpenSlot numarasından gider.'), body);
}

async function renderLegal() {
  const info = await api('/api/admin/legal');
  const err = errorBox();
  const input = (name, attrs = {}) => h('input', { name, value: info[name] ?? '', ...attrs });
  const f = {
    companyName: input('companyName', { maxlength: 200, autocomplete: 'organization' }),
    address: h('textarea', { name: 'address', rows: 2, maxlength: 400, autocomplete: 'street-address' }, info.address ?? ''),
    taxOffice: input('taxOffice', { maxlength: 100 }),
    taxNumber: input('taxNumber', { maxlength: 20, inputmode: 'numeric' }),
    mersis: input('mersis', { maxlength: 20, inputmode: 'numeric' }),
    email: input('email', { type: 'email', maxlength: 200, autocomplete: 'email' }),
    phone: input('phone', { type: 'tel', maxlength: 30, autocomplete: 'tel' }),
    kep: input('kep', { maxlength: 200 }),
    court: input('court', { maxlength: 100 })
  };
  const status = h('p', { class: 'muted', role: 'status' });
  const showStatus = (missing, updatedAt) => {
    status.textContent = missing.length
      ? `Eksik: ${missing.join(', ')}. Eksik alanlar metinlerde "girilmedi" olarak görünür.`
      : `Zorunlu bilgiler tamam${updatedAt ? ` · son kayıt ${rel(updatedAt)}` : ''}.`;
  };
  showStatus(info.missing, info.updatedAt);
  const save = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Kaydet');
  const docs = [['kullanim-kosullari', 'Kullanım koşulları'], ['gizlilik', 'Gizlilik'], ['mesafeli-satis', 'Mesafeli satış']];

  replace(main, 
    pageHead('Yasal bilgiler', 'Kullanım koşulları, gizlilik politikası ve mesafeli satış sözleşmesinin sonundaki "Hizmet sağlayıcı" '
      + 'bölümü bu bilgilerle dolar. Kaydettiğiniz anda sayfalarda görünür.'),
    h('form', { class: 'card card-narrow', novalidate: true, onSubmit: e => {
      e.preventDefault();
      err.hide();
      const body = Object.fromEntries(Object.entries(f).map(([k, el]) => [k, el.value.trim()]));
      busy(save, async () => {
        try {
          const r = await api('/api/admin/legal', { method: 'PUT', body });
          showStatus(r.missing, r.updatedAt);
          toast('Yasal bilgiler kaydedildi.', 'success');
        } catch (ex) { err.show(ex.message); }
      });
    } },
      h('h2', {}, 'Hizmet sağlayıcı'),
      field('Unvan', f.companyName, 'Şirketin tam ticari unvanı ya da şahıs işletmesinde ad soyad. Zorunlu.'),
      field('Adres', f.address, 'Tebligat adresi. Zorunlu.'),
      h('div', { class: 'field-row' },
        field('Vergi dairesi', f.taxOffice),
        field('Vergi numarası', f.taxNumber, 'Şahıs işletmesinde TC kimlik numarası. Zorunlu.')),
      h('div', { class: 'field-row' },
        field('E-posta', f.email, 'Metinlerde iletişim adresi olarak görünür. Zorunlu.'),
        field('Telefon', f.phone, 'İsteğe bağlı.')),
      h('div', { class: 'field-row' },
        field('MERSİS numarası', f.mersis, 'Şirketlerde; yoksa boş bırakın.'),
        field('KEP adresi', f.kep, 'İsteğe bağlı.')),
      field('Yetkili mahkeme yeri', f.court, 'Uyuşmazlıklarda yetkili mahkeme ve icra daireleri, ör. İstanbul (Çağlayan).'),
      status, err.el,
      h('div', { class: 'toolbar' }, save,
        docs.map(([slug, label]) => h('a', { class: 'btn btn-ghost', href: `/yasal/${slug}`, target: '_blank', rel: 'noopener' }, label)))),
    h('p', { class: 'muted card-narrow' }, 'Metinlerin kendisi taslaktır; yayından önce bir hukukçuya okutun.'));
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

  replace(main, 
    pageHead('Denetim kaydı', 'Tüm işletmelerdeki girişler, değişiklikler ve yetkisiz denemeler.'),
    h('div', { class: 'toolbar admin-toolbar' }, h('label', { class: 'search-box' }, icon('search'), search), tenant),
    h('div', { class: 'table-wrap' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['Zaman', 'İşletme', 'Kim', 'Ne', 'IP'].map(c => h('th', {}, c)))), tbody)),
    h('div', { class: 'pager' }, prev, info, next));
  await load();
}

// ------------------------------------------------------------------ Destek talepleri

const SUPPORT_FILTERS = [['open', 'Açık'], ['answered', 'Yanıtlandı'], ['closed', 'Kapandı'], ['all', 'Tümü']];

async function renderSupportAdmin(params, arg) {
  if (arg) return renderSupportTicket(Number(arg));
  const status = SUPPORT_FILTERS.some(f => f[0] === params.get('durum')) ? params.get('durum') : 'open';
  const list = await api(`/api/admin/support?status=${status}`);
  refreshSupportBadge();
  const segs = h('div', { class: 'segmented', role: 'group', 'aria-label': 'Durum' }, SUPPORT_FILTERS.map(([k, label]) =>
    h('button', { class: 'seg', type: 'button', 'aria-pressed': String(k === status), onClick: () => go(`#/admin/destek?durum=${k}`) }, label)));
  const rows = list.map(t => h('tr', { class: 'support-row', tabindex: '0', role: 'link', 'aria-label': `${t.tenantName}: ${t.subject}`,
    onClick: () => go(`#/admin/destek/${t.id}`), onKeydown: e => { if (e.key === 'Enter') go(`#/admin/destek/${t.id}`); } },
    h('td', {}, h('div', { class: 'stack' }, h('strong', {}, t.subject), h('small', { class: 'muted' }, `${t.categoryLabel} · #${t.id} · ${t.messageCount} mesaj`))),
    h('td', {}, h('div', { class: 'stack' }, h('span', {}, t.tenantName), h('small', { class: 'muted mono' }, `/${t.tenantSlug}`))),
    h('td', {}, supportChip(t.status)),
    h('td', {}, h('span', { title: fmtUtc(t.lastMessageAt) }, rel(t.lastMessageAt)))));
  replace(main, 
    pageHead('Destek talepleri', 'İşletmelerin panelden açtığı talepler. Yanıtınız işletmenin panelinde görünür ve talebi açana e-postayla gider.'),
    h('div', { class: 'toolbar admin-filters' }, segs),
    h('div', { class: 'table-wrap' }, h('table', { class: 'table admin-table' },
      h('thead', {}, h('tr', {}, ['Talep', 'İşletme', 'Durum', 'Son hareket'].map(c => h('th', {}, c)))),
      h('tbody', {}, rows.length ? rows : [emptyRow(4, status === 'open' ? 'Yanıt bekleyen talep yok.' : 'Bu durumda talep yok.')]))));
}

async function renderSupportTicket(id) {
  const t = await api(`/api/admin/support/${id}`);
  refreshSupportBadge();
  const reload = () => adminRoute();
  const reply = h('textarea', { required: true, maxlength: 4000, rows: 5, placeholder: 'Yanıtınızı yazın' });
  const err = errorBox();
  const send = h('button', { class: 'btn btn-primary', type: 'submit' }, icon('send', 'icon icon-sm'), 'Yanıtla');
  const files = attachPicker('/api/admin/support/attachments', err);
  const setStatus = (action, msg) => h('button', { class: 'btn btn-ghost', type: 'button', onClick: e => busy(e.currentTarget, async () => {
    try { await api(`/api/admin/support/${id}/${action}`, { method: 'POST' }); toast(msg, 'success'); reload(); }
    catch (ex) { toast(ex.message, 'error'); }
  }) }, action === 'close' ? 'Kapat' : 'Yeniden aç');
  const person = (label, u) => u ? h('p', {}, h('span', { class: 'muted' }, `${label}: `), u.name, ' · ',
    h('a', { href: `mailto:${u.email}`, class: 'label-link' }, u.email), u.phone ? [' · ', telLink(u.phone)] : null) : null;
  replace(main, 
    pageHead(t.subject, `${t.categoryLabel} · #${t.id} · ${fmtUtc(t.createdAt)} tarihinde açıldı`,
      h('a', { href: '#/admin/destek', class: 'btn btn-ghost' }, icon('back', 'icon icon-sm'), 'Tüm talepler'),
      t.status === 'closed' ? setStatus('reopen', 'Talep yeniden açıldı.') : setStatus('close', 'Talep kapatıldı.')),
    h('div', { class: 'admin-grid' },
      h('section', { class: 'card admin-span-2 support-ticket' },
        h('div', { class: 'card-title-row' }, h('h2', { class: 'card-title' }, 'Yazışma'), supportChip(t.status)),
        supportThread(t.messages, true, '/api/admin/support/attachments/'),
        h('form', { class: 'support-reply', novalidate: true, onSubmit: e => {
          e.preventDefault();
          err.hide();
          if (!reply.value.trim()) { reply.focus(); return err.show('Yanıt yazın.'); }
          if (files.uploading()) return err.show('Dosyalar yükleniyor, birazdan tekrar deneyin.');
          busy(send, async () => {
            try {
              await api(`/api/admin/support/${id}/messages`, { method: 'POST', body: { body: reply.value.trim(), attachmentIds: files.ids() } });
              toast('Yanıt gönderildi.', 'success');
              reload();
            } catch (ex) { err.show(ex.message); }
          });
        } }, field('Yanıtınız', reply, 'İşletme panelinde "OpenSlot ekibi" adıyla görünür.'), files.el, err.el, h('div', { class: 'support-actions' }, send))),
      h('section', { class: 'card' },
        h('h2', { class: 'card-title' }, 'İşletme'),
        h('p', {}, h('a', { href: `#/admin/isletme/${t.tenant.id}`, class: 'label-link' }, h('strong', {}, t.tenant.name)), ' ',
          h('small', { class: 'muted mono' }, `/${t.tenant.slug}`)),
        person('Talebi açan', t.opener),
        t.owner && t.owner.email !== t.opener?.email ? person('Sahibi', t.owner) : null)));
  sendOnCtrlEnter(reply, reply.form);
}
