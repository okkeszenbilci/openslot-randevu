// Ayarlar → Bildirimler: bildirim ve hatırlatma ayarı (BİL-01/02), kanal durumu (BİL-03), mesaj şablonları (BİL-04),
// gönderim logu ve yeniden deneme (BİL-05).
import { api, tenantPath, qs } from './api.js';
import { h, append, replace, field, errorBox, busy, openModal, toast } from './dom.js';
import { fmtUtc } from './time.js';
import { openTemplateEditor } from './template-editor.js';
import { notifySettingsCard } from './desktop-notify.js';
import { smsCard } from './sms-settings.js';
import { whatsAppCard } from './whatsapp-settings.js';

const KIND = { BookingCreated: 'Onay', BookingCancelled: 'İptal', Reminder: 'Hatırlatma', BookingRescheduled: 'Saat değişikliği', BookingPending: 'Onay bekliyor', WaitlistSlotOpened: 'Bekleme listesi', WaitlistHoldOffered: 'Bekleme listesi · saat ayrıldı', ReviewRequest: 'Değerlendirme isteği' };
/** Şablon bölümleri: müşterinin mesajı aldığı sıra ve ne zaman gittiği. */
const KIND_INFO = [
  ['BookingCreated', 'Rezervasyon alındığında ya da onaylandığında'],
  ['BookingPending', 'Onay gerektiren hizmette talep alındığında'],
  ['Reminder', 'Randevudan önce, yukarıdaki hatırlatma süresinde'],
  ['BookingRescheduled', 'Rezervasyonun saati değiştiğinde'],
  ['BookingCancelled', 'Rezervasyon iptal edildiğinde ya da talep reddedildiğinde'],
  ['ReviewRequest', 'Randevudan yarım saat sonra (açıksa)'],
  ['WaitlistSlotOpened', 'Bekleme listesindeki müşteriye yer açıldığında'],
  ['WaitlistHoldOffered', 'Sıradaki müşteriye süreli olarak saat ayrıldığında']
];
const CHANNEL_ORDER = ['Email', 'Sms', 'WhatsApp'];
const tplView = { kind: 'BookingCreated' };
const CHANNEL = { Email: 'E-posta', Sms: 'SMS', WhatsApp: 'WhatsApp' };
const STATUS = {
  Pending: { label: 'Bekliyor', cls: 'st-confirmed' },
  Sent: { label: 'Gönderildi', cls: 'st-completed' },
  Failed: { label: 'Başarısız', cls: 'chip-locked' }
};
const REMINDER_OPTIONS = [0, 1, 2, 3, 6, 12, 24, 48, 72];

export async function renderNotifications(body, ctx) {
  const s = ctx.settings;
  const err = errorBox();

  // ---------------------------------------------------------------- Ayar formu
  const enabled = h('input', { type: 'checkbox', checked: s.notificationsEnabled });
  const reminder = h('select', {}, [...new Set([...REMINDER_OPTIONS, s.reminderHours])].sort((a, b) => a - b)
    .map(v => h('option', { value: v }, v === 0 ? 'Hatırlatma gönderme' : `${v} saat önce`)));
  reminder.value = String(s.reminderHours);
  const reviews = h('input', { type: 'checkbox', checked: s.reviewRequestsEnabled !== false });
  const save = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Kaydet');

  const form = h('form', { class: 'card card-narrow', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    busy(save, async () => {
      try {
        await api(tenantPath('/settings'), { method: 'PUT', body: {
          name: s.name, timeZone: s.timeZone, currency: s.currency, primaryColor: s.primaryColor,
          logoUrl: s.logoUrl, contactPhone: s.contactPhone, contactEmail: s.contactEmail, address: s.address,
          privacyNotice: s.privacyNotice, allowResourceChoice: s.allowResourceChoice,
          notificationsEnabled: enabled.checked, reminderHours: Number(reminder.value), reviewRequestsEnabled: reviews.checked
        } });
        await ctx.loadReferenceData();
        toast('Bildirim ayarları kaydedildi.', 'success');
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('h2', {}, 'Müşteri bildirimleri'),
    ctx.isPro ? null : h('div', { class: 'callout callout-info' }, h('strong', {}, 'Hatırlatma ve SMS Pro paketinde. '),
      'Ücretsiz pakette onay, iptal ve saat değişikliği e-postaları gider. ', ctx.canEdit ? h('a', { href: '#/paket' }, 'Paketleri görün') : null),
    h('label', { class: 'check' }, enabled, 'Rezervasyon alındığında, iptal edildiğinde ve öncesinde müşteriye bildirim gönder'),
    field('Hatırlatma', reminder, 'Rezervasyon başlangıcından bu kadar önce hatırlatma gider. Bu süre içinde alınan rezervasyonlara yalnızca onay mesajı gider.'),
    h('label', { class: 'check' }, reviews, 'Randevudan yarım saat sonra müşteriden 1–5 yıldızlık değerlendirme iste'),
    h('p', { class: 'hint' }, 'Puanlar ve yorumlar Raporlar sayfasında görünür. Gelmeyen ve iptal edilen randevulara istek gitmez.'),
    err.el, save);
  if (!ctx.canEdit) for (const el of form.querySelectorAll('input, select, button')) el.disabled = true;

  // ---------------------------------------------------------------- Kanallar + log
  const channelsBox = h('div', { class: 'channel-list' });
  const status = h('select', { 'aria-label': 'Durum filtresi' },
    h('option', { value: '' }, 'Tümü'), Object.entries(STATUS).map(([k, v]) => h('option', { value: k }, v.label)));
  const refresh = h('button', { class: 'btn btn-ghost btn-sm', type: 'button' }, 'Yenile');
  const logBox = h('div', { class: 'table-wrap' });

  // BİL-04: mesaj şablonları (yalnızca işletme sahibi düzenler).
  const templatesBox = h('div', {});
  const templatesSection = ctx.canEdit ? h('section', { class: 'card' }, h('h2', {}, 'Mesaj şablonları'),
    h('p', { class: 'hint' }, 'Düzenlemek istediğiniz mesajı seçin; o mesajın her kanaldaki metni açılır. Değiştirmediğiniz metinlerde varsayılan kullanılır.'),
    templatesBox) : null;

  append(body, [
    // Masaüstü bildirimi bu bilgisayarın ayarıdır (işletme ayarı değil); platform yöneticisi almaz.
    ctx.session.user.role === 'PlatformAdmin' ? null : notifySettingsCard(),
    form,
    ctx.canEdit ? whatsAppCard(ctx, { onChange: () => load() }) : null,
    ctx.canEdit ? smsCard({ onChange: () => load() }) : null,
    templatesSection,
    h('section', { class: 'card' }, h('h2', {}, 'Kanallar'), channelsBox,
      h('p', { class: 'hint' }, 'E-posta, adresini bırakan müşterilere gider. SMS, Netgsm hesabınızı bağladıysanız her müşteriye gider.')),
    h('section', { class: 'card' },
      h('div', { class: 'page-head' }, h('h2', {}, 'Gönderim kaydı'), h('div', { class: 'toolbar' }, status, refresh)),
      h('p', { class: 'hint' }, 'Gönderilemeyen bildirimler 1, 5, 15 ve 60 dakika arayla en fazla 5 kez yeniden denenir.'),
      logBox)]);

  status.addEventListener('change', load);
  refresh.addEventListener('click', () => busy(refresh, load));

  async function load() {
    logBox.setAttribute('aria-busy', 'true');
    try {
      const res = await api(tenantPath(`/notifications${qs({ status: status.value || null, limit: 200 })}`));
      replace(channelsBox, res.channels.map(c => h('div', { class: 'channel' },
        h('strong', {}, CHANNEL[c.kind] ?? c.kind),
        h('span', { class: 'muted' }, c.name),
        h('span', { class: `chip ${c.configured ? 'chip-active' : 'chip-inactive'}` }, c.configured ? 'Açık' : 'Kapalı'),
        c.configured && /mailpit/i.test(c.name)
          ? h('a', { href: 'http://localhost:8025', target: '_blank', rel: 'noopener' }, 'Gelen kutusu (Mailpit) ↗') : null)));
      replace(logBox, res.items.length ? table(res.items) : h('p', { class: 'empty' }, 'Henüz bildirim yok.'));
    } catch (ex) {
      replace(logBox, h('p', { class: 'form-error' }, ex.message));
    } finally {
      logBox.removeAttribute('aria-busy');
    }
  }

  function table(items) {
    return h('table', { class: 'table' },
      h('thead', {}, h('tr', {}, ['Zaman', 'Tür', 'Kanal', 'Alıcı', 'Rezervasyon', 'Durum', 'Deneme', ''].map(t => h('th', { scope: 'col' }, t)))),
      h('tbody', {}, items.map(n => {
        const retry = n.status === 'Failed' && ctx.canEdit
          ? h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: e => {
              e.stopPropagation();
              busy(e.currentTarget, async () => {
                try {
                  await api(tenantPath(`/notifications/${n.id}/retry`), { method: 'POST' });
                  toast('Bildirim yeniden kuyruğa alındı.', 'success');
                  await load();
                } catch (ex) { toast(ex.message, 'error'); }
              });
            } }, 'Yeniden dene')
          : null;
        const tr = h('tr', { class: 'clickable', tabindex: 0, title: 'Mesajı göster' },
          h('td', { class: 'nowrap' }, fmtUtc(n.sentAt ?? n.createdAt)),
          h('td', {}, KIND[n.kind] ?? n.kind),
          h('td', {}, CHANNEL[n.channel] ?? n.channel),
          h('td', {}, n.recipient),
          h('td', {}, n.bookingCode ? h('code', {}, n.bookingCode) : h('span', { class: 'muted' }, 'bekleme listesi')),
          h('td', {}, h('span', { class: `chip ${STATUS[n.status]?.cls ?? ''}`, title: n.lastError ?? null }, STATUS[n.status]?.label ?? n.status)),
          h('td', {}, String(n.attempts)),
          h('td', {}, h('div', { class: 'row-actions' }, retry)));
        const open = () => showMessage(n);
        tr.addEventListener('click', open);
        tr.addEventListener('keydown', e => { if (e.key === 'Enter') open(); });
        return tr;
      })));
  }

  // Şablonlar mesaj türüne göre bölümlere ayrılır: solda tür seçilir, sağda o türün kanal metinleri açılır.
  async function loadTemplates() {
    if (!templatesSection) return;
    try {
      const res = await api(tenantPath('/notification-templates'));
      const byKind = new Map();
      for (const item of res.items) (byKind.get(item.kind) ?? byKind.set(item.kind, []).get(item.kind)).push(item);
      const kinds = [...KIND_INFO.filter(([k]) => byKind.has(k)), ...[...byKind.keys()].filter(k => !KIND_INFO.some(([x]) => x === k)).map(k => [k, ''])];
      if (!byKind.has(tplView.kind)) tplView.kind = kinds[0]?.[0];

      const detail = h('div', { class: 'tpl-detail', role: 'tabpanel', id: 'tpl-panel' });
      const nav = h('div', { class: 'tpl-nav', role: 'tablist', 'aria-label': 'Mesaj türü', 'aria-orientation': 'vertical' });
      const select = kind => {
        tplView.kind = kind;
        for (const b of nav.children) {
          const on = b.dataset.kind === kind;
          b.setAttribute('aria-selected', String(on));
          b.tabIndex = on ? 0 : -1;
        }
        const [, when] = kinds.find(([k]) => k === kind) ?? [kind, ''];
        const items = [...byKind.get(kind)].sort((a, b) => CHANNEL_ORDER.indexOf(a.channel) - CHANNEL_ORDER.indexOf(b.channel));
        replace(detail,
          h('div', { class: 'tpl-detail-head' }, h('h3', {}, KIND[kind] ?? kind), when ? h('p', { class: 'muted' }, when) : null),
          h('div', { class: 'tpl-channels' }, items.map(item => h('article', { class: 'tpl-channel' },
            h('header', {},
              h('strong', {}, CHANNEL[item.channel] ?? item.channel),
              h('span', { class: `chip ${item.custom ? 'chip-active' : 'chip-inactive'}` }, item.custom ? 'Özel' : 'Varsayılan'),
              h('button', { class: 'btn btn-ghost btn-sm', type: 'button', 'aria-label': `${KIND[kind] ?? kind} · ${CHANNEL[item.channel] ?? item.channel} şablonunu düzenle`,
                onClick: () => openItemEditor(item, res.placeholders, loadTemplates) }, 'Düzenle')),
            item.subject ? h('p', { class: 'tpl-subject' }, h('span', { class: 'muted' }, 'Konu: '), item.subject) : null,
            h('pre', { class: 'tpl-body' }, item.body)))));
      };
      nav.append(...kinds.map(([kind]) => {
        const custom = byKind.get(kind).filter(i => i.custom).length;
        return h('button', { class: 'tpl-tab', type: 'button', role: 'tab', 'data-kind': kind, 'aria-controls': 'tpl-panel',
          onClick: () => select(kind) },
          h('span', {}, KIND[kind] ?? kind),
          custom ? h('span', { class: 'tpl-count', title: `${custom} özel metin` }, `${custom} özel`) : null);
      }));
      // Ok tuşlarıyla türler arasında gezinme.
      nav.addEventListener('keydown', e => {
        if (!['ArrowDown', 'ArrowUp', 'ArrowRight', 'ArrowLeft'].includes(e.key)) return;
        e.preventDefault();
        const list = [...nav.children];
        const i = list.findIndex(b => b.dataset.kind === tplView.kind);
        const next = list[(i + (e.key === 'ArrowDown' || e.key === 'ArrowRight' ? 1 : list.length - 1)) % list.length];
        select(next.dataset.kind);
        next.focus();
      });
      replace(templatesBox, h('div', { class: 'tpl-layout' }, nav, detail));
      select(tplView.kind);
    } catch (ex) {
      replace(templatesBox, h('p', { class: 'form-error' }, ex.message));
    }
  }

  await Promise.all([load(), loadTemplates()]);
}

/** BİL-04: şablon düzenleyici (ortak düzenleyici, işletmenin uçlarıyla). */
function openItemEditor(item, placeholders, onSaved) {
  const base = tenantPath(`/notification-templates/${item.kind}/${item.channel}`);
  const isEmail = item.channel === 'Email';
  openTemplateEditor({
    title: `${KIND[item.kind] ?? item.kind} · ${CHANNEL[item.channel] ?? item.channel} şablonu`,
    isEmail, smsHint: item.channel === 'Sms', subject: item.subject, body: item.body, maxLength: item.maxLength, placeholders, custom: item.custom,
    preview: d => api(tenantPath('/notification-templates/preview'), { method: 'POST', body: { kind: item.kind, channel: item.channel, ...d } }),
    test: isEmail ? d => api(tenantPath('/notification-templates/test'), { method: 'POST', body: { kind: item.kind, channel: item.channel, ...d } }) : null,
    save: d => api(base, { method: 'PUT', body: d }),
    reset: () => api(base, { method: 'DELETE' }),
    onSaved
  });
}

function showMessage(n) {
  const modal = openModal({
    title: `${KIND[n.kind] ?? n.kind} · ${CHANNEL[n.channel] ?? n.channel}`,
    wide: true,
    body: [
      h('dl', { class: 'detail-list' },
        [h('dt', {}, 'Alıcı'), h('dd', {}, n.recipient)],
        n.subject ? [h('dt', {}, 'Konu'), h('dd', {}, n.subject)] : null,
        [h('dt', {}, 'Durum'), h('dd', {}, `${STATUS[n.status]?.label ?? n.status} · ${n.attempts} deneme`)],
        [h('dt', {}, 'Oluşturuldu'), h('dd', {}, fmtUtc(n.createdAt))],
        n.sentAt ? [h('dt', {}, 'Gönderildi'), h('dd', {}, fmtUtc(n.sentAt))] : null,
        n.status === 'Pending' ? [h('dt', {}, 'Sıradaki deneme'), h('dd', {}, fmtUtc(n.nextAttemptAt))] : null,
        n.lastError ? [h('dt', {}, 'Son hata'), h('dd', { class: 'error-text' }, n.lastError)] : null),
      h('pre', { class: 'message-body' }, n.body)],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Kapat')]
  });
}
