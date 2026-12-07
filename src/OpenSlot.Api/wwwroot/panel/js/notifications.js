// Ayarlar → Bildirimler: bildirim ve hatırlatma ayarı (BİL-01/02), kanal durumu (BİL-03), gönderim logu ve
// yeniden deneme (BİL-05).
import { api, tenantPath, qs } from './api.js';
import { h, replace, field, errorBox, busy, openModal, toast } from './dom.js';
import { fmtUtc } from './time.js';

const KIND = { BookingCreated: 'Onay', BookingCancelled: 'İptal', Reminder: 'Hatırlatma', BookingRescheduled: 'Saat değişikliği' };
const CHANNEL = { Email: 'E-posta', Sms: 'SMS' };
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
          notificationsEnabled: enabled.checked, reminderHours: Number(reminder.value)
        } });
        await ctx.loadReferenceData();
        toast('Bildirim ayarları kaydedildi.', 'success');
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('h2', {}, 'Müşteri bildirimleri'),
    h('label', { class: 'check' }, enabled, 'Rezervasyon alındığında, iptal edildiğinde ve öncesinde müşteriye bildirim gönder'),
    field('Hatırlatma', reminder, 'Rezervasyon başlangıcından bu kadar önce hatırlatma gider. Bu süre içinde alınan rezervasyonlara yalnızca onay mesajı gider.'),
    err.el, save);
  if (!ctx.canEdit) for (const el of form.querySelectorAll('input, select, button')) el.disabled = true;

  // ---------------------------------------------------------------- Kanallar + log
  const channelsBox = h('div', { class: 'channel-list' });
  const status = h('select', { 'aria-label': 'Durum filtresi' },
    h('option', { value: '' }, 'Tümü'), Object.entries(STATUS).map(([k, v]) => h('option', { value: k }, v.label)));
  const refresh = h('button', { class: 'btn btn-ghost btn-sm', type: 'button' }, 'Yenile');
  const logBox = h('div', { class: 'table-wrap' });

  body.append(form,
    h('section', { class: 'card' }, h('h2', {}, 'Kanallar'), channelsBox,
      h('p', { class: 'hint' }, 'Kanallar sunucu ortam değişkenleriyle açılır: Notifications__Email__Host (SMTP) ve Notifications__Sms__Provider. ' +
        'E-posta yalnızca adresini bırakan müşterilere, SMS her müşteriye gider.')),
    h('section', { class: 'card' },
      h('div', { class: 'page-head' }, h('h2', {}, 'Gönderim kaydı'), h('div', { class: 'toolbar' }, status, refresh)),
      h('p', { class: 'hint' }, 'Gönderilemeyen bildirimler 1, 5, 15 ve 60 dakika arayla en fazla 5 kez yeniden denenir.'),
      logBox));

  status.addEventListener('change', load);
  refresh.addEventListener('click', () => busy(refresh, load));

  async function load() {
    logBox.setAttribute('aria-busy', 'true');
    try {
      const res = await api(tenantPath(`/notifications${qs({ status: status.value || null, limit: 200 })}`));
      replace(channelsBox, res.channels.map(c => h('div', { class: 'channel' },
        h('strong', {}, CHANNEL[c.kind] ?? c.kind),
        h('span', { class: 'muted' }, c.name),
        h('span', { class: `chip ${c.configured ? 'chip-active' : 'chip-inactive'}` }, c.configured ? 'Açık' : 'Yapılandırılmamış'),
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
          h('td', {}, h('code', {}, n.bookingCode)),
          h('td', {}, h('span', { class: `chip ${STATUS[n.status]?.cls ?? ''}`, title: n.lastError ?? null }, STATUS[n.status]?.label ?? n.status)),
          h('td', {}, String(n.attempts)),
          h('td', {}, h('div', { class: 'row-actions' }, retry)));
        const open = () => showMessage(n);
        tr.addEventListener('click', open);
        tr.addEventListener('keydown', e => { if (e.key === 'Enter') open(); });
        return tr;
      })));
  }

  await load();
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
