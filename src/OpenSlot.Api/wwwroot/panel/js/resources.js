// PAN-03: kaynaklar, kaynak türleri, haftalık çalışma saatleri ve kapalı dönemler.
import { api, tenantPath, qs } from './api.js';
import { h, replace, field, errorBox, busy, openModal, toast, tabs, confirmButton, avatar } from './dom.js';
import { copyButton } from './booking-modals.js';
import { icon } from './icons.js';
import { miniStat } from './services.js';
import { imagePicker } from './image-picker.js';
import { fmtTime, timeToMin, dayIndex, DAY_NAMES, DAY_SHORT, today, addDays, parseLocal, fmtDate, toLocal } from './time.js';

const view = { tab: 'resources', showPast: false };

// Pazartesi'den başlayan sıra (API'de 0 = Pazar).
const WEEK = [1, 2, 3, 4, 5, 6, 0];

export async function renderResources(main, ctx) {
  const body = h('div');
  main.append(
    h('div', { class: 'page-head' }, h('h1', {}, 'Kaynaklar')),
    tabs([
      ['resources', 'Kaynaklar'],
      ['types', 'Kaynak türleri'],
      ['timeoffs', 'Kapalı dönemler'],
      ['special', 'Özel günler']
    ], view.tab, key => { view.tab = key; show(); }),
    body);

  async function show() {
    replace(body);
    if (view.tab === 'types') return renderTypes(body, ctx, show);
    if (view.tab === 'timeoffs') return renderTimeOffs(body, ctx);
    if (view.tab === 'special') return renderSpecialHours(body, ctx);
    return renderResourceList(body, ctx, show);
  }
  await show();
}

// ------------------------------------------------------------------ Kaynak listesi

function renderResourceList(body, ctx, refresh) {
  const canEdit = ctx.canEdit;
  const noTypes = ctx.resourceTypes.length === 0;
  const reload = async () => { await ctx.loadReferenceData(); refresh(); };

  const add = canEdit ? h('button', { class: 'btn btn-primary', type: 'button', disabled: noTypes,
    title: noTypes ? 'Önce bir kaynak türü ekleyin' : null,
    onClick: () => openResourceForm(ctx, null, reload) }, '+ Yeni kaynak') : null;

  body.append(h('div', { class: 'page-head' },
    h('p', { class: 'muted' }, 'Rezervasyona atanan doktor, oda, saha, ekipman gibi her şey bir kaynaktır.'),
    add));

  if (noTypes) {
    body.append(h('p', { class: 'callout' }, 'Henüz kaynak türü yok. "Kaynak türleri" sekmesinden önce bir tür ekleyin (ör. Doktor, Oda, Saha).'));
    return;
  }
  if (!ctx.resources.length) {
    body.append(h('p', { class: 'empty' }, 'Henüz kaynak yok.'));
    return;
  }

  const active = ctx.resources.filter(r => r.isActive);
  body.append(h('div', { class: 'mini-stats' },
    miniStat('layers', 'Kaynak', ctx.resources.length),
    miniStat('check', 'Aktif', active.length),
    miniStat('tag', 'Kaynak türü', ctx.resourceTypes.length),
    miniStat('ban', 'Çalışma saati tanımsız', ctx.resources.filter(r => !r.workingHours?.length).length)));

  if (ctx.resources.some(r => r.locked)) body.append(h('div', { class: 'callout', role: 'status' },
    h('strong', {}, 'Ücretsiz pakette her türden bir kaynak yeni randevu alır. '),
    'Hangisinin alacağını kartındaki "Randevuları bu alsın" düğmesiyle seçin. Diğerleri silinmez, alınmış randevuları geçerlidir; Pro\'da hepsi açılır. ',
    canEdit ? h('a', { href: '#/paket' }, 'Paketleri görün') : null));

  body.append(h('ul', { class: 'res-grid', 'aria-label': 'Kaynaklar' }, ctx.resources.map(r => h('li', { class: `res-card${r.isActive ? '' : ' is-inactive'}` },
    h('div', { class: 'res-head' },
      r.photoUrl ? h('img', { class: 'res-photo', src: r.photoUrl, alt: '', loading: 'lazy', referrerpolicy: 'no-referrer' }) : avatar(r.name),
      h('div', { class: 'res-title' }, h('h2', {}, r.name), r.description ? h('p', { class: 'muted' }, r.description) : null),
      r.locked ? h('span', { class: 'chip chip-pending', title: 'Ücretsiz pakette her türden bir kaynak yeni randevu alır' }, 'Yeni randevu almıyor') : activeChip(r.isActive)),
    h('div', { class: 'res-facts' },
      h('span', { class: 'tag' }, r.type),
      h('span', { class: 'res-fact', title: 'Aynı anda kaç rezervasyon alabilir' }, icon('users', 'icon icon-xs'), `Kapasite ${r.capacity}`),
      h('span', { class: 'res-fact', title: 'Her randevudan sonra bırakılan ara' }, icon('hourglass', 'icon icon-xs'), r.bufferMinutes ? `${r.bufferMinutes} dk ara` : 'Ara yok')),
    weekStrip(r.workingHours),
    h('div', { class: 'res-hours' }, hoursChips(r.workingHours)),
    h('div', { class: 'res-foot' },
      r.locked && canEdit ? h('button', { class: 'btn btn-ghost btn-sm res-keep', type: 'button', 'aria-label': `Yeni randevuları ${r.name} alsın`,
        onClick: e => busy(e.currentTarget, async () => {
          try { await api(tenantPath(`/resources/${r.id}/keep-open`), { method: 'POST' }); toast(`Yeni randevuları artık ${r.name} alacak.`, 'success'); await reload(); }
          catch (ex) { toast(ex.message, 'error'); }
        }) }, 'Randevuları bu alsın') : null,
      h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => openCalendarFeed(ctx, r),
        title: 'Google / Apple / Outlook takvimine abone ol', 'aria-label': `${r.name} takvim bağlantısı` }, icon('calendar', 'icon icon-sm'), 'Takvim'),
      h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => openResourceForm(ctx, r, reload),
        'aria-label': `${r.name} ${canEdit ? 'düzenle' : 'görüntüle'}` }, icon(canEdit ? 'edit' : 'eye', 'icon icon-sm'), canEdit ? 'Düzenle' : 'Görüntüle'))))));
}

/** Pazartesiden pazara yedi kutu: çalışılan günler dolu, kapalı günler soluk. */
function weekStrip(hours) {
  const open = new Set((hours ?? []).map(w => dayIndex(w.dayOfWeek)));
  return h('ol', { class: 'week-strip', 'aria-label': `Çalışma günleri: ${WEEK.filter(d => open.has(d)).map(d => DAY_NAMES[d]).join(', ') || 'yok'}` },
    WEEK.map(d => h('li', { class: open.has(d) ? 'on' : '', 'aria-hidden': 'true' }, DAY_SHORT[d])));
}

/**
 * TAK-01: kaynağın (personel, oda, saha) randevularını telefondaki takvime taşıyan abonelik bağlantısı.
 * Bağlantı gizlidir: bilen herkes randevuları (müşteri adı ve telefonuyla) görür. Yenilemek eskisini geçersiz kılar.
 */
async function openCalendarFeed(ctx, resource) {
  const err = errorBox();
  const body = h('div', { class: 'feed-body' });
  const footer = h('div', { class: 'modal-actions-inline' });
  let feed;
  try {
    feed = await api(tenantPath(`/resources/${resource.id}/calendar-feed`));
  } catch (ex) { return toast(ex.message, 'error'); }

  const call = (method, button) => busy(button, async () => {
    err.hide();
    try {
      feed = method === 'DELETE'
        ? (await api(tenantPath(`/resources/${resource.id}/calendar-feed`), { method }), { enabled: false })
        : await api(tenantPath(`/resources/${resource.id}/calendar-feed`), { method });
      render();
      toast(method === 'DELETE' ? 'Takvim bağlantısı kapatıldı.' : 'Yeni takvim bağlantısı hazır.', 'success');
    } catch (ex) { err.show(ex.message); }
  });

  function render() {
    if (!feed.enabled) {
      const create = h('button', { class: 'btn btn-primary', type: 'button' }, 'Takvim bağlantısı oluştur');
      create.addEventListener('click', () => call('POST', create));
      replace(body,
        h('div', { class: 'feed-hero' }, h('span', { class: 'page-icon', 'aria-hidden': 'true' }, icon('calendar')),
          h('div', {}, h('strong', {}, `${resource.name} randevuları telefonunuzda`),
            h('p', { class: 'muted' }, 'Google Takvim, Apple Takvim veya Outlook bu bağlantıya abone olur; yeni ve iptal edilen randevular kendiliğinden güncellenir (takvim uygulaması genellikle birkaç saatte bir yeniler).'))),
        ctx.canEdit ? create : h('p', { class: 'callout callout-info' }, 'Bağlantıyı işletme sahibi oluşturabilir.'));
      return;
    }
    const url = h('input', { type: 'text', readonly: true, value: feed.url, 'aria-label': 'Takvim adresi' });
    url.addEventListener('focus', () => url.select());
    const regen = confirmButton('Bağlantıyı yenile', 'Eski bağlantı çalışmayacak — yenile', b => call('POST', b), 'btn-ghost btn-sm');
    const off = confirmButton('Bağlantıyı kapat', 'Emin misiniz? Kapat', b => call('DELETE', b), 'btn-ghost btn-sm');
    replace(body,
      h('div', { class: 'feed-apps' },
        h('a', { class: 'feed-app', href: feed.google, target: '_blank', rel: 'noopener noreferrer' },
          h('strong', {}, 'Google Takvim'), h('span', {}, 'Tek tıkla ekle →')),
        h('a', { class: 'feed-app', href: feed.webcal },
          h('strong', {}, 'Apple Takvim / Outlook'), h('span', {}, 'webcal ile aç →'))),
      h('div', { class: 'copy-row' }, field('Abonelik adresi (diğer uygulamalar için)', url), copyButton(feed.url)),
      h('p', { class: 'callout' }, 'Bu adres gizlidir: bilen herkes bu kaynağın randevularını müşteri adı ve telefonuyla görebilir. Yalnızca ilgili personelle paylaşın; ele geçtiğini düşünürseniz yenileyin.'),
      ctx.canEdit ? h('div', { class: 'row-actions' }, regen, off) : null);
  }

  render();
  const modal = openModal({
    title: `Takvim senkronu · ${resource.name}`,
    wide: true,
    body: [h('h3', { class: 'section-title' }, '1. OpenSlot → telefon takvimi'), body, err.el,
      h('h3', { class: 'section-title' }, '2. Dış takvim → OpenSlot'), await externalCalendar(ctx, resource)],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Kapat')]
  });
}

/**
 * TAK-02: iki yönlü takvimin ikinci yarısı. Kişinin Google / Outlook / Apple takviminin gizli iCal adresi girilir;
 * oradaki etkinlikler 15 dakikada bir okunur ve OpenSlot'ta o kaynak için dolu sayılır.
 */
async function externalCalendar(ctx, resource) {
  const box = h('div', { class: 'feed-body' });
  const err = errorBox();
  const path = tenantPath(`/resources/${resource.id}/external-calendar`);
  let state;
  try { state = await api(path); } catch (ex) { return h('p', { class: 'form-error' }, ex.message); }

  const when = iso => iso ? new Date(iso.endsWith('Z') ? iso : iso + 'Z').toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' }) : '—';
  const run = (button, fn, message) => busy(button, async () => {
    err.hide();
    try {
      state = await fn();
      render();
      if (state.error) err.show(`Takvim okunamadı: ${state.error}`);
      else if (message) toast(message, 'success');
    } catch (ex) { err.show(ex.message); }
  });

  function render() {
    if (!state.connected) {
      const url = h('input', { type: 'url', placeholder: 'https://calendar.google.com/calendar/ical/…/basic.ics', autocomplete: 'off' });
      const connect = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Bağla ve eşitle');
      const form = h('form', { class: 'form-grid', novalidate: true, onSubmit: e => {
        e.preventDefault();
        run(connect, () => api(path, { method: 'PUT', body: { url: url.value.trim() } }), 'Dış takvim bağlandı.');
      } },
        field('Gizli iCal adresi', url, 'Google Takvim: Ayarlar → takvimi seçin → "iCal biçiminde gizli adres". Outlook: Ayarlar → Takvim → Paylaşılan takvimler → Takvim yayımla → ICS bağlantısı.'),
        ctx.canEdit ? connect : h('p', { class: 'callout callout-info' }, 'Dış takvimi işletme sahibi bağlayabilir.'));
      replace(box, h('p', { class: 'muted' }, `${resource.name} kişisinin kendi takvimindeki toplantı, izin gibi etkinlikler OpenSlot'ta o saatleri doldurur; müşteri o saatlere randevu alamaz. Etkinliklerin yalnızca saatleri okunur, başlık ve içerikleri saklanmaz.`), form);
      return;
    }
    const sync = h('button', { class: 'btn btn-ghost btn-sm', type: 'button' }, 'Şimdi eşitle');
    sync.addEventListener('click', () => run(sync, () => api(`${path}/sync`, { method: 'POST' }), 'Eşitlendi.'));
    const off = confirmButton('Bağlantıyı kaldır', 'Dış takvimden gelen dolu saatler silinecek — kaldır', b =>
      run(b, async () => { await api(path, { method: 'DELETE' }); return { connected: false }; }, 'Dış takvim bağlantısı kaldırıldı.'), 'btn-ghost btn-sm');
    replace(box,
      h('dl', { class: 'detail-list' },
        h('dt', {}, 'Takvim'), h('dd', {}, h('code', {}, state.url)),
        h('dt', {}, 'Son eşitleme'), h('dd', {}, when(state.syncedAt)),
        h('dt', {}, 'Dolu aralık'), h('dd', {}, `${state.busy} (bugünden itibaren)`),
        state.error ? [h('dt', {}, 'Durum'), h('dd', { class: 'form-error' }, state.error)] : null),
      h('p', { class: 'hint' }, 'Takvim 15 dakikada bir kendiliğinden okunur. Dış takvimden gelen aralıklar takvimde "Dış takvimde dolu" olarak görünür ve yalnızca dış takvimde değiştirilebilir.'),
      h('div', { class: 'row-actions' }, sync, ctx.canEdit ? off : null));
  }
  render();
  return h('div', {}, box, err.el);
}

export const activeChip = active =>
  h('span', { class: `chip ${active ? 'chip-active' : 'chip-inactive'}` }, active ? 'Aktif' : 'Pasif');

/** "Pzt–Cum 09:00–17:00 · Cmt 10:00–14:00": aynı saatlere sahip ardışık günler birleştirilir. */
export function summarizeHours(hours) {
  if (!hours?.length) return h('span', { class: 'muted' }, 'Tanımlı değil (rezervasyon alamaz)');
  const byDay = new Map(WEEK.map(d => [d, []]));
  for (const w of hours) byDay.get(dayIndex(w.dayOfWeek))?.push(`${w.startTime.slice(0, 5)}–${w.endTime.slice(0, 5)}`);
  const groups = [];
  for (const d of WEEK) {
    const key = byDay.get(d).sort().join(', ');
    if (!key) continue;
    const last = groups.at(-1);
    if (last && last.key === key && WEEK.indexOf(last.to) === WEEK.indexOf(d) - 1) last.to = d;
    else groups.push({ from: d, to: d, key });
  }
  return groups.map(g => `${DAY_SHORT[g.from]}${g.to !== g.from ? `–${DAY_SHORT[g.to]}` : ''} ${g.key}`).join(' · ');
}

/** Tabloda: her gün grubu ayrı bir satır ("Pzt–Cum  09:00–12:00, 13:00–17:00"). */
function hoursChips(hours) {
  const text = summarizeHours(hours);
  if (typeof text !== 'string') return text;
  return h('ul', { class: 'hours' }, text.split(' · ').map(g => {
    const i = g.indexOf(' ');
    return h('li', {}, h('strong', {}, g.slice(0, i)), h('span', {}, g.slice(i + 1).split(', ').join(' · ')));
  }));
}

// ------------------------------------------------------------------ Kaynak formu

function openResourceForm(ctx, resource, onSaved) {
  const editing = !!resource;
  const ro = !ctx.canEdit;
  const err = errorBox();

  const name = h('input', { type: 'text', required: true, maxlength: 200, value: resource?.name ?? '', disabled: ro });
  const type = h('select', { required: true, disabled: ro }, ctx.resourceTypes.map(t => h('option', { value: t.id }, t.name)));
  type.value = String(resource?.resourceTypeId ?? ctx.resourceTypes[0].id);
  const capacity = h('input', { type: 'number', min: 1, max: 10000, step: 1, required: true, value: resource?.capacity ?? 1, disabled: ro });
  const buffer = h('input', { type: 'number', min: 0, max: 1440, step: 5, value: resource?.bufferMinutes ?? 0, disabled: ro });
  const sortOrder = h('input', { type: 'number', min: -1000, max: 1000, step: 1, value: resource?.sortOrder ?? 0, disabled: ro });
  const description = h('textarea', { rows: 2, maxlength: 1000, disabled: ro }, resource?.description ?? '');
  const photo = imagePicker({ value: resource?.photoUrl ?? '', disabled: ro, maxSide: 640, label: 'Fotoğraf',
    hint: 'İsteğe bağlı. Widget\'ta kaynak seçilirken gösterilir (ör. doktor fotoğrafı).' });
  const active = h('input', { type: 'checkbox', checked: resource?.isActive ?? true, disabled: ro });
  const hours = workingHoursEditor(resource?.workingHours ?? defaultHours(), ro);

  const form = h('form', { id: 'resource-form', novalidate: true, onSubmit: e => { e.preventDefault(); save(); } },
    h('div', { class: 'field-row' }, field('Ad', name), field('Tür', type)),
    h('div', { class: 'field-row-3' },
      field('Kapasite', capacity, 'Aynı anda kaç kişi/birim. Doktor 1, yoga salonu 20.'),
      field('Tampon (dk)', buffer, 'Her rezervasyondan sonra boşluk.'),
      field('Sıra', sortOrder, 'Küçük olan önce listelenir.')),
    field('Açıklama', description),
    photo.el,
    editing ? h('label', { class: 'check' }, active, 'Aktif (pasif kaynak yeni rezervasyon almaz)') : null,
    h('fieldset', { class: 'group' }, h('legend', {}, 'Haftalık çalışma saatleri'), hours.el),
    err.el);

  const saveBtn = h('button', { class: 'btn btn-primary', type: 'submit', form: 'resource-form' }, 'Kaydet');
  const remove = editing && !ro ? confirmButton('Sil', 'Emin misiniz? Sil', async btn => {
    await busy(btn, async () => {
      try {
        const res = await api(tenantPath(`/resources/${resource.id}`), { method: 'DELETE' });
        modal.close();
        toast(futureNote(res.message, res.futureBookings), res.deleted ? 'success' : 'warning');
        onSaved();
      } catch (ex) { err.show(ex.message); }
    });
  }) : null;

  async function save() {
    err.hide();
    const wh = hours.value();
    if (wh.error) return err.show(wh.error);
    const body = {
      resourceTypeId: Number(type.value),
      name: name.value.trim(),
      capacity: Number(capacity.value),
      bufferMinutes: Number(buffer.value || 0),
      sortOrder: Number(sortOrder.value || 0),
      description: description.value.trim() || null,
      photoUrl: photo.value || null,
      isActive: active.checked,
      workingHours: wh.list
    };
    if (!body.name) return err.show('Kaynak adı zorunlu.');
    if (!Number.isInteger(body.capacity) || body.capacity < 1) return err.show('Kapasite en az 1 olmalı.');
    await busy(saveBtn, async () => {
      try {
        const res = editing
          ? await api(tenantPath(`/resources/${resource.id}`), { method: 'PUT', body })
          : await api(tenantPath('/resources'), { method: 'POST', body });
        modal.close();
        if (res.futureBookings > 0)
          toast(futureNote('Kaynak kaydedildi.', res.futureBookings), 'warning');
        else toast(editing ? 'Kaynak kaydedildi.' : 'Kaynak eklendi.', 'success');
        onSaved();
      } catch (ex) { err.show(ex.message); }
    });
  }

  const modal = openModal({
    title: editing ? (ro ? resource.name : `Kaynağı düzenle: ${resource.name}`) : 'Yeni kaynak',
    body: form,
    wide: true,
    footer: ro
      ? [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Kapat')]
      : [remove ? h('span', { class: 'spacer' }, remove) : null,
         h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), saveBtn]
  });
  if (!ro) name.focus();
}

const futureNote = (message, n) => n > 0
  ? `${message} Bu kaynağın ${n} ileri tarihli onaylı rezervasyonu var; otomatik iptal edilmez, kontrol edin.`
  : message;

/** Yeni kaynak için öneri: hafta içi 09:00–17:00. */
const defaultHours = () => [1, 2, 3, 4, 5].map(d => ({ dayOfWeek: d, startTime: '09:00:00', endTime: '17:00:00' }));

/**
 * Her gün için açık/kapalı ve bir veya daha fazla aralık (öğle arası için iki aralık gibi).
 * value() → { list } veya { error }.
 */
function workingHoursEditor(initial, ro) {
  const days = new Map(WEEK.map(d => [d, []]));
  for (const w of initial) days.get(dayIndex(w.dayOfWeek))?.push({ start: w.startTime.slice(0, 5), end: w.endTime.slice(0, 5) });

  const el = h('div', { class: 'wh' });
  const rows = new Map();

  function rangeRow(day, r) {
    const start = h('input', { type: 'time', step: 300, value: r.start, required: true, disabled: ro,
      'aria-label': `${DAY_NAMES[day]} başlangıç` });
    const end = h('input', { type: 'time', step: 300, value: r.end, required: true, disabled: ro,
      'aria-label': `${DAY_NAMES[day]} bitiş` });
    const row = h('div', { class: 'wh-range' }, start, h('span', { 'aria-hidden': 'true' }, '–'), end,
      ro ? null : h('button', { class: 'icon-btn', type: 'button', 'aria-label': `${DAY_NAMES[day]} aralığını kaldır`,
        onClick: () => { row.remove(); syncDay(day); } }, '×'));
    row._get = () => ({ start: start.value, end: end.value });
    return row;
  }

  function syncDay(day) {
    const { ranges, open } = rows.get(day);
    const has = ranges.querySelector('.wh-range');
    open.checked = !!has;
    ranges.querySelector('.wh-closed')?.remove();
    if (!has) ranges.prepend(h('span', { class: 'wh-closed' }, 'Kapalı'));
  }

  for (const day of WEEK) {
    const open = h('input', { type: 'checkbox', checked: days.get(day).length > 0, disabled: ro });
    const ranges = h('div', { class: 'wh-ranges' });
    const addBtn = ro ? null : h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => {
      const last = [...ranges.querySelectorAll('.wh-range')].at(-1)?._get();
      const startMin = last ? Math.min(timeToMin(last.end) + 60, 23 * 60) : 9 * 60;
      ranges.insertBefore(rangeRow(day, { start: fmtTime(startMin), end: fmtTime(Math.min(startMin + 4 * 60, 23 * 60 + 55)) }), addBtn);
      syncDay(day);
    } }, '+ Aralık');
    for (const r of days.get(day)) ranges.append(rangeRow(day, r));
    if (addBtn) ranges.append(addBtn);
    open.addEventListener('change', () => {
      if (open.checked) addBtn.click();
      else ranges.querySelectorAll('.wh-range').forEach(x => x.remove());
      syncDay(day);
    });
    rows.set(day, { open, ranges });
    el.append(h('div', { class: 'wh-day' }, h('label', { class: 'check' }, open, DAY_NAMES[day]), ranges));
    syncDay(day);
  }

  if (!ro) {
    const copy = h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => {
      const monday = [...rows.get(1).ranges.querySelectorAll('.wh-range')].map(r => r._get());
      for (const d of [2, 3, 4, 5]) {
        const { ranges } = rows.get(d);
        const addBtn = ranges.querySelector('.btn');
        ranges.querySelectorAll('.wh-range').forEach(x => x.remove());
        for (const r of monday) ranges.insertBefore(rangeRow(d, r), addBtn);
        syncDay(d);
      }
    } }, 'Pazartesi saatlerini hafta içine kopyala');
    el.append(h('div', { class: 'wh-tools' }, copy));
  }

  function value() {
    const list = [];
    for (const day of WEEK) {
      const ranges = [...rows.get(day).ranges.querySelectorAll('.wh-range')].map(r => r._get());
      for (const r of ranges) {
        if (!r.start || !r.end) return { error: `${DAY_NAMES[day]}: saatleri doldurun.` };
        if (timeToMin(r.end) <= timeToMin(r.start)) return { error: `${DAY_NAMES[day]}: bitiş başlangıçtan sonra olmalı.` };
      }
      const sorted = ranges.map(r => [timeToMin(r.start), timeToMin(r.end)]).sort((a, b) => a[0] - b[0]);
      for (let i = 1; i < sorted.length; i++)
        if (sorted[i][0] < sorted[i - 1][1]) return { error: `${DAY_NAMES[day]}: aralıklar çakışıyor.` };
      for (const [s, e] of sorted) list.push({ dayOfWeek: day, startTime: `${fmtTime(s)}:00`, endTime: `${fmtTime(e)}:00` });
    }
    return { list };
  }

  return { el, value };
}

// ------------------------------------------------------------------ Kaynak türleri

function renderTypes(body, ctx, refresh) {
  const canEdit = ctx.canEdit;
  const reload = async () => { await ctx.loadReferenceData(); refresh(); };

  body.append(h('p', { class: 'muted' },
    'Hizmetler kaynak türü üzerinden tanımlanır: "Genel Muayene 1 Doktor + 1 Oda gerektirir" gibi. ' +
    'Bir türde birden çok kaynak olabilir; sistem boş olanı atar.'));

  if (ctx.resourceTypes.length) {
    body.append(h('div', { class: 'table-wrap card-narrow' }, h('table', { class: 'table' },
      h('thead', {}, h('tr', {}, ['Tür', 'Kaynak', 'Hizmet', ''].map(t => h('th', { scope: 'col' }, t)))),
      h('tbody', {}, ctx.resourceTypes.map(t => {
        const inUse = t.resourceCount > 0 || t.serviceCount > 0;
        return h('tr', {},
          h('td', {}, h('strong', {}, t.name)),
          h('td', {}, String(t.resourceCount)),
          h('td', {}, String(t.serviceCount)),
          h('td', {}, canEdit ? h('div', { class: 'row-actions' },
            h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => renameType(t, reload) }, 'Yeniden adlandır'),
            inUse
              ? h('button', { class: 'btn btn-ghost btn-sm', type: 'button', disabled: true,
                  title: 'Bu türde kaynak veya bu türü gerektiren hizmet var' }, 'Sil')
              : confirmButton('Sil', 'Emin misiniz?', async btn => {
                  await busy(btn, async () => {
                    try {
                      await api(tenantPath(`/resource-types/${t.id}`), { method: 'DELETE' });
                      toast(`"${t.name}" silindi.`, 'success');
                      reload();
                    } catch (ex) { toast(ex.message, 'error'); }
                  });
                }, 'btn-ghost btn-sm')) : null));
      })))));
  } else {
    body.append(h('p', { class: 'empty' }, 'Henüz kaynak türü yok.'));
  }

  if (!canEdit) return;
  const name = h('input', { type: 'text', maxlength: 100, required: true, placeholder: 'ör. Doktor, Oda, Saha' });
  const err = errorBox();
  const addBtn = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Tür ekle');
  body.append(h('form', { class: 'card card-narrow', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!name.value.trim()) return err.show('Tür adı zorunlu.');
    busy(addBtn, async () => {
      try {
        await api(tenantPath('/resource-types'), { method: 'POST', body: { name: name.value.trim() } });
        toast(`"${name.value.trim()}" eklendi.`, 'success');
        reload();
      } catch (ex) { err.show(ex.message); }
    });
  } }, h('h2', {}, 'Yeni kaynak türü'), h('div', { class: 'inline-form' }, field('Ad', name), addBtn), err.el));
}

function renameType(t, onSaved) {
  const name = h('input', { type: 'text', maxlength: 100, required: true, value: t.name });
  const err = errorBox();
  const save = h('button', { class: 'btn btn-primary', type: 'submit', form: 'rename-type' }, 'Kaydet');
  const modal = openModal({
    title: 'Kaynak türünü yeniden adlandır',
    body: h('form', { id: 'rename-type', novalidate: true, onSubmit: e => {
      e.preventDefault();
      err.hide();
      if (!name.value.trim()) return err.show('Tür adı zorunlu.');
      busy(save, async () => {
        try {
          await api(tenantPath(`/resource-types/${t.id}`), { method: 'PUT', body: { name: name.value.trim() } });
          modal.close();
          toast('Tür adı güncellendi.', 'success');
          onSaved();
        } catch (ex) { err.show(ex.message); }
      });
    } }, field('Ad', name), err.el),
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), save]
  });
  name.select();
}

// ------------------------------------------------------------------ Kapalı dönemler

async function renderTimeOffs(body, ctx) {
  const canEdit = ctx.canEdit;
  const past = h('input', { type: 'checkbox', checked: view.showPast });
  const list = h('div', { class: 'table-wrap', 'aria-busy': 'true' });
  past.addEventListener('change', () => { view.showPast = past.checked; load(); });

  body.append(
    h('div', { class: 'page-head' },
      h('p', { class: 'muted' }, 'Tatil, izin, bakım gibi dönemlerde kaynak (veya tüm işletme) rezervasyon almaz.'),
      h('div', { class: 'toolbar' },
        h('label', { class: 'check' }, past, 'Geçmişi göster'),
        canEdit ? h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => openHolidays(load) }, 'Resmi tatiller') : null,
        canEdit ? h('button', { class: 'btn btn-primary', type: 'button', onClick: () => openTimeOffForm(ctx, load) }, '+ Kapalı dönem') : null)),
    list);

  async function load() {
    list.setAttribute('aria-busy', 'true');
    try {
      const rows = await api(tenantPath(`/time-offs${qs({ from: view.showPast ? '' : toLocal(today(), 0), includeExternal: false })}`));
      replace(list, rows.length ? h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, ['Kapsam', 'Başlangıç', 'Bitiş', 'Açıklama', ''].map(t => h('th', { scope: 'col' }, t)))),
        h('tbody', {}, rows.map(t => h('tr', {},
          h('td', {}, t.resourceName ?? h('strong', {}, 'Tüm işletme')),
          h('td', { class: 'nowrap' }, fmtStamp(t.start)),
          h('td', { class: 'nowrap' }, fmtStamp(t.end)),
          h('td', {}, t.reason ?? ''),
          h('td', {}, canEdit ? h('div', { class: 'row-actions' }, confirmButton('Sil', 'Emin misiniz?', async btn => {
            await busy(btn, async () => {
              try {
                await api(tenantPath(`/time-offs/${t.id}`), { method: 'DELETE' });
                toast('Kapalı dönem silindi.', 'success');
                load();
              } catch (ex) { toast(ex.message, 'error'); }
            });
          }, 'btn-ghost btn-sm')) : null)))))
        : h('p', { class: 'empty' }, view.showPast ? 'Kapalı dönem yok.' : 'Yaklaşan kapalı dönem yok.'));
    } catch (ex) {
      replace(list, h('p', { class: 'form-error', role: 'alert' }, ex.message));
    } finally {
      list.setAttribute('aria-busy', 'false');
    }
  }
  await load();
}

const fmtStamp = s => {
  const p = parseLocal(s);
  return `${fmtDate(p.date, { weekday: false })} ${fmtTime(p.min)}`;
};

/**
 * ÇAL-04: resmi tatilleri işletme geneli kapalı dönem olarak tek seferde ekleme. Eklenmiş ve geçmiş tatiller
 * işaretlidir; arife günleri 13:00'ten itibaren kapanır.
 */
function openHolidays(onSaved) {
  const thisYear = Number(today().slice(0, 4));
  const year = h('select', { 'aria-label': 'Yıl' }, [thisYear, thisYear + 1].map(y => h('option', { value: y }, String(y))));
  // Yılın son resmi tatili 29 Ekim: sonrasında açılışta gelecek yıl seçili gelsin.
  if (today() > `${thisYear}-10-29`) year.value = String(thisYear + 1);
  const listBox = h('div', { 'aria-live': 'polite' });
  const err = errorBox();
  const save = h('button', { class: 'btn btn-primary', type: 'button', disabled: true }, 'Seçilenleri ekle');
  let data = null;

  const fmtRange = it => {
    const s = parseLocal(it.start), e = parseLocal(it.end);
    if (it.halfDay) return `${fmtDate(s.date, { year: false })} ${fmtTime(s.min)}'dan itibaren`;
    const last = addDays(e.date, -1);
    return last === s.date ? fmtDate(s.date, { year: false }) : `${fmtDate(s.date, { year: false, weekday: false })} – ${fmtDate(last, { year: false })}`;
  };

  async function load() {
    err.hide();
    replace(listBox, h('p', { class: 'muted' }, 'Yükleniyor…'));
    try {
      data = await api(tenantPath(`/time-offs/holidays${qs({ year: year.value })}`));
      const boxes = data.items.map(it => {
        const done = it.added || it.past;
        const cb = h('input', { type: 'checkbox', value: it.key, checked: !done, disabled: done });
        cb.addEventListener('change', sync);
        return h('label', { class: done ? 'is-done' : '' }, cb,
          h('span', {}, h('strong', {}, it.name), h('br'), h('small', {}, fmtRange(it))),
          h('small', {}, it.added ? 'Eklendi' : it.past ? 'Geçti' : ''));
      });
      replace(listBox,
        data.hasReligiousHolidays ? null : h('p', { class: 'callout' },
          `${data.year} için dini bayram tarihleri henüz tabloda yok; yalnızca sabit tarihli tatiller listelendi. Bayramları "+ Kapalı dönem" ile ekleyebilirsiniz.`),
        h('div', { class: 'holiday-list' }, boxes));
      sync();
    } catch (ex) { replace(listBox); err.show(ex.message); }
  }

  function sync() { save.disabled = !listBox.querySelector('input:checked:not(:disabled)'); }

  save.addEventListener('click', () => busy(save, async () => {
    err.hide();
    const keys = [...listBox.querySelectorAll('input:checked:not(:disabled)')].map(c => c.value);
    try {
      const res = await api(tenantPath('/time-offs/holidays'), { method: 'POST', body: { year: Number(year.value), keys } });
      modal.close();
      const n = res.conflictingBookingIds.length;
      const msg = `${res.added} resmi tatil kapalı dönem olarak eklendi.`;
      if (n) toast(`${msg} Bu günlerde ${n} onaylı rezervasyon var (#${res.conflictingBookingIds.join(', #')}); otomatik iptal edilmez, müşterilerle görüşün.`, 'warning');
      else toast(msg, 'success');
      onSaved();
    } catch (ex) { err.show(ex.message); }
  }));
  year.addEventListener('change', load);

  const modal = openModal({
    title: 'Resmi tatilleri ekle',
    body: [h('p', { class: 'muted' }, 'Seçilen günler tüm işletme için kapalı olur. Arife günleri yarım gündür (13:00 sonrası).'),
      field('Yıl', year), listBox, err.el],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), save]
  });
  load();
}

function openTimeOffForm(ctx, onSaved) {
  const scope = h('select', {}, h('option', { value: '' }, 'Tüm işletme (resmi tatil vb.)'),
    ctx.resources.filter(r => r.isActive).map(r => h('option', { value: r.id }, `${r.name} — ${r.type}`)));
  const allDay = h('input', { type: 'checkbox', checked: true });
  const startDate = h('input', { type: 'date', required: true, value: today() });
  const endDate = h('input', { type: 'date', required: true, value: today() });
  const startTime = h('input', { type: 'time', step: 300, value: '09:00' });
  const endTime = h('input', { type: 'time', step: 300, value: '17:00' });
  const reason = h('input', { type: 'text', maxlength: 200, placeholder: 'ör. Yıllık izin, Kurban Bayramı' });
  const err = errorBox();
  const times = h('div', { class: 'field-row', hidden: true }, field('Başlangıç saati', startTime), field('Bitiş saati', endTime));
  allDay.addEventListener('change', () => { times.hidden = allDay.checked; });
  startDate.addEventListener('change', () => { if (endDate.value < startDate.value) endDate.value = startDate.value; });

  const save = h('button', { class: 'btn btn-primary', type: 'submit', form: 'timeoff-form' }, 'Ekle');
  const form = h('form', { id: 'timeoff-form', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!startDate.value || !endDate.value) return err.show('Tarihleri seçin.');
    // Tüm gün: bitiş tarihi dahil, yani ertesi gün 00:00'a kadar.
    const start = allDay.checked ? toLocal(startDate.value, 0) : `${startDate.value}T${startTime.value}:00`;
    const end = allDay.checked ? toLocal(addDays(endDate.value, 1), 0) : `${endDate.value}T${endTime.value}:00`;
    if (!allDay.checked && (!startTime.value || !endTime.value)) return err.show('Saatleri seçin.');
    if (end <= start) return err.show('Bitiş başlangıçtan sonra olmalı.');
    busy(save, async () => {
      try {
        const res = await api(tenantPath('/time-offs'), { method: 'POST', body: {
          resourceId: scope.value ? Number(scope.value) : null, start, end, reason: reason.value.trim() || null
        } });
        modal.close();
        const n = res.conflictingBookingIds.length;
        if (n) toast(`Kapalı dönem eklendi. Bu aralıkta ${n} onaylı rezervasyon var ` +
          `(#${res.conflictingBookingIds.join(', #')}); otomatik iptal edilmez, müşterilerle görüşün.`, 'warning');
        else toast('Kapalı dönem eklendi.', 'success');
        onSaved();
      } catch (ex) { err.show(ex.message); }
    });
  } },
    field('Kapsam', scope),
    h('label', { class: 'check' }, allDay, 'Tüm gün'),
    h('div', { class: 'field-row' }, field('Başlangıç tarihi', startDate), field('Bitiş tarihi (dahil)', endDate)),
    times,
    field('Açıklama', reason),
    err.el);

  const modal = openModal({
    title: 'Yeni kapalı dönem',
    body: form,
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), save]
  });
}


// ------------------------------------------------------------------ Özel günler (ÇAL-05)

const hm = t => t.slice(0, 5);

async function renderSpecialHours(body, ctx) {
  const canEdit = ctx.canEdit;
  const past = h('input', { type: 'checkbox', checked: view.showPast });
  const list = h('div', { class: 'table-wrap', 'aria-busy': 'true' });
  past.addEventListener('change', () => { view.showPast = past.checked; load(); });

  body.append(
    h('div', { class: 'page-head' },
      h('p', { class: 'muted' }, 'Belirli bir tarihte farklı çalışma saati (ör. arife günü yarım gün, cumartesi ek mesai). ' +
        'İşletme geneli saat, kaynakların o günkü normal saatlerini daraltır; kaynağa özel saat ise o günün saatlerinin yerine geçer.'),
      h('div', { class: 'toolbar' },
        h('label', { class: 'check' }, past, 'Geçmişi göster'),
        canEdit ? h('button', { class: 'btn btn-primary', type: 'button', onClick: () => openSpecialForm(ctx, null, load) }, '+ Özel gün') : null)),
    list);

  async function load() {
    list.setAttribute('aria-busy', 'true');
    try {
      const rows = await api(tenantPath(`/special-hours${qs({ from: view.showPast ? '' : today() })}`));
      replace(list, rows.length ? h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, ['Tarih', 'Kapsam', 'Çalışma saatleri', 'Açıklama', ''].map(t => h('th', { scope: 'col' }, t)))),
        h('tbody', {}, rows.map(r => h('tr', {},
          h('td', { class: 'nowrap' }, fmtDate(r.date)),
          h('td', {}, r.resourceName ?? h('strong', {}, 'Tüm işletme')),
          h('td', { class: 'nowrap' }, r.intervals.map(i => `${hm(i.start)}–${hm(i.end)}`).join(', ')),
          h('td', {}, r.note ?? ''),
          h('td', {}, canEdit ? h('div', { class: 'row-actions' },
            h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => openSpecialForm(ctx, r, load) }, 'Düzenle'),
            confirmButton('Sil', 'Emin misiniz?', async btn => {
              await busy(btn, async () => {
                try {
                  await api(tenantPath(`/special-hours${qs({ date: r.date, resourceId: r.resourceId ?? '' })}`), { method: 'DELETE' });
                  toast('Özel gün silindi; normal saatler geçerli.', 'success');
                  load();
                } catch (ex) { toast(ex.message, 'error'); }
              });
            }, 'btn-ghost btn-sm')) : null)))))
        : h('p', { class: 'empty' }, view.showPast ? 'Özel gün yok.' : 'Yaklaşan özel gün yok.'));
    } catch (ex) {
      replace(list, h('p', { class: 'form-error', role: 'alert' }, ex.message));
    } finally {
      list.setAttribute('aria-busy', 'false');
    }
  }
  await load();
}

function openSpecialForm(ctx, existing, onSaved) {
  const scope = h('select', { disabled: !!existing }, h('option', { value: '' }, 'Tüm işletme'),
    ctx.resources.filter(r => r.isActive || r.id === existing?.resourceId).map(r => h('option', { value: r.id }, `${r.name} — ${r.type}`)));
  const date = h('input', { type: 'date', required: true, value: existing?.date ?? today(), disabled: !!existing });
  const note = h('input', { type: 'text', maxlength: 200, value: existing?.note ?? '', placeholder: 'ör. Kurban Bayramı arifesi' });
  if (existing) scope.value = existing.resourceId ?? '';
  const rows = h('div', { class: 'special-ranges' });
  const err = errorBox();

  const addRow = (start = '09:00', end = '13:00') => {
    const s = h('input', { type: 'time', step: 300, value: start, 'aria-label': 'Başlangıç' });
    const e = h('input', { type: 'time', step: 300, value: end, 'aria-label': 'Bitiş' });
    const row = h('div', { class: 'special-range' }, s, h('span', {}, '–'), e,
      h('button', { class: 'btn btn-ghost btn-sm', type: 'button', 'aria-label': 'Aralığı kaldır',
        onClick: () => { if (rows.children.length > 1) row.remove(); } }, '✕'));
    rows.append(row);
  };
  (existing?.intervals ?? [{ start: '09:00', end: '13:00' }]).forEach(i => addRow(hm(i.start), hm(i.end)));

  const save = h('button', { class: 'btn btn-primary', type: 'submit', form: 'special-form' }, 'Kaydet');
  const form = h('form', { id: 'special-form', novalidate: true, onSubmit: ev => {
    ev.preventDefault();
    err.hide();
    if (!date.value) return err.show('Tarih seçin.');
    const intervals = [...rows.querySelectorAll('.special-range')].map(r => {
      const [s, e] = r.querySelectorAll('input');
      return { start: s.value, end: e.value };
    });
    if (intervals.some(i => !i.start || !i.end)) return err.show('Saatleri doldurun.');
    busy(save, async () => {
      try {
        const res = await api(tenantPath('/special-hours'), { method: 'PUT', body: {
          resourceId: scope.value ? Number(scope.value) : null, date: date.value,
          intervals: intervals.map(i => ({ start: `${i.start}:00`, end: `${i.end}:00` })), note: note.value.trim() || null
        } });
        modal.close();
        const n = res.conflictingBookingIds.length;
        if (n) toast(`Özel gün kaydedildi. Bu saatlerin dışında ${n} onaylı rezervasyon var ` +
          `(#${res.conflictingBookingIds.join(', #')}); otomatik iptal edilmez, müşterilerle görüşün.`, 'warning');
        else toast('Özel gün kaydedildi.', 'success');
        onSaved();
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('div', { class: 'field-row' }, field('Kapsam', scope), field('Tarih', date)),
    h('fieldset', { class: 'group' }, h('legend', {}, 'Çalışma aralıkları'), rows,
      h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => addRow('14:00', '18:00') }, '+ Aralık ekle')),
    h('p', { class: 'hint' }, 'Günü tamamen kapatmak için "Kapalı dönemler" sekmesini kullanın.'),
    field('Açıklama', note),
    err.el);

  const modal = openModal({
    title: existing ? 'Özel günü düzenle' : 'Yeni özel gün',
    body: form,
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), save]
  });
}
