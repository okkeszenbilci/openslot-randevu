// Logo / kaynak fotoğrafı seçici: bilgisayardan dosya yükleme ya da https adresi. Büyük görseller tarayıcıda
// küçültülür (sunucu sınırı 1 MB). Değer: "/api/images/{id}", "https://…" ya da boş.
import { uploadImage } from './api.js';
import { h, toast } from './dom.js';
import { icon } from './icons.js';

const MAX_BYTES = 1024 * 1024;
const TYPES = ['image/png', 'image/jpeg', 'image/webp', 'image/gif'];

/** Panelde gösterilebilir görsel adresi mi? (yüklenen ya da https) */
export const isImageUrl = v => /^\/api\/images\/[0-9a-f-]{36}$/i.test(v) || /^https:\/\/\S+$/i.test(v);

/** Görseli en uzun kenarı maxSide olacak şekilde küçültür; zaten küçükse aynen döner. */
async function shrink(file, maxSide) {
  if (file.size <= MAX_BYTES && file.type === 'image/gif') return file;
  const bmp = await createImageBitmap(file);
  const scale = Math.min(1, maxSide / Math.max(bmp.width, bmp.height));
  if (scale === 1 && file.size <= MAX_BYTES) { bmp.close(); return file; }
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(bmp.width * scale);
  canvas.height = Math.round(bmp.height * scale);
  canvas.getContext('2d').drawImage(bmp, 0, 0, canvas.width, canvas.height);
  bmp.close();
  // Saydamlık logolarda önemli: PNG/WebP saydam kalır, fotoğraflar JPEG olur.
  const type = file.type === 'image/jpeg' ? 'image/jpeg' : 'image/webp';
  return new Promise(resolve => canvas.toBlob(b => resolve(b), type, 0.86));
}

/**
 * opts: { value, disabled, maxSide, label, hint, onChange }
 * Döner: { el, input (adres kutusu), get value() }
 */
export function imagePicker({ value = '', disabled = false, maxSide = 800, label = 'Görsel', hint = '', onChange = () => {} } = {}) {
  const url = h('input', { type: 'text', maxlength: 500, value, disabled, placeholder: 'veya https://… adresi', spellcheck: 'false', autocomplete: 'off' });
  const img = h('img', { alt: '' });
  const thumb = h('div', { class: 'picker-thumb' }, img, icon('foto', 'icon picker-empty'));
  const file = h('input', { type: 'file', accept: TYPES.join(','), hidden: true });
  const status = h('small', { class: 'hint', 'aria-live': 'polite' });
  const choose = h('button', { type: 'button', class: 'btn btn-ghost btn-sm', disabled, onClick: () => file.click() }, 'Bilgisayardan seç');
  const remove = h('button', { type: 'button', class: 'btn btn-ghost btn-sm', disabled, onClick: () => set('') }, 'Kaldır');

  img.addEventListener('error', () => thumb.classList.remove('has-image'));
  img.addEventListener('load', () => thumb.classList.add('has-image'));

  function refresh() {
    const v = url.value.trim();
    remove.hidden = !v;
    if (isImageUrl(v)) { if (img.getAttribute('src') !== v) img.src = v; }
    else { thumb.classList.remove('has-image'); img.removeAttribute('src'); }
  }
  function set(v) { url.value = v; refresh(); onChange(v); }

  url.addEventListener('input', () => { refresh(); onChange(url.value.trim()); });
  file.addEventListener('change', async () => {
    const f = file.files[0];
    file.value = '';
    if (!f) return;
    if (!TYPES.includes(f.type)) return toast('Yalnızca PNG, JPEG, WebP veya GIF seçebilirsiniz.', 'error');
    choose.disabled = true;
    status.textContent = 'Yükleniyor…';
    try {
      const blob = await shrink(f, maxSide);
      if (blob.size > MAX_BYTES) throw new Error('Görsel küçültüldükten sonra da 1 MB\'tan büyük.');
      set(await uploadImage(blob));
      status.textContent = 'Yüklendi. Kalıcı olması için Kaydet\'e basın.';
    } catch (ex) {
      status.textContent = '';
      toast(ex.message, 'error');
    } finally {
      choose.disabled = disabled;
    }
  });
  refresh();

  const id = url.id || (url.id = `img-${Math.random().toString(36).slice(2, 8)}`);
  const el = h('div', { class: 'field image-picker' },
    h('label', { for: id }, label),
    h('div', { class: 'picker-row' }, thumb,
      h('div', { class: 'picker-body' }, h('div', { class: 'picker-actions' }, choose, remove), url)),
    file,
    hint ? h('small', { class: 'hint' }, hint) : null,
    status);
  return { el, input: url, get value() { return url.value.trim(); } };
}
