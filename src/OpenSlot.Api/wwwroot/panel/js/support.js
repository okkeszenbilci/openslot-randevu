// Destek: işletme panelden talep açar, OpenSlot ekibiyle yazışır. #/destek (liste + yeni talep), #/destek/{id} (yazışma).
import { api, tenantPath, uploadFile, fetchBlob, download } from './api.js';
import { h, replace, field, errorBox, busy, toast, openModal } from './dom.js';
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
  const files = attachPicker(tenantPath('/support/attachments'), err);
  const send = h('button', { class: 'btn btn-primary', type: 'submit' }, icon('send', 'icon icon-sm'), 'Talebi gönder');
  return h('form', { class: 'card sup-new', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!category) { cats.querySelector('input')?.focus(); return err.show('Konu seçin.'); }
    if (!subject.value.trim()) { subject.focus(); return err.show('Başlık yazın.'); }
    if (!body.value.trim()) { body.focus(); return err.show('Mesaj yazın.'); }
    if (files.uploading()) return err.show('Dosyalar yükleniyor, birazdan tekrar deneyin.');
    busy(send, async () => {
      try {
        const r = await api(tenantPath('/support'), { method: 'POST',
          body: { category, subject: subject.value.trim(), body: body.value.trim(), attachmentIds: files.ids() } });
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
    files.el,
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
  const files = attachPicker(tenantPath('/support/attachments'), err);
  const send = h('button', { class: 'btn btn-primary', type: 'submit' }, icon('send', 'icon icon-sm'), 'Gönder');
  const form = h('form', { class: 'sup-composer', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!reply.value.trim()) { reply.focus(); return err.show('Mesaj yazın.'); }
    if (files.uploading()) return err.show('Dosyalar yükleniyor, birazdan tekrar deneyin.');
    busy(send, async () => {
      try {
        await api(tenantPath(`/support/${id}/messages`), { method: 'POST', body: { body: reply.value.trim(), attachmentIds: files.ids() } });
        toast('Mesajınız iletildi.', 'success');
        main.replaceChildren();
        await renderTicket(main, id);
      } catch (ex) { err.show(ex.message); }
    });
  } }, reply, files.input, files.list, err.el,
    h('div', { class: 'sup-composer-bar' },
      files.button,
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
      thread(t.messages, false, tenantPath('/support/attachments/')),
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
export function thread(messages, platformView, fileBase) {
  return h('ol', { class: 'thread' }, messages.map(m => {
    const mine = m.fromPlatform === platformView;
    return h('li', { class: `msg${mine ? ' is-mine' : ''}${m.fromPlatform ? ' is-platform' : ''}` },
      h('span', { class: 'msg-avatar', 'aria-hidden': 'true' }, m.fromPlatform ? icon('support', 'icon icon-sm') : initials(m.author)),
      h('div', { class: 'msg-bubble' },
        h('div', { class: 'msg-meta' }, h('strong', {}, m.author), h('span', { title: fmtUtc(m.createdAt) }, ago(m.createdAt))),
        h('div', { class: 'msg-body' }, m.body),
        m.attachments?.length ? h('ul', { class: 'msg-files', 'aria-label': 'Ekler' }, m.attachments.map(f => fileTile(f, fileBase, m.attachments))) : null));
  }));
}

// ------------------------------------------------------------------ Ekler

const MAX_FILES = 3;
const MAX_BYTES = 5 * 1024 * 1024;
const ACCEPT = '.pdf,.png,.jpg,.jpeg,.webp,.gif,application/pdf,image/png,image/jpeg,image/webp,image/gif';
const fmtSize = n => n < 1024 * 1024 ? `${Math.max(1, Math.round(n / 1024))} KB` : `${(n / 1024 / 1024).toFixed(1).replace('.', ',')} MB`;

/**
 * Dosya ekleme: seçilen dosya hemen yüklenir (sunucu türü içerikten denetler), listede adı ve boyutuyla görünür,
 * kaldırılabilir. Mesaj gönderilirken yüklenen dosyaların kimlikleri gider. { el, button, list, ids(), uploading() }
 */
export function attachPicker(uploadPath, err) {
  const items = []; // { id?, name, size, row, pending }
  const input = h('input', { type: 'file', accept: ACCEPT, multiple: true, hidden: true, 'aria-hidden': 'true', tabindex: '-1' });
  const button = h('button', { class: 'btn btn-ghost btn-sm sup-attach-btn', type: 'button', title: `PDF ya da görsel · dosya başına 5 MB · en fazla ${MAX_FILES} dosya`, onClick: () => input.click() },
    icon('clip', 'icon icon-sm'), 'Dosya ekle');
  const list = h('ul', { class: 'sup-files', 'aria-live': 'polite' });
  const sync = () => { button.disabled = items.length >= MAX_FILES; list.hidden = items.length === 0; };

  input.addEventListener('change', () => {
    err?.hide();
    for (const file of [...input.files]) {
      if (items.length >= MAX_FILES) { err?.show(`En fazla ${MAX_FILES} dosya ekleyebilirsiniz.`); break; }
      if (file.size > MAX_BYTES) { err?.show(`"${file.name}" 5 MB'tan büyük.`); continue; }
      const item = { name: file.name, size: file.size, pending: true };
      const status = h('small', { class: 'muted' }, 'yükleniyor…');
      const remove = h('button', { class: 'sup-file-x', type: 'button', 'aria-label': `${file.name} dosyasını kaldır`, onClick: () => {
        items.splice(items.indexOf(item), 1); item.row.remove(); sync();
      } }, icon('close', 'icon icon-sm'));
      item.row = h('li', { class: 'sup-file is-pending' },
        h('span', { class: 'sup-file-ic', 'aria-hidden': 'true' }, icon(file.type === 'application/pdf' ? 'file' : 'image', 'icon icon-sm')),
        h('span', { class: 'sup-file-name' }, file.name), status, remove);
      items.push(item); list.append(item.row); sync();
      uploadFile(uploadPath, file).then(r => {
        Object.assign(item, { id: r.id, name: r.name, pending: false });
        item.row.classList.remove('is-pending');
        item.row.querySelector('.sup-file-name').textContent = r.name;
        status.textContent = fmtSize(r.size);
      }).catch(ex => {
        if (items.includes(item)) { items.splice(items.indexOf(item), 1); item.row.remove(); sync(); }
        err?.show(`"${file.name}" eklenemedi: ${ex.message}`);
      });
    }
    input.value = '';
  });
  sync();
  return {
    button, list, input,
    el: h('div', { class: 'sup-attach' }, input, h('div', { class: 'sup-attach-row' }, button,
      h('small', { class: 'muted' }, `PDF ya da görsel · dosya başına 5 MB · en fazla ${MAX_FILES} dosya`)), list),
    ids: () => items.filter(x => x.id).map(x => x.id),
    uploading: () => items.some(x => x.pending)
  };
}

/** Mesajdaki ek: görselde küçük resim (oturumla çekilir), PDF'te belge kartı; tıklayınca sayfadan çıkmadan önizleme açılır. */
function fileTile(f, base, all) {
  const isImage = f.type.startsWith('image/');
  const thumb = h('span', { class: 'msg-file-thumb', 'aria-hidden': 'true' }, icon(isImage ? 'image' : 'file'));
  if (isImage) {
    fetchBlob(`${base}${f.id}`).then(blob => {
      const url = URL.createObjectURL(blob);
      const img = h('img', { src: url, alt: '' });
      img.addEventListener('load', () => URL.revokeObjectURL(url), { once: true });
      thumb.replaceChildren(img);
      thumb.classList.add('has-img');
    }).catch(() => {});
  }
  return h('li', {}, h('button', { class: 'msg-file', type: 'button', title: `${f.name} dosyasını önizle`, onClick: () => openPreview(all, all.indexOf(f), base) },
    thumb, h('span', { class: 'msg-file-text' }, h('strong', {}, f.name), h('small', {}, `${isImage ? 'Görsel' : 'PDF'} · ${fmtSize(f.size)}`)),
    icon('eye', 'icon icon-sm')));
}

const isIos = () => /iP(hone|ad|od)/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);

/**
 * Ek önizleme penceresi: görsel ekrana sığar (tıklayınca gerçek boyut), PDF tarayıcının kendi görüntüleyicisinde açılır.
 * Dosya oturumla çekilir; blob türü yalnızca sunucunun izin verdiği görsel / PDF türlerinden biri olur, başka içerik
 * çerçeveye verilmez. Mesajda birden çok ek varsa oklarla gezilir.
 */
function openPreview(files, index, base) {
  let url = null, turn = 0;
  const stage = h('div', { class: 'file-stage', 'aria-live': 'polite' });
  const counter = h('span', { class: 'muted spacer' });
  const newTab = h('a', { class: 'btn btn-ghost', target: '_blank', rel: 'noopener', hidden: true }, 'Yeni sekmede aç');
  const save = h('button', { class: 'btn btn-primary', type: 'button', onClick: e => busy(e.currentTarget, () =>
    download(`${base}${files[index].id}`).catch(ex => toast(ex.message, 'error'))) }, icon('download', 'icon icon-sm'), 'İndir');
  const step = (d, label, text) => h('button', { class: 'btn btn-ghost', type: 'button', 'aria-label': label, onClick: () => go(d) }, text);
  const release = () => { if (url) URL.revokeObjectURL(url); url = null; };
  const modal = openModal({
    title: files[index].name, cls: 'modal-file', body: stage, onClose: () => { turn++; release(); },
    footer: [counter, files.length > 1 ? [step(-1, 'Önceki ek', '‹'), step(1, 'Sonraki ek', '›')] : null, newTab, save]
  });
  const go = d => { index = (index + d + files.length) % files.length; show(); };
  if (files.length > 1) modal.dialog.addEventListener('keydown', e => {
    if (e.key === 'ArrowLeft') go(-1); else if (e.key === 'ArrowRight') go(1);
  });
  const message = text => h('p', { class: 'file-note' }, text);

  async function show() {
    const f = files[index], mine = ++turn;
    const isPdf = f.type === 'application/pdf';
    release();
    newTab.hidden = true;
    modal.dialog.querySelector('.modal-head h2').textContent = f.name;
    counter.textContent = `${isPdf ? 'PDF' : 'Görsel'} · ${fmtSize(f.size)}${files.length > 1 ? ` · ${index + 1} / ${files.length}` : ''}`;
    replace(stage, message('Yükleniyor…'));
    let blob;
    try { blob = await fetchBlob(`${base}${f.id}`); }
    catch { if (mine === turn) replace(stage, message('Dosya açılamadı. Bağlantınızı kontrol edip yeniden deneyin.')); return; }
    if (mine !== turn) return;
    url = URL.createObjectURL(blob.slice(0, blob.size, f.type));
    if (!isPdf) {
      const img = h('img', { class: 'file-img', src: url, alt: f.name, title: 'Gerçek boyut için tıklayın', onClick: () => stage.classList.toggle('is-full') });
      img.addEventListener('error', () => { if (mine === turn) replace(stage, message('Bu görsel açılamadı. İndirip deneyebilirsiniz.')); });
      stage.classList.remove('is-full');
      return replace(stage, img);
    }
    // Bazı telefon tarayıcılarında (ör. Android Chrome) sayfa içi PDF görüntüleyici yoktur; çerçeve orada boş kalırdı.
    if (navigator.pdfViewerEnabled === false)
      return replace(stage, message('Bu tarayıcı PDF\'yi sayfa içinde gösteremiyor. "İndir" ile açabilirsiniz.'));
    newTab.href = url;
    newTab.hidden = false;
    replace(stage, isIos() ? message('Burada yalnızca ilk sayfa görünebilir; tamamı için "Yeni sekmede aç"a dokunun.') : null,
      h('iframe', { class: 'file-pdf', src: url, title: f.name }));
  }
  show();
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
