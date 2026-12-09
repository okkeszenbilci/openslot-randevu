// KVKK: saklama süresi (KVK-04) ve denetim kaydı (KVK-05). Yalnızca işletme sahibi.
import { api, tenantPath, qs } from './api.js';
import { h, replace, field, errorBox, busy, toast, confirmButton } from './dom.js';
import { fmtDate } from './time.js';

const RETENTION = [[0, 'Kapalı (yalnızca elle anonimleştirme)'], [6, '6 ay'], [12, '1 yıl'], [24, '2 yıl'], [36, '3 yıl'], [60, '5 yıl'], [120, '10 yıl']];
const audit = { page: 1, q: '', from: '', to: '' };

const fmtStamp = iso => {
  const d = new Date(iso.endsWith('Z') ? iso : `${iso}Z`); // sunucu UTC döner
  return d.toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' });
};

export function renderPrivacy(body, ctx) {
  body.append(retentionCard(ctx), auditCard());
}

function retentionCard(ctx) {
  const s = ctx.settings;
  const months = h('select', {}, RETENTION.map(([v, l]) => h('option', { value: v }, l)));
  if (!RETENTION.some(([v]) => v === s.dataRetentionMonths)) months.append(h('option', { value: s.dataRetentionMonths }, `${s.dataRetentionMonths} ay`));
  months.value = String(s.dataRetentionMonths ?? 0);
  const preview = h('p', { class: 'muted', 'aria-live': 'polite' });
  const err = errorBox();
  const save = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Kaydet');
  const run = confirmButton('Şimdi uygula', 'Geri alınamaz. Uygula', async btn => {
    await busy(btn, async () => {
      try {
        const r = await api(tenantPath('/privacy/retention/run'), { method: 'POST' });
        toast(`${r.customers} müşteri anonimleştirildi, ${r.waitlistEntries} eski bekleme kaydı silindi.`, 'success');
        loadPreview();
      } catch (ex) { toast(ex.message, 'error'); }
    });
  }, 'btn-danger');

  async function loadPreview() {
    try {
      const r = await api(tenantPath('/privacy/retention'));
      run.hidden = r.months === 0;
      preview.textContent = r.months === 0
        ? 'Otomatik silme kapalı. Müşteri kartından tek tek anonimleştirebilirsiniz.'
        : `${fmtDate(r.cutoff.slice(0, 10))} tarihinden beri rezervasyonu olmayan ${r.customers} müşteri ve ${r.waitlistEntries} eski bekleme kaydı ` +
          'bir sonraki otomatik çalışmada (günde birkaç kez) anonimleştirilecek.';
    } catch (ex) { preview.textContent = ex.message; }
  }

  const form = h('form', { class: 'card', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    busy(save, async () => {
      try {
        // PUT tüm ayarları bekler: diğer alanlar mevcut değerleriyle gönderilir.
        await api(tenantPath('/settings'), { method: 'PUT', body: {
          name: s.name, timeZone: s.timeZone, currency: s.currency, primaryColor: s.primaryColor,
          logoUrl: s.logoUrl, contactPhone: s.contactPhone, contactEmail: s.contactEmail, address: s.address,
          privacyNotice: s.privacyNotice, allowResourceChoice: s.allowResourceChoice,
          dataRetentionMonths: Number(months.value)
        } });
        await ctx.loadReferenceData();
        toast('Saklama süresi kaydedildi.', 'success');
        loadPreview();
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('h2', {}, 'Kişisel veri saklama süresi'),
    h('p', { class: 'hint' }, 'Son rezervasyonunun üzerinden bu süre geçen müşterinin adı, telefonu, e-postası, notları ve mesaj içerikleri ' +
      'otomatik olarak silinir (anonimleştirilir). Rezervasyon sayıları raporlar için kalır. İleri tarihli rezervasyonu olan müşteriye dokunulmaz.'),
    field('Saklama süresi', months),
    preview, err.el,
    h('div', { class: 'form-actions' }, run, save));
  loadPreview();
  return form;
}

function auditCard() {
  const q = h('input', { type: 'search', placeholder: 'Kullanıcı e-postası', value: audit.q, maxlength: 100 });
  const from = h('input', { type: 'date', value: audit.from });
  const to = h('input', { type: 'date', value: audit.to });
  const list = h('div', { class: 'table-wrap', 'aria-busy': 'true' });
  const pager = h('div', { class: 'pager' });

  async function load() {
    list.setAttribute('aria-busy', 'true');
    try {
      const r = await api(tenantPath(`/audit${qs({ page: audit.page, q: audit.q, from: audit.from, to: audit.to })}`));
      replace(list, r.items.length ? h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, ['Zaman', 'Kim', 'İşlem', 'Kayıt', 'IP'].map(t => h('th', { scope: 'col' }, t)))),
        h('tbody', {}, r.items.map(a => h('tr', { class: a.statusCode >= 400 ? 'is-warning' : '' },
          h('td', { class: 'nowrap' }, fmtStamp(a.createdAt)),
          h('td', {}, a.actor),
          h('td', {}, a.label, h('span', { class: 'sub', title: a.action }, a.path)),
          h('td', {}, a.entityId ? `#${a.entityId}` : ''),
          h('td', { class: 'nowrap' }, a.ipAddress ?? '')))))
        : h('p', { class: 'empty' }, 'Kayıt yok.'));
      const pages = Math.max(1, Math.ceil(r.total / r.pageSize));
      replace(pager,
        h('button', { class: 'btn btn-ghost btn-sm', type: 'button', disabled: audit.page <= 1, onClick: () => { audit.page--; load(); } }, '‹ Önceki'),
        h('span', { class: 'muted' }, `${r.total} kayıt · sayfa ${audit.page}/${pages}`),
        h('button', { class: 'btn btn-ghost btn-sm', type: 'button', disabled: audit.page >= pages, onClick: () => { audit.page++; load(); } }, 'Sonraki ›'));
    } catch (ex) {
      replace(list, h('p', { class: 'form-error', role: 'alert' }, ex.message));
    } finally { list.setAttribute('aria-busy', 'false'); }
  }

  const filters = h('form', { class: 'filters', onSubmit: e => {
    e.preventDefault();
    Object.assign(audit, { page: 1, q: q.value.trim(), from: from.value, to: to.value });
    load();
  } }, field('Kullanıcı', q), field('Başlangıç', from), field('Bitiş', to),
    h('div', { class: 'filter-actions' }, h('button', { class: 'btn btn-primary', type: 'submit' }, 'Filtrele')));

  load();
  return h('section', { class: 'card' },
    h('h2', {}, 'Denetim kaydı'),
    h('p', { class: 'hint' }, 'Panelden ve API anahtarıyla yapılan her değişiklik, dışa aktarımlar, giriş denemeleri ve yetkisiz denemeler ' +
      'kim, ne zaman, hangi IP\'den bilgisiyle kaydedilir. Kayıtlar değiştirilemez ve silinemez. Saatler tarayıcınızın saat diliminde.'),
    filters, list, pager);
}
