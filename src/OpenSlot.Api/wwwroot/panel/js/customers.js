// Müşteriler: telefonla eşleşen müşteri kartları (MÜŞ-01/02), personel notu (MÜŞ-03), engelleme (MÜŞ-04)
// ve KVKK anonimleştirme (KVK-03).
import { api, tenantPath, qs } from './api.js';
import { h, replace, field, errorBox, busy, openModal, toast, confirmButton, css, avatar } from './dom.js';
import { parseLocal, fmtDate, fmtTime, fmtDateTime, fmtUtc } from './time.js';
import { statusChip, openBookingDetail } from './booking-modals.js';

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
  const count = h('span', { class: 'muted', 'aria-live': 'polite' });
  const tableBox = h('div', { class: 'table-wrap' });
  const pager = h('div', { class: 'pager' });

  main.append(
    h('div', { class: 'page-head' }, h('h1', {}, 'Müşteriler'), h('div', { class: 'toolbar' }, search, sort,
      h('label', { class: 'check' }, blockedOnly, 'Yalnızca engelliler'))),
    h('p', { class: 'hint' }, 'Rezervasyonlar telefon numarasıyla (biçimden bağımsız) aynı müşteri kartında toplanır.'),
    count, tableBox, pager);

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
      count.textContent = res.total ? `${res.total} müşteri` : '';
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
    return h('table', { class: 'table' },
      h('thead', {}, h('tr', {}, ['Müşteri', 'Telefon', 'Rezervasyon', 'Geldi', 'Gelmedi', 'İptal', 'Son ziyaret', 'Sıradaki', '']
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
        h('td', {}, String(c.total)),
        h('td', {}, String(c.completed)),
        h('td', {}, c.noShow ? h('span', { class: `chip ${isFrequentNoShow(c) ? 'st-noshow' : 'chip-inactive'}`,
          title: isFrequentNoShow(c) ? 'Sık gelmeyen müşteri' : null }, String(c.noShow)) : '0'),
        h('td', {}, String(c.cancelled)),
        h('td', { class: 'nowrap' }, c.lastVisit ? fmtDate(parseLocal(c.lastVisit).date, { weekday: false }) : '—'),
        h('td', { class: 'nowrap' }, c.nextBooking ? fmtDateTime(c.nextBooking) : '—'),
        h('td', {}, h('div', { class: 'row-actions' }, h('button', { class: 'btn btn-ghost btn-sm', type: 'button',
          'aria-label': `${c.name} kartını aç`, onClick: () => openCustomerCard(ctx, c.id, load) }, 'Kart')))))));
  }

  await load();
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

  const tile = (label, value, cls = '') => h('div', { class: `stat ${cls}` }, h('strong', {}, String(value)), h('span', {}, label));
  const stats = h('div', { class: 'stats' },
    tile('Rezervasyon', c.total),
    tile('Geldi', c.completed, 'stat-ok'),
    tile('Gelmedi', c.noShow, c.noShow ? 'stat-warn' : ''),
    tile('İptal', c.cancelled),
    tile('Yaklaşan', c.upcoming, c.upcoming ? 'stat-info' : ''),
    c.packageLeft != null ? tile('Kalan seans', c.packageLeft, c.packageLeft <= 1 ? 'stat-warn' : 'stat-ok') : null);

  const packageBox = packageSection(ctx, id, packages, c.anonymized, err, reopen);

  const info = h('dl', { class: 'detail-list' },
    dlRow('Telefon', c.phone ? h('a', { href: `tel:${c.phone.replace(/[^\d+]/g, '')}` }, c.phone) : '—'),
    dlRow('E-posta', c.email ? h('a', { href: `mailto:${c.email}` }, c.email)
      : c.anonymized ? '—' : h('span', { class: 'muted' }, 'Yok (yalnızca SMS bildirimi)')),
    dlRow('İlk kayıt', fmtUtc(card.createdAt)),
    dlRow('Son ziyaret', c.lastVisit ? fmtDateTime(c.lastVisit) : '—'),
    dlRow('KVKK onayı', card.consentCount ? `${card.consentCount} rezervasyonda alındı` : 'Kayıt yok (panelden alınan rezervasyonlar)'),
    card.anonymizedAt ? dlRow('Anonimleştirildi', fmtUtc(card.anonymizedAt)) : null);

  // Ad ve e-posta düzeltme (telefon, eşleştirme anahtarı olduğu için değiştirilmez).
  let editForm = null;
  if (!c.anonymized) {
    const name = h('input', { type: 'text', required: true, maxlength: 200, value: c.name });
    const email = h('input', { type: 'email', maxlength: 256, value: c.email ?? '', placeholder: 'ornek@posta.com',
      'aria-describedby': `customer-email-hint-${id}` });
    const save = h('button', { class: 'btn btn-ghost btn-sm', type: 'submit' }, 'Kaydet');
    editForm = h('form', { class: 'inline-form', novalidate: true, onSubmit: e => {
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
      h('small', { class: 'hint inline-form-hint', id: `customer-email-hint-${id}` }, 'Onay ve hatırlatma e-postaları bu adrese gider.'));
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
    ? h('div', { class: 'table-wrap' }, h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, ['Tarih', 'Saat', 'Hizmet', 'Kaynak', 'Durum', 'Kod'].map(t => h('th', { scope: 'col' }, t)))),
        h('tbody', {}, card.bookings.map(b => {
          const s = parseLocal(b.start), e = parseLocal(b.end);
          const tr = h('tr', { class: `clickable${b.status === 'Cancelled' ? ' is-cancelled' : ''}`, tabindex: 0,
            title: 'Rezervasyon detayını aç' },
            h('td', { class: 'nowrap' }, fmtDate(s.date, { weekday: false })),
            h('td', { class: 'nowrap' }, `${fmtTime(s.min)}–${fmtTime(e.min)}`),
            h('td', {}, b.serviceName),
            h('td', {}, b.resources.map(r => r.resourceName).join(', ')),
            h('td', {}, statusChip(b.status)),
            h('td', {}, h('code', {}, b.code)));
          const open = () => openBookingDetail(b, reopen);
          tr.addEventListener('click', open);
          tr.addEventListener('keydown', ev => { if (ev.key === 'Enter') open(); });
          return tr;
        }))))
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

  const modal = openModal({
    title: c.anonymized ? 'Anonim müşteri' : c.name,
    wide: true,
    body: [
      isFrequentNoShow(c) && !card.blockedAt ? h('p', { class: 'callout' }, `Bu müşteri ${c.noShow} kez randevusuna gelmedi.`) : null,
      card.blockedAt ? blockBox : null,
      stats, info, packageBox, editForm, noteForm, err.el,
      h('h3', { class: 'section-title' }, `Rezervasyon geçmişi (${card.bookings.length})`),
      history,
      card.blockedAt ? null : blockBox],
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

  if (!packages.length && !form) return null;
  return h('section', { class: 'package-section' },
    h('h3', { class: 'section-title' }, 'Seans paketleri'),
    packages.length ? list : h('p', { class: 'muted' }, 'Paket yok. Paket tanımlanınca her rezervasyon bir seans düşer, iptal edilirse geri gelir.'),
    form);
}

function dlRow(label, value) {
  return [h('dt', {}, label), h('dd', {}, value)];
}
