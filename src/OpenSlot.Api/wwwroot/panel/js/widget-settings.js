// PAN-06: widget kodunu kopyalama ve canlı önizleme; KVK-01 aydınlatma metni ve kaynak seçimi ayarı.
import { api, tenantPath } from './api.js';
import { h, field, errorBox, busy, toast } from './dom.js';

const view = { lang: 'tr' };

/** Widget betiğini panelde bir kez yükler (CSP: aynı kaynaktan, script-src 'self'). */
let widgetScript = null;
function loadWidgetScript() {
  if (customElements.get('openslot-booking')) return Promise.resolve();
  widgetScript ??= new Promise((resolve, reject) => {
    const s = document.createElement('script');
    s.src = '/widget/openslot.js';
    s.async = true;
    s.onload = () => resolve();
    s.onerror = () => { widgetScript = null; reject(new Error('Widget betiği yüklenemedi.')); };
    document.head.append(s);
  });
  return widgetScript;
}

export function renderWidget(body, ctx) {
  const s = ctx.settings;
  const origin = location.origin;

  // ---------------------------------------------------------------- Kod
  const lang = h('select', {}, h('option', { value: 'tr' }, 'Türkçe'), h('option', { value: 'en' }, 'English'));
  lang.value = view.lang;
  const snippet = h('textarea', { rows: 3, readonly: true, spellcheck: 'false', class: 'code-box' });
  const tagSnippet = h('textarea', { rows: 2, readonly: true, spellcheck: 'false', class: 'code-box' });
  const update = () => {
    snippet.value = `<script src="${origin}/widget/openslot.js" data-tenant="${s.slug}" data-lang="${lang.value}" async></script>`;
    tagSnippet.value = `<script src="${origin}/widget/openslot.js" async></script>\n<openslot-booking tenant="${s.slug}" lang="${lang.value}"></openslot-booking>`;
  };
  update();
  const copy = (area, button) => async () => {
    try {
      await navigator.clipboard.writeText(area.value);
    } catch {
      area.select();
      document.execCommand?.('copy');
    }
    const old = button.textContent;
    button.textContent = 'Kopyalandı ✓';
    setTimeout(() => { button.textContent = old; }, 1500);
  };
  const copy1 = h('button', { class: 'btn btn-primary btn-sm', type: 'button' }, 'Kodu kopyala');
  copy1.addEventListener('click', copy(snippet, copy1));
  const copy2 = h('button', { class: 'btn btn-ghost btn-sm', type: 'button' }, 'Kopyala');
  copy2.addEventListener('click', copy(tagSnippet, copy2));

  body.append(h('section', { class: 'card' },
    h('h2', {}, 'Sitenize ekleyin'),
    h('p', { class: 'muted' }, 'Aşağıdaki tek satırı web sitenizde widget\'ın görünmesini istediğiniz yere yapıştırın. ' +
      'Widget, sitenizin stillerinden etkilenmez; renk ve logo İşletme ayarlarından otomatik gelir.'),
    h('div', { class: 'inline-form' }, field('Dil', lang)),
    field('Tek satırlık kod', snippet),
    h('div', { class: 'toolbar' }, copy1),
    h('details', { class: 'more' }, h('summary', {}, 'Konumu kendim belirlemek istiyorum'),
      h('p', { class: 'hint' }, 'Betiği bir kez ekleyip widget\'ı sayfanın istediğiniz yerine etiketle koyabilirsiniz:'),
      tagSnippet, h('div', { class: 'toolbar' }, copy2))));

  // ---------------------------------------------------------------- Ayarlar (KVKK, kaynak seçimi)
  const ro = !ctx.canEdit;
  const allowChoice = h('input', { type: 'checkbox', checked: s.allowResourceChoice, disabled: ro });
  const notice = h('textarea', { rows: 7, maxlength: 8000, disabled: ro,
    placeholder: 'Boş bırakılırsa widget, işletme adınızla hazırlanmış genel bir metin gösterir.' }, s.privacyNotice ?? '');
  const version = h('span', {}, `Güncel sürüm: ${s.privacyNoticeVersion}`);
  const err = errorBox();
  const save = ro ? null : h('button', { class: 'btn btn-primary', type: 'submit' }, 'Kaydet');
  body.append(h('form', { class: 'card', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    busy(save, async () => {
      try {
        const before = s.privacyNoticeVersion;
        await api(tenantPath('/settings'), { method: 'PUT', body: {
          name: s.name, timeZone: s.timeZone, currency: s.currency, primaryColor: s.primaryColor,
          logoUrl: s.logoUrl, contactPhone: s.contactPhone, contactEmail: s.contactEmail, address: s.address,
          privacyNotice: notice.value.trim() || null,
          allowResourceChoice: allowChoice.checked
        } });
        await ctx.loadReferenceData();
        const after = ctx.settings.privacyNoticeVersion;
        toast(after !== before
          ? `Kaydedildi. Aydınlatma metni sürüm ${after} oldu; yeni rezervasyonlar bu sürümle onaylanır.`
          : 'Kaydedildi.', 'success');
        version.textContent = `Güncel sürüm: ${after}`;
        mountPreview();
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('h2', {}, 'Widget ayarları'),
    ro ? h('p', { class: 'hint' }, 'Bu ayarları yalnızca işletme sahibi değiştirebilir.') : null,
    h('label', { class: 'check' }, allowChoice, 'Müşteri belirli bir kaynak seçebilsin (ör. doktor, eğitmen)'),
    h('p', { class: 'hint' }, 'Yalnızca birden fazla kaynağı olan türler için sorulur. Kapalıysa sistem uygun olanı otomatik atar.'),
    field('KVKK aydınlatma metni', notice,
      'Müşteri rezervasyondan önce bu metni görür ve onay kutusunu işaretler. Rıza; tarih, metin sürümü ve IP adresiyle saklanır.'),
    h('p', { class: 'hint' }, version),
    err.el, save));

  // ---------------------------------------------------------------- Önizleme
  const stage = h('div', { class: 'widget-stage' });
  body.append(h('section', { class: 'card' },
    h('h2', {}, 'Önizleme'),
    h('p', { class: 'callout' }, 'Önizleme gerçek widget\'tır: burada onaylanan rezervasyonlar takvime gerçekten eklenir.'),
    stage));

  function mountPreview() {
    loadWidgetScript().then(() => {
      const el = document.createElement('openslot-booking');
      el.setAttribute('tenant', s.slug);
      el.setAttribute('lang', lang.value);
      el.setAttribute('api', origin);
      stage.replaceChildren(el);
    }).catch(ex => stage.replaceChildren(h('p', { class: 'form-error', role: 'alert' }, ex.message)));
  }
  lang.addEventListener('change', () => { view.lang = lang.value; update(); mountPreview(); });
  mountPreview();
}
