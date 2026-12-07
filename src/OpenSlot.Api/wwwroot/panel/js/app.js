import { api, getSession, setSession, setUnauthorizedHandler, tenantPath, ApiError } from './api.js';
import { h, field, errorBox, busy, toast, openModal } from './dom.js';
import { renderCalendar, resetCalendar } from './calendar.js';
import { renderToday } from './today.js';
import { renderBookings, resetBookingFilters } from './bookings.js';
import { renderCustomers } from './customers.js';
import { renderReports } from './reports.js';
import { renderResources } from './resources.js';
import { renderServices } from './services.js';
import { renderSettings } from './settings.js';
import { setTimeZone } from './time.js';

const root = document.getElementById('app');

const ROLE_LABELS = { PlatformAdmin: 'Platform yöneticisi', Owner: 'İşletme sahibi', Staff: 'Personel' };

const ROUTES = {
  bugun: { title: 'Bugün', render: renderToday },
  takvim: { title: 'Takvim', render: renderCalendar },
  rezervasyonlar: { title: 'Rezervasyonlar', render: renderBookings },
  musteriler: { title: 'Müşteriler', render: renderCustomers },
  raporlar: { title: 'Raporlar', render: renderReports },
  kaynaklar: { title: 'Kaynaklar', render: renderResources },
  hizmetler: { title: 'Hizmetler', render: renderServices },
  ayarlar: { title: 'Ayarlar', render: renderSettings }
};

/** Görünümlerin paylaştığı bağlam: işletme ayarları, kullanıcı, kaynak türü/kaynak/hizmet listeleri. */
const ctx = {
  session: null,
  settings: null,
  resourceTypes: [],
  resources: [],
  services: [],
  /** Yönetim işlemleri (ekle/düzenle/sil): işletme sahibi ve platform yöneticisi. Personel yalnızca görür. */
  get canEdit() { return ['Owner', 'PlatformAdmin'].includes(ctx.session?.user.role); },
  async loadReferenceData() {
    const [settings, types, resources, services] = await Promise.all([
      api(tenantPath('/settings')),
      api(tenantPath('/resource-types')),
      api(tenantPath('/resources')),
      api(tenantPath('/services?includeInactive=true'))
    ]);
    ctx.settings = settings;
    setTimeZone(settings.timeZone);
    ctx.resourceTypes = types;
    // Sunucu SortOrder'a göre sıralar; takvim sütunları da bu sırayı izler.
    ctx.resources = resources;
    ctx.services = services;
  },
  resource: id => ctx.resources.find(r => r.id === id),
  service: id => ctx.services.find(s => s.id === id),
  money(value) {
    try { return new Intl.NumberFormat('tr-TR', { style: 'currency', currency: ctx.settings.currency }).format(value); }
    catch { return `${value} ${ctx.settings.currency}`; }
  },
  onTenantRenamed(name) {
    const s = getSession();
    s.tenant.name = name;
    setSession(s);
    const el = document.querySelector('.tenant-name');
    if (el) el.textContent = name;
  }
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
    h('li', {}, h('button', { class: `tenant-item${t.suspendedAt ? ' is-suspended' : ''}`, type: 'button', onClick: async () => {
      const s = getSession();
      s.tenant = t;
      setSession(s);
      await enterTenant();
    } }, h('strong', {}, t.name), h('span', { class: 'muted' }, `/${t.slug}`),
      t.suspendedAt ? h('span', { class: 'chip chip-locked' }, 'Askıda') : null))));

  root.replaceChildren(h('main', { class: 'login-page' },
    h('div', { class: 'login-card' },
      h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('p', { class: 'muted' }, 'Yönetmek istediğiniz işletmeyi seçin'),
      tenants.length ? list : h('p', {}, 'Henüz işletme yok.'),
      h('button', { class: 'btn btn-primary btn-block', type: 'button', onClick: openCreateTenant }, '+ Yeni işletme'),
      h('button', { class: 'btn btn-ghost btn-block', type: 'button', onClick: logout }, 'Çıkış yap'))));
}

/** İŞL-01: platform yöneticisi işletmeyi ve işletme sahibi hesabını birlikte açar. İŞL-05: sektör şablonu. */
async function openCreateTenant() {
  let templates = [];
  try { templates = await api('/api/tenants/templates'); } catch { /* şablonsuz devam */ }
  const templateBox = templateChooser(templates);
  const name = h('input', { type: 'text', required: true, maxlength: 200, autocomplete: 'off' });
  const slug = h('input', { type: 'text', required: true, maxlength: 100, autocomplete: 'off', spellcheck: 'false',
    pattern: '[a-z0-9]+(-[a-z0-9]+)*', placeholder: 'ornek-isletme' });
  let slugTouched = false;
  slug.addEventListener('input', () => { slugTouched = true; });
  name.addEventListener('input', () => { if (!slugTouched) slug.value = slugify(name.value); });
  const ownerName = h('input', { type: 'text', maxlength: 200, autocomplete: 'off' });
  const ownerEmail = h('input', { type: 'email', maxlength: 256, autocomplete: 'off' });
  const ownerPassword = h('input', { type: 'password', maxlength: 128, autocomplete: 'new-password' });
  const err = errorBox();
  const save = h('button', { class: 'btn btn-primary', type: 'submit', form: 'tenant-form' }, 'İşletmeyi oluştur');

  const form = h('form', { id: 'tenant-form', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    const withOwner = ownerEmail.value.trim() !== '';
    if (!name.value.trim() || !slug.value.trim()) return err.show('İşletme adı ve kısa ad zorunlu.');
    if (withOwner && (!ownerName.value.trim() || !ownerPassword.value)) return err.show('İşletme sahibi için ad ve şifre de girin.');
    busy(save, async () => {
      try {
        const t = await api('/api/tenants', { method: 'POST', body: {
          name: name.value.trim(), slug: slug.value.trim(),
          ownerEmail: withOwner ? ownerEmail.value.trim() : null,
          ownerName: withOwner ? ownerName.value.trim() : null,
          ownerPassword: withOwner ? ownerPassword.value : null,
          template: templateBox.value() || null
        } });
        modal.close();
        toast(`"${t.name}" oluşturuldu.`, 'success');
        const s = getSession();
        s.tenant = { id: t.id, name: t.name, slug: t.slug };
        setSession(s);
        location.hash = templateBox.value() ? '#/takvim' : '#/ayarlar';
        await enterTenant();
      } catch (ex) { err.show(ex.message); }
    });
  } },
    field('İşletme adı', name),
    field('Kısa ad', slug, 'Adreslerde kullanılır: /api/t/kisa-ad. Küçük harf, rakam ve tire. Sonradan değiştirilemez.'),
    templateBox.el,
    h('fieldset', { class: 'group' }, h('legend', {}, 'İşletme sahibi (isteğe bağlı)'),
      field('Ad soyad', ownerName), field('E-posta', ownerEmail),
      field('Geçici şifre', ownerPassword, 'En az 8 karakter, en az bir harf ve bir rakam.')),
    err.el);

  const modal = openModal({
    title: 'Yeni işletme',
    wide: templates.length > 0,
    body: form,
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), save]
  });
  name.focus();
}

const TR_MAP = { ç: 'c', ğ: 'g', ı: 'i', ö: 'o', ş: 's', ü: 'u', â: 'a', î: 'i', û: 'u' };
const slugify = v => v.toLocaleLowerCase('tr-TR').replace(/[çğıöşüâîû]/g, c => TR_MAP[c])
  .normalize('NFKD').replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 100);

async function enterTenant() {
  ctx.session = getSession();
  // Önceki işletmenin filtre ve seçimleri taşınmasın (platform yöneticisi işletme değiştirebilir).
  resetCalendar();
  resetBookingFilters();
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
  const key = requested in ROUTES ? requested : 'bugun';
  const r = ROUTES[key];
  for (const a of document.querySelectorAll('.nav a')) {
    if (a.dataset.route === key) a.setAttribute('aria-current', 'page');
    else a.removeAttribute('aria-current');
  }
  document.title = `${r.title} · ${ctx.session.tenant.name} · OpenSlot`;
  main.replaceChildren();
  // İŞL-04: askıdaki işletmede her ekranın üstünde uyarı.
  if (ctx.settings?.suspendedAt)
    main.append(h('div', { class: 'callout callout-danger', role: 'status' },
      h('strong', {}, 'İşletme askıya alındı. '),
      'Widget ve panel yeni rezervasyon kabul etmiyor; mevcut rezervasyonlar ve kayıtlar görüntülenebilir.',
      ctx.settings.suspensionReason ? h('span', { class: 'sub' }, `Gerekçe: ${ctx.settings.suspensionReason}`) : null));
  r.render(main, ctx).catch(ex => {
    if (ex instanceof ApiError && ex.status === 401) return;
    toast(ex.message, 'error');
  });
}

window.addEventListener('hashchange', route);
start();

/** Sektör şablonu seçimi: "Boş işletme" + hazır şablonlar (ne oluşturulacağı özetiyle). */
function templateChooser(templates) {
  const options = [{ key: '', name: 'Boş işletme', icon: '📝', description: 'Kaynak ve hizmetleri kendiniz tanımlarsınız.' }, ...templates];
  const el = h('fieldset', { class: 'group template-choice' }, h('legend', {}, 'Başlangıç şablonu'),
    h('div', { class: 'template-grid' }, options.map((t, i) => h('label', { class: 'template-card' },
      h('input', { type: 'radio', name: 'tenant-template', value: t.key, checked: i === 0 }),
      h('span', { class: 'template-icon', 'aria-hidden': 'true' }, t.icon),
      h('span', { class: 'template-text' },
        h('strong', {}, t.name),
        h('span', { class: 'muted' }, t.description),
        t.resources ? h('small', {}, `Kaynaklar: ${t.resources.join(', ')}`) : null,
        t.services ? h('small', {}, `Hizmetler: ${t.services.join(', ')}`) : null)))),
    templates.length ? h('p', { class: 'hint' }, 'Şablon yalnızca başlangıç içindir; her şey sonra panelden değiştirilebilir.') : null);
  return { el, value: () => el.querySelector('input:checked')?.value ?? '' };
}
