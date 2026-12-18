// Mesaj şablonu düzenleyicisi: işletme panelindeki bildirim şablonları ve platform konsolundaki OpenSlot e-postaları
// aynı düzenleyiciyi kullanır. E-postada önizleme, sunucunun ürettiği HTML'in kendisidir (ayrı adreste, betik
// çalıştıramayan bir çerçevede); yazdıkça kısa bir beklemeyle yenilenir.
import { h, replace, field, errorBox, busy, openModal, toast } from './dom.js';

/**
 * @param {object} o
 * @param {string} o.title
 * @param {boolean} o.isEmail
 * @param {string|null} o.subject
 * @param {string} o.body
 * @param {number} o.maxLength
 * @param {{key:string, description:string}[]} o.placeholders
 * @param {boolean} o.custom            varsayılandan farklı mı (Varsayılana dön düğmesi)
 * @param {(d:{subject:string|null, body:string}) => Promise<{subject?:string, body:string, length?:number, previewUrl?:string|null}>} o.preview
 * @param {(d:{subject:string|null, body:string}) => Promise<void>} o.save
 * @param {() => Promise<void>} o.reset
 * @param {((d:{subject:string|null, body:string}) => Promise<{email:string, delivered:boolean}>)|null} o.test  yalnızca e-posta
 * @param {boolean} [o.smsHint]         SMS şablonu: 160 karakteri aşınca çok parçalı gönderim uyarısı
 * @param {() => void} o.onSaved
 */
export function openTemplateEditor(o) {
  const err = errorBox();
  const subject = o.isEmail ? h('input', { type: 'text', maxlength: 200, value: o.subject ?? '' }) : null;
  const text = h('textarea', { rows: o.isEmail ? 12 : 5, maxlength: o.maxLength, class: 'template-body' });
  text.value = o.body;
  const counter = h('small', { class: 'muted' });
  const updateCounter = () => { counter.textContent = `${text.value.length} / ${o.maxLength} karakter`; };
  updateCounter();
  const draft = () => ({ subject: subject?.value ?? null, body: text.value });

  let lastFocus = text;
  subject?.addEventListener('focus', () => { lastFocus = subject; });
  text.addEventListener('focus', () => { lastFocus = text; });
  const insert = key => {
    const el = lastFocus;
    const [a, b] = [el.selectionStart ?? el.value.length, el.selectionEnd ?? el.value.length];
    el.value = el.value.slice(0, a) + key + el.value.slice(b);
    el.focus();
    el.selectionStart = el.selectionEnd = a + key.length;
    changed();
  };
  const chips = h('div', { class: 'placeholder-chips' }, o.placeholders.map(p =>
    h('button', { class: 'chip chip-btn', type: 'button', title: p.description, onClick: () => insert(p.key) }, p.key)));

  const preview = h('div', { class: 'template-preview', hidden: true });
  let seq = 0;
  const showPreview = async () => {
    const mine = ++seq;
    err.hide();
    try {
      const r = await o.preview(draft());
      if (mine !== seq) return; // daha yeni bir önizleme istendi
      replace(preview, h('strong', {}, 'Önizleme (örnek verilerle)'),
        r.subject ? h('p', {}, h('span', { class: 'muted' }, 'Konu: '), r.subject) : null,
        r.previewUrl
          ? [h('iframe', { class: 'email-preview-frame', sandbox: '', title: 'E-posta önizlemesi', src: r.previewUrl, loading: 'lazy' }),
             h('p', { class: 'hint' }, 'Önizlemedeki bağlantılar örnektir, tıklanmaz. Gerçek görünüm için kendinize deneme gönderin.')]
          : h('pre', { class: 'message-body' }, r.body),
        o.smsHint && r.length > 160 ? h('p', { class: 'hint' }, `${r.length} karakter: SMS birden çok parça olarak gönderilir.`) : null);
      preview.hidden = false;
    } catch (ex) { if (mine === seq) err.show(ex.message); }
  };
  // Önizleme açıldıktan sonra yazdıkça yenilenir.
  let timer;
  const changed = () => {
    updateCounter();
    if (preview.hidden) return;
    clearTimeout(timer);
    timer = setTimeout(showPreview, 700);
  };
  text.addEventListener('input', changed);
  subject?.addEventListener('input', changed);

  const previewBtn = h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => busy(previewBtn, showPreview) }, 'Önizle');

  const testBtn = o.test ? h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => busy(testBtn, async () => {
    err.hide();
    try {
      const r = await o.test(draft());
      if (r.delivered) toast(`Deneme e-postası ${r.email} adresine gönderildi.`, 'success');
      else toast('E-posta gönderimi (SMTP) ayarlı değil; deneme yalnızca sunucu kaydına yazıldı.', 'info');
    } catch (ex) { err.show(ex.message); }
  }) }, 'Bana deneme gönder') : null;

  const save = h('button', { class: 'btn btn-primary', type: 'button', onClick: () => busy(save, async () => {
    err.hide();
    try {
      await o.save(draft());
      toast('Şablon kaydedildi.', 'success');
      modal.close();
      o.onSaved();
    } catch (ex) { err.show(ex.message); }
  }) }, 'Kaydet');

  const reset = o.custom ? h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => busy(reset, async () => {
    try {
      await o.reset();
      toast('Varsayılan metne dönüldü.', 'success');
      modal.close();
      o.onSaved();
    } catch (ex) { err.show(ex.message); }
  }) }, 'Varsayılana dön') : null;

  const modal = openModal({
    title: o.title,
    wide: true,
    onClose: () => clearTimeout(timer),
    body: [
      o.isEmail ? field('Konu', subject) : null,
      field('Mesaj', text),
      counter,
      h('p', { class: 'hint' }, 'Değişken eklemek için tıklayın (imlecin olduğu yere eklenir):'),
      chips,
      err.el,
      preview],
    footer: [reset ? h('span', { class: 'spacer' }, reset) : null, testBtn, previewBtn, save]
  });
  // E-postada önizleme hemen açılır: tasarımı görmek için ayrıca düğmeye basmak gerekmez.
  if (o.isEmail) showPreview();
}
