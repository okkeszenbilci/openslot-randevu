// Platform konsolu → WhatsApp: bütün işletmelerin ortak numarası (Meta Cloud API). Adım adım: bağla, bildirim adresi,
// şablon onayı, deneme ve ana düğme. Anahtarlar yalnızca buradan girilir; sunucudan hiç geri gelmez.
import { api } from './api.js';
import { h, replace, field, errorBox, busy, toast, confirmButton } from './dom.js';
import { icon } from './icons.js';
import { fmtUtc } from './time.js';

const PATH = '/api/admin/whatsapp';
const num = new Intl.NumberFormat('tr-TR');
const TPL = {
  APPROVED: ['Onaylı', 'chip-active'], PENDING: ['Meta inceliyor', 'st-pending'], REJECTED: ['Reddedildi', 'chip-locked'],
  PAUSED: ['Meta durdurdu', 'chip-locked'], DISABLED: ['Meta kapattı', 'chip-locked']
};

export async function renderWhatsApp(body) {
  let state = await api(PATH);
  const redraw = next => { state = next; draw(); };
  const call = (err, path, options, message) => async () => {
    err.hide();
    try {
      redraw(await api(PATH + path, options));
      if (message) toast(message, 'success');
    } catch (ex) { err.show(ex.message); }
  };
  const chip = (on, yes, no) => h('span', { class: `chip ${on ? 'chip-active' : 'chip-inactive'}` }, on ? yes : no);

  function draw() {
    replace(body, h('div', { class: 'tg-stack' }, connectCard(),
      state.connected ? [state.registered ? null : registerCard(), webhookCard(), templatesCard(), sendCard(), usageCard()] : null));
  }

  /** 1. adım: Meta'daki kimlikler ve anahtarlar. */
  function connectCard() {
    const err = errorBox();
    const text = (value, extra) => h('input', { type: 'text', inputmode: 'numeric', maxlength: 40, autocomplete: 'off', spellcheck: 'false', required: true, value: value ?? '', ...extra });
    const secret = max => h('input', { type: 'password', maxlength: max, autocomplete: 'new-password', spellcheck: 'false', required: !state.connected,
      placeholder: state.connected ? 'Kayıtlı — değiştirmek için yapıştırın' : '' });
    const phoneId = text(state.phoneNumberId), accountId = text(state.businessAccountId), token = secret(2000), app = secret(200);
    const save = h('button', { class: 'btn btn-primary', type: 'submit' }, state.connected ? 'Kaydet' : 'Numarayı bağla');
    const remove = state.connected ? confirmButton('Bağlantıyı kaldır', 'WhatsApp gitmeyecek, kaldır', b => busy(b, async () => {
      try {
        await api(PATH, { method: 'DELETE' });
        toast('WhatsApp bağlantısı kaldırıldı.', 'success');
        redraw(await api(PATH));
      } catch (ex) { err.show(ex.message); }
    }), 'btn-ghost') : null;
    return h('form', { class: 'card card-narrow', novalidate: true, onSubmit: e => {
      e.preventDefault();
      busy(save, call(err, '/connection', { method: 'PUT', body: { phoneNumberId: phoneId.value.trim(), businessAccountId: accountId.value.trim(),
        accessToken: token.value.trim() || null, appSecret: app.value.trim() || null } }, 'WhatsApp numarası bağlandı.'));
    } },
      h('div', { class: 'card-title-row' }, h('h2', {}, '1. WhatsApp numarası'), chip(state.connected, state.displayPhone || 'Bağlı', 'Bağlı değil')),
      state.connected ? h('p', {}, 'Müşterinin göreceği ad: ', h('strong', {}, state.verifiedName || '—')) : null,
      h('ol', { class: 'tg-steps muted' },
        h('li', {}, 'Meta\'da işletme hesabı açıp şirketinizi doğrulatın ve WhatsApp ürünü olan bir uygulama oluşturun.'),
        h('li', {}, 'WhatsApp\'ta kullanılmayan ayrı bir telefon numarası ve ödeme kartı ekleyin.'),
        h('li', {}, 'Sistem kullanıcısı için kalıcı erişim anahtarı üretin (business_management, whatsapp_business_management ve whatsapp_business_messaging izinleriyle).')),
      field('Telefon numarası kimliği', phoneId, 'Meta\'da "Phone number ID". Telefon numarasının kendisi değildir.'),
      field('WhatsApp hesap kimliği', accountId, 'Meta\'da "WhatsApp Business Account ID".'),
      field('Erişim anahtarı', token, 'Şifreli saklanır ve bir daha gösterilmez. Kimseyle paylaşmayın.'),
      field('Uygulama gizli anahtarı', app, 'Meta uygulamasında Ayarlar → Temel → "App Secret". Meta\'dan gelen bildirimleri doğrular.'),
      err.el, h('div', { class: 'toolbar' }, save, remove));
  }

  /** Yalnızca numara henüz Cloud API'de etkin değilse. */
  function registerCard() {
    const err = errorBox();
    const pin = h('input', { type: 'text', inputmode: 'numeric', maxlength: 6, autocomplete: 'off', required: true });
    const save = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Numarayı etkinleştir');
    return h('form', { class: 'card card-narrow', novalidate: true, onSubmit: e => {
      e.preventDefault();
      busy(save, call(err, '/register', { method: 'POST', body: { pin: pin.value.trim() } }, 'Etkinleştirme isteği Meta\'ya gönderildi.'));
    } },
      h('div', { class: 'card-title-row' }, h('h2', {}, 'Numarayı etkinleştirin'), chip(false, '', 'Etkin değil')),
      h('p', { class: 'muted' }, 'Yeni numara bir kez etkinleştirilir. 6 rakamlı bir PIN belirleyin ve güvenli bir yere not edin: numarayı taşırken Meta sorar, OpenSlot saklamaz. Numarada iki adımlı doğrulama açıksa mevcut PIN\'i yazın.'),
      field('PIN', pin), err.el, save);
  }

  /** 2. adım: Meta'ya yapıştırılacak adres. */
  function webhookCard() {
    const err = errorBox();
    const copyable = (label, value) => {
      const input = h('input', { type: 'text', readonly: true, value, onFocus: e => e.target.select() });
      return h('div', { class: 'wa-copy' }, field(label, input), h('button', { class: 'btn btn-ghost', type: 'button', 'aria-label': `${label}: kopyala`, onClick: async () => {
        try { await navigator.clipboard.writeText(value); toast('Kopyalandı.', 'success'); } catch { input.focus(); }
      } }, 'Kopyala'));
    };
    const check = h('button', { class: 'btn btn-ghost', type: 'button', onClick: e => busy(e.currentTarget, call(err, '', {})) }, 'Doğrulandı mı, bak');
    return h('section', { class: 'card card-narrow' },
      h('div', { class: 'card-title-row' }, h('h2', {}, '2. Bildirim adresi'), chip(state.webhookVerifiedAt, 'Doğrulandı', 'Doğrulanmadı')),
      h('p', { class: 'muted' }, 'Meta uygulamasında WhatsApp → Yapılandırma → Webhook bölümüne bu iki değeri yapıştırıp kaydedin; ardından ',
        h('code', {}, 'messages'), ' ve ', h('code', {}, 'message_template_status_update'), ' alanlarına abone olun. İletilemeyen mesajlar ve "DUR" yazanlar böyle öğrenilir.'),
      copyable('Geri arama adresi (Callback URL)', state.webhookUrl), copyable('Doğrulama kodu (Verify token)', state.verifyToken),
      err.el, state.webhookVerifiedAt ? h('p', { class: 'hint' }, `Meta adresi doğruladı: ${fmtUtc(state.webhookVerifiedAt)}`) : check);
  }

  /** 3. adım: sabit metinlerin Meta onayı. */
  function templatesCard() {
    const err = errorBox();
    const missing = state.templates.some(t => !t.status);
    return h('section', { class: 'card card-narrow' },
      h('h2', {}, '3. Mesaj şablonları'),
      h('p', { class: 'muted' }, 'Meta her metni önceden onaylar. Onaylanmayan şablonun mesajı gitmez; o müşteriye e-posta ve varsa SMS gider.'),
      h('ul', { class: 'wa-templates' }, state.templates.map(t => {
        const [label, cls] = t.status ? TPL[t.status] ?? [t.status, 'chip-inactive'] : ['Gönderilmedi', 'chip-inactive'];
        return h('li', {},
          h('div', { class: 'card-title-row' }, h('strong', {}, t.title), h('span', { class: `chip ${cls}` }, label)),
          h('pre', { class: 'tpl-body' }, t.body),
          t.reason ? h('p', { class: 'form-error' }, `Meta'nın gerekçesi: ${t.reason}. Ayrıntı ve itiraz WhatsApp Manager'dadır.`) : null,
          t.category && t.category !== 'UTILITY' ? h('p', { class: 'form-error' }, `Meta bu şablonu ${t.category} saydı; mesaj ücreti daha yüksek olabilir.`) : null);
      })),
      err.el, h('div', { class: 'toolbar' },
        missing ? h('button', { class: 'btn btn-primary', type: 'button', onClick: e => busy(e.currentTarget, call(err, '/templates', { method: 'POST' }, 'Şablonlar Meta onayına gönderildi.')) }, 'Meta onayına gönder') : null,
        h('button', { class: 'btn btn-ghost', type: 'button', onClick: e => busy(e.currentTarget, call(err, '/refresh', { method: 'POST' }, 'Durum yenilendi.')) }, 'Durumu yenile')));
  }

  /** 4. adım: deneme ve ana düğme. */
  function sendCard() {
    const err = errorBox();
    const phone = h('input', { type: 'tel', maxlength: 30, autocomplete: 'off', inputmode: 'tel', placeholder: '0555 123 45 67' });
    const approved = state.templates.some(t => t.status === 'APPROVED');
    const test = h('button', { class: 'btn btn-ghost', type: 'button', disabled: !approved, onClick: e => busy(e.currentTarget,
      call(err, '/test', { method: 'POST', body: { phone: phone.value.trim() } }, 'Meta mesajı kabul etti. WhatsApp\'ınıza bakın.')) }, icon('send', 'icon icon-sm'), 'Deneme mesajı gönder');
    const toggle = state.enabled
      ? confirmButton('WhatsApp gönderimini kapat', 'Tüm işletmelerde dursun', b => busy(b, call(err, '/enabled', { method: 'PUT', body: { enabled: false } }, 'WhatsApp gönderimi kapatıldı.')), 'btn-ghost')
      : h('button', { class: 'btn btn-primary', type: 'button', disabled: !approved || !state.webhookVerifiedAt,
          onClick: e => busy(e.currentTarget, call(err, '/enabled', { method: 'PUT', body: { enabled: true } }, 'WhatsApp gönderimi açıldı.')) }, 'WhatsApp gönderimini aç');
    return h('section', { class: 'card card-narrow' },
      h('div', { class: 'card-title-row' }, h('h2', {}, '4. Deneme ve gönderim'), chip(state.enabled, 'Açık', 'Kapalı')),
      state.lastError ? h('div', { class: 'callout callout-danger', role: 'status' }, h('strong', {}, 'Meta bir sorun bildirdi. '), state.lastError) : null,
      state.lastSentAt ? h('p', { class: 'hint' }, `Son mesaj: ${fmtUtc(state.lastSentAt)}`) : null,
      h('div', { class: 'inline-form' }, field('Deneme telefonu', phone), test),
      h('p', { class: 'hint' }, 'Gerçek bir WhatsApp mesajı gider ve Meta hesabınıza ücret yazılabilir.'),
      state.enabled ? null : h('div', { class: 'callout callout-info' }, h('strong', {}, 'Açmadan önce: '),
        'müşterinin adı ve telefonu yurt dışına (Meta) aktarılacağı için gizlilik metinlerini hukukçunuza onaylatın. Açınca Pro işletmeler kendi ayarlarından WhatsApp\'ı kullanabilir; hiçbirinde kendiliğinden açılmaz.'),
      err.el, h('div', { class: 'toolbar' }, toggle));
  }

  function usageCard() {
    return h('section', { class: 'card card-narrow' },
      h('h2', {}, 'Bu ayki mesajlar'),
      h('p', { class: 'muted' }, `WhatsApp'ı açan işletme: ${num.format(state.tenantsEnabled)} · DUR yazan numara: ${num.format(state.optedOut)} · İşletme başına aylık sınır: ${num.format(state.limit)}`),
      state.usage.length ? h('div', { class: 'table-wrap' }, h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, h('th', { scope: 'col' }, 'İşletme'), h('th', { scope: 'col' }, 'Mesaj'))),
        h('tbody', {}, state.usage.map(u => h('tr', {}, h('td', {}, h('a', { href: `#/admin/isletme/${u.id}` }, u.name)), h('td', {}, num.format(u.count)))))))
        : h('p', { class: 'empty' }, 'Bu ay WhatsApp mesajı gönderilmedi.'));
  }

  draw();
}
