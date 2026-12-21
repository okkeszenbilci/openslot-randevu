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

  main.append(
    h('div', { class: 'page-head' }, h('h1', {}, 'Destek')),
    steps(),
    h('div', { class: 'sup-layout' },
      newTicketForm(data.categories),
      h('div', { class: 'sup-side' }, ticketList(data.tickets), contactCard(data.contact))));
}

/** Nasıl işler: üç adım (ürünün gerçekten yaptığı şey; süre sözü verilmez). */
function steps() {
  const items = [
    ['chat', 'Konuyu seçip yazın', 'Ne yapmak istediğinizi ve ne olduğunu anlatın.'],
    ['mail', 'Yanıtımız size ulaşır', 'Bu sayfada ve e-postanızda görürsünüz; menüde rozet çıkar.'],
    ['check', 'Yazışmaya devam edin', 'Aynı talep üzerinden sorunuz çözülene kadar yazışırız.']
  ];
  return h('ol', { class: 'sup-steps', 'aria-label': 'Destek nasıl işler' }, items.map(([ic, title, text], i) =>
    h('li', {}, h('span', { class: 'sup-step-ic', 'aria-hidden': 'true' }, icon(ic, 'icon icon-sm'), h('b', {}, String(i + 1))),
      h('span', {}, h('strong', {}, title), h('small', {}, text)))));
}

function newTicketForm(categories) {
  let category = '';
  const name = `sup-cat-${Date.now()}`;
  const cats = h('div', { class: 'sup-cats', role: 'radiogroup', 'aria-label': 'Konu' }, categories.map(c =>
    h('label', { class: 'sup-cat' },
      h('input', { type: 'radio', name, value: c.key, onChange: e => { category = e.target.value; } }),
      h('span', { class: 'sup-cat-ic', 'aria-hidden': 'true' }, icon(CATEGORY_ICON[c.key] ?? 'help', 'icon icon-sm')),
      h('span', { class: 'sup-cat-label' }, c.label))));
  const subject = h('input', { type: 'text', required: true, maxlength: 150, placeholder: 'Ör. Galeriye fotoğraf yükleyemiyorum' });
  const body = h('textarea', { required: true, maxlength: 4000, rows: 6,
    placeholder: 'Ne yapmak istediğinizi ve ne olduğunu yazın. Hata aldıysanız ekrandaki mesajı da ekleyin.' });
  const counter = h('small', { class: 'sup-count', 'aria-live': 'polite' }, '0 / 4000');
  body.addEventListener('input', () => { counter.textContent = `${body.value.length} / 4000`; });
  const err = errorBox();
  const send = h('button', { class: 'btn btn-primary', type: 'submit' }, icon('send', 'icon icon-sm'), 'Talebi gönder');
  return h('form', { class: 'card sup-new', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!category) { cats.querySelector('input')?.focus(); return err.show('Konu seçin.'); }
    if (!subject.value.trim()) { subject.focus(); return err.show('Başlık yazın.'); }
    if (!body.value.trim()) { body.focus(); return err.show('Mesaj yazın.'); }
    busy(send, async () => {
      try {
        const r = await api(tenantPath('/support'), { method: 'POST', body: { category, subject: subject.value.trim(), body: body.value.trim() } });
        toast('Talebiniz bize ulaştı.', 'success');
        location.hash = `#/destek/${r.id}`;
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('div', { class: 'sup-card-head' },
      h('span', { class: 'sup-card-ic', 'aria-hidden': 'true' }, icon('support')),
      h('div', {}, h('h2', { class: 'card-title' }, 'Yeni destek talebi'),
        h('p', { class: 'muted' }, 'OpenSlot ekibine doğrudan ulaşır.'))),
    h('fieldset', { class: 'sup-fieldset' }, h('legend', {}, 'Konu'), cats),
    field('Başlık', subject),
    h('div', { class: 'field' }, h('label', { for: body.id || (body.id = 'sup-body') }, 'Mesaj'), body, counter),
    err.el,
    h('div', { class: 'support-actions' }, send, h('small', { class: 'muted' }, 'Yanıtımızı burada ve e-postanızda görürsünüz.')));
}

function ticketList(tickets) {
  const open = tickets.filter(t => t.status !== 'closed').length;
  return h('section', { class: 'card sup-list' },
    h('div', { class: 'sup-list-head' },
      h('h2', { class: 'card-title' }, 'Talepleriniz'),
      tickets.length ? h('span', { class: 'muted' }, open ? `${open} açık` : 'Hepsi kapalı') : null),
    tickets.length
      ? h('ul', { class: 'sup-tickets' }, tickets.map(t => h('li', {},
          h('a', { class: `sup-ticket is-${t.status}${t.unread ? ' is-unread' : ''}`, href: `#/destek/${t.id}`,
            'aria-label': `${t.subject}, ${STATUS[t.status]?.[1] ?? ''}${t.unread ? ', okunmamış yanıt' : ''}` },
            h('span', { class: 'sup-ticket-ic', 'aria-hidden': 'true' }, icon(CATEGORY_ICON[t.category] ?? 'help', 'icon icon-sm')),
            h('span', { class: 'sup-ticket-main' },
              h('strong', {}, t.subject),
              h('small', { class: 'muted' }, `${t.categoryLabel} · #${t.id} · ${ago(t.lastMessageAt)}`)),
            h('span', { class: 'sup-ticket-end' },
              t.unread ? h('span', { class: 'sup-new-badge' }, 'Yeni yanıt') : statusChip(t.status))))))
      : h('div', { class: 'sup-empty' },
          h('span', { class: 'sup-empty-ic', 'aria-hidden': 'true' }, icon('inbox')),
          h('strong', {}, 'Henüz talebiniz yok'),
          h('small', { class: 'muted' }, 'Açtığınız talepler ve yanıtlarımız burada listelenir.')));
}

function contactCard(c) {
  if (!c) return null;
  const wa = c.whatsapp ? `https://wa.me/${c.whatsapp}` : null;
  const link = (ic, label, href, external) => h('li', {}, h('a', { class: 'sup-contact-link', href, ...(external ? { target: '_blank', rel: 'noopener' } : {}) },
    h('span', { class: 'sup-contact-ic', 'aria-hidden': 'true' }, icon(ic, 'icon icon-sm')), h('span', {}, label)));
  return h('aside', { class: 'card sup-contact' },
    h('h2', { class: 'card-title' }, 'Bize doğrudan ulaşın'),
    h('p', { class: 'muted' }, 'Talep açmak yerine yazabilir ya da arayabilirsiniz.'),
    h('ul', { class: 'sup-contact-links' },
      c.email ? link('mail', c.email, `mailto:${c.email}`) : null,
      c.phone ? link('phone', c.phone, `tel:${c.phone.replace(/[^0-9+]/g, '')}`) : null,
      wa ? link('chat', 'WhatsApp\'tan yazın', wa, true) : null));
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
  const reply = h('textarea', { required: true, maxlength: 4000, rows: 3, placeholder: t.status === 'closed' ? 'Yazarsanız talep yeniden açılır' : 'Yanıtınızı yazın',
    'aria-label': 'Yanıtınız' });
  const err = errorBox();
  const send = h('button', { class: 'btn btn-primary', type: 'submit' }, icon('send', 'icon icon-sm'), 'Gönder');
  const form = h('form', { class: 'sup-composer', novalidate: true, onSubmit: e => {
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
  } }, reply, err.el,
    h('div', { class: 'sup-composer-bar' },
      h('small', { class: 'muted' }, 'Göndermek için Ctrl + Enter'), send));
  sendOnCtrlEnter(reply, form);
  const [, label, hint] = STATUS[t.status] ?? STATUS.open;
  main.append(
    h('div', { class: 'page-head' }, h('h1', {}, 'Destek')),
    h('a', { href: '#/destek', class: 'label-link support-back' }, icon('back', 'icon icon-sm'), 'Tüm talepler'),
    h('section', { class: 'card sup-ticket-card' },
      h('header', { class: 'sup-ticket-head' },
        h('span', { class: 'sup-card-ic', 'aria-hidden': 'true' }, icon(CATEGORY_ICON[t.category] ?? 'help')),
        h('div', { class: 'sup-ticket-title' },
          h('h2', {}, t.subject),
          h('small', { class: 'muted' }, `${t.categoryLabel} · #${t.id} · ${fmtUtc(t.createdAt)} tarihinde açıldı`)),
        h('div', { class: `sup-state is-${t.status}` }, h('strong', {}, label), h('small', {}, hint))),
      thread(t.messages, false),
      form));
  main.querySelector('.thread li:last-child')?.scrollIntoView({ block: 'nearest' });
}

/** Ctrl/Cmd + Enter ile gönderir (Enter yeni satır olarak kalır). */
export function sendOnCtrlEnter(textarea, form) {
  textarea.addEventListener('keydown', e => {
    if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) { e.preventDefault(); form.requestSubmit(); }
  });
}

/** Yazışma: işletmenin mesajları sağda, OpenSlot ekibininkiler solda (konsolda tersi). */
export function thread(messages, platformView) {
  return h('ol', { class: 'thread' }, messages.map(m => {
    const mine = m.fromPlatform === platformView;
    return h('li', { class: `msg${mine ? ' is-mine' : ''}${m.fromPlatform ? ' is-platform' : ''}` },
      h('span', { class: 'msg-avatar', 'aria-hidden': 'true' }, m.fromPlatform ? icon('support', 'icon icon-sm') : initials(m.author)),
      h('div', { class: 'msg-bubble' },
        h('div', { class: 'msg-meta' }, h('strong', {}, m.author), h('span', { title: fmtUtc(m.createdAt) }, ago(m.createdAt))),
        h('div', { class: 'msg-body' }, m.body)));
  }));
}

const CATEGORY_ICON = { general: 'help', booking: 'calendar', website: 'layers', domain: 'globe', billing: 'wallet', bug: 'shield' };

const initials = name => (name || '?').split(/\s+/).filter(Boolean).slice(0, 2).map(w => w[0].toLocaleUpperCase('tr-TR')).join('');

/** "3 saat önce" gibi; bir haftadan eskiyse tarih. */
function ago(s) {
  if (!s) return '—';
  const d = new Date(/[zZ]|[+-]\d\d:\d\d$/.test(s) ? s : `${s}Z`);
  const sec = Math.round((Date.now() - d.getTime()) / 1000);
  if (sec < 60) return 'az önce';
  const rtf = new Intl.RelativeTimeFormat('tr-TR', { numeric: 'auto' });
  if (sec < 3600) return rtf.format(-Math.floor(sec / 60), 'minute');
  if (sec < 86400) return rtf.format(-Math.floor(sec / 3600), 'hour');
  if (sec < 7 * 86400) return rtf.format(-Math.floor(sec / 86400), 'day');
  return fmtUtc(s);
}
