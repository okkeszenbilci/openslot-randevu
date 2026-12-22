import { api, getSession, setSession, setUnauthorizedHandler, tenantPath, ApiError, sessionExpired, refreshSession, startSessionKeepAlive } from './api.js';
import { h, append, replace, field, errorBox, busy, toast, openModal } from './dom.js';
import { renderCalendar, resetCalendar } from './calendar.js';
import { renderToday, TAGLINES } from './today.js';
import { startTour, maybeStartTour } from './tour.js';
import { renderAdmin, adminRoute } from './admin.js';
import { renderBookings, resetBookingFilters } from './bookings.js';
import { renderCustomers } from './customers.js';
import { renderReports } from './reports.js';
import { renderResources } from './resources.js';
import { renderServices } from './services.js';
import { renderSettings } from './settings.js';
import { renderPlan, planBanner } from './plan.js';
import { setTimeZone } from './time.js';
import { renderSupport, refreshSupportBadge } from './support.js';
import { icon, SECTOR_LABELS } from './icons.js';
import { setupInstallButton } from './install.js';
import { startAttendance, stopAttendance } from './attendance.js';
import { startEventPolling, stopEventPolling, notifyBanner, removePushSubscription } from './desktop-notify.js';

const root = document.getElementById('app');

const ROLE_LABELS = { PlatformAdmin: 'Platform yöneticisi', Owner: 'İşletme sahibi', Staff: 'Personel' };

const ROUTES = {
  bugun: { title: 'Bugün', icon: 'home', group: 'Günlük', render: renderToday },
  takvim: { title: 'Takvim', icon: 'calendar', group: 'Günlük', render: renderCalendar,
    sub: 'Kaynak kaynak gün ve hafta görünümü. Boş bir alana tıklayarak randevu ekleyin.' },
  rezervasyonlar: { title: 'Rezervasyonlar', icon: 'list', group: 'Günlük', render: renderBookings,
    sub: 'Tüm randevular; tarihe, hizmete, kaynağa ve duruma göre süzün.' },
  musteriler: { title: 'Müşteriler', icon: 'users', group: 'Günlük', render: renderCustomers,
    sub: 'Müşteri geçmişi, notlar, seans paketleri ve gelme alışkanlıkları.' },
  raporlar: { title: 'Raporlar', icon: 'chart', group: 'İşletme', render: renderReports,
    sub: 'Doluluk, gelmeme ve ciro; seçtiğiniz tarih aralığı için.' },
  kaynaklar: { title: 'Kaynaklar', icon: 'layers', group: 'İşletme', render: renderResources,
    sub: 'Randevuya atanan kişi, oda, saha ve ekipmanlar; çalışma saatleri ve kapalı dönemler.' },
  hizmetler: { title: 'Hizmetler', icon: 'tag', group: 'İşletme', render: renderServices,
    sub: 'Müşterilerin seçtiği hizmetler; süre, fiyat, gereken kaynaklar ve kurallar.' },
  ayarlar: { title: 'Ayarlar', icon: 'settings', group: 'İşletme', render: renderSettings,
    sub: 'İşletme bilgileri, widget tasarımı, bildirimler, kullanıcılar ve entegrasyonlar.' },
  paket: { title: 'Paket', icon: 'package', group: 'İşletme', render: renderPlan, owner: true,
    sub: 'Kullandığınız paket, bu ayki randevu sayınız ve diğer paketler.' },
  destek: { title: 'Destek', icon: 'support', group: 'İşletme', render: renderSupport, badge: true,
    sub: 'Sorunuzu ya da sorununuzu OpenSlot ekibine iletin; yazışmanın tamamı burada kalır.' }
};

/** Görünümlerin paylaştığı bağlam: işletme ayarları, kullanıcı, kaynak türü/kaynak/hizmet listeleri. */
const ctx = {
  session: null,
  settings: null,
  resourceTypes: [],
  resources: [],
  services: [],
  /** Randevu paketi (/plan); okunamazsa null: panel sınırsız gibi davranır, sınırı sunucu uygular. */
  plan: null,
  get isPro() { return ctx.plan?.isPro ?? true; },
  /** Yönetim işlemleri (ekle/düzenle/sil): işletme sahibi ve platform yöneticisi. Personel yalnızca görür. */
  get canEdit() { return ['Owner', 'PlatformAdmin'].includes(ctx.session?.user.role); },
  async loadReferenceData() {
    const [settings, types, resources, services, plan] = await Promise.all([
      api(tenantPath('/settings')),
      api(tenantPath('/resource-types')),
      api(tenantPath('/resources')),
      api(tenantPath('/services?includeInactive=true')),
      api(tenantPath('/plan')).catch(ex => { if (ex.status === 401) throw ex; return null; })
    ]);
    ctx.settings = settings;
    ctx.plan = plan;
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
function authPage(card, aside = null) {
  return h('main', { class: 'login-page' },
    aside ?? h('aside', { class: 'login-aside', 'aria-hidden': 'true' },
      h('div', { class: 'brand brand-light' }, h('span', { class: 'brand-mark' }), 'OpenSlot'),
      h('div', { class: 'login-pitch' },
        h('p', { class: 'login-kicker' }, 'Randevu ve rezervasyon yönetimi'),
        h('p', { class: 'login-headline' }, 'Takviminiz düzenli, müşterileriniz bir tık uzakta.'),
        h('ul', { class: 'login-points' },
          ['Sitenize tek satırla eklenen rezervasyon widget\'ı', 'Kaynak, hizmet ve çalışma saati yönetimi',
            'Hatırlatma, rapor ve KVKK araçları'].map(t => h('li', {}, icon('check'), t)))),
      h('p', { class: 'login-foot' }, '20 sektöre özel tasarım · berberden halı sahaya')),
    h('div', { class: 'login-main' }, card));
}

function renderLogin(message, { notice, email: presetEmail } = {}) {
  applyPanelTheme(null);
  document.title = 'Giriş · OpenSlot';
  const email = h('input', { type: 'email', autocomplete: 'username', required: true, autofocus: !presetEmail, value: presetEmail ?? '' });
  const password = h('input', { id: 'login-pass', type: 'password', autocomplete: 'current-password', required: true, autofocus: !!presetEmail });
  const remember = h('input', { type: 'checkbox' });
  const forgot = h('a', { class: 'label-link', href: '#/sifremi-unuttum' }, 'Şifremi unuttum');
  forgot.addEventListener('click', e => { e.preventDefault(); history.replaceState(null, '', '#/sifremi-unuttum'); renderForgot(email.value.trim()); });
  const err = errorBox();
  const submit = h('button', { class: 'btn btn-primary btn-block', type: 'submit' }, 'Giriş yap');
  if (message) err.show(message);

  const form = h('form', { class: 'login-card', novalidate: true, onSubmit: e => {
    e.preventDefault();
    if (!email.value || !password.value) return err.show('E-posta ve şifre zorunlu.');
    busy(submit, async () => {
      err.hide();
      try {
        const res = await api('/api/auth/login', { method: 'POST', auth: false,
          body: { email: email.value, password: password.value, rememberMe: remember.checked } });
        setSession({ token: res.token, expiresAt: res.expiresAt, remember: remember.checked, user: res.user, tenant: null });
        if (/^#\/(kayit|dogrula|sifre)/.test(location.hash)) location.hash = '';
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
    h('div', { class: 'field' },
      h('div', { class: 'label-row' },
        h('label', { for: 'login-pass' }, 'Şifre'),
        forgot),
      password),
    h('label', { class: 'check login-remember' }, remember, 'Bu bilgisayarda beni hatırla'),
    err.el,
    submit,
    h('p', { class: 'login-switch' }, 'İşletmeniz henüz kayıtlı değil mi? ', h('a', { href: '#/kayit' }, 'Ücretsiz kayıt olun')));

  root.replaceChildren(authPage(form));
}


/** Yeni şifre alanı: göster/gizle düğmesi ve canlı işaretlenen kurallar (sunucu da aynı kuralları uygular). */
function newPasswordField(id, label = 'Şifre') {
  const input = h('input', { id, type: 'password', required: true, maxlength: 128, autocomplete: 'new-password', 'aria-describedby': `${id}-rules` });
  const rules = [
    ['En az 8 karakter', v => v.length >= 8],
    ['Bir harf', v => /\p{L}/u.test(v)],
    ['Bir rakam', v => /\d/.test(v)]
  ].map(([text, test]) => ({ test, el: h('li', {}, icon('check'), text) }));
  input.addEventListener('input', () => { for (const r of rules) r.el.classList.toggle('is-ok', r.test(input.value)); });
  const reveal = h('button', { class: 'pass-toggle', type: 'button', 'aria-label': 'Şifreyi göster', 'aria-pressed': 'false', onClick: () => {
    const show = input.type === 'password';
    input.type = show ? 'text' : 'password';
    reveal.setAttribute('aria-pressed', String(show));
    reveal.setAttribute('aria-label', show ? 'Şifreyi gizle' : 'Şifreyi göster');
    reveal.textContent = show ? 'Gizle' : 'Göster';
  } }, 'Göster');
  const el = h('div', { class: 'field' },
    h('label', { for: id }, label),
    h('div', { class: 'pass-field' }, input, reveal),
    h('ul', { id: `${id}-rules`, class: 'pass-rules' }, rules.map(r => r.el)));
  return { el, input, ok: () => rules.every(r => r.test(input.value)) };
}

const brandLg = () => h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot');
const toLogin = (text, opts) => {
  const a = h('a', { href: '#' }, text);
  a.addEventListener('click', e => { e.preventDefault(); history.replaceState(null, '', location.pathname); renderLogin(null, opts?.()); });
  return a;
};

// ------------------------------------------------------------------ Şifremi unuttum

function renderForgot(presetEmail = '') {
  applyPanelTheme(null);
  document.title = 'Şifremi unuttum · OpenSlot';
  const email = h('input', { type: 'email', autocomplete: 'username', required: true, autofocus: true, maxlength: 256, value: presetEmail });
  const err = errorBox();
  const submit = h('button', { class: 'btn btn-primary btn-block', type: 'submit' }, 'Sıfırlama bağlantısı gönder');
  const form = h('form', { class: 'login-card', novalidate: true, onSubmit: e => {
    e.preventDefault();
    if (!email.value.trim() || !email.checkValidity()) { email.focus(); return err.show('Geçerli bir e-posta adresi yazın.'); }
    busy(submit, async () => {
      err.hide();
      try {
        const res = await api('/api/auth/forgot-password', { method: 'POST', auth: false, body: { email: email.value.trim() } });
        renderForgotSent(res.email, res.minutes);
      } catch (ex) { err.show(ex.message); }
    });
  } },
    brandLg(),
    h('h1', { class: 'login-title' }, 'Şifremi unuttum'),
    h('p', { class: 'muted' }, 'Hesabınızın e-posta adresini yazın; yeni şifre belirlemeniz için bir bağlantı gönderelim.'),
    field('E-posta', email),
    err.el,
    submit,
    h('p', { class: 'login-switch' }, 'Şifrenizi hatırladınız mı? ', toLogin('Giriş yapın', () => ({ email: email.value.trim() || undefined }))));
  root.replaceChildren(authPage(form));
}

function renderForgotSent(email, minutes) {
  document.title = 'E-postanızı kontrol edin · OpenSlot';
  root.replaceChildren(authPage(h('div', { class: 'login-card', role: 'status' },
    brandLg(),
    h('h1', { class: 'login-title' }, 'E-postanızı kontrol edin'),
    h('p', {}, h('strong', {}, email), ' adresine kayıtlı bir hesap varsa şifre sıfırlama bağlantısı gönderdik.'),
    h('p', { class: 'muted' }, `Bağlantı ${minutes} dakika geçerlidir ve tek kullanımlıktır. Birkaç dakika içinde gelmezse istenmeyen (spam) klasörüne bakın ya da bir dakika sonra yeniden isteyin.`),
    h('p', { class: 'login-switch' }, toLogin('Giriş ekranına dön', () => ({ email }))))));
}

function renderResetPassword(token) {
  applyPanelTheme(null);
  document.title = 'Yeni şifre · OpenSlot';
  const pw = newPasswordField('rp-pass', 'Yeni şifre');
  const again = h('input', { id: 'rp-again', type: 'password', required: true, maxlength: 128, autocomplete: 'new-password' });
  const err = errorBox();
  const submit = h('button', { class: 'btn btn-primary btn-block', type: 'submit' }, 'Şifremi değiştir');
  const form = h('form', { class: 'login-card', novalidate: true, onSubmit: e => {
    e.preventDefault();
    if (!pw.ok()) { pw.input.focus(); return err.show('Şifre en az 8 karakter olmalı, en az bir harf ve bir rakam içermeli.'); }
    if (pw.input.value !== again.value) { again.focus(); return err.show('İki şifre birbirinin aynısı değil.'); }
    busy(submit, async () => {
      err.hide();
      try {
        const res = await api('/api/auth/reset-password', { method: 'POST', auth: false, body: { token, newPassword: pw.input.value } });
        // Kod tek kullanımlık: adres çubuğundan ve geçmişten kaldır; açık oturum varsa kapanır.
        history.replaceState(null, '', location.pathname);
        setSession(null);
        renderLogin(null, { email: res.email, notice: 'Şifreniz değiştirildi. Yeni şifrenizle giriş yapın.' });
      } catch (ex) {
        if (ex instanceof ApiError && ex.code === 'invalid_token') return renderResetInvalid(ex.message);
        err.show(ex.message);
      }
    });
  } },
    brandLg(),
    h('h1', { class: 'login-title' }, 'Yeni şifrenizi belirleyin'),
    h('p', { class: 'muted' }, 'Bu şifreyle yönetim panelinize giriş yapacaksınız.'),
    pw.el,
    field('Yeni şifre (tekrar)', again),
    err.el,
    submit,
    h('p', { class: 'login-switch' }, toLogin('Giriş ekranına dön')));
  root.replaceChildren(authPage(form));
  pw.input.focus();
}

function renderResetInvalid(message) {
  history.replaceState(null, '', location.pathname);
  const again = h('a', { href: '#/sifremi-unuttum' }, 'Yeni bağlantı isteyin');
  root.replaceChildren(authPage(h('div', { class: 'login-card', role: 'alert' },
    brandLg(),
    h('h1', { class: 'login-title' }, 'Bağlantı kullanılamıyor'),
    h('p', { class: 'muted' }, message),
    h('p', { class: 'login-switch' }, again, ' · ', toLogin('Giriş ekranına dön')))));
}

// ------------------------------------------------------------------ Kendi kendine kayıt (e-posta doğrulamalı)

/** Oturum yokken açılabilen sayfalar. İşlendiyse true döner. */
function publicRoute() {
  const hash = location.hash;
  const verify = hash.match(/^#\/dogrula\/([A-Za-z0-9_-]+)$/);
  if (verify) { renderVerify(verify[1]); return true; }
  const reset = hash.match(/^#\/sifre-yenile\/([A-Za-z0-9_-]+)$/);
  if (reset) { renderResetPassword(reset[1]); return true; }
  if (hash.startsWith('#/sifremi-unuttum')) { renderForgot(); return true; }
  if (hash.startsWith('#/kayit')) { renderSignup(); return true; }
  return false;
}

async function renderSignup() {
  applyPanelTheme(null);
  document.title = 'Kayıt ol · OpenSlot';
  let config;
  try { config = await api('/api/signup/config', { auth: false }); }
  catch (ex) { return renderLogin(ex.message); }
  const back = h('a', { href: '#' }, 'Giriş yapın');
  back.addEventListener('click', e => { e.preventDefault(); location.hash = ''; renderLogin(); });

  if (!config.enabled) {
    root.replaceChildren(authPage(h('div', { class: 'login-card' },
      h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('h1', { class: 'login-title' }, 'Kayıt şu an kapalı'),
      h('p', { class: 'muted' }, 'Bu kurulumda işletmeler kendi kendine kayıt olamıyor. İşletmenizin açılması için platform yöneticisiyle iletişime geçin.'),
      h('p', { class: 'login-switch' }, back))));
    return;
  }

  // ---------------------------------------------------------------- Alanlar
  const name = h('input', { id: 'su-name', type: 'text', required: true, maxlength: 200, autocomplete: 'organization', placeholder: 'Örn. Usta Berber' });
  // Kısa ad elle değiştirilemez: işletme adından türetilir (alınmışsa sonuna numara eklenir).
  const slug = h('input', { id: 'su-slug', type: 'text', readonly: true, tabindex: '-1', maxlength: 100, autocomplete: 'off', spellcheck: 'false',
    placeholder: 'usta-berber', 'aria-describedby': 'su-slug-hint su-slug-state' });
  const slugState = h('p', { id: 'su-slug-state', class: 'slug-state', 'aria-live': 'polite' });
  const ownerName = h('input', { type: 'text', required: true, maxlength: 200, autocomplete: 'name' });
  const phone = h('input', { id: 'su-phone', type: 'tel', required: true, maxlength: 30, autocomplete: 'tel', inputmode: 'tel', placeholder: '0555 123 45 67' });
  const email = h('input', { type: 'email', required: true, maxlength: 256, autocomplete: 'email', placeholder: 'ornek@isletmeniz.com' });
  const pw = newPasswordField('su-pass');
  const password = pw.input;
  const accept = h('input', { type: 'checkbox', required: true });

  // Kısa ad: işletme adından türetilir; alınmışsa sırayla -2, -3 … denenir. Uygunluk sunucuya sorulur.
  let slugTimer, slugOk = null, slugChecked = '', slugRun = 0;
  const setSlugState = (kind, text) => { slugState.className = `slug-state${kind ? ` is-${kind}` : ''}`; slugState.textContent = text; };
  const checkSlug = () => new Promise(resolve => {
    clearTimeout(slugTimer);
    const run = ++slugRun;
    const base = slugify(name.value).slice(0, 90).replace(/-+$/, '');
    slugOk = null;
    if (!base) { slug.value = ''; setSlugState('', ''); return resolve(false); }
    slug.value = base;
    setSlugState('wait', 'Kontrol ediliyor…');
    slugTimer = setTimeout(async () => {
      try {
        for (let n = 1; n <= 20; n++) {
          const candidate = n === 1 ? base : `${base}-${n}`;
          const r = await api(`/api/signup/slug?value=${encodeURIComponent(candidate)}`, { auth: false });
          if (run !== slugRun) return resolve(false);
          if (r.available) {
            slug.value = candidate; slugOk = true; slugChecked = candidate;
            setSlugState('ok', n === 1 ? 'Kısa adınız hazır.' : `"${base}" kullanıldığı için kısa adınız "${candidate}" oldu.`);
            return resolve(true);
          }
        }
        slugOk = false; setSlugState('bad', 'Bu ada uygun kısa ad bulunamadı; işletme adını biraz değiştirin.'); resolve(false);
      } catch { if (run === slugRun) setSlugState('', ''); resolve(false); }
    }, 300);
  });
  name.addEventListener('input', () => {
    preview.name.textContent = name.value.trim() || 'İşletmeniz';
    checkSlug();
  });

  // ---------------------------------------------------------------- Sektör seçimi
  const sectors = [{ key: '', name: 'Boş işletme', theme: 'modern', description: 'Kaynak ve hizmetleri kendiniz tanımlarsınız.' },
    ...config.templates.map(t => ({ ...t, theme: t.theme || 'modern' }))];
  let sector = sectors[0];
  const detail = h('div', { class: 'sector-detail', 'aria-live': 'polite' });
  const sectorGrid = h('div', { class: 'sector-grid', role: 'radiogroup', 'aria-label': 'Sektör' }, sectors.map((t, i) =>
    h('label', { class: 'sector-tile', dataset: { theme: t.theme } },
      h('input', { type: 'radio', name: 'su-sector', value: t.key, checked: i === 0, onChange: () => selectSector(t) }),
      h('span', { class: 'tenant-emblem', 'aria-hidden': 'true' }, icon(t.theme)),
      h('span', { class: 'sector-name' }, t.name.split(' / ')[0]))));
  function selectSector(t) {
    sector = t;
    replace(detail,
      h('strong', {}, t.name),
      h('p', {}, t.description),
      t.resources?.length ? h('p', { class: 'sector-list' }, h('span', {}, 'Kaynaklar'), t.resources.join(' · ')) : null,
      t.services?.length ? h('p', { class: 'sector-list' }, h('span', {}, 'Hizmetler'), t.services.join(' · ')) : null,
      h('p', { class: 'hint' }, t.key ? 'Hepsi başlangıç içindir; panelden istediğiniz gibi değiştirebilirsiniz.'
        : 'Paneliniz OpenSlot\'un genel tasarımıyla açılır; tasarımı sonra Ayarlar\'dan seçebilirsiniz.'));
    preview.set(t.theme);
  }

  // ---------------------------------------------------------------- Paket seçimi
  // Her kayıt Pro denemesiyle başlar. Pro / Pro + Site seçilirse talep platform yöneticisine düşer; ödeme kayıtta alınmaz.
  // Tanıtım sayfasındaki paket düğmeleri ?paket=pro|pro-site ile gelir.
  const money = v => v == null ? 'Bilgi alın'
    : new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY', maximumFractionDigits: 0 }).format(v);
  const plans = [
    { key: 'none', alias: 'ucretsiz', name: 'Ücretsiz', price: money(0), per: '',
      text: `Tek başına çalışanlar için: her türden 1 kaynak, ayda ${config.freeBookings} randevu, online form, takvim ve müşteri listesi.` },
    { key: 'pro', alias: 'pro', name: 'Pro', price: money(config.prices?.pro), per: config.prices?.pro != null ? '+ KDV / ay' : '',
      text: 'Sınırsız kaynak ve randevu, e-posta ve SMS hatırlatma, raporlar, seans paketleri.' },
    { key: 'prosite', alias: 'pro-site', name: 'Pro + Site', price: money(config.prices?.proSite), per: config.prices?.proSite != null ? '+ KDV / ay' : '',
      text: 'Pro\'daki her şey; sektörünüze uygun hazır web sitesi, isterseniz kendi alan adınızda.' }
  ];
  const wanted = new URLSearchParams(location.hash.split('?')[1] ?? '').get('paket');
  let plan = plans.find(p => p.alias === wanted || p.key === wanted) ?? plans[0];
  const planNote = h('p', { class: 'hint plan-note', 'aria-live': 'polite' });
  const saleLink = h('a', { href: '/yasal/mesafeli-satis', target: '_blank', rel: 'noopener' }, 'Ön bilgilendirme ve mesafeli satış sözleşmesi');
  const planGrid = h('div', { class: 'plan-grid', role: 'radiogroup', 'aria-label': 'Paket' }, plans.map(p =>
    h('label', { class: 'plan-tile' },
      h('input', { type: 'radio', name: 'su-plan', value: p.key, checked: p === plan, onChange: () => selectPlan(p) }),
      h('span', { class: 'plan-tile-name' }, p.name),
      h('span', { class: 'plan-tile-price' }, p.price, p.per ? h('small', {}, ` ${p.per}`) : null),
      h('span', { class: 'plan-tile-text' }, p.text))));
  function selectPlan(p) {
    plan = p;
    planNote.replaceChildren(...(p.key === 'none'
      ? [`${config.trialDays} gün boyunca Pro özelliklerini de ücretsiz denersiniz; kart istenmez. Süre bitince Ücretsiz pakette devam edersiniz, kayıtlarınız silinmez.`]
      : [`Ödeme kayıtta alınmaz: ${config.trialDays} günlük Pro denemesiyle hemen başlarsınız. Seçiminiz bize iletilir; sizinle iletişime geçeriz, ödemeden sonra paketiniz açılır. `,
        saleLink, '.']));
  }
  selectPlan(plan);

  // ---------------------------------------------------------------- Alan adı (yalnızca Pro + Site)
  // İsteğe bağlı. Yazılan ad alınmış mı, boşta mı sunucuya sorulur; boştaysa satın alma için ekip arar.
  const domain = h('input', { id: 'su-domain', type: 'text', maxlength: 253, autocomplete: 'off', spellcheck: 'false', inputmode: 'url',
    placeholder: 'isletmeniz.com', 'aria-describedby': 'su-domain-state' });
  const domainState = h('p', { id: 'su-domain-state', class: 'slug-state domain-state', 'aria-live': 'polite' });
  const DOMAIN_EMPTY = 'Alan adınız yok mu? Boş bırakın; ekibimiz uygun bir ad seçmenize yardım eder.';
  let domainTimer, domainResult = null, domainChecked = '';
  const setDomainState = (kind, text) => { domainState.className = `slug-state domain-state${kind ? ` is-${kind}` : ''}`; domainState.textContent = text; };
  const domainMessage = r => r.status === 'registered'
    ? ['ok', `${r.domain} kayıtlı görünüyor. Ödemeden sonra sitenizi bu adrese bağlarız; DNS ayarını size göstereceğiz.`]
    : r.status === 'available'
      ? ['warn', `${r.domain} henüz alınmamış. Alan adını satın almanız gerekir; ekibimiz sizi arayıp satın alma ve kurulumda yardımcı olur.`]
      : ['warn', 'Bu alan adını otomatik kontrol edemedik; ekibimiz kontrol edip size dönecek.'];
  const checkDomain = () => new Promise(resolve => {
    clearTimeout(domainTimer);
    const v = domain.value.trim();
    domainResult = null;
    if (!v) { setDomainState('', DOMAIN_EMPTY); return resolve({ ok: true, empty: true }); }
    setDomainState('wait', 'Kontrol ediliyor…');
    domainTimer = setTimeout(async () => {
      let r;
      try { r = await api(`/api/signup/domain?value=${encodeURIComponent(v)}`, { auth: false }); }
      catch { r = { ok: true, domain: v, status: 'unknown' }; }
      if (domain.value.trim() !== v) return resolve({ ok: false, stale: true });
      domainResult = r; domainChecked = v;
      if (r.ok) setDomainState(...domainMessage(r)); else setDomainState('bad', r.error);
      resolve(r);
    }, 300);
  });
  domain.addEventListener('input', checkDomain);
  const domainField = h('div', { class: 'field domain-field' },
    h('label', { for: 'su-domain' }, 'Alan adınız ', h('span', { class: 'muted' }, '(isteğe bağlı)')),
    domain, domainState);
  const syncDomainField = () => {
    domainField.hidden = plan.key !== 'prosite';
    if (!domainField.hidden && !domain.value.trim()) setDomainState('', DOMAIN_EMPTY);
  };
  planGrid.addEventListener('change', syncDomainField);
  syncDomainField();

  // ---------------------------------------------------------------- Canlı önizleme (sol panel)
  const preview = (() => {
    const el = h('div', { class: 'sp-window', dataset: { theme: 'modern' } });
    const emblem = h('span', { class: 'tenant-emblem' });
    const nameEl = h('strong', {}, 'İşletmeniz');
    const sectorEl = h('small', {});
    const tagline = h('span', { class: 'sp-tagline' });
    el.append(
      h('div', { class: 'sp-bar' }, h('i'), h('i'), h('i')),
      h('div', { class: 'sp-body' },
        h('div', { class: 'sp-side' },
          h('div', { class: 'sp-tenant' }, emblem, h('span', {}, nameEl, sectorEl)),
          ['home', 'calendar', 'list', 'users', 'chart'].map((n, i) => h('span', { class: `sp-nav${i === 0 ? ' is-on' : ''}` }, icon(n), h('b')))),
        h('div', { class: 'sp-main' },
          h('div', { class: 'hero sp-hero' }, h('span', { class: 'sp-hero-title' }, 'Bugün'), tagline),
          h('div', { class: 'sp-stats' }, ['23', '%42', '5'].map((v, i) => h('div', { class: `stat${i === 0 ? ' stat-info' : ''}` },
            h('span', {}, ['Rezervasyon', 'Doluluk', 'Tamamlandı'][i]), h('strong', {}, v)))),
          h('div', { class: 'sp-card' }, h('b'), h('b'), h('b')))));
    const caption = h('p', { class: 'sp-caption' });
    return {
      el, caption, name: nameEl,
      set(theme) {
        el.dataset.theme = theme;
        emblem.replaceChildren(icon(theme));
        sectorEl.textContent = SECTOR_LABELS[theme];
        tagline.textContent = TAGLINES[theme];
        caption.textContent = theme === 'modern' ? 'Genel tasarım' : `${SECTOR_LABELS[theme]} tasarımı`;
      }
    };
  })();

  const aside = h('aside', { class: 'login-aside signup-aside', 'aria-hidden': 'true' },
    h('div', { class: 'brand brand-light' }, h('span', { class: 'brand-mark' }), 'OpenSlot'),
    h('div', { class: 'signup-pitch' },
      h('p', { class: 'login-kicker' }, 'Paneliniz böyle görünecek'),
      h('p', { class: 'login-headline' }, 'Sektörünüze özel bir panel, birkaç dakikada hazır.'),
      preview.el,
      preview.caption),
    h('p', { class: 'login-foot' }, 'Ücretsiz · Kredi kartı gerekmez · E-posta doğrulamasıyla açılır'));

  // ---------------------------------------------------------------- Adımlar
  const steps = [
    { label: 'İşletme', title: 'İşletmenizi tanıtın', sub: 'Müşterileriniz rezervasyon formunda bu adı görür.', body: [
      field('İşletme adı', name),
      h('div', { class: 'field' },
        h('label', { for: 'su-slug' }, 'Kısa ad'),
        slug,
        h('small', { id: 'su-slug-hint', class: 'hint' }, 'İşletme adınızdan otomatik oluşur; randevu formu kodunda ve hazır web sitenizin adresinde kullanılır. Sonradan değiştirilemez.'),
        slugState)] },
    { label: 'Sektör', title: 'Sektörünüzü seçin', sub: 'Hazır kaynak, hizmet ve çalışma saatleriyle başlarsınız; tasarımınız da buna göre belirlenir.', body: [
      sectorGrid, detail] },
    { label: 'Paket', title: 'Paketinizi seçin', sub: `Hangisini seçerseniz seçin ${config.trialDays} günlük kartsız Pro denemesiyle başlarsınız.`, body: [
      planGrid, planNote, domainField] },
    { label: 'Hesap', title: 'Yönetici hesabınızı oluşturun', sub: 'Panele bu bilgilerle giriş yapacaksınız.', body: [
      field('Ad soyad', ownerName),
      field('Telefon', phone, 'Size ulaşmamız için; sitenizde görünmez.'),
      field('E-posta', email, 'Doğrulama bağlantısı bu adrese gönderilir.'),
      pw.el,
      h('label', { class: 'check' }, accept,
        h('span', {}, h('a', { href: '/yasal/kullanim-kosullari', target: '_blank', rel: 'noopener' }, 'Kullanım koşullarını'), ' okudum, kabul ediyorum. ',
          'Bilgilerimin ', h('a', { href: '/yasal/gizlilik', target: '_blank', rel: 'noopener' }, 'gizlilik politikasında'),
          ' yazan amaçlarla işleneceği konusunda bilgilendirildim.'))] }
  ];

  const err = errorBox();
  const stepper = h('ol', { class: 'stepper' }, steps.map((s, i) => h('li', {}, h('span', {}, `${i + 1}. ${s.label}`))));
  const title = h('h1', { class: 'login-title', tabindex: '-1' });
  const sub = h('p', { class: 'muted' });
  const panes = steps.map(s => h('div', { class: 'step-pane' }, s.body));
  const prevBtn = h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => go(current - 1) }, 'Geri');
  const nextBtn = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Devam');
  let current = 0;

  function go(i, focus = true) {
    current = i;
    err.hide();
    steps.forEach((s, j) => {
      panes[j].hidden = j !== i;
      stepper.children[j].className = j < i ? 'is-done' : j === i ? 'is-current' : '';
      if (j === i) stepper.children[j].setAttribute('aria-current', 'step'); else stepper.children[j].removeAttribute('aria-current');
    });
    title.textContent = steps[i].title;
    sub.textContent = steps[i].sub;
    prevBtn.hidden = i === 0;
    nextBtn.textContent = i === steps.length - 1 ? 'Hesabımı oluştur' : 'Devam';
    if (focus) (i === 0 ? name : i === 1 ? sectorGrid.querySelector('input:checked') : i === 2 ? planGrid.querySelector('input:checked') : ownerName).focus();
  }

  async function validate(i) {
    if (i === 0) {
      if (!name.value.trim()) { name.focus(); return 'İşletme adını yazın.'; }
      const ok = slugOk !== null && slugChecked === slug.value.trim() ? slugOk : await checkSlug();
      if (!ok) { name.focus(); return slugState.textContent || 'Bu ad için kısa ad oluşturulamadı; işletme adını değiştirin.'; }
    }
    if (i === 2 && plan.key === 'prosite' && domain.value.trim()) {
      const r = domainResult && domainChecked === domain.value.trim() ? domainResult : await checkDomain();
      if (!r.ok) { domain.focus(); return r.error || 'Alan adını isletmem.com biçiminde yazın.'; }
    }
    if (i === 3) {
      if (!ownerName.value.trim()) { ownerName.focus(); return 'Adınızı ve soyadınızı yazın.'; }
      const digits = phone.value.replace(/\D/g, '');
      if (digits.length < 10 || !/^[0-9+()\-\s]{7,30}$/.test(phone.value.trim())) { phone.focus(); return 'Size ulaşabilmemiz için geçerli bir telefon numarası yazın.'; }
      if (!email.value.trim() || !email.checkValidity()) { email.focus(); return 'Geçerli bir e-posta adresi yazın.'; }
      if (!pw.ok()) { password.focus(); return 'Şifre en az 8 karakter olmalı, en az bir harf ve bir rakam içermeli.'; }
      if (!accept.checked) { accept.focus(); return 'Devam etmek için onay kutusunu işaretleyin.'; }
    }
    return null;
  }

  const form = h('form', { class: 'login-card signup-card', novalidate: true, onSubmit: e => {
    e.preventDefault();
    busy(nextBtn, async () => {
      err.hide();
      const problem = await validate(current);
      if (problem) return err.show(problem);
      if (current < steps.length - 1) return go(current + 1);
      const wantsDomain = plan.key === 'prosite' && !!domain.value.trim();
      try {
        const res = await api('/api/signup', { method: 'POST', auth: false, body: {
          businessName: name.value.trim(), slug: slug.value.trim(), template: sector.key || null,
          ownerName: ownerName.value.trim(), phone: phone.value.trim(), email: email.value.trim(), password: password.value, acceptTerms: true,
          sitePlan: plan.key, domain: wantsDomain ? domain.value.trim() : null
        } });
        // Boşta ya da kontrol edilemeyen alan adı: satın alma için ekip arar.
        const callAboutDomain = wantsDomain && domainResult?.status !== 'registered';
        renderSignupSent(res.email, config.tokenHours, res.mailFailed, plan.key === 'none' ? null : plan.name, callAboutDomain);
      } catch (ex) {
        // Kısa ad bu arada alındıysa ilk adıma dön.
        if (/kısa ad/i.test(ex.message)) { go(0); slugOk = null; checkSlug(); err.show('Kısa adınız bu arada başkası tarafından alındı; yeni kısa adınızı kontrol edip yeniden deneyin.'); return; }
        else if (/alan ad/i.test(ex.message)) go(2);
        err.show(ex.message);
      }
    });
  } },
    h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
    stepper, title, sub, panes, err.el,
    h('div', { class: 'step-actions' }, prevBtn, nextBtn),
    h('p', { class: 'login-switch' }, 'Zaten hesabınız var mı? ', back));

  root.replaceChildren(authPage(form, aside));
  selectSector(sector);
  go(0);
}

function renderSignupSent(email, hours, mailFailed = false, planName = null, callAboutDomain = false) {
  const planLine = planName ? h('p', { class: 'muted' }, `Seçtiğiniz ${planName} paket kaydınızla birlikte bize iletildi; paketiniz için sizinle iletişime geçeceğiz.`,
    callAboutDomain ? ' Alan adınız için sizi arayacağız.' : '') : null;
  applyPanelTheme(null);
  const back = h('a', { href: '#' }, 'Giriş ekranına dön');
  back.addEventListener('click', e => { e.preventDefault(); location.hash = ''; renderLogin(); });
  if (mailFailed) {
    // E-posta gönderilemedi: istek silinmedi, platform yöneticisinin onayını bekliyor.
    document.title = 'Kaydınız onay bekliyor · OpenSlot';
    root.replaceChildren(authPage(h('div', { class: 'login-card', role: 'status' },
      h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
      h('h1', { class: 'login-title' }, 'Kaydınız alındı'),
      h('p', {}, 'Doğrulama e-postasını ', h('strong', {}, email), ' adresine şu anda gönderemedik. Kaydınız silinmedi; '
        + 'platform yöneticisinin onayına iletildi.'),
      h('p', { class: 'muted' }, `Onaylandığında, kayıtta belirlediğiniz şifreyle giriş yapabilirsiniz. Kayıt isteği ${hours} saat geçerlidir.`),
      planLine,
      h('p', { class: 'login-switch' }, back))));
    return;
  }
  document.title = 'E-postanızı kontrol edin · OpenSlot';
  root.replaceChildren(authPage(h('div', { class: 'login-card', role: 'status' },
    h('div', { class: 'brand brand-lg' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
    h('h1', { class: 'login-title' }, 'E-postanızı kontrol edin'),
    h('p', {}, h('strong', {}, email), ' adresine bir doğrulama bağlantısı gönderdik. Kaydınızı tamamlamak için bağlantıyı açın.'),
    h('p', { class: 'muted' }, `Bağlantı ${hours} saat geçerlidir. E-posta birkaç dakika içinde gelmezse istenmeyen (spam) klasörüne bakın ya da bir dakika sonra yeniden kayıt olun.`),
    planLine,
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
  if (location.hash.startsWith('#/dogrula/') || location.hash.startsWith('#/sifre-yenile/')) return void publicRoute();
  let s = getSession();
  if (!s) return publicRoute() || renderLogin();
  // "Beni hatırla": pencere kapalıyken süresi dolan token aynı gün içinde sessizce yenilenir.
  // Yenilenemezse aşağıdaki /me 401 döner ve giriş ekranı gelir.
  if (s.remember && sessionExpired() && await refreshSession()) s = getSession();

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
  startSessionKeepAlive();

  // Platform yöneticisi bir işletmeye bağlı değildir: önce işletme seçer.
  if (!s.tenant) return openConsole();
  await enterTenant();
}

/** Platform yöneticisi: işletme seçilmemişken platform konsolu açılır. */
function openConsole() {
  renderAdmin({
    root,
    logout,
    openCreateTenant,
    async enterTenant(t) {
      const s = getSession();
      s.tenant = t;
      setSession(s);
      history.replaceState(null, '', '#/bugun');
      await enterTenant();
    }
  });
}

/** İşletme panelinden konsola dön. */
function backToConsole() {
  stopEventPolling();
  const s = getSession();
  s.tenant = null;
  setSession(s);
  document.body.classList.remove('nav-open');
  location.hash = '#/admin/isletmeler';
  openConsole();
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
  const ownerPhone = h('input', { type: 'tel', maxlength: 30, autocomplete: 'off', inputmode: 'tel' });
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
          ownerPhone: withOwner && ownerPhone.value.trim() ? ownerPhone.value.trim() : null,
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
      field('Geçici şifre', ownerPassword, 'En az 8 karakter, en az bir harf ve bir rakam.'),
      field('Telefon (isteğe bağlı)', ownerPhone, 'Boş bırakılırsa işletme sahibinden ilk girişte istenir.')),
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
  if (location.hash.split('/')[1] !== 'destek') refreshSupportBadge();
  await askPhoneIfMissing();
  maybeStartTour(ctx);
  // Masaüstü bildirimleri (işletme sahibi ve personel; platform yöneticisinde başlamaz).
  startEventPolling(ctx, { onEvents: refreshDailyView });
  // Saati yaklaşan ve saati gelen randevuları doğrulama penceresi (tur ya da başka pencere açıksa bekler).
  startAttendance(ctx, { onChanged: refreshDailyView });
}

/**
 * Telefonu olmayan kullanıcıdan (kayıt formunda telefon istenmeden önce açılmış hesaplar) girişte telefon istenir.
 * Pencere telefon kaydedilmeden kapanmaz; yalnızca çıkış yapılabilir. Platform yöneticisine sorulmaz.
 */
async function askPhoneIfMissing() {
  if (ctx.session?.user.role === 'PlatformAdmin') return;
  let me;
  try { me = await api('/api/auth/me'); } catch { return; }
  if (me.user.phone) return;
  await new Promise(resolve => {
    const phone = h('input', { id: 'ask-phone', type: 'tel', required: true, maxlength: 30, autocomplete: 'tel', inputmode: 'tel', placeholder: '0555 123 45 67' });
    const err = errorBox();
    const save = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Kaydet ve devam et');
    const dlg = h('dialog', { class: 'modal', 'aria-labelledby': 'ask-phone-title' },
      h('form', { novalidate: true, onSubmit: e => {
        e.preventDefault();
        err.hide();
        const v = phone.value.trim();
        if (v.replace(/\D/g, '').length < 10 || !/^[0-9+()\-\s]{7,30}$/.test(v)) { phone.focus(); return err.show('Size ulaşabilmemiz için geçerli bir telefon numarası yazın.'); }
        busy(save, async () => {
          try {
            await api('/api/auth/me/phone', { method: 'PUT', body: { phone: v } });
            dlg.close();
            toast('Telefon numaranız kaydedildi.', 'success');
            resolve();
          } catch (ex) { err.show(ex.message); }
        });
      } },
        h('header', { class: 'modal-head' }, h('h2', { id: 'ask-phone-title' }, 'Telefon numaranızı ekleyin')),
        h('div', { class: 'modal-body' },
          h('p', {}, 'Hesabınızla ilgili bir konuda ya da destek talebinizde size ulaşabilmemiz için telefon numaranızı ekleyin.'),
          field('Telefon', phone, 'Yalnızca OpenSlot ekibi görür; sitenizde ve müşterilerinize giden mesajlarda görünmez.'),
          err.el),
        h('footer', { class: 'modal-foot' },
          h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => { dlg.close(); resolve(); logout(); } }, 'Çıkış yap'),
          save)));
    // Telefon kaydedilmeden Esc ile kapanmasın.
    dlg.addEventListener('cancel', e => e.preventDefault());
    dlg.addEventListener('close', () => dlg.remove());
    document.body.append(dlg);
    dlg.showModal();
    phone.focus();
  });
}

/** Yeni müşteri işlemi geldiğinde açık günlük ekran (Bugün, Takvim, Rezervasyonlar) yenilenir; açık pencere bozulmaz. */
function refreshDailyView() {
  const key = location.hash.replace(/^#\/?/, '').split('?')[0] || 'bugun';
  if (!['bugun', 'takvim', 'rezervasyonlar'].includes(key)) return;
  if (document.querySelector('.modal-backdrop, dialog[open]')) return;
  route();
}

function logout() {
  stopEventPolling();
  stopAttendance({ forget: true });
  removePushSubscription().catch(() => {}); // bu bilgisayara artık bildirim gitmesin (oturum bilgisi çağrı anında alınır)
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

/** Masaüstü uygulaması: tarayıcı izin verdiğinde görünen "Bilgisayara yükle" düğmesi (install.js). */
function installButton() {
  const b = h('button', { class: 'side-install', type: 'button', hidden: true,
    title: 'Paneli bu bilgisayara uygulama olarak yükleyin: masaüstünden kendi penceresinde açılır.' },
    icon('download'), h('span', {}, 'Bilgisayara yükle'));
  setupInstallButton(b);
  return b;
}

let main;

function renderShell() {
  const s = ctx.session;
  const theme = document.documentElement.dataset.theme || 'modern';
  const groups = {};
  for (const entry of Object.entries(ROUTES)) if (!entry[1].owner || ctx.canEdit) (groups[entry[1].group] ??= []).push(entry);
  const nav = h('nav', { class: 'nav', 'aria-label': 'Ana menü' },
    Object.entries(groups).map(([title, items]) => h('div', { class: 'nav-group' },
      h('p', { class: 'nav-title' }, title),
      items.map(([key, r]) => h('a', { href: `#/${key}`, dataset: { route: key }, onClick: closeDrawer },
        icon(r.icon), h('span', {}, r.title), r.badge ? h('span', { class: 'nav-badge', hidden: true }) : null)))));

  const initials = s.user.name.split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0].toLocaleUpperCase('tr')).join('');
  const switchTenant = s.user.role === 'PlatformAdmin'
    ? h('button', { class: 'side-action', type: 'button', title: 'Platform konsoluna dön', 'aria-label': 'Platform konsoluna dön', onClick: () => {
        backToConsole();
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
    installButton(),
    h('div', { class: 'side-user' },
      h('span', { class: 'avatar', 'aria-hidden': 'true' }, initials || '?'),
      h('span', { class: 'user-name' }, h('strong', {}, s.user.name), h('small', {}, ROLE_LABELS[s.user.role] ?? s.user.role)),
      s.user.role === 'PlatformAdmin' ? null : h('button', { class: 'side-action tour-help', type: 'button', title: 'Panel turu', 'aria-label': 'Panel turunu başlat',
        onClick: () => { closeDrawer(); startTour(ctx); } }, icon('help')),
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
        s.user.role === 'PlatformAdmin' ? h('div', { class: 'admin-bar', role: 'note' },
          icon('shield', 'icon icon-sm'),
          h('span', {}, 'Platform yöneticisi olarak ', h('strong', {}, s.tenant.name), ' panelini yönetiyorsunuz.'),
          h('button', { class: 'admin-bar-btn', type: 'button', onClick: backToConsole }, icon('back', 'icon icon-sm'), 'Konsola dön')) : null,
        h('header', { class: 'mobile-bar' }, menuBtn,
          h('div', { class: 'brand' }, h('span', { class: 'brand-mark', 'aria-hidden': 'true' }), 'OpenSlot'),
          h('span', { class: 'tenant-name' }, s.tenant.name)),
        s.user.role === 'PlatformAdmin' ? null : notifyBanner(),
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
  const requested = location.hash.replace(/^#\/?/, '').split('?')[0].split('/')[0];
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
  if (key === 'bugun') { const b = planBanner(ctx); if (b) main.append(b); }
  ctx.decorate = () => decorateHead(r);
  r.render(main, ctx).then(() => decorateHead(r)).catch(ex => {
    if (ex instanceof ApiError && ex.status === 401) return;
    toast(ex.message, 'error');
  });
}

/**
 * Sayfa başlığını sektöre göre giydirilmiş bir banda çevirir: bölüm ikonu, üst satırda sektör ve bölüm,
 * altta kısa açıklama; sağda sayfanın kendi düğmeleri. Deseni ve büyük amblemi temadan gelir (app.css → .page-banner).
 * Bugün sayfasının kendi karşılama alanı var.
 */
function decorateHead(r) {
  const head = main.querySelector(':scope > .page-head');
  const h1 = head?.querySelector(':scope > h1');
  if (!h1 || head.classList.contains('page-banner')) return;
  const theme = document.documentElement.dataset.theme in SECTOR_LABELS ? document.documentElement.dataset.theme : 'modern';
  const title = h('div', { class: 'page-title' }, h('p', { class: 'page-kicker' }, `${SECTOR_LABELS[theme]} · ${r.group}`));
  h1.replaceWith(h('div', { class: 'page-lead' }, h('span', { class: 'page-icon', 'aria-hidden': 'true' }, icon(r.icon)), title));
  append(title, [h1, r.sub ? h('p', { class: 'page-sub' }, r.sub) : null]);
  head.classList.add('page-banner');
  head.prepend(h('span', { class: 'page-emblem', 'aria-hidden': 'true' }, icon(theme)));
}

window.addEventListener('hashchange', () => {
  if (location.hash.startsWith('#/dogrula/') || location.hash.startsWith('#/sifre-yenile/')) return void publicRoute();
  const session = getSession();
  if (!session) { if (!publicRoute()) renderLogin(); return; }
  if (session.user.role === 'PlatformAdmin' && !session.tenant) { if (!adminRoute()) openConsole(); return; }
  route();
});
// Uygulama olarak yükleme ve çevrimdışı açılış ekranı için (bkz. sw.js). Panel dosyaları SW'den geçmez.
if ('serviceWorker' in navigator) navigator.serviceWorker.register('/panel/sw.js').catch(() => {});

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
