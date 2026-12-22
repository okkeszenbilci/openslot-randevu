// Müşteriler: telefonla eşleşen müşteri kartları (MÜŞ-01/02), personel notu (MÜŞ-03), engelleme (MÜŞ-04)
// ve KVKK anonimleştirme (KVK-03).
import { api, tenantPath, qs } from './api.js';
import { h, replace, field, errorBox, busy, openModal, toast, confirmButton, css, avatar } from './dom.js';
import { parseLocal, fmtDate, fmtTime, fmtDateTime, fmtUtc } from './time.js';
import { statusChip, openBookingDetail } from './booking-modals.js';
import { icon } from './icons.js';

const PAGE_SIZE = 50;
const view = { q: '', sort: 'recent', page: 1, blocked: false };

const SORTS = [['recent', 'Son rezervasyon'], ['name', 'Ada göre'], ['visits', 'En çok gelen'], ['noshow', 'En çok gelmeyen']];

/** Sık gelmeyen müşteri: en az 2 kez gelmemiş ve gelmeme oranı %25'ten fazla. Yalnızca görsel uyarı. */
const isFrequentNoShow = c => c.noShow >= 2 && c.noShow / Math.max(1, c.completed + c.noShow) > 0.25;

export async function renderCustomers(main, ctx) {
  const search = h('input', { type: 'search', placeholder: 'Ad, telefon veya e-posta', value: view.q,
    'aria-label': 'Müşteri ara', maxlength: 100 });
  const sort = h('select', { 'aria-label': 'Sıralama' }, SORTS.map(([k, l]) => h('option', { value: k }, l)));
  sort.value = view.sort;
  const blockedOnly = h('input', { type: 'checkbox', checked: view.blocked });
  blockedOnly.addEventListener('change', () => { view.blocked = blockedOnly.checked; view.page = 1; load(); });
  const count = h('strong', { class: 'cust-count', 'aria-live': 'polite' });
  const tableBox = h('div', { class: 'table-wrap' });
  const pager = h('div', { class: 'pager' });

  main.append(
    h('div', { class: 'page-head' }, h('h1', {}, 'Müşteriler')),
    h('div', { class: 'cust-bar' },
      h('label', { class: 'cust-search' }, icon('search', 'icon icon-sm'), search),
      h('label', { class: 'cust-sort' }, h('span', { class: 'muted' }, 'Sırala'), sort),
      h('label', { class: 'cust-toggle' }, blockedOnly, h('span', {}, 'Yalnızca engelliler'))),
    h('div', { class: 'cust-meta' }, count,
      h('span', { class: 'muted' }, 'Rezervasyonlar telefon numarasıyla (biçimden bağımsız) aynı müşteri kartında toplanır.')),
    tableBox, pager);

  let timer;
  search.addEventListener('input', () => {
    clearTimeout(timer);
    timer = setTimeout(() => { view.q = search.value.trim(); view.page = 1; load(); }, 300);
  });
  sort.addEventListener('change', () => { view.sort = sort.value; view.page = 1; load(); });

  let req = 0;
  async function load() {
    const mine = ++req;
    tableBox.setAttribute('aria-busy', 'true');
    try {
      const res = await api(tenantPath(`/customers${qs({ q: view.q || null, sort: view.sort, page: view.page, pageSize: PAGE_SIZE, blocked: view.blocked || null })}`));
      if (mine !== req) return;
      count.textContent = res.total ? `${res.total.toLocaleString('tr-TR')} müşteri` : '';
      replace(tableBox, res.items.length ? table(res.items) : h('p', { class: 'empty' }, view.q ? 'Aramayla eşleşen müşteri yok.' : 'Henüz müşteri yok.'));
      const pages = Math.max(1, Math.ceil(res.total / PAGE_SIZE));
      replace(pager, pages > 1 ? [
        h('button', { class: 'btn btn-ghost btn-sm', type: 'button', disabled: view.page <= 1, onClick: () => { view.page--; load(); } }, '‹ Önceki'),
        h('span', { class: 'muted' }, `Sayfa ${view.page} / ${pages}`),
        h('button', { class: 'btn btn-ghost btn-sm', type: 'button', disabled: view.page >= pages, onClick: () => { view.page++; load(); } }, 'Sonraki ›')
      ] : []);
    } catch (ex) {
      if (mine === req) replace(tableBox, h('p', { class: 'form-error' }, ex.message));
    } finally {
      if (mine === req) tableBox.removeAttribute('aria-busy');
    }
  }

  function table(items) {
    return h('table', { class: 'table cust-table' },
      h('thead', {}, h('tr', {}, ['Müşteri', 'Telefon', 'Geçmiş', 'Son ziyaret', 'Sıradaki', '']
        .map(t => h('th', { scope: 'col' }, t)))),
      h('tbody', {}, items.map(c => h('tr', { class: c.anonymized ? 'is-inactive' : '' },
        // İsim de kartı açar (Kart düğmesiyle aynı); klavyeyle de kullanılabilsin diye düğme.
        h('td', {}, h('div', { class: 'person' }, avatar(c.name), h('div', {}, h('button', { class: 'customer-name', type: 'button', title: 'Müşteri kartını aç',
          onClick: () => openCustomerCard(ctx, c.id, load) }, c.name),
          c.blocked ? h('span', { class: 'chip chip-blocked', title: 'Widget\'tan rezervasyon yapamaz' }, 'Engelli') : null,
          c.packageLeft != null ? h('span', { class: `chip chip-package${c.packageLeft <= 1 ? ' is-low' : ''}`,
            title: 'Geçerli seans paketlerinde kalan hak' }, `Paket: ${c.packageLeft} seans`) : null,
          c.email ? h('span', { class: 'sub' }, c.email) : null))),
        h('td', { class: 'nowrap' }, c.phone || '—'),
        h('td', {}, historyBar(c)),
        h('td', { class: 'nowrap' }, c.lastVisit ? fmtDate(parseLocal(c.lastVisit).date, { weekday: false }) : h('span', { class: 'muted' }, '—')),
        h('td', { class: 'nowrap' }, c.nextBooking ? h('span', { class: 'cust-next' }, icon('calendar', 'icon icon-xs'), fmtDateTime(c.nextBooking)) : h('span', { class: 'muted' }, '—')),
        h('td', {}, h('div', { class: 'row-actions' }, h('button', { class: 'btn btn-ghost btn-sm', type: 'button',
          'aria-label': `${c.name} kartını aç`, onClick: () => openCustomerCard(ctx, c.id, load) }, 'Kart')))))));
  }

  await load();
}

/** Geldi / gelmedi / iptal / bekleyen oranlarını gösteren ince çubuk ve sayılar. */
function historyBar(c) {
  const other = Math.max(0, c.total - c.completed - c.noShow - c.cancelled);
  const seg = (n, cls) => n ? css(h('span', { class: `hb-seg ${cls}` }), { '--w': String(n / Math.max(1, c.total)) }) : null;
  const label = `${c.total} rezervasyon: ${c.completed} geldi, ${c.noShow} gelmedi, ${c.cancelled} iptal`;
  return h('div', { class: 'hb', title: label, 'aria-label': label, role: 'img' },
    h('div', { class: 'hb-top' }, h('strong', {}, String(c.total)), h('span', { class: 'muted' }, ' rezervasyon'),
      c.noShow ? h('span', { class: `hb-noshow${isFrequentNoShow(c) ? ' is-frequent' : ''}` }, `${c.noShow} gelmedi`) : null),
    h('div', { class: 'hb-bar' }, seg(c.completed, 'is-done'), seg(other, 'is-open'), seg(c.noShow, 'is-noshow'), seg(c.cancelled, 'is-cancel')));
}

/** Müşteri kartı penceresi. Takvimdeki rezervasyon detayından da açılır. */
export async function openCustomerCard(ctx, id, onChanged) {
  let card, packages;
  try {
    [card, packages] = await Promise.all([api(tenantPath(`/customers/${id}`)), api(tenantPath(`/customers/${id}/packages`))]);
  } catch (ex) {
    return toast(ex.message, 'error');
  }
  const c = card.summary;
  const err = errorBox();
  const reopen = () => { modal.close(); onChanged?.(); openCustomerCard(ctx, id, onChanged); };

  const tile = (label, value, tone = '') => h('div', { class: `cc-stat${tone ? ` is-${tone}` : ''}` }, h('strong', {}, String(value)), h('span', {}, label));
  const stats = h('div', { class: 'cc-stats' },
    tile('Rezervasyon', c.total),
    tile('Geldi', c.completed, c.completed ? 'ok' : ''),
    tile('Gelmedi', c.noShow, c.noShow ? 'warn' : ''),
    tile('İptal', c.cancelled),
    tile('Yaklaşan', c.upcoming, c.upcoming ? 'info' : ''),
    c.packageLeft != null ? tile('Kalan seans', c.packageLeft, c.packageLeft <= 1 ? 'warn' : 'ok') : null);

  const packageBox = packageSection(ctx, id, packages, c.anonymized, err, reopen);

  const infoRow = (ic, label, value) => h('div', { class: 'cc-info-row' }, h('span', { class: 'cc-info-ic', 'aria-hidden': 'true' }, icon(ic, 'icon icon-sm')),
    h('div', {}, h('dt', {}, label), h('dd', {}, value)));
  const info = h('dl', { class: 'cc-info' },
    infoRow('phone', 'Telefon', c.phone ? h('a', { href: `tel:${c.phone.replace(/[^\d+]/g, '')}` }, c.phone) : '—'),
    infoRow('mail', 'E-posta', c.email ? h('a', { href: `mailto:${c.email}` }, c.email)
      : c.anonymized ? '—' : h('span', { class: 'muted' }, 'Yok (yalnızca SMS bildirimi)')),
    infoRow('calendar', 'İlk kayıt', fmtUtc(card.createdAt)),
    infoRow('clock', 'Son ziyaret', c.lastVisit ? fmtDateTime(c.lastVisit) : '—'),
    infoRow('shield', 'KVKK onayı', card.consentCount ? `${card.consentCount} rezervasyonda alındı` : 'Kayıt yok (panelden alınan rezervasyonlar)'),
    card.anonymizedAt ? infoRow('userx', 'Anonimleştirildi', fmtUtc(card.anonymizedAt)) : null);

  // Ad ve e-posta düzeltme (telefon, eşleştirme anahtarı olduğu için değiştirilmez).
  let editForm = null;
  if (!c.anonymized) {
    const name = h('input', { type: 'text', required: true, maxlength: 200, value: c.name });
    const email = h('input', { type: 'email', maxlength: 256, value: c.email ?? '', placeholder: 'ornek@posta.com',
      'aria-describedby': `customer-email-hint-${id}` });
    const save = h('button', { class: 'btn btn-ghost btn-sm', type: 'submit' }, 'Kaydet');
    editForm = h('form', { class: 'cc-edit-form', novalidate: true, onSubmit: e => {
      e.preventDefault();
      err.hide();
      busy(save, async () => {
        try {
          await api(tenantPath(`/customers/${id}`), { method: 'PUT', body: { name: name.value.trim(), email: email.value.trim() || null } });
          toast('Müşteri bilgileri kaydedildi.', 'success');
          reopen();
        } catch (ex) { err.show(ex.message); }
      });
    } }, field('Ad', name), field('E-posta', email), save,
      // Açıklama satırın altında: alanın içinde olsaydı E-posta kutusunu yukarı iter, Ad ile hizası bozulurdu.
      h('small', { class: 'hint', id: `customer-email-hint-${id}` }, 'Onay ve hatırlatma e-postaları bu adrese gider. Telefon, kayıtları eşleştirdiği için değiştirilmez.'));
    editForm = h('details', { class: 'cc-edit' }, h('summary', {}, icon('edit', 'icon icon-sm'), 'Ad ve e-postayı düzenle'), editForm);
  }

  // MÜŞ-03: personel içi not (müşteri görmez).
  let noteForm = null;
  if (!c.anonymized) {
    const note = h('textarea', { rows: 3, maxlength: 2000, placeholder: 'Ör. Sabah saatlerini tercih ediyor; aramadan önce mesaj atın.' });
    note.value = card.note ?? '';
    const saveNote = h('button', { class: 'btn btn-ghost btn-sm', type: 'submit' }, 'Notu kaydet');
    noteForm = h('form', { class: 'note-form', novalidate: true, onSubmit: e => {
      e.preventDefault();
      err.hide();
      busy(saveNote, async () => {
        try {
          await api(tenantPath(`/customers/${id}/note`), { method: 'PUT', body: { note: note.value.trim() || null } });
          toast('Not kaydedildi.', 'success');
          onChanged?.();
        } catch (ex) { err.show(ex.message); }
      });
    } }, field('Personel notu', note, 'Yalnızca panelde görünür; müşteriye gösterilmez.'), saveNote);
  }

  // MÜŞ-04: engelle / engeli kaldır. Engelli müşteri widget'tan rezervasyon yapamaz; panelden eklenebilir.
  let blockBox = null;
  if (!c.anonymized) {
    if (card.blockedAt) {
      const unblock = h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => busy(unblock, async () => {
        try {
          await api(tenantPath(`/customers/${id}/unblock`), { method: 'POST' });
          toast('Engel kaldırıldı.', 'success');
          reopen();
        } catch (ex) { err.show(ex.message); }
      }) }, 'Engeli kaldır');
      blockBox = h('div', { class: 'callout callout-danger' },
        h('strong', {}, `Engelli müşteri (${fmtUtc(card.blockedAt)})`),
        h('p', {}, card.blockReason ? `Gerekçe: ${card.blockReason}` : 'Gerekçe girilmemiş.'),
        h('p', { class: 'muted' }, 'Widget\'tan rezervasyon yapamaz; panelden rezervasyon ekleyebilirsiniz.'),
        unblock);
    } else {
      const reason = h('input', { type: 'text', maxlength: 500,
        placeholder: isFrequentNoShow(c) ? `Ör. ${c.noShow} kez randevusuna gelmedi` : 'Gerekçe (isteğe bağlı)' });
      const blockBtn = confirmButton('Müşteriyi engelle', 'Engellemeyi onayla', btn => busy(btn, async () => {
        err.hide();
        try {
          await api(tenantPath(`/customers/${id}/block`), { method: 'POST', body: { reason: reason.value.trim() || null } });
          toast('Müşteri engellendi; widget\'tan rezervasyon yapamayacak.', 'success');
          reopen();
        } catch (ex) { err.show(ex.message); }
      }), 'btn-ghost');
      blockBox = h('details', { class: 'block-details' }, h('summary', {}, 'Engelle (widget\'tan rezervasyonu durdur)'),
        h('div', { class: 'inline-form' }, field('Gerekçe', reason, 'Müşteriye gösterilmez.'), blockBtn));
    }
  }

  const history = card.bookings.length
    ? h('ol', { class: 'cc-timeline' }, card.bookings.map(b => {
        const st = parseLocal(b.start), en = parseLocal(b.end);
        const item = h('li', { class: `cc-tl-item cc-st-${b.status.toLowerCase()}`, tabindex: 0, role: 'button',
          'aria-label': `${fmtDate(st.date, { weekday: false })} ${fmtTime(st.min)} ${b.serviceName}: rezervasyon detayını aç` },
          h('span', { class: 'cc-tl-dot', 'aria-hidden': 'true' }),
          h('div', { class: 'cc-tl-main' },
            h('div', { class: 'cc-tl-top' }, h('strong', {}, b.serviceName), statusChip(b.status)),
            h('span', { class: 'cc-tl-when' }, `${fmtDate(st.date, { weekday: false })} · ${fmtTime(st.min)}–${fmtTime(en.min)}`),
            h('span', { class: 'cc-tl-sub' }, b.resources.map(r => r.resourceName).join(', '), ' · ', h('code', {}, b.code))));
        const open = () => openBookingDetail(b, reopen);
        item.addEventListener('click', open);
        item.addEventListener('keydown', ev => { if (ev.key === 'Enter' || ev.key === ' ') { ev.preventDefault(); open(); } });
        return item;
      }))
    : h('p', { class: 'muted' }, 'Rezervasyon yok.');

  // KVK-03: geri alınamaz; iki adımlı onay. Yalnızca işletme sahibi.
  const anonymize = ctx.canEdit && !c.anonymized
    ? confirmButton('KVKK: verileri anonimleştir', 'Geri alınamaz — anonimleştir', btn => busy(btn, async () => {
        err.hide();
        try {
          await api(tenantPath(`/customers/${id}/anonymize`), { method: 'POST' });
          toast('Müşterinin kişisel verileri anonimleştirildi. Rezervasyon istatistikleri korundu.', 'success');
          reopen();
        } catch (ex) { err.show(ex.message); }
      }), 'btn-ghost')
    : null;

  const chips = [
    card.blockedAt ? h('span', { class: 'chip chip-blocked' }, 'Engelli') : null,
    isFrequentNoShow(c) ? h('span', { class: 'chip chip-locked' }, `${c.noShow} kez gelmedi`) : null,
    c.upcoming ? h('span', { class: 'chip chip-active' }, `${c.upcoming} yaklaşan randevu`) : null,
    c.anonymized ? h('span', { class: 'chip chip-inactive' }, 'Anonimleştirildi') : null].filter(Boolean);
  const hero = h('div', { class: 'cc-hero' }, avatar(c.anonymized ? '?' : c.name),
    h('div', { class: 'cc-hero-main' },
      h('span', { class: 'cc-hero-name' }, c.anonymized ? 'Anonim müşteri' : c.name),
      h('span', { class: 'cc-hero-sub' }, c.phone || '—', c.lastVisit ? ` · Son ziyaret ${fmtDate(parseLocal(c.lastVisit).date, { weekday: false })}` : ''),
      chips.length ? h('div', { class: 'cc-hero-chips' }, chips) : null),
    c.phone && !c.anonymized ? h('a', { class: 'btn btn-ghost btn-sm', href: `tel:${c.phone.replace(/[^\d+]/g, '')}` }, icon('phone', 'icon icon-sm'), 'Ara') : null);

  const modal = openModal({
    title: 'Müşteri kartı',
    wide: true,
    cls: 'modal-customer',
    body: [
      hero,
      card.blockedAt ? blockBox : null,
      stats, err.el,
      h('div', { class: 'cc-cols' },
        h('div', { class: 'cc-col' },
          h('section', { class: 'cc-panel' }, h('h3', { class: 'cc-panel-title' }, 'İletişim ve kayıt'), info, editForm),
          noteForm ? h('section', { class: 'cc-panel' }, noteForm) : null,
          card.blockedAt ? null : blockBox),
        h('div', { class: 'cc-col' },
          h('section', { class: 'cc-panel' }, packageBox),
          h('section', { class: 'cc-panel' }, h('h3', { class: 'cc-panel-title' }, `Rezervasyon geçmişi (${card.bookings.length})`), history)))],
    footer: [anonymize ? h('span', { class: 'spacer' }, anonymize) : null,
      h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Kapat')]
  });
}

/**
 * PKT-01: seans paketleri. Her rezervasyon (iptal edilmedikçe) bir hak düşer; hizmete özel paket önce kullanılır.
 * Kullanılmamış paket silinebilir; kullanılmış paket geçmiş için kalır.
 */
function packageSection(ctx, customerId, packages, anonymized, err, reopen) {
  const list = h('div', { class: 'package-list' }, packages.map(p => {
    const bar = h('span', { class: 'package-bar-fill' });
    css(bar, { width: `${Math.round(100 * Math.min(p.used, p.sessions) / p.sessions)}%` });
    const del = p.used === 0 ? confirmButton('Sil', 'Silmeyi onayla', btn => busy(btn, async () => {
      err.hide();
      try {
        await api(tenantPath(`/customers/${customerId}/packages/${p.id}`), { method: 'DELETE' });
        toast('Paket silindi.', 'success');
        reopen();
      } catch (ex) { err.show(ex.message); }
    }), 'btn-ghost btn-sm') : null;
    const state = !p.active ? (p.left === 0 ? 'Bitti' : 'Süresi doldu') : p.left <= 1 ? 'Son seans' : 'Aktif';
    return h('div', { class: `package-card${p.active ? '' : ' is-done'}` },
      h('div', { class: 'package-top' },
        h('strong', {}, p.name),
        h('span', { class: `chip ${p.active ? (p.left <= 1 ? 'st-pending' : 'st-confirmed') : 'chip-inactive'}` }, state)),
      h('div', { class: 'package-count' }, h('b', {}, String(p.left)), ` / ${p.sessions} seans kaldı`),
      h('span', { class: 'package-bar', role: 'img', 'aria-label': `${p.sessions} seansın ${p.used} tanesi kullanıldı` }, bar),
      h('span', { class: 'sub' }, [p.serviceName ?? 'Tüm hizmetler', p.price != null ? ctx.money(p.price) : null,
        p.expiresOn ? `son gün ${fmtDate(p.expiresOn, { weekday: false })}` : null, p.note].filter(Boolean).join(' · ')),
      del);
  }));

  let form = null;
  if (!anonymized) {
    const name = h('input', { type: 'text', required: true, maxlength: 200, placeholder: 'Ör. 10 seans fizik tedavi' });
    const sessions = h('input', { type: 'number', min: 1, max: 500, value: 10, required: true, inputmode: 'numeric' });
    const service = h('select', {}, h('option', { value: '' }, 'Tüm hizmetler'),
      ctx.services.filter(s => s.isActive).map(s => h('option', { value: s.id }, s.name)));
    const expires = h('input', { type: 'date' });
    const note = h('input', { type: 'text', maxlength: 500, placeholder: 'Ör. Ödendi, fatura no 1042' });
    // RAP-05: paketin fiyatı satıldığı gün ciroya yazılır; paketten düşen seanslar ayrıca sayılmaz.
    const price = h('input', { type: 'number', min: 0, step: '0.01', inputmode: 'decimal', placeholder: 'Ör. 4500' });
    const save = h('button', { class: 'btn btn-primary btn-sm', type: 'submit' }, 'Paketi tanımla');
    service.addEventListener('change', () => {
      if (!name.value.trim() && service.value) name.value = `${sessions.value} seans ${ctx.service(Number(service.value))?.name ?? ''}`.trim();
    });
    form = h('details', { class: 'block-details package-add' }, h('summary', {}, '+ Seans paketi tanımla'),
      h('form', { class: 'form-grid', novalidate: true, onSubmit: e => {
        e.preventDefault();
        err.hide();
        if (!name.value.trim()) return err.show('Paket adı zorunlu.');
        if (price.value && !(Number(price.value) >= 0)) return err.show('Fiyat geçerli bir sayı olmalı.');
        busy(save, async () => {
          try {
            await api(tenantPath(`/customers/${customerId}/packages`), { method: 'POST', body: {
              name: name.value.trim(), sessions: Number(sessions.value), serviceId: service.value ? Number(service.value) : null,
              expiresOn: expires.value || null, note: note.value.trim() || null, price: price.value ? Number(price.value) : null } });
            toast('Paket tanımlandı. Bu müşterinin rezervasyonları paketten düşülecek.', 'success');
            reopen();
          } catch (ex) { err.show(ex.message); }
        });
      } },
        h('div', { class: 'field-row' }, field('Hizmet', service, 'Boş bırakılırsa her hizmette kullanılır.'), field('Seans sayısı', sessions)),
        h('div', { class: 'field-row' }, field('Paket adı', name), field(`Fiyat (${ctx.settings.currency})`, price, 'Satış günü ciroya yazılır.')),
        h('div', { class: 'field-row' }, field('Son kullanma (isteğe bağlı)', expires), field('Not', note)),
        h('div', {}, save)));
  }

  // Yeni paket tanımlamak Pro'dadır; tanımlı paketler kullanılmaya devam eder.
  if (form && !ctx.isPro) form = h('p', { class: 'hint' }, 'Yeni seans paketi tanımlama Pro paketinde kullanılabilir. ',
    ctx.canEdit ? h('a', { href: '#/paket' }, 'Paketleri görün') : null);
  if (!packages.length && !form) return null;
  return h('div', { class: 'package-section' },
    h('h3', { class: 'cc-panel-title' }, 'Seans paketleri'),
    packages.length ? list : h('p', { class: 'muted' }, 'Paket yok. Paket tanımlanınca her rezervasyon bir seans düşer, iptal edilirse geri gelir.'),
    form);
}

function dlRow(label, value) {
  return [h('dt', {}, label), h('dd', {}, value)];
}
