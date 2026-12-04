import { api, getSession, setSession, setUnauthorizedHandler, tenantPath, ApiError } from './api.js';
import { h, field, errorBox, busy, toast } from './dom.js';
import { renderCalendar } from './calendar.js';
import { renderBookings } from './bookings.js';

const root = document.getElementById('app');

const ROLE_LABELS = { PlatformAdmin: 'Platform yöneticisi', Owner: 'İşletme sahibi', Staff: 'Personel' };

const ROUTES = {
  takvim: { title: 'Takvim', render: renderCalendar },
  rezervasyonlar: { title: 'Rezervasyonlar', render: renderBookings }
};

/** Görünümlerin paylaştığı bağlam: işletme, kullanıcı, kaynak ve hizmet listeleri. */
const ctx = {
  session: null,
  resources: [],
  services: [],
  async loadReferenceData() {
    const [resources, services] = await Promise.all([
      api(tenantPath('/resources')),
      api(tenantPath('/services?includeInactive=true'))
    ]);
    ctx.resources = resources.sort((a, b) => a.type.localeCompare(b.type, 'tr') || a.id - b.id);
    ctx.services = services;
  },
  resource: id => ctx.resources.find(r => r.id === id),
  service: id => ctx.services.find(s => s.id === id)
};

setUnauthorizedHandler(() => {
  setSession(null);
  renderLogin('Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.');
});

// ------------------------------------------------------------------ Giriş

function renderLogin(message) {
  document.title = 'Giriş · OpenSlot';
  const email = h('input', { type: 'email', autocomplete: 'username', required: true, autofocus: true });
  const password = h('input', { type: 'password', autocomplete: 'current-password', required: true });
  const err = errorBox();
  const submit = h('button', { class: 'btn btn-primary btn-block', type: 'submit' }, 'Giriş yap');
  if (message) err.show(message);

  const form = h('form', { class: 'login-card', novalidate: true, onSubmit: e => {
    e.preventDefault();
    if (!email.value || !password.value) return err.show('E-posta ve şifre zorunlu.');
    busy(submit, async () => {
      err.hide();
      try {
        const res = await api('/api/auth/login', { method: 'POST', auth: false, body: { email: email.value, password: password.value } });
        setSession({ token: res.token, expiresAt: res.expiresAt, user: res.user, tenant: null });
        await start();
      } catch (ex) {
        err.show(ex.message);
        password.value = '';
        password.focus();
      }
    });
  } },
    h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
    h('p', { class: 'muted' }, 'Yönetim paneline giriş'),
    field('E-posta', email),
    field('Şifre', password),
    err.el,
    submit);

  root.replaceChildren(h('main', { class: 'login-page' }, form));
}

// ------------------------------------------------------------------ Açılış

async function start() {
  const s = getSession();
  if (!s) return renderLogin();

  let me;
  try {
    me = await api('/api/auth/me');
  } catch (ex) {
    if (ex instanceof ApiError && ex.status === 401) return; // handler giriş ekranını gösterdi
    return renderFatal(ex.message);
  }
  s.user = me.user;
  if (me.tenant) s.tenant = me.tenant;
  setSession(s);

  // Platform yöneticisi bir işletmeye bağlı değildir: önce işletme seçer.
  if (!s.tenant) return renderTenantPicker();
  await enterTenant();
}

async function renderTenantPicker() {
  document.title = 'İşletme seç · OpenSlot';
  let tenants;
  try { tenants = await api('/api/tenants'); }
  catch (ex) { return renderFatal(ex.message); }

  const list = h('ul', { class: 'tenant-list' }, tenants.map(t =>
    h('li', {}, h('button', { class: 'tenant-item', type: 'button', onClick: async () => {
      const s = getSession();
      s.tenant = t;
      setSession(s);
      await enterTenant();
    } }, h('strong', {}, t.name), h('span', { class: 'muted' }, `/${t.slug}`)))));

  root.replaceChildren(h('main', { class: 'login-page' },
    h('div', { class: 'login-card' },
      h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('p', { class: 'muted' }, 'Yönetmek istediğiniz işletmeyi seçin'),
      tenants.length ? list : h('p', {}, 'Henüz işletme yok.'),
      h('button', { class: 'btn btn-ghost btn-block', type: 'button', onClick: logout }, 'Çıkış yap'))));
}

async function enterTenant() {
  ctx.session = getSession();
  try { await ctx.loadReferenceData(); }
  catch (ex) {
    if (ex instanceof ApiError && ex.status === 401) return;
    return renderFatal(ex.message);
  }
  renderShell();
  route();
}

function logout() {
  setSession(null);
  location.hash = '';
  renderLogin();
}

function renderFatal(message) {
  root.replaceChildren(h('main', { class: 'login-page' },
    h('div', { class: 'login-card' },
      h('p', { class: 'form-error', role: 'alert' }, message),
      h('button', { class: 'btn btn-primary btn-block', type: 'button', onClick: () => start() }, 'Tekrar dene'),
      h('button', { class: 'btn btn-ghost btn-block', type: 'button', onClick: logout }, 'Çıkış yap'))));
}

// ------------------------------------------------------------------ Kabuk ve yönlendirme

let main;

function renderShell() {
  const s = ctx.session;
  const nav = h('nav', { class: 'nav', 'aria-label': 'Ana menü' },
    Object.entries(ROUTES).map(([key, r]) => h('a', { href: `#/${key}`, dataset: { route: key } }, r.title)));

  const switchTenant = s.user.role === 'PlatformAdmin'
    ? h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => {
        s.tenant = null; setSession(s); location.hash = ''; renderTenantPicker();
      } }, 'İşletme değiştir')
    : null;

  main = h('main', { class: 'content', id: 'main', tabindex: '-1' });
  root.replaceChildren(
    h('a', { class: 'skip-link', href: '#main' }, 'İçeriğe geç'),
    h('header', { class: 'topbar' },
      h('div', { class: 'brand' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('span', { class: 'tenant-name' }, s.tenant.name),
      nav,
      h('div', { class: 'userbox' },
        h('span', { class: 'user-name' }, s.user.name, h('small', {}, ROLE_LABELS[s.user.role] ?? s.user.role)),
        switchTenant,
        h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: logout }, 'Çıkış'))),
    main);
}

function route() {
  if (!main || !ctx.session?.tenant) return;
  const requested = location.hash.replace(/^#\/?/, '').split('?')[0];
  const key = requested in ROUTES ? requested : 'takvim';
  const r = ROUTES[key];
  for (const a of document.querySelectorAll('.nav a')) {
    if (a.dataset.route === key) a.setAttribute('aria-current', 'page');
    else a.removeAttribute('aria-current');
  }
  document.title = `${r.title} · ${ctx.session.tenant.name} · OpenSlot`;
  main.replaceChildren();
  r.render(main, ctx).catch(ex => {
    if (ex instanceof ApiError && ex.status === 401) return;
    toast(ex.message, 'error');
  });
}

window.addEventListener('hashchange', route);
start();
