// Ayarlar: işletme bilgileri (İŞL-03), kullanıcılar ve roller (PAN-07), entegrasyon (ENT-01/02), kendi şifresini değiştirme.
import { api, tenantPath } from './api.js';
import { h, append, replace, field, errorBox, busy, openModal, toast, css, avatar } from './dom.js';
import { icon } from './icons.js';
import { imagePicker, isImageUrl } from './image-picker.js';
import { renderWidget } from './widget-settings.js';
import { renderNotifications } from './notifications.js';
import { renderIntegrations } from './integrations.js';
import { renderPrivacy } from './privacy.js';
import { renderWebsite } from './website.js';
import { notifySettingsCard } from './desktop-notify.js';

const view = { tab: 'business' };

const ROLE_OPTIONS = [['Owner', 'İşletme sahibi'], ['Staff', 'Personel']];
const roleLabel = r => ROLE_OPTIONS.find(([k]) => k === r)?.[1] ?? r;

/** Ayarlar bölümleri: anahtar, ad, ikon, kısa açıklama, grup; yalnızca sahibin gördükleri işaretli. */
const SECTIONS = [
  ['business', 'İşletme', 'building', 'Ad, iletişim, logo ve bölge', 'İşletme'],
  ['widget', 'Tasarım ve widget', 'layers', 'Rezervasyon ekranının görünümü', 'İşletme'],
  ['website', 'Web sitem', 'globe', 'Siteniz, içeriği ve alan adı', 'İşletme', true],
  ['notifications', 'Bildirimler', 'mail', 'E-posta, SMS ve mesaj metinleri', 'Müşteriyle iletişim', true],
  ['users', 'Kullanıcılar', 'users', 'Ekip üyeleri ve roller', 'Ekip ve güvenlik', true],
  ['integrations', 'Entegrasyon', 'swap', 'API anahtarları ve webhook', 'Ekip ve güvenlik', true],
  ['privacy', 'KVKK ve denetim', 'shield', 'Kişisel veriler ve işlem kaydı', 'Ekip ve güvenlik', true],
  ['account', 'Hesabım', 'login', 'Şifre ve bu bilgisayar', 'Kişisel']
];

export async function renderSettings(main, ctx) {
  const items = SECTIONS.filter(x => !x[5] || ctx.canEdit);
  if (!items.some(([k]) => k === view.tab)) view.tab = 'business';
  const body = h('div', { class: 'set-body' });
  const head = h('div', { class: 'set-section-head' });
  const panel = h('section', { class: 'set-panel', role: 'tabpanel', 'aria-labelledby': `set-tab-${view.tab}` }, head, body);
  main.append(h('div', { class: 'page-head' }, h('h1', {}, 'Ayarlar')),
    h('div', { class: 'set-layout' }, settingsNav(items, view.tab, key => { view.tab = key; show(); }), panel));

  async function show() {
    const [, label, ic, desc] = items.find(([k]) => k === view.tab);
    panel.setAttribute('aria-labelledby', `set-tab-${view.tab}`);
    replace(head, h('span', { class: 'set-section-ic', 'aria-hidden': 'true' }, icon(ic)),
      h('div', {}, h('h2', {}, label), h('p', { class: 'muted' }, desc)));
    replace(body);
    if (view.tab === 'users') return renderUsers(body, ctx);
    if (view.tab === 'widget') return renderWidget(body, ctx);
    if (view.tab === 'website') return renderWebsite(body);
    if (view.tab === 'notifications') return renderNotifications(body, ctx);
    if (view.tab === 'integrations') return renderIntegrations(body, ctx);
    if (view.tab === 'privacy') return renderPrivacy(body, ctx);
    if (view.tab === 'account') return renderAccount(body, ctx);
    return renderBusiness(body, ctx);
  }
  await show();
}

/** Soldaki gruplu ayar menüsü (dar ekranda yatay kaydırılan sıra). Sekme rolleri korunur; ok tuşlarıyla gezilir. */
function settingsNav(items, selected, onSelect) {
  const buttons = [];
  const groups = [];
  for (const [key, label, ic, desc, group] of items) {
    const b = h('button', { class: 'set-tab', type: 'button', role: 'tab', id: `set-tab-${key}`, 'aria-selected': String(key === selected),
      tabindex: key === selected ? 0 : -1, 'aria-label': label, title: desc, dataset: { key }, onClick: () => select(key) },
      h('span', { class: 'set-tab-ic', 'aria-hidden': 'true' }, icon(ic, 'icon icon-sm')),
      h('span', { class: 'set-tab-text' }, h('strong', {}, label), h('small', {}, desc)));
    buttons.push(b);
    let g = groups.at(-1);
    if (!g || g.name !== group) groups.push(g = { name: group, buttons: [] });
    g.buttons.push(b);
  }
  function select(key, focus = false) {
    for (const b of buttons) {
      const on = b.dataset.key === key;
      b.setAttribute('aria-selected', String(on));
      b.tabIndex = on ? 0 : -1;
      if (on) { if (focus) b.focus(); b.scrollIntoView({ block: 'nearest', inline: 'nearest' }); }
    }
    onSelect(key);
  }
  const list = h('nav', { class: 'set-nav', 'aria-label': 'Ayar bölümleri' },
    h('div', { role: 'tablist', 'aria-orientation': 'vertical', class: 'set-tablist' },
      groups.map(g => h('div', { class: 'set-group', role: 'presentation' },
        h('span', { class: 'set-group-label', 'aria-hidden': 'true' }, g.name), g.buttons))));
  // Yatay şeritte sağda görünmeyen bölüm varsa kenar solar; sona kaydırılınca solma kalkar.
  const edge = () => list.classList.toggle('can-scroll', list.scrollWidth - list.clientWidth - list.scrollLeft > 4);
  list.addEventListener('scroll', edge, { passive: true });
  // Seçili bölüm şeridin sonundaysa sayfa açılınca (ve genişlik değişince) görünür yere kaydırılır.
  const reveal = () => {
    const tab = buttons.find(b => b.getAttribute('aria-selected') === 'true');
    if (tab && list.scrollWidth > list.clientWidth) {
      const a = tab.getBoundingClientRect(), l = list.getBoundingClientRect();
      list.scrollLeft += a.left + a.width / 2 - (l.left + l.width / 2);
    }
    edge();
  };
  new ResizeObserver(reveal).observe(list);
  list.addEventListener('keydown', e => {
    const step = { ArrowDown: 1, ArrowRight: 1, ArrowUp: -1, ArrowLeft: -1 }[e.key];
    if (!step) return;
    const i = buttons.indexOf(document.activeElement);
    if (i < 0) return;
    e.preventDefault();
    select(buttons[(i + step + buttons.length) % buttons.length].dataset.key, true);
  });
  return list;
}

// ------------------------------------------------------------------ İşletme bilgileri

const CURRENCIES = ['TRY', 'EUR', 'USD', 'GBP'];

function timeZones() {
  try { return Intl.supportedValuesOf('timeZone'); } catch { return ['Europe/Istanbul', 'UTC']; }
}

function renderBusiness(body, ctx) {
  const s = ctx.settings;
  const ro = !ctx.canEdit;
  const err = errorBox();

  const name = h('input', { type: 'text', required: true, maxlength: 200, value: s.name, disabled: ro });
  const tzList = h('datalist', { id: 'tz-list' }, timeZones().map(z => h('option', { value: z })));
  const timeZone = h('input', { type: 'text', required: true, maxlength: 64, value: s.timeZone, list: 'tz-list', disabled: ro,
    autocomplete: 'off', spellcheck: 'false' });
  const curList = h('datalist', { id: 'cur-list' }, CURRENCIES.map(c => h('option', { value: c })));
  const currency = h('input', { type: 'text', required: true, maxlength: 3, value: s.currency, list: 'cur-list', disabled: ro,
    autocomplete: 'off', spellcheck: 'false' });
  const colorPick = h('input', { type: 'color', value: s.primaryColor.toLowerCase(), disabled: ro, 'aria-label': 'Ana renk seçici' });
  const colorText = h('input', { type: 'text', maxlength: 7, value: s.primaryColor, disabled: ro, spellcheck: 'false' });
  colorPick.addEventListener('input', () => { colorText.value = colorPick.value.toUpperCase(); });
  colorText.addEventListener('input', () => { if (/^#[0-9a-f]{6}$/i.test(colorText.value)) colorPick.value = colorText.value.toLowerCase(); });
  const logo = imagePicker({ value: s.logoUrl ?? '', disabled: ro, maxSide: 600, label: 'Logo',
    hint: 'PNG, JPEG, WebP veya GIF; büyük görseller otomatik küçültülür. Saydam arka planlı PNG en iyi sonucu verir.',
    onChange: () => refresh() });
  const phone = h('input', { type: 'tel', maxlength: 30, value: s.contactPhone ?? '', disabled: ro });
  const email = h('input', { type: 'email', maxlength: 256, value: s.contactEmail ?? '', disabled: ro });
  const address = h('textarea', { rows: 2, maxlength: 500, disabled: ro }, s.address ?? '');
  const dailyLimit = h('input', { type: 'number', min: 0, max: 50, step: 1, value: s.maxBookingsPerPhonePerDay ?? 0, disabled: ro });

  const save = ro ? null : h('button', { class: 'btn btn-primary', type: 'submit' }, 'Kaydet');
  const form = h('form', { class: 'card biz-form', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    const dto = {
      name: name.value.trim(),
      timeZone: timeZone.value.trim(),
      currency: currency.value.trim().toUpperCase(),
      primaryColor: colorText.value.trim(),
      logoUrl: logo.value || null,
      contactPhone: phone.value.trim() || null,
      contactEmail: email.value.trim() || null,
      address: address.value.trim() || null,
      // Widget sekmesinde düzenlenen alanlar aynen korunur (metin değişmezse KVKK sürümü artmaz).
      privacyNotice: s.privacyNotice,
      allowResourceChoice: s.allowResourceChoice,
      maxBookingsPerPhonePerDay: Number(dailyLimit.value || 0)
    };
    if (!dto.name) return err.show('İşletme adı zorunlu.');
    if (!Number.isInteger(dto.maxBookingsPerPhonePerDay) || dto.maxBookingsPerPhonePerDay < 0 || dto.maxBookingsPerPhonePerDay > 50)
      return err.show('Günlük rezervasyon sınırı 0–50 arasında olmalı.');
    busy(save, async () => {
      try {
        await api(tenantPath('/settings'), { method: 'PUT', body: dto });
        await ctx.loadReferenceData();
        ctx.onTenantRenamed(ctx.settings.name);
        toast('Ayarlar kaydedildi.', 'success');
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('h2', {}, 'İşletme bilgileri'),
    ro ? h('p', { class: 'hint' }, 'Ayarları yalnızca işletme sahibi değiştirebilir.') : null,
    h('div', { class: 'form-sections' },
      h('section', { class: 'form-section' },
        h('h3', { class: 'form-section-title' }, icon('building'), 'Kimlik ve görünüm'),
        field('İşletme adı', name),
        h('div', { class: 'field' }, h('label', { for: colorText.id || (colorText.id = 'primary-color') }, 'Ana renk'),
          h('div', { class: 'color-row' }, colorPick, colorText),
          h('small', { class: 'hint' }, 'Rezervasyon widget\'ında kullanılır.')),
        logo.el),
      h('section', { class: 'form-section' },
        h('h3', { class: 'form-section-title' }, icon('phone'), 'İletişim'),
        field('Telefon', phone), field('E-posta', email),
        field('Adres', address)),
      h('section', { class: 'form-section' },
        h('h3', { class: 'form-section-title' }, icon('clock'), 'Bölge'),
        h('div', { class: 'field-row' },
          field('Saat dilimi', timeZone, 'Rezervasyon saatleri ve "şu an" bu dilime göre hesaplanır.'),
          field('Para birimi', currency, 'ISO kodu: TRY, EUR, USD…')),
        tzList, curList),
      h('section', { class: 'form-section' },
        h('h3', { class: 'form-section-title' }, icon('shield'), 'Rezervasyon kuralı'),
        field('Aynı telefonla günlük en fazla rezervasyon', dailyLimit,
          'Widget\'tan kötüye kullanıma karşı (ör. 2). 0 = sınırsız. Panelden eklenen rezervasyonlara uygulanmaz.'))),
    h('p', { class: 'hint' }, `Kısa ad (adres): /${s.slug} — değiştirilemez.`),
    err.el,
    save ? h('div', { class: 'form-actions' }, save) : null);

  // Canlı önizleme: müşterinin widget'ta ve bildirimlerde gördüğü işletme kartı.
  const pvLogo = h('div', { class: 'biz-card-logo' });
  const pvName = h('strong', { class: 'biz-card-name' });
  const pvContact = h('ul', { class: 'biz-card-contact' });
  const pvButton = h('span', { class: 'biz-card-btn' }, 'Randevu al');
  const card = h('div', { class: 'biz-card' }, h('div', { class: 'biz-card-top' }, pvLogo, pvName), pvContact, pvButton);
  const refresh = () => {
    const color = /^#[0-9a-f]{6}$/i.test(colorText.value) ? colorText.value : s.primaryColor;
    css(card, { '--biz': color });
    if (isImageUrl(logo.value)) {
      const img = h('img', { alt: '' });
      img.addEventListener('error', () => replace(pvLogo, avatar(name.value || s.name)));
      img.src = logo.value;
      replace(pvLogo, img);
    } else replace(pvLogo, avatar(name.value || s.name));
    pvName.textContent = name.value.trim() || 'İşletme adı';
    const rows = [['phone', phone.value.trim()], ['mail', email.value.trim()], ['pin', address.value.trim()]].filter(([, v]) => v);
    replace(pvContact, rows.length ? rows.map(([i, v]) => h('li', {}, icon(i), h('span', {}, v)))
      : h('li', { class: 'muted' }, 'İletişim bilgisi eklenmedi'));
  };
  for (const el of [name, colorPick, colorText, phone, email, address]) el.addEventListener('input', refresh);
  refresh();

  body.append(h('div', { class: 'biz-layout' }, form,
    h('aside', { class: 'card biz-preview' },
      h('h2', {}, 'Önizleme'),
      h('p', { class: 'hint' }, 'Müşterinin rezervasyon ekranında gördüğü işletme kartı.'),
      card,
      h('p', { class: 'biz-slug' }, icon('arrow'), h('span', {}, `/${s.slug}`)))));

  if (ctx.session.user.role === 'PlatformAdmin') body.append(platformCard(ctx));
}

/** İŞL-04: yalnızca platform yöneticisi işletmeyi askıya alır / yeniden açar. */
function platformCard(ctx) {
  const s = ctx.settings;
  const err = errorBox();
  const reason = h('input', { type: 'text', maxlength: 500, placeholder: 'ör. ödeme gecikmesi' });
  const after = async message => {
    await ctx.loadReferenceData();
    toast(message, 'success');
    location.reload();
  };
  const action = s.suspendedAt
    ? h('button', { class: 'btn btn-primary', type: 'button', onClick: e => busy(e.currentTarget, async () => {
        try {
          await api(`/api/tenants/${s.id}/resume`, { method: 'POST' });
          await after('İşletme yeniden rezervasyon almaya başladı.');
        } catch (ex) { err.show(ex.message); }
      }) }, 'Askıyı kaldır')
    : h('button', { class: 'btn btn-danger', type: 'button', onClick: e => {
        const b = e.currentTarget;
        if (!b.dataset.confirm) { b.dataset.confirm = '1'; b.textContent = 'Emin misiniz? Askıya al'; return; }
        busy(b, async () => {
          try {
            await api(`/api/tenants/${s.id}/suspend`, { method: 'POST', body: { reason: reason.value.trim() || null } });
            await after('İşletme askıya alındı.');
          } catch (ex) { err.show(ex.message); }
        });
      } }, 'Askıya al');
  return h('section', { class: 'card card-narrow' },
    h('h2', {}, 'Platform yönetimi'),
    h('p', { class: 'muted' }, s.suspendedAt
      ? 'Bu işletme askıda: yeni rezervasyon kabul etmiyor.'
      : 'Askıya alınan işletme widget\'tan ve panelden yeni rezervasyon almaz; kayıtları ve girişleri korunur.'),
    s.suspendedAt ? null : field('Gerekçe (işletme sahibine gösterilir)', reason),
    err.el, action);
}

// ------------------------------------------------------------------ Kullanıcılar (PAN-07)

async function renderUsers(body, ctx) {
  const list = h('ul', { class: 'user-cards', 'aria-busy': 'true', 'aria-label': 'Kullanıcılar' });
  body.append(h('div', { class: 'set-intro' },
    h('p', { class: 'muted' }, 'İşletme sahibi her şeyi yönetir; personel takvimi ve rezervasyonları görür, rezervasyon ekler ve iptal eder.'),
    h('button', { class: 'btn btn-primary', type: 'button', onClick: () => openUserForm(ctx, null, load) }, icon('plus', 'icon icon-sm'), 'Kullanıcı ekle')), list);

  async function load() {
    list.setAttribute('aria-busy', 'true');
    try {
      const users = await api(tenantPath('/users'));
      const now = new Date();
      replace(list, users.map(u => {
        const locked = u.lockoutUntil && new Date(u.lockoutUntil.endsWith('Z') ? u.lockoutUntil : `${u.lockoutUntil}Z`) > now;
        const self = u.id === ctx.session.user.id;
        return h('li', { class: `user-card${u.isActive ? '' : ' is-inactive'}` },
          avatar(u.name),
          h('div', { class: 'user-card-main' },
            h('div', { class: 'user-card-name' }, h('strong', {}, u.name), self ? h('span', { class: 'user-self' }, 'Siz') : null),
            h('small', { class: 'muted' }, u.email),
            h('div', { class: 'user-card-tags' },
              h('span', { class: `tag${u.role === 'Owner' ? ' tag-owner' : ''}` }, roleLabel(u.role)),
              locked ? h('span', { class: 'chip chip-locked' }, 'Kilitli')
                : h('span', { class: `chip ${u.isActive ? 'chip-active' : 'chip-inactive'}` }, u.isActive ? 'Aktif' : 'Pasif'),
              h('small', { class: 'muted' }, 'Son giriş: ', u.lastLoginAt ? fmtUtc(u.lastLoginAt) : 'hiç'))),
          h('div', { class: 'user-card-actions' },
            h('button', { class: 'btn btn-ghost btn-sm', type: 'button', 'aria-label': `${u.name} kullanıcısını düzenle`, onClick: () => openUserForm(ctx, u, load) }, 'Düzenle'),
            h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => openResetPassword(u, load) },
              locked ? 'Şifre sıfırla / kilidi aç' : 'Şifre sıfırla')));
      }));
    } catch (ex) {
      replace(list, h('li', { class: 'form-error', role: 'alert' }, ex.message));
    } finally {
      list.setAttribute('aria-busy', 'false');
    }
  }
  await load();
}

/** Sunucu UTC saklar ("2026-12-04T09:30:00" veya "...Z"); tarayıcı saatinde gösterilir. */
function fmtUtc(s) {
  const d = new Date(s.endsWith('Z') ? s : `${s}Z`);
  return d.toLocaleString('tr-TR', { dateStyle: 'medium', timeStyle: 'short' });
}

function roleSelect(value, disabled) {
  const sel = h('select', { disabled }, ROLE_OPTIONS.map(([k, label]) => h('option', { value: k }, label)));
  sel.value = value;
  return sel;
}

function openUserForm(ctx, user, onSaved) {
  const editing = !!user;
  const self = editing && user.id === ctx.session.user.id;
  const err = errorBox();
  const email = h('input', { type: 'email', required: true, maxlength: 256, value: user?.email ?? '', disabled: editing, autocomplete: 'off' });
  const name = h('input', { type: 'text', required: true, maxlength: 200, value: user?.name ?? '', autocomplete: 'off' });
  const role = roleSelect(user?.role ?? 'Staff', self);
  const active = h('input', { type: 'checkbox', checked: user?.isActive ?? true, disabled: self });
  const password = h('input', { type: 'password', required: true, maxlength: 128, autocomplete: 'new-password' });

  const save = h('button', { class: 'btn btn-primary', type: 'submit', form: 'user-form' }, 'Kaydet');
  const form = h('form', { id: 'user-form', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!name.value.trim()) return err.show('Ad zorunlu.');
    busy(save, async () => {
      try {
        if (editing)
          await api(tenantPath(`/users/${user.id}`), { method: 'PUT', body: { name: name.value.trim(), role: role.value, isActive: active.checked } });
        else
          await api(tenantPath('/users'), { method: 'POST', body: { email: email.value.trim(), name: name.value.trim(), role: role.value, password: password.value } });
        modal.close();
        toast(editing ? 'Kullanıcı güncellendi.' : 'Kullanıcı eklendi. Şifreyi kendisine güvenli bir yoldan iletin.', 'success');
        onSaved();
      } catch (ex) { err.show(ex.message); }
    });
  } },
    field('E-posta', email, editing ? 'E-posta değiştirilemez.' : null),
    field('Ad soyad', name),
    field('Rol', role, self ? 'Kendi rolünüzü değiştiremezsiniz.' : null),
    editing ? h('label', { class: 'check' }, active, 'Aktif (pasif kullanıcı giriş yapamaz, açık oturumu da hemen geçersiz olur)') : null,
    editing ? null : field('Geçici şifre', password, 'En az 8 karakter, en az bir harf ve bir rakam.'),
    err.el);

  const modal = openModal({
    title: editing ? `Kullanıcıyı düzenle: ${user.name}` : 'Yeni kullanıcı',
    body: form,
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), save]
  });
  (editing ? name : email).focus();
}

function openResetPassword(user, onSaved) {
  const err = errorBox();
  const password = h('input', { type: 'password', required: true, maxlength: 128, autocomplete: 'new-password' });
  const save = h('button', { class: 'btn btn-primary', type: 'submit', form: 'reset-form' }, 'Şifreyi sıfırla');
  const modal = openModal({
    title: `Şifre sıfırla: ${user.name}`,
    body: h('form', { id: 'reset-form', novalidate: true, onSubmit: e => {
      e.preventDefault();
      err.hide();
      busy(save, async () => {
        try {
          await api(tenantPath(`/users/${user.id}/reset-password`), { method: 'POST', body: { newPassword: password.value } });
          modal.close();
          toast('Şifre sıfırlandı; hesap kilidi varsa kaldırıldı.', 'success');
          onSaved();
        } catch (ex) { err.show(ex.message); }
      });
    } }, field('Yeni şifre', password, 'En az 8 karakter, en az bir harf ve bir rakam.'), err.el),
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), save]
  });
  password.focus();
}

// ------------------------------------------------------------------ Hesabım

function renderAccount(body, ctx) {
  const u = ctx.session.user;
  const err = errorBox();
  const current = h('input', { type: 'password', required: true, autocomplete: 'current-password' });
  const next = h('input', { type: 'password', required: true, maxlength: 128, autocomplete: 'new-password' });
  const repeat = h('input', { type: 'password', required: true, maxlength: 128, autocomplete: 'new-password' });
  const save = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Şifreyi değiştir');

  append(body, [
    // Personel "Bildirimler" sekmesini görmez: masaüstü bildirimi ayarı onun için burada.
    ctx.canEdit ? null : notifySettingsCard(),
    h('section', { class: 'card card-narrow' }, h('h2', {}, 'Hesap'),
      h('dl', { class: 'detail-list' },
        h('dt', {}, 'Ad'), h('dd', {}, u.name),
        h('dt', {}, 'E-posta'), h('dd', {}, u.email),
        h('dt', {}, 'Rol'), h('dd', {}, u.role === 'PlatformAdmin' ? 'Platform yöneticisi' : roleLabel(u.role)))),
    h('form', { class: 'card card-narrow', novalidate: true, onSubmit: e => {
      e.preventDefault();
      err.hide();
      if (next.value !== repeat.value) return err.show('Yeni şifreler eşleşmiyor.');
      busy(save, async () => {
        try {
          await api('/api/auth/change-password', { method: 'POST', body: { currentPassword: current.value, newPassword: next.value } });
          current.value = next.value = repeat.value = '';
          toast('Şifreniz değiştirildi.', 'success');
        } catch (ex) { err.show(ex.message); }
      });
    } },
      h('h2', {}, 'Şifre değiştir'),
      field('Mevcut şifre', current),
      field('Yeni şifre', next, 'En az 8 karakter, en az bir harf ve bir rakam.'),
      field('Yeni şifre (tekrar)', repeat),
      err.el, save)]);
}
