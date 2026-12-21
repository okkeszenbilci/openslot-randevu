// PAN-04: hizmetler ve kaynak gereksinimleri, rezervasyon/iptal kuralları (HİZ-01..06).
import { api, tenantPath } from './api.js';
import { h, replace, field, errorBox, busy, openModal, toast, confirmButton } from './dom.js';
import { activeChip } from './resources.js';
import { icon } from './icons.js';

export async function renderServices(main, ctx) {
  const canEdit = ctx.canEdit;
  const noTypes = ctx.resourceTypes.length === 0;
  const reload = async () => { await ctx.loadReferenceData(); replace(main); renderServices(main, ctx); };

  main.append(h('div', { class: 'page-head' },
    h('h1', {}, 'Hizmetler'),
    canEdit ? h('button', { class: 'btn btn-primary', type: 'button', disabled: noTypes,
      title: noTypes ? 'Önce Kaynaklar ekranından bir kaynak türü ekleyin' : null,
      onClick: () => openServiceForm(ctx, null, reload) }, '+ Yeni hizmet') : null));

  if (noTypes) {
    main.append(h('p', { class: 'callout' }, 'Hizmet tanımlamak için önce Kaynaklar → Kaynak türleri ekranından bir tür ekleyin.'));
    return;
  }
  if (!ctx.services.length) {
    main.append(h('p', { class: 'empty' }, 'Henüz hizmet yok.'));
    return;
  }

  const active = ctx.services.filter(s => s.isActive);
  const approval = ctx.services.filter(s => s.requiresApproval).length;
  const avg = active.length ? Math.round(active.reduce((t, s) => t + s.durationMinutes, 0) / active.length) : 0;
  main.append(h('div', { class: 'mini-stats' },
    miniStat('tag', 'Hizmet', ctx.services.length),
    miniStat('check', 'Aktif', active.length),
    miniStat('clock', 'Ortalama süre', avg ? fmtDuration(avg) : '—'),
    miniStat('shield', 'Onay gerektiren', approval)));

  main.append(h('ul', { class: 'svc-grid', 'aria-label': 'Hizmetler' }, ctx.services.map(s => h('li', { class: `svc-card${s.isActive ? '' : ' is-inactive'}` },
    h('div', { class: 'svc-head' },
      h('span', { class: 'svc-mark', 'aria-hidden': 'true' }, icon('tag')),
      h('div', { class: 'svc-title' }, h('h2', {}, s.name), s.description ? h('p', { class: 'muted' }, s.description) : null),
      activeChip(s.isActive)),
    h('div', { class: 'svc-facts' },
      h('span', { class: 'time-pill' }, icon('clock'), fmtDuration(s.durationMinutes)),
      h('span', { class: 'svc-fact', title: 'Müşterinin seçebileceği başlangıç saatleri bu aralıkla dizilir' }, `${s.slotStepMinutes} dk adım`),
      h('span', { class: 'svc-price' }, s.price != null ? ctx.money(s.price) : h('span', { class: 'muted' }, 'Fiyat gösterilmez'))),
    h('div', { class: 'svc-section' }, h('span', { class: 'svc-label' }, 'Gereken kaynaklar'),
      h('div', { class: 'svc-reqs' }, s.requirements.map(r => h('span', { class: 'tag' }, `${r.type} × ${r.quantity}`)))),
    h('div', { class: 'svc-section' }, h('span', { class: 'svc-label' }, 'Kurallar'), rulesSummary(s)),
    h('div', { class: 'svc-foot' },
      h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => openServiceForm(ctx, s, reload),
        'aria-label': `${s.name} ${canEdit ? 'düzenle' : 'görüntüle'}` }, icon(canEdit ? 'edit' : 'eye', 'icon icon-sm'), canEdit ? 'Düzenle' : 'Görüntüle'))))));
}

/** Sayfa başındaki küçük özet kutusu (sayı + etiket). */
export function miniStat(ic, label, value) {
  return h('div', { class: 'mini-stat' }, h('span', { class: 'mini-stat-ic', 'aria-hidden': 'true' }, icon(ic, 'icon icon-sm')),
    h('div', {}, h('strong', {}, String(value)), h('small', {}, label)));
}

/** 90 → "1 sa 30 dk", 2880 → "2 gün" */
export function fmtDuration(min) {
  if (!min) return '0 dk';
  const d = Math.floor(min / 1440), hh = Math.floor((min % 1440) / 60), mm = min % 60;
  return [d && `${d} gün`, hh && `${hh} sa`, mm && `${mm} dk`].filter(Boolean).join(' ');
}

function rulesSummary(s) {
  const parts = [];
  if (s.minNoticeMinutes) parts.push(`En az ${fmtDuration(s.minNoticeMinutes)} önce`);
  if (s.maxAdvanceDays) parts.push(`En fazla ${s.maxAdvanceDays} gün ileri`);
  if (s.requiresApproval) parts.push('Onay gerektirir');
  if (s.cancelNoticeMinutes) parts.push(`İptal: ${fmtDuration(s.cancelNoticeMinutes)} öncesine kadar`);
  return parts.length ? h('ul', { class: 'rules' }, parts.map(t => h('li', {}, t))) : h('span', { class: 'muted' }, 'Ek kural yok');
}

function openServiceForm(ctx, service, onSaved) {
  const editing = !!service;
  const ro = !ctx.canEdit;
  const err = errorBox();

  const num = (value, attrs = {}) => h('input', { type: 'number', step: 1, value: value ?? '', disabled: ro, ...attrs });
  const name = h('input', { type: 'text', required: true, maxlength: 200, value: service?.name ?? '', disabled: ro });
  const description = h('textarea', { rows: 2, maxlength: 1000, disabled: ro }, service?.description ?? '');
  const duration = num(service?.durationMinutes ?? 30, { min: 5, max: 1440, step: 5, required: true });
  const step = num(service?.slotStepMinutes ?? 30, { min: 5, max: 1440, step: 5, required: true });
  const price = num(service?.price, { min: 0, step: '0.01', inputmode: 'decimal', placeholder: 'Boş = gösterilmez' });
  const minNotice = num(service?.minNoticeMinutes ?? 0, { min: 0, max: 525600 });
  const maxAdvance = num(service?.maxAdvanceDays, { min: 1, max: 3650, placeholder: 'Sınırsız' });
  const cancelNotice = num(service?.cancelNoticeMinutes ?? 0, { min: 0, max: 525600 });
  const active = h('input', { type: 'checkbox', checked: service?.isActive ?? true, disabled: ro });
  const approval = h('input', { type: 'checkbox', checked: service?.requiresApproval ?? false, disabled: ro });

  // Gereksinimler: tür + miktar satırları.
  const reqBox = h('div');
  // Yeni satır, henüz kullanılmayan ilk türle açılır (aynı tür iki kez seçilemez).
  const unusedType = () => {
    const used = new Set([...reqBox.querySelectorAll('.req-row')].map(r => r._get().resourceTypeId));
    return (ctx.resourceTypes.find(t => !used.has(t.id)) ?? ctx.resourceTypes[0]).id;
  };
  function reqRow(r = { resourceTypeId: unusedType(), quantity: 1 }) {
    const type = h('select', { disabled: ro, 'aria-label': 'Kaynak türü' }, ctx.resourceTypes.map(t => h('option', { value: t.id }, t.name)));
    type.value = String(r.resourceTypeId);
    const qty = h('input', { type: 'number', min: 1, max: 1000, step: 1, value: r.quantity, disabled: ro, 'aria-label': 'Miktar' });
    const row = h('div', { class: 'req-row' }, type, qty,
      ro ? h('span') : h('button', { class: 'icon-btn', type: 'button', 'aria-label': 'Gereksinimi kaldır', onClick: () => row.remove() }, '×'));
    row._get = () => ({ resourceTypeId: Number(type.value), quantity: Number(qty.value) });
    return row;
  }
  for (const r of service?.requirements ?? [undefined]) reqBox.append(reqRow(r));
  const addReq = ro ? null : h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => reqBox.append(reqRow()) }, '+ Gereksinim');

  const form = h('form', { id: 'service-form', novalidate: true, onSubmit: e => { e.preventDefault(); save(); } },
    field('Ad', name),
    field('Açıklama', description, 'Müşteriye rezervasyon ekranında gösterilir.'),
    h('div', { class: 'field-row-3' },
      field('Süre (dk)', duration),
      field('Slot adımı (dk)', step, 'Başlangıç saatleri kaç dakikada bir önerilsin.'),
      field(`Fiyat (${ctx.settings.currency})`, price, 'Bilgi amaçlı; ödeme alınmaz.')),
    h('fieldset', { class: 'group' }, h('legend', {}, 'Kaynak gereksinimleri'),
      h('p', { class: 'hint' }, 'Rezervasyon için her satırdaki türden belirtilen sayıda boş kaynak gerekir (ör. 1 Doktor + 1 Oda).'),
      reqBox, addReq),
    h('fieldset', { class: 'group' }, h('legend', {}, 'Rezervasyon kuralları'),
      h('div', { class: 'field-row-3' },
        field('En az önceden (dk)', minNotice, '0 = sınır yok. 120 = en az 2 saat önce.'),
        field('En fazla ileri (gün)', maxAdvance, 'Boş = sınır yok.'),
        field('Müşteri iptali (dk önce)', cancelNotice, '0 = başlangıca kadar iptal edebilir.')),
      h('label', { class: 'check' }, approval, 'Onay gerektirir'),
      h('p', { class: 'hint' }, 'Açıksa widget\'tan gelen rezervasyonlar "Onay bekliyor" olarak oluşur ve saati tutar; siz onaylayınca kesinleşir. Panelden eklenenler doğrudan onaylıdır.')),
    editing ? h('label', { class: 'check' }, active, 'Aktif (pasif hizmet müşteriye listelenmez)') : null,
    err.el);

  const saveBtn = h('button', { class: 'btn btn-primary', type: 'submit', form: 'service-form' }, 'Kaydet');
  const remove = editing && !ro ? confirmButton('Sil', 'Emin misiniz? Sil', async btn => {
    await busy(btn, async () => {
      try {
        const res = await api(tenantPath(`/services/${service.id}`), { method: 'DELETE' });
        modal.close();
        toast(res.futureBookings ? `${res.message} ${res.futureBookings} ileri tarihli rezervasyon geçerliliğini koruyor.` : res.message,
          res.deleted ? 'success' : 'warning');
        onSaved();
      } catch (ex) { err.show(ex.message); }
    });
  }) : null;

  async function save() {
    err.hide();
    const requirements = [...reqBox.querySelectorAll('.req-row')].map(r => r._get());
    const body = {
      name: name.value.trim(),
      description: description.value.trim() || null,
      durationMinutes: Number(duration.value),
      slotStepMinutes: Number(step.value),
      price: price.value === '' ? null : Number(price.value),
      isActive: active.checked,
      requirements,
      minNoticeMinutes: Number(minNotice.value || 0),
      maxAdvanceDays: maxAdvance.value === '' ? null : Number(maxAdvance.value),
      cancelNoticeMinutes: Number(cancelNotice.value || 0),
      requiresApproval: approval.checked
    };
    if (!body.name) return err.show('Hizmet adı zorunlu.');
    if (!(body.durationMinutes > 0) || !(body.slotStepMinutes > 0)) return err.show('Süre ve adım pozitif olmalı.');
    if (!requirements.length) return err.show('En az bir kaynak gereksinimi ekleyin.');
    if (new Set(requirements.map(r => r.resourceTypeId)).size !== requirements.length)
      return err.show('Aynı kaynak türü bir kez eklenebilir; miktarı artırın.');
    await busy(saveBtn, async () => {
      try {
        const res = editing
          ? await api(tenantPath(`/services/${service.id}`), { method: 'PUT', body })
          : await api(tenantPath('/services'), { method: 'POST', body });
        modal.close();
        if (res.futureBookings > 0)
          toast(`Hizmet kaydedildi. ${res.futureBookings} ileri tarihli rezervasyon eski süre ve kaynaklarıyla geçerli kalır.`, 'warning');
        else toast(editing ? 'Hizmet kaydedildi.' : 'Hizmet eklendi.', 'success');
        onSaved();
      } catch (ex) { err.show(ex.message); }
    });
  }

  const modal = openModal({
    title: editing ? (ro ? service.name : `Hizmeti düzenle: ${service.name}`) : 'Yeni hizmet',
    body: form,
    wide: true,
    footer: ro
      ? [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Kapat')]
      : [remove ? h('span', { class: 'spacer' }, remove) : null,
         h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), saveBtn]
  });
  if (!ro) name.focus();
}
