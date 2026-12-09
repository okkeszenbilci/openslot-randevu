// Rezervasyon ekleme ve detay pencereleri: takvim ve liste ekranı ortak kullanır (PAN-02).
import { api, tenantPath, qs } from './api.js';
import { h, replace, field, errorBox, busy, openModal, toast } from './dom.js';
import { parseLocal, toLocal, fmtTime, fmtDate, timeToMin, isPast, today } from './time.js';
import { openCustomerCard } from './customers.js';

export const STATUS = {
  Pending: { label: 'Onay bekliyor', cls: 'st-pending' },
  Confirmed: { label: 'Onaylı', cls: 'st-confirmed' },
  Completed: { label: 'Tamamlandı', cls: 'st-completed' },
  NoShow: { label: 'Gelmedi', cls: 'st-noshow' },
  Cancelled: { label: 'İptal', cls: 'st-cancelled' }
};

export const statusChip = status =>
  h('span', { class: `chip ${STATUS[status]?.cls ?? ''}` }, STATUS[status]?.label ?? status);

// ------------------------------------------------------------------ Yeni rezervasyon

/**
 * @param ctx      uygulama bağlamı (hizmet/kaynak listeleri)
 * @param initial  { date, min, resourceId } — takvimde tıklanan hücre
 * @param onSaved  kayıttan sonra çağrılır
 */
export function openCreateBooking(ctx, { date = today(), min = null, resourceId = null } = {}, onSaved) {
  const clicked = resourceId ? ctx.resource(resourceId) : null;
  const active = ctx.services.filter(s => s.isActive);
  if (!active.length) return toast('Önce bir hizmet tanımlayın.', 'error');

  // Tıklanan kaynağı kullanabilen hizmet varsa onu öne al.
  const fits = s => clicked && s.requirements.some(r => r.resourceTypeId === clicked.resourceTypeId);
  const initialService = active.find(fits) ?? active[0];

  const service = h('select', { required: true },
    active.map(s => h('option', { value: s.id }, `${s.name} (${s.durationMinutes} dk)`)));
  service.value = String(initialService.id);
  const dateIn = h('input', { type: 'date', required: true, value: date });
  const timeIn = h('input', { type: 'time', required: true, step: 300, value: min != null ? fmtTime(min) : '' });
  const resourceSel = h('select', {});
  const name = h('input', { type: 'text', required: true, maxlength: 200, autocomplete: 'off' });
  const phone = h('input', { type: 'tel', required: true, maxlength: 30, autocomplete: 'off', inputmode: 'tel' });
  const email = h('input', { type: 'email', maxlength: 256, autocomplete: 'off', placeholder: 'İsteğe bağlı' });
  const note = h('textarea', { rows: 2, maxlength: 1000 });
  const slotsBox = h('div', { class: 'slot-chips', 'aria-live': 'polite' });
  const err = errorBox();

  function selectedService() { return ctx.service(Number(service.value)); }

  // Kaynak tercihi: hizmetin gereksindiği türlerdeki aktif kaynaklar.
  function fillResources() {
    const s = selectedService();
    const typeIds = new Set(s.requirements.map(r => r.resourceTypeId));
    const options = ctx.resources.filter(r => r.isActive && typeIds.has(r.resourceTypeId));
    replace(resourceSel, h('option', { value: '' }, 'Fark etmez (otomatik ata)'),
      options.map(r => h('option', { value: r.id }, `${r.name} — ${r.type}`)));
    resourceSel.value = clicked && typeIds.has(clicked.resourceTypeId) ? String(clicked.id) : '';
  }

  // Boş saatler: seçilen hizmet ve tarih için API'nin önerdiği başlangıçlar (tıklayınca saat alanına yazılır).
  let slotReq = 0;
  async function loadSlots() {
    const req = ++slotReq;
    slotsBox.replaceChildren(h('span', { class: 'muted' }, 'Boş saatler yükleniyor…'));
    try {
      const slots = await api(tenantPath(`/services/${service.value}/availability${qs({ date: dateIn.value })}`));
      if (req !== slotReq) return;
      replace(slotsBox, slots.length
        ? slots.map(sl => {
            const t = fmtTime(parseLocal(sl.start).min);
            return h('button', { type: 'button', class: `slot-chip${timeIn.value === t ? ' is-selected' : ''}`,
              onClick: () => { timeIn.value = t; markSelected(); } }, t);
          })
        : h('span', { class: 'muted' }, 'Bu tarihte boş saat yok.'));
    } catch (ex) {
      if (req === slotReq) slotsBox.replaceChildren(h('span', { class: 'muted' }, ex.message));
    }
  }
  function markSelected() {
    for (const b of slotsBox.querySelectorAll('.slot-chip'))
      b.classList.toggle('is-selected', b.textContent === timeIn.value);
  }

  service.addEventListener('change', () => { fillResources(); loadSlots(); });
  dateIn.addEventListener('change', loadSlots);
  timeIn.addEventListener('input', markSelected);
  fillResources();
  loadSlots();

  const save = h('button', { class: 'btn btn-primary', type: 'submit', form: 'create-booking' }, 'Rezervasyonu oluştur');
  const form = h('form', { id: 'create-booking', class: 'form-grid', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!dateIn.value || !timeIn.value) return err.show('Tarih ve saat seçin.');
    if (!name.value.trim() || !phone.value.trim()) return err.show('Müşteri adı ve telefonu zorunlu.');
    busy(save, async () => {
      try {
        const created = await api(tenantPath('/bookings'), { method: 'POST', body: {
          serviceId: Number(service.value),
          start: toLocal(dateIn.value, timeToMin(timeIn.value)),
          customerName: name.value.trim(),
          customerPhone: phone.value.trim(),
          customerEmail: email.value.trim() || null,
          note: note.value.trim() || null,
          preferredResourceIds: resourceSel.value ? [Number(resourceSel.value)] : null
        } });
        modal.close();
        toast(`Rezervasyon #${created.id} oluşturuldu. Kod: ${created.code}`, 'success');
        onSaved?.(created);
      } catch (ex) {
        err.show(ex.message);
        if (ex.status === 409) loadSlots(); // saat dolmuş olabilir: güncel boş saatleri göster
      }
    });
  } },
    field('Hizmet', service),
    h('div', { class: 'field-row' }, field('Tarih', dateIn), field('Saat', timeIn)),
    h('div', { class: 'field' }, h('span', { class: 'label' }, 'Boş saatler'), slotsBox),
    field('Kaynak tercihi', resourceSel, 'Belirli bir kaynak seçilirse o türde yalnızca o kullanılır.'),
    field('Müşteri adı', name),
    h('div', { class: 'field-row' }, field('Telefon', phone), field('E-posta', email, 'Verilirse onay ve hatırlatma e-postası gider.')),
    field('Not', note),
    err.el);

  const modal = openModal({
    title: 'Yeni rezervasyon',
    body: form,
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), save]
  });
  name.focus();
}

// ------------------------------------------------------------------ Rezervasyon detayı

export function openBookingDetail(booking, onChanged, ctx = null) {
  const start = parseLocal(booking.start);
  const end = parseLocal(booking.end);
  const started = isPast(booking.start);
  const err = errorBox();

  const dl = h('dl', { class: 'detail-list' },
    row('Durum', statusChip(booking.status)),
    row('Hizmet', booking.serviceName),
    row('Tarih', fmtDate(start.date)),
    row('Saat', `${fmtTime(start.min)} – ${fmtTime(end.min)}`),
    row('Kaynaklar', h('ul', { class: 'plain' }, booking.resources.map(r =>
      h('li', {}, r.resourceName, r.quantity > 1 ? h('span', { class: 'muted' }, ` × ${r.quantity}`) : null)))),
    row('Müşteri', booking.customerId && ctx
      ? h('button', { class: 'link-btn', type: 'button', title: 'Müşteri kartını aç',
          onClick: () => { modal.close(); openCustomerCard(ctx, booking.customerId, onChanged); } }, `${booking.customerName} →`)
      : booking.customerName),
    row('Telefon', booking.customerPhone
      ? h('a', { href: `tel:${booking.customerPhone.replace(/[^\d+]/g, '')}` }, booking.customerPhone) : '—'),
    booking.customerEmail ? row('E-posta', h('a', { href: `mailto:${booking.customerEmail}` }, booking.customerEmail)) : null,
    booking.note ? row('Not', booking.note) : null,
    booking.cancelReason ? row('Ret gerekçesi', booking.cancelReason) : null,
    row('Rezervasyon kodu', h('code', {}, booking.code)),
    row('Kayıt', `#${booking.id}`));

  async function act(button, fn, message) {
    await busy(button, async () => {
      err.hide();
      try {
        await fn();
        modal.close();
        toast(message, 'success');
        onChanged?.();
      } catch (ex) { err.show(ex.message); }
    });
  }

  const setStatus = (status, label, cls) => {
    const b = h('button', { class: `btn ${cls}`, type: 'button', disabled: !started,
      title: started ? null : 'Rezervasyon saati gelmeden işaretlenemez' }, label);
    b.addEventListener('click', () => act(b, () =>
      api(tenantPath(`/bookings/${booking.id}/status`), { method: 'PATCH', body: { status } }),
      `Rezervasyon "${STATUS[status].label}" olarak işaretlendi.`));
    return b;
  };

  // İptal iki adımlı: ilk tıklama onay ister.
  const cancel = h('button', { class: 'btn btn-danger', type: 'button' }, 'İptal et');
  cancel.addEventListener('click', () => {
    if (!cancel.dataset.confirm) {
      cancel.dataset.confirm = '1';
      cancel.textContent = 'Emin misiniz? İptal et';
      return;
    }
    act(cancel, () => api(tenantPath(`/bookings/${booking.id}/cancel`), { method: 'POST' }), 'Rezervasyon iptal edildi.');
  });

  // REZ-07: henüz başlamamış onaylı rezervasyonun saati değiştirilebilir.
  const reschedule = h('button', { class: 'btn btn-ghost', type: 'button',
    onClick: () => { modal.close(); openReschedule(booking, onChanged); } }, 'Saati değiştir');

  // HİZ-07: onay bekleyen talep. Ret gerekçesi isteğe bağlıdır ve yalnızca panelde görünür.
  const reasonBox = h('div', { hidden: true });
  const reason = h('input', { type: 'text', maxlength: 500, placeholder: 'ör. O saatte uygun doktor yok' });
  reasonBox.append(field('Ret gerekçesi (isteğe bağlı, müşteriye gösterilmez)', reason));
  const approve = h('button', { class: 'btn btn-success', type: 'button', disabled: started,
    title: started ? 'Saati geçmiş talep onaylanamaz' : null }, 'Onayla');
  approve.addEventListener('click', () => act(approve,
    () => api(tenantPath(`/bookings/${booking.id}/approve`), { method: 'POST' }), 'Talep onaylandı; müşteriye bildirildi.'));
  const reject = h('button', { class: 'btn btn-danger', type: 'button' }, 'Reddet');
  reject.addEventListener('click', () => {
    if (reasonBox.hidden) { reasonBox.hidden = false; reject.textContent = 'Reddi onayla'; reason.focus(); return; }
    act(reject, () => api(tenantPath(`/bookings/${booking.id}/reject`), { method: 'POST', body: { reason: reason.value.trim() || null } }),
      'Talep reddedildi; müşteriye bildirildi.');
  });

  const actions = [];
  if (booking.status === 'Pending') actions.push(...(started ? [] : [reschedule]), reject, approve);
  else if (booking.status === 'Confirmed') actions.push(...(started ? [] : [reschedule]),
    setStatus('Completed', 'Geldi / Tamamlandı', 'btn-success'), setStatus('NoShow', 'Gelmedi', 'btn-warning'), cancel);
  else if (booking.status === 'Completed') actions.push(setStatus('NoShow', '"Gelmedi" olarak düzelt', 'btn-warning'));
  else if (booking.status === 'NoShow') actions.push(setStatus('Completed', '"Tamamlandı" olarak düzelt', 'btn-success'));

  const modal = openModal({
    title: `${booking.customerName} · ${fmtTime(start.min)}`,
    body: [dl, booking.status === 'Pending'
      ? h('p', { class: 'callout' }, 'Bu talep onayınızı bekliyor. Saat müşteri için ayrıldı; onaylayınca müşteriye onay mesajı, reddedince iptal mesajı gider.') : null,
      reasonBox, !started && booking.status === 'Confirmed'
      ? h('p', { class: 'hint' }, '"Tamamlandı" ve "Gelmedi", rezervasyon saati geldikten sonra işaretlenebilir.') : null, err.el],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Kapat'), ...actions]
  });
}

/**
 * REZ-07: saat değiştirme. Yeni saat seçilir, sunucu tek işlemde yeni kaynakları atar; saat doluysa hiçbir şey
 * değişmez. Kaynak tercihi: mevcut kaynaklardan biri korunabilir (ör. aynı doktor) ya da uygun olan atanır.
 */
function openReschedule(booking, onChanged) {
  const start = parseLocal(booking.start);
  const err = errorBox();
  const dateIn = h('input', { type: 'date', value: start.date, min: today(), required: true });
  const keep = h('select', {}, h('option', { value: '' }, 'Fark etmez (uygun kaynak atanır)'),
    booking.resources.map(r => h('option', { value: r.resourceId }, `Yalnızca ${r.resourceName}`)));
  const slotsBox = h('div', { class: 'slot-chips', 'aria-live': 'polite' });
  const submit = h('button', { class: 'btn btn-primary', type: 'button', disabled: true }, 'Saati değiştir');
  let selected = null;
  submit.addEventListener('click', () => selected && save(submit, selected));

  let req = 0;
  async function loadSlots() {
    const mine = ++req;
    selected = null;
    submit.disabled = true;
    slotsBox.replaceChildren(h('span', { class: 'muted' }, 'Boş saatler yükleniyor…'));
    try {
      const slots = await api(tenantPath(`/services/${booking.serviceId}/availability${qs({ date: dateIn.value, resourceId: keep.value || null })}`));
      if (mine !== req) return;
      replace(slotsBox, slots.length
        ? slots.map(sl => {
            const t = parseLocal(sl.start);
            const current = sl.start.slice(0, 16) === booking.start.slice(0, 16);
            return h('button', { type: 'button', class: 'slot-chip', disabled: current, title: current ? 'Mevcut saat' : null,
              'aria-pressed': 'false', onClick: e => {
                for (const b of slotsBox.querySelectorAll('.slot-chip')) { b.classList.remove('is-selected'); b.setAttribute('aria-pressed', 'false'); }
                e.currentTarget.classList.add('is-selected');
                e.currentTarget.setAttribute('aria-pressed', 'true');
                selected = sl.start;
                submit.disabled = false;
              } }, fmtTime(t.min));
          })
        : h('span', { class: 'muted' }, 'Bu tarihte boş saat yok.'));
    } catch (ex) {
      if (mine === req) slotsBox.replaceChildren(h('span', { class: 'muted' }, ex.message));
    }
  }

  function save(button, newStart) {
    err.hide();
    busy(button, async () => {
      try {
        await api(tenantPath(`/bookings/${booking.id}/reschedule`), { method: 'POST',
          body: { start: newStart, preferredResourceIds: keep.value ? [Number(keep.value)] : null } });
        modal.close();
        const n = parseLocal(newStart);
        toast(`Rezervasyon ${fmtDate(n.date, { weekday: false })} ${fmtTime(n.min)} saatine taşındı. Müşteriye bildirim gönderilir.`, 'success');
        onChanged?.();
      } catch (ex) {
        err.show(ex.message);
        loadSlots(); // saat bu arada dolduysa listeyi yenile
      }
    });
  }

  dateIn.addEventListener('change', () => dateIn.value && loadSlots());
  keep.addEventListener('change', loadSlots);

  const modal = openModal({
    title: `Saati değiştir · ${booking.customerName}`,
    body: [
      h('p', { class: 'muted' }, `${booking.serviceName} · şu an ${fmtDate(start.date, { weekday: false })} ${fmtTime(start.min)}. Rezervasyon kodu değişmez.`),
      field('Yeni tarih', dateIn),
      field('Kaynak', keep),
      h('div', { class: 'field' }, h('span', { class: 'label' }, 'Boş saatler'), slotsBox),
      err.el],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), submit]
  });
  loadSlots();
}

function row(label, value) {
  return [h('dt', {}, label), h('dd', {}, value)];
}
