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
import { icon, SECTOR_LABELS } from './icons.js';

const root = document.getElementById('app');

const ROLE_LABELS = { PlatformAdmin: 'Platform yöneticisi', Owner: 'İşletme sahibi', Staff: 'Personel' };

const ROUTES = {
  bugun: { title: 'Bugün', icon: 'home', group: 'Günlük', render: renderToday },
  takvim: { title: 'Takvim', icon: 'calendar', group: 'Günlük', render: renderCalendar },
  rezervasyonlar: { title: 'Rezervasyonlar', icon: 'list', group: 'Günlük', render: renderBookings },
  musteriler: { title: 'Müşteriler', icon: 'users', group: 'Günlük', render: renderCustomers },
  raporlar: { title: 'Raporlar', icon: 'chart', group: 'İşletme', render: renderReports },
  kaynaklar: { title: 'Kaynaklar', icon: 'layers', group: 'İşletme', render: renderResources },
  hizmetler: { title: 'Hizmetler', icon: 'tag', group: 'İşletme', render: renderServices },
  ayarlar: { title: 'Ayarlar', icon: 'settings', group: 'İşletme', render: renderSettings }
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
    applyPanelTheme(settings.theme);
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
    for (const el of document.querySelectorAll('.tenant-name')) el.textContent = name;
  }
};

setUnauthorizedHandler(() => {
  setSession(null);
  renderLogin('Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.');
});

// ------------------------------------------------------------------ Giriş

/**
 * Panel, işletmenin widget tasarımıyla aynı sektör temasını giyer (app.css → html[data-theme]).
 * Giriş, kayıt ve işletme seçimi ekranları OpenSlot'un kendi (modern) tasarımıyla kalır.
 */
function applyPanelTheme(theme) {
  const key = theme && theme in SECTOR_LABELS ? theme : 'modern';
  document.documentElement.dataset.theme = key;
  // Tasarım kaydedilince yan menüdeki amblem ve sektör adı da güncellenir.
  for (const el of document.querySelectorAll('.tenant-emblem')) el.replaceChildren(icon(key));
  for (const el of document.querySelectorAll('.tenant-sector')) el.textContent = SECTOR_LABELS[key];
}

/** Giriş, kayıt ve işletme seçimi ekranlarının ortak düzeni: solda marka paneli, sağda form. */
function authPage(card) {
  return h('main', { class: 'login-page' },
    h('aside', { class: 'login-aside', 'aria-hidden': 'true' },
      h('div', { class: 'brand brand-light' }, h('span', { class: 'brand-mark' }), 'OpenSlot'),
      h('div', { class: 'login-pitch' },
        h('p', { class: 'login-kicker' }, 'Randevu ve rezervasyon yönetimi'),
        h('p', { class: 'login-headline' }, 'Takviminiz düzenli, müşterileriniz bir tık uzakta.'),
        h('ul', { class: 'login-points' },
          ['Sitenize tek satırla eklenen rezervasyon widget\'ı', 'Kaynak, hizmet ve çalışma saati yönetimi',
            'Hatırlatma, rapor ve KVKK araçları'].map(t => h('li', {}, icon('check'), t)))),
      h('p', { class: 'login-foot' }, '15 sektöre özel tasarım · berberden halı sahaya')),
    h('div', { class: 'login-main' }, card));
}

function renderLogin(message, { notice, email: presetEmail } = {}) {
  applyPanelTheme(null);
  document.title = 'Giriş · OpenSlot';
  const email = h('input', { type: 'email', autocomplete: 'username', required: true, autofocus: !presetEmail, value: presetEmail ?? '' });
  const password = h('input', { type: 'password', autocomplete: 'current-password', required: true, autofocus: !!presetEmail });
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
        if (location.hash.startsWith('#/kayit') || location.hash.startsWith('#/dogrula')) location.hash = '';
        await start();
      } catch (ex) {
        err.show(ex.message);
        password.value = '';
        password.focus();
      }
    });
  } },
    h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
    h('h1', { class: 'login-title' }, 'Tekrar hoş geldiniz'),
    h('p', { class: 'muted' }, 'Yönetim panelinize giriş yapın.'),
    notice ? h('div', { class: 'callout callout-success', role: 'status' }, notice) : null,
    field('E-posta', email),
    field('Şifre', password),
    err.el,
    submit,
    h('p', { class: 'login-switch' }, 'İşletmeniz henüz kayıtlı değil mi? ', h('a', { href: '#/kayit' }, 'Ücretsiz kayıt olun')));

  root.replaceChildren(authPage(form));
}

// ------------------------------------------------------------------ Kendi kendine kayıt (e-posta doğrulamalı)

/** Oturum yokken açılabilen sayfalar. İşlendiyse true döner. */
function publicRoute() {
  const hash = location.hash;
  const verify = hash.match(/^#\/dogrula\/([A-Za-z0-9_-]+)$/);
  if (verify) { renderVerify(verify[1]); return true; }
  if (hash.startsWith('#/kayit')) { renderSignup(); return true; }
  return false;
}

async function renderSignup() {
  applyPanelTheme(null);
  document.title = 'Kayıt ol · OpenSlot';
  let config;
  try { config = await api('/api/signup/config', { auth: false }); }
  catch (ex) { return renderLogin(ex.message); }
  const back = h('a', { href: '#' }, 'Giriş ekranına dön');
  back.addEventListener('click', e => { e.preventDefault(); location.hash = ''; renderLogin(); });

  if (!config.enabled) {
    root.replaceChildren(authPage(h('div', { class: 'login-card' },
      h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('p', {}, 'Bu kurulumda işletmeler kendi kendine kayıt olamıyor. İşletmenizin açılması için platform yöneticisiyle iletişime geçin.'),
      h('p', { class: 'login-switch' }, back))));
    return;
  }

  const templateBox = templateChooser(config.templates);
  const name = h('input', { type: 'text', required: true, maxlength: 200, autocomplete: 'organization', autofocus: true });
  const slug = h('input', { type: 'text', required: true, maxlength: 100, autocomplete: 'off', spellcheck: 'false',
    pattern: '[a-z0-9]+(-[a-z0-9]+)*', placeholder: 'ornek-isletme' });
  const slugState = h('small', { class: 'hint', 'aria-live': 'polite' });
  let slugTouched = false, slugTimer;
  const checkSlug = () => {
    clearTimeout(slugTimer);
    const v = slug.value.trim();
    if (!v) { slugState.textContent = ''; return; }
    slugTimer = setTimeout(async () => {
      try {
        const r = await api(`/api/signup/slug?value=${encodeURIComponent(v)}`, { auth: false });
        if (slug.value.trim() !== v) return;
        slugState.textContent = r.available ? `✓ Uygun: /api/t/${v}` : r.error;
        slugState.className = r.available ? 'hint text-ok' : 'hint error-text';
      } catch { slugState.textContent = ''; }
    }, 350);
  };
  slug.addEventListener('input', () => { slugTouched = true; checkSlug(); });
  name.addEventListener('input', () => { if (!slugTouched) { slug.value = slugify(name.value); checkSlug(); } });
  const ownerName = h('input', { type: 'text', required: true, maxlength: 200, autocomplete: 'name' });
  const email = h('input', { type: 'email', required: true, maxlength: 256, autocomplete: 'email' });
  const password = h('input', { type: 'password', required: true, maxlength: 128, autocomplete: 'new-password' });
  const accept = h('input', { type: 'checkbox', required: true });
  const err = errorBox();
  const submit = h('button', { class: 'btn btn-primary btn-block', type: 'submit' }, 'Kayıt ol');

  const form = h('form', { class: 'login-card login-card-wide', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!name.value.trim() || !slug.value.trim() || !ownerName.value.trim() || !email.value.trim() || !password.value)
      return err.show('Tüm alanları doldurun.');
    if (!accept.checked) return err.show('Devam etmek için onay kutusunu işaretleyin.');
    busy(submit, async () => {
      try {
        const res = await api('/api/signup', { method: 'POST', auth: false, body: {
          businessName: name.value.trim(), slug: slug.value.trim(), template: templateBox.value() || null,
          ownerName: ownerName.value.trim(), email: email.value.trim(), password: password.value, acceptTerms: true
        } });
        renderSignupSent(res.email, config.tokenHours);
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
    h('h1', { class: 'login-title' }, 'Ücretsiz kayıt olun'),
    h('p', { class: 'muted' }, 'İşletmenizi oluşturun. E-posta adresinizi doğruladığınızda paneliniz hazır olur.'),
    h('fieldset', { class: 'group' }, h('legend', {}, 'İşletme'),
      field('İşletme adı', name),
      field('Kısa ad', slug, 'Rezervasyon adresinizde görünür. Küçük harf, rakam ve tire; sonradan değiştirilemez.'),
      slugState),
    templateBox.el,
    h('fieldset', { class: 'group' }, h('legend', {}, 'Yönetici hesabınız'),
      field('Ad soyad', ownerName),
      field('E-posta', email, 'Doğrulama bağlantısı bu adrese gönderilir.'),
      field('Şifre', password, 'En az 8 karakter, en az bir harf ve bir rakam.')),
    h('label', { class: 'check' }, accept,
      h('span', {}, 'Ad, e-posta ve işletme bilgilerimin hesap oluşturmak ve hizmeti sunmak amacıyla işlenmesini kabul ediyorum.')),
    err.el,
    submit,
    h('p', { class: 'login-switch' }, 'Zaten hesabınız var mı? ', back));

  root.replaceChildren(authPage(form));
}

function renderSignupSent(email, hours) {
  applyPanelTheme(null);
  document.title = 'E-postanızı kontrol edin · OpenSlot';
  const back = h('a', { href: '#' }, 'Giriş ekranına dön');
  back.addEventListener('click', e => { e.preventDefault(); location.hash = ''; renderLogin(); });
  root.replaceChildren(authPage(h('div', { class: 'login-card', role: 'status' },
    h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
    h('h1', { class: 'login-title' }, 'E-postanızı kontrol edin'),
    h('p', {}, h('strong', {}, email), ' adresine bir doğrulama bağlantısı gönderdik. Kaydınızı tamamlamak için bağlantıyı açın.'),
    h('p', { class: 'muted' }, `Bağlantı ${hours} saat geçerlidir. E-posta birkaç dakika içinde gelmezse istenmeyen (spam) klasörüne bakın ya da bir dakika sonra yeniden kayıt olun.`),
    h('p', { class: 'login-switch' }, back))));
}

async function renderVerify(token) {
  applyPanelTheme(null);
  document.title = 'Kayıt doğrulanıyor · OpenSlot';
  const status = h('p', { role: 'status' }, 'E-posta adresiniz doğrulanıyor…');
  root.replaceChildren(authPage(h('div', { class: 'login-card' },
    h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'), status)));
  try {
    const res = await api('/api/signup/verify', { method: 'POST', auth: false, body: { token } });
    // Kod tek kullanımlık: adres çubuğundan ve geçmişten kaldır.
    history.replaceState(null, '', location.pathname);
    setSession(null);
    renderLogin(null, { email: res.email, notice: `"${res.name}" hazır. Şifrenizle giriş yapın; kaynaklarınızı ve hizmetlerinizi panelden düzenleyebilirsiniz.` });
  } catch (ex) {
    history.replaceState(null, '', location.pathname);
    const again = h('a', { href: '#/kayit' }, 'Yeniden kayıt olun');
    status.replaceChildren(h('span', { class: 'form-error' }, ex.message), h('br'), again);
  }
}

// ------------------------------------------------------------------ Açılış

async function start() {
  // Doğrulama bağlantısı oturum olsa da işlenir; kayıt sayfası yalnızca oturumsuzken.
  if (location.hash.startsWith('#/dogrula/')) return void publicRoute();
  const s = getSession();
  if (!s) return publicRoute() || renderLogin();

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
  applyPanelTheme(null);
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

  root.replaceChildren(authPage(
    h('div', { class: 'login-card' },
      h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('h1', { class: 'login-title' }, 'İşletme seçin'),
      h('p', { class: 'muted' }, 'Yönetmek istediğiniz işletmeyi seçin.'),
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
  document.body.classList.remove('nav-open');
  setSession(null);
  location.hash = '';
  renderLogin();
}

function renderFatal(message) {
  root.replaceChildren(authPage(
    h('div', { class: 'login-card' },
      h('p', { class: 'form-error', role: 'alert' }, message),
      h('button', { class: 'btn btn-primary btn-block', type: 'button', onClick: () => start() }, 'Tekrar dene'),
      h('button', { class: 'btn btn-ghost btn-block', type: 'button', onClick: logout }, 'Çıkış yap'))));
}

// ------------------------------------------------------------------ Kabuk ve yönlendirme

let main;

function renderShell() {
  const s = ctx.session;
  const theme = document.documentElement.dataset.theme || 'modern';
  const groups = {};
  for (const entry of Object.entries(ROUTES)) (groups[entry[1].group] ??= []).push(entry);
  const nav = h('nav', { class: 'nav', 'aria-label': 'Ana menü' },
    Object.entries(groups).map(([title, items]) => h('div', { class: 'nav-group' },
      h('p', { class: 'nav-title' }, title),
      items.map(([key, r]) => h('a', { href: `#/${key}`, dataset: { route: key }, onClick: closeDrawer },
        icon(r.icon), h('span', {}, r.title))))));

  const initials = s.user.name.split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0].toLocaleUpperCase('tr')).join('');
  const switchTenant = s.user.role === 'PlatformAdmin'
    ? h('button', { class: 'side-action', type: 'button', title: 'İşletme değiştir', 'aria-label': 'İşletme değiştir', onClick: () => {
        s.tenant = null; setSession(s); location.hash = ''; renderTenantPicker();
      } }, icon('swap'))
    : null;

  const sidebar = h('aside', { class: 'sidebar', id: 'sidebar' },
    h('div', { class: 'side-head' },
      h('div', { class: 'brand' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('button', { class: 'side-action side-close', type: 'button', 'aria-label': 'Menüyü kapat', onClick: closeDrawer }, icon('close'))),
    h('div', { class: 'side-tenant' },
      h('span', { class: 'tenant-emblem', 'aria-hidden': 'true' }, icon(theme)),
      h('span', { class: 'side-tenant-text' },
        h('strong', { class: 'tenant-name' }, s.tenant.name),
        h('small', { class: 'tenant-sector' }, SECTOR_LABELS[theme] ?? ''))),
    nav,
    h('div', { class: 'side-user' },
      h('span', { class: 'avatar', 'aria-hidden': 'true' }, initials || '?'),
      h('span', { class: 'user-name' }, h('strong', {}, s.user.name), h('small', {}, ROLE_LABELS[s.user.role] ?? s.user.role)),
      switchTenant,
      h('button', { class: 'side-action', type: 'button', title: 'Çıkış yap', 'aria-label': 'Çıkış yap', onClick: logout }, icon('logout'))));

  const menuBtn = h('button', { class: 'side-action', type: 'button', 'aria-label': 'Menüyü aç', 'aria-controls': 'sidebar',
    'aria-expanded': 'false', onClick: openDrawer }, icon('menu'));
  main = h('main', { class: 'content', id: 'main', tabindex: '-1' });
  root.replaceChildren(
    h('a', { class: 'skip-link', href: '#main' }, 'İçeriğe geç'),
    h('div', { class: 'shell' },
      sidebar,
      h('div', { class: 'scrim', onClick: closeDrawer }),
      h('div', { class: 'main-col' },
        h('header', { class: 'mobile-bar' }, menuBtn,
          h('div', { class: 'brand' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
          h('span', { class: 'tenant-name' }, s.tenant.name)),
        main)));

  function openDrawer() {
    document.body.classList.add('nav-open');
    menuBtn.setAttribute('aria-expanded', 'true');
    sidebar.querySelector('a[aria-current]')?.focus();
  }
  function closeDrawer() {
    if (!document.body.classList.contains('nav-open')) return;
    document.body.classList.remove('nav-open');
    menuBtn.setAttribute('aria-expanded', 'false');
  }
  sidebar.addEventListener('keydown', e => { if (e.key === 'Escape') { closeDrawer(); menuBtn.focus(); } });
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

window.addEventListener('hashchange', () => {
  if (location.hash.startsWith('#/dogrula/')) return void publicRoute();
  if (!getSession()) { if (!publicRoute()) renderLogin(); return; }
  route();
});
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
