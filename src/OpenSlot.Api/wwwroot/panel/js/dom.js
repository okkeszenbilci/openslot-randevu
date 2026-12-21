// Küçük DOM yardımcıları. Kullanıcı verisi her zaman metin düğümü olarak eklenir (innerHTML yok),
// böylece müşteri adı gibi alanlardaki HTML/JS çalıştırılamaz.

/**
 * h('button', { class: 'btn', onClick: fn, disabled: true }, 'Kaydet')
 * - on* anahtarları olay dinleyicisi olur
 * - value / checked özellik olarak çocuklar eklendikten sonra atanır (select için gerekli)
 */
export function h(tag, attrs = {}, ...children) {
  const el = document.createElement(tag);
  let value, checked;
  for (const [k, v] of Object.entries(attrs ?? {})) {
    if (v == null || v === false) continue;
    if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2).toLowerCase(), v);
    else if (k === 'class') el.className = v;
    else if (k === 'value') value = v;
    else if (k === 'checked') checked = v;
    else if (k === 'dataset') Object.assign(el.dataset, v);
    else el.setAttribute(k, v === true ? '' : String(v));
  }
  append(el, children);
  if (value !== undefined) el.value = value;
  if (checked !== undefined) el.checked = checked;
  return el;
}

export function append(el, children) {
  for (const c of [children].flat(Infinity)) {
    if (c == null || c === false) continue;
    el.append(c instanceof Node ? c : document.createTextNode(String(c)));
  }
  return el;
}

/** replaceChildren'ın dizi kabul eden hâli (yerleşik olan dizileri "[object …]" metnine çevirir). */
export function replace(el, ...children) {
  el.replaceChildren();
  return append(el, children);
}

/** Konumlandırma gibi dinamik stiller CSSOM ile atanır (CSP inline style attribute'una izin vermez). */
export function css(el, props) {
  for (const [k, v] of Object.entries(props)) {
    if (k.startsWith('--')) el.style.setProperty(k, v);
    else el.style[k] = v;
  }
  return el;
}

let toastSeq = 0;
export function toast(message, kind = 'info') {
  const box = document.getElementById('toasts');
  const id = `toast-${++toastSeq}`;
  const el = h('div', { class: `toast toast-${kind}`, id }, message);
  box.append(el);
  setTimeout(() => el.remove(), kind === 'error' ? 7000 : 4000);
}

/** <dialog> tabanlı modal: odak tuzağı ve Esc ile kapanma tarayıcıdan gelir. */
export function openModal({ title, body, footer, onClose, wide = false, cls = '' }) {
  const titleId = `modal-title-${++toastSeq}`;
  const dlg = h('dialog', { class: `modal${wide ? ' modal-wide' : ''}${cls ? ` ${cls}` : ''}`, 'aria-labelledby': titleId },
    h('header', { class: 'modal-head' },
      h('h2', { id: titleId }, title),
      h('button', { class: 'icon-btn', type: 'button', 'aria-label': 'Kapat', onClick: () => close() }, '×')),
    h('div', { class: 'modal-body' }, body),
    footer ? h('footer', { class: 'modal-foot' }, footer) : null);

  function close() {
    if (!dlg.open) return;
    dlg.close();
  }
  dlg.addEventListener('close', () => { dlg.remove(); onClose?.(); });
  // Arka plana tıklayınca kapan.
  dlg.addEventListener('click', e => { if (e.target === dlg) close(); });
  document.body.append(dlg);
  dlg.showModal();
  return { close, dialog: dlg };
}

/** Form alanı: <label> + kontrol + isteğe bağlı açıklama. */
export function field(label, control, hint) {
  const id = control.id || (control.id = `f-${++toastSeq}`);
  return h('div', { class: 'field' },
    h('label', { for: id }, label),
    control,
    hint ? h('small', { class: 'hint' }, hint) : null);
}

export function errorBox() {
  const el = h('p', { class: 'form-error', role: 'alert', hidden: true });
  return {
    el,
    show(msg) { el.textContent = msg; el.hidden = false; },
    hide() { el.hidden = true; el.textContent = ''; }
  };
}

/** Düğmeyi işlem sürerken kilitler; çift tıklamayla iki kez gönderimi önler. */
export async function busy(button, fn) {
  if (button.disabled) return;
  button.disabled = true;
  button.setAttribute('aria-busy', 'true');
  try { return await fn(); }
  finally { button.disabled = false; button.removeAttribute('aria-busy'); }
}

/**
 * Sekmeler (WAI-ARIA tablist). items: [[key, etiket], ...]. Ok tuşlarıyla gezilebilir.
 */
export function tabs(items, selected, onSelect) {
  const list = h('div', { class: 'tabs', role: 'tablist' });
  const buttons = items.map(([key, label]) => h('button', {
    class: 'tab', type: 'button', role: 'tab', 'aria-selected': String(key === selected), tabindex: key === selected ? 0 : -1,
    dataset: { key }, onClick: () => select(key)
  }, label));
  function select(key, focus = false) {
    for (const b of buttons) {
      const on = b.dataset.key === key;
      b.setAttribute('aria-selected', String(on));
      b.tabIndex = on ? 0 : -1;
      if (on && focus) b.focus();
    }
    onSelect(key);
  }
  list.addEventListener('keydown', e => {
    if (e.key !== 'ArrowRight' && e.key !== 'ArrowLeft') return;
    const i = buttons.findIndex(b => b === document.activeElement);
    if (i < 0) return;
    const next = buttons[(i + (e.key === 'ArrowRight' ? 1 : buttons.length - 1)) % buttons.length];
    select(next.dataset.key, true);
  });
  return append(list, buttons);
}

/**
 * İki adımlı onay düğmesi: ilk tıklama onay ister (kırmızıya döner), ikinci tıklama işlemi yapar.
 * 5 sn içinde onaylanmazsa eski hâline döner.
 */
export function confirmButton(label, confirmLabel, onConfirm, cls = 'btn-danger') {
  const b = h('button', { class: `btn ${cls}`, type: 'button' }, label);
  let timer;
  const reset = () => { delete b.dataset.confirm; b.textContent = label; b.className = `btn ${cls}`; };
  b.addEventListener('click', () => {
    if (!b.dataset.confirm) {
      b.dataset.confirm = '1';
      b.textContent = confirmLabel;
      b.className = `btn btn-danger${cls.includes('btn-sm') ? ' btn-sm' : ''}`;
      timer = setTimeout(() => { if (b.dataset.confirm) reset(); }, 5000);
      return;
    }
    clearTimeout(timer);
    reset();
    onConfirm(b);
  });
  return b;
}

/** "Dr. Ayşe Yılmaz" → "AY" (unvanlar atlanır). */
export function initials(name) {
  const words = String(name ?? '').split(/\s+/).filter(w => w && !/\.$/.test(w) && /\p{L}|\d/u.test(w[0]));
  return words.length > 1 ? (words[0][0] + words.at(-1)[0]).toLocaleUpperCase('tr')
    : (words[0]?.slice(0, 2) ?? '?').toLocaleUpperCase('tr');
}

/** İsimden her seferinde aynı tonu seçen baş harf rozeti; tonlar temanın renklerinden türetilir (app.css → .ava-N). */
export function avatar(name, extra = '') {
  let n = 0;
  for (const ch of String(name ?? '')) n = (n * 31 + ch.codePointAt(0)) >>> 0;
  return h('span', { class: `ava ava-${n % 5}${extra ? ` ${extra}` : ''}`, 'aria-hidden': 'true' }, initials(name));
}
