// Destek: işletme panelden talep açar, OpenSlot ekibiyle yazışır. #/destek (liste + yeni talep), #/destek/{id} (yazışma).
import { api, tenantPath } from './api.js';
import { h, field, errorBox, busy, toast } from './dom.js';
import { icon } from './icons.js';
import { fmtUtc } from './time.js';

export const STATUS = {
  open: ['chip-pending', 'Açık', 'Yanıtımızı bekliyor'],
  answered: ['chip-active', 'Yanıtlandı', 'Yanıt verdik; yazışmaya devam edebilirsiniz'],
  closed: ['chip-inactive', 'Kapandı', 'Talep kapatıldı; yazarsanız yeniden açılır']
};
export const statusChip = s => { const [cls, label, title] = STATUS[s] ?? STATUS.open; return h('span', { class: `chip ${cls}`, title }, label); };

/** Menüdeki okunmamış yanıt rozeti. */
export async function refreshSupportBadge() {
  const badge = document.querySelector('.nav a[data-route="destek"] .nav-badge');
  if (!badge) return;
  try {
    const { count } = await api(tenantPath('/support/unread'));
    badge.textContent = String(count);
    badge.hidden = count === 0;
    badge.title = count ? `${count} talebinizde okunmamış yanıt var` : '';
  } catch { /* rozet isteğe bağlı */ }
}

export async function renderSupport(main) {
  const id = Number(location.hash.split('?')[0].split('/')[2]);
  if (id) return renderTicket(main, id);
  const data = await api(tenantPath('/support'));
  refreshSupportBadge();

  // ---------------------------------------------------------------- Yeni talep
  const category = h('select', { required: true },
    h('option', { value: '' }, 'Konu seçin'),
    data.categories.map(c => h('option', { value: c.key }, c.label)));
  const subject = h('input', { type: 'text', required: true, maxlength: 150, placeholder: 'Ör. Galeriye fotoğraf yükleyemiyorum' });
  const body = h('textarea', { required: true, maxlength: 4000, rows: 6,
    placeholder: 'Ne yapmak istediğinizi ve ne olduğunu yazın. Hata aldıysanız ekrandaki mesajı da ekleyin.' });
  const err = errorBox();
  const send = h('button', { class: 'btn btn-primary', type: 'submit' }, icon('send', 'icon icon-sm'), 'Talebi gönder');
  const form = h('form', { class: 'card support-new', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!category.value) { category.focus(); return err.show('Konu seçin.'); }
    if (!subject.value.trim()) { subject.focus(); return err.show('Başlık yazın.'); }
    if (!body.value.trim()) { body.focus(); return err.show('Mesaj yazın.'); }
    busy(send, async () => {
      try {
        const r = await api(tenantPath('/support'), { method: 'POST', body: { category: category.value, subject: subject.value.trim(), body: body.value.trim() } });
        toast('Talebiniz bize ulaştı.', 'success');
        location.hash = `#/destek/${r.id}`;
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('h2', { class: 'card-title' }, 'Yeni destek talebi'),
    field('Konu', category), field('Başlık', subject), field('Mesaj', body),
    err.el,
    h('div', { class: 'support-actions' }, send, h('small', { class: 'muted' }, 'Yanıtımızı burada ve e-postanızda görürsünüz.')));

  // ---------------------------------------------------------------- Talepler
  const rows = data.tickets.map(t => h('tr', { class: `support-row${t.unread ? ' is-unread' : ''}`, tabindex: '0', role: 'link',
    'aria-label': `${t.subject}${t.unread ? ', okunmamış yanıt' : ''}`,
    onClick: () => { location.hash = `#/destek/${t.id}`; },
    onKeydown: e => { if (e.key === 'Enter') location.hash = `#/destek/${t.id}`; } },
    h('td', {}, h('div', { class: 'stack' },
      h('strong', {}, t.unread ? h('span', { class: 'unread-dot', 'aria-hidden': 'true' }) : null, t.subject),
      h('small', { class: 'muted' }, `${t.categoryLabel} · #${t.id}`))),
    h('td', {}, statusChip(t.status)),
    h('td', { class: 'nowrap' }, fmtUtc(t.lastMessageAt))));
  const list = h('section', { class: 'card' },
    h('h2', { class: 'card-title' }, 'Talepleriniz'),
    rows.length
      ? h('div', { class: 'table-wrap table-flat' }, h('table', { class: 'table' },
          h('thead', {}, h('tr', {}, ['Talep', 'Durum', 'Son hareket'].map(c => h('th', {}, c)))), h('tbody', {}, rows)))
      : h('p', { class: 'muted' }, 'Henüz destek talebiniz yok. Sorunuzu yukarıdaki formdan iletebilirsiniz.'));

  main.append(
    h('div', { class: 'page-head' }, h('h1', {}, 'Destek')),
    h('div', { class: `support-grid${data.contact ? '' : ' no-contact'}` }, h('div', { class: 'support-main' }, form, list), contactCard(data.contact)));
}

function contactCard(c) {
  if (!c) return null;
  const wa = c.whatsapp ? `https://wa.me/${c.whatsapp}` : null;
  return h('aside', { class: 'card support-contact' },
    h('h2', { class: 'card-title' }, 'Bize ulaşın'),
    h('p', { class: 'muted' }, 'Talep açmak yerine doğrudan da yazabilir ya da arayabilirsiniz.'),
    h('ul', { class: 'support-links' },
      c.email ? h('li', {}, icon('mail', 'icon icon-sm'), h('a', { href: `mailto:${c.email}`, class: 'label-link' }, c.email)) : null,
      c.phone ? h('li', {}, icon('phone', 'icon icon-sm'), h('a', { href: `tel:${c.phone.replace(/[^0-9+]/g, '')}`, class: 'label-link' }, c.phone)) : null,
      wa ? h('li', {}, icon('chat', 'icon icon-sm'), h('a', { href: wa, target: '_blank', rel: 'noopener', class: 'label-link' }, 'WhatsApp\'tan yazın')) : null));
}

async function renderTicket(main, id) {
  let t;
  try { t = await api(tenantPath(`/support/${id}`)); }
  catch (ex) {
    main.append(h('div', { class: 'page-head' }, h('h1', {}, 'Destek')),
      h('div', { class: 'callout', role: 'status' }, ex.message, ' ', h('a', { href: '#/destek', class: 'label-link' }, 'Taleplerinize dönün')));
    return;
  }
  refreshSupportBadge();
  const reply = h('textarea', { required: true, maxlength: 4000, rows: 4, placeholder: 'Yanıtınızı yazın' });
  const err = errorBox();
  const send = h('button', { class: 'btn btn-primary', type: 'submit' }, icon('send', 'icon icon-sm'), 'Gönder');
  main.append(
    h('div', { class: 'page-head' }, h('h1', {}, 'Destek')),
    h('p', {}, h('a', { href: '#/destek', class: 'label-link support-back' }, icon('back', 'icon icon-sm'), 'Tüm talepler')),
    h('section', { class: 'card support-ticket' },
      h('div', { class: 'card-title-row' },
        h('div', {}, h('h2', { class: 'card-title' }, t.subject), h('small', { class: 'muted' }, `${t.categoryLabel} · #${t.id} · ${fmtUtc(t.createdAt)}`)),
        statusChip(t.status)),
      thread(t.messages, false),
      t.status === 'closed' ? h('p', { class: 'hint' }, 'Bu talep kapatıldı. Yazarsanız yeniden açılır.') : null,
      h('form', { class: 'support-reply', novalidate: true, onSubmit: e => {
        e.preventDefault();
        err.hide();
        if (!reply.value.trim()) { reply.focus(); return err.show('Mesaj yazın.'); }
        busy(send, async () => {
          try {
            await api(tenantPath(`/support/${id}/messages`), { method: 'POST', body: { body: reply.value.trim() } });
            toast('Mesajınız iletildi.', 'success');
            main.replaceChildren();
            await renderTicket(main, id);
          } catch (ex) { err.show(ex.message); }
        });
      } }, field('Yanıtınız', reply), err.el, h('div', { class: 'support-actions' }, send))));
}

/** Yazışma: işletmenin mesajları sağda, OpenSlot ekibininkiler solda (konsolda tersi). */
export function thread(messages, platformView) {
  return h('ol', { class: 'thread' }, messages.map(m => {
    const mine = m.fromPlatform === platformView;
    return h('li', { class: `msg${mine ? ' is-mine' : ''}${m.fromPlatform ? ' is-platform' : ''}` },
      h('div', { class: 'msg-meta' }, h('strong', {}, m.author), h('span', { class: 'muted' }, fmtUtc(m.createdAt))),
      h('div', { class: 'msg-body' }, m.body));
  }));
}
