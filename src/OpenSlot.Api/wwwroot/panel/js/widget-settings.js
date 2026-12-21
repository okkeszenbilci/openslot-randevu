// PAN-06: widget kodunu kopyalama ve canlı önizleme; KVK-01 aydınlatma metni ve kaynak seçimi ayarı.
import { api, tenantPath } from './api.js';
import { h, field, errorBox, busy, toast } from './dom.js';

const view = { lang: 'tr', theme: null };
let themeList = null;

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
  // Seçimler solda, önizleme sağda sabit durur: tasarım seçince sayfayı kaydırmadan sonucu görürsünüz.
  // Dar ekranda önizleme Tasarım kartının hemen altına iner.
  const layout = h('div', { class: 'widget-layout' });
  body.append(layout);
  const slots = { design: h('div', { class: 'wl-design' }), preview: h('div', { class: 'wl-preview' }),
    code: h('div', { class: 'wl-code' }), settings: h('div', { class: 'wl-settings' }) };
  layout.append(slots.design, slots.preview, slots.code, slots.settings);
  const previewNote = h('span', { class: 'muted' });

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

  slots.code.append(h('section', { class: 'card' },
    h('h2', {}, 'Sitenize ekleyin'),
    h('p', { class: 'muted' }, 'Aşağıdaki tek satırı web sitenizde widget\'ın görünmesini istediğiniz yere yapıştırın. ' +
      'Widget, sitenizin stillerinden etkilenmez; tasarım bu sayfadan, renk ve logo İşletme ayarlarından otomatik gelir.'),
    h('div', { class: 'inline-form' }, field('Dil', lang)),
    field('Tek satırlık kod', snippet),
    h('div', { class: 'toolbar' }, copy1),
    h('details', { class: 'more' }, h('summary', {}, 'Konumu kendim belirlemek istiyorum'),
      h('p', { class: 'hint' }, 'Betiği bir kez ekleyip widget\'ı sayfanın istediğiniz yerine etiketle koyabilirsiniz:'),
      tagSnippet, h('div', { class: 'toolbar' }, copy2))));

  // ---------------------------------------------------------------- Tasarım (sektöre özel tema)
  const roTheme = !ctx.canEdit;
  view.theme = view.theme && view.theme !== s.theme ? view.theme : null;
  const themeGrid = h('div', { class: 'theme-grid', role: 'radiogroup', 'aria-label': 'Widget tasarımı' });
  const useColor = h('input', { type: 'checkbox', checked: true, disabled: roTheme });
  const colorNote = h('span', {});
  const themeErr = errorBox();
  const themeSave = roTheme ? null : h('button', { class: 'btn btn-primary', type: 'button', disabled: true }, 'Tasarımı kaydet');
  const selected = () => view.theme ?? s.theme ?? 'modern';
  const pendingColor = () => {
    const t = themeList?.find(x => x.key === selected());
    return useColor.checked && t && view.theme ? t.color : null;
  };
  const syncThemeUi = () => {
    for (const card of themeGrid.children) {
      const on = card.dataset.key === selected();
      card.setAttribute('aria-checked', String(on));
      card.tabIndex = on ? 0 : -1;
    }
    const t = themeList?.find(x => x.key === selected());
    colorNote.textContent = t ? `Temanın önerdiği ana rengi de kullan (${t.color})` : '';
    previewNote.textContent = t ? (view.theme ? `${t.name} · kaydedilmedi` : t.name) : '';
    if (themeSave) themeSave.disabled = !view.theme;
  };
  const pickTheme = key => {
    view.theme = key === s.theme ? null : key;
    syncThemeUi();
    restylePreview();
  };
  useColor.addEventListener('change', () => restylePreview());
  themeGrid.addEventListener('keydown', e => {
    if (!['ArrowRight', 'ArrowDown', 'ArrowLeft', 'ArrowUp'].includes(e.key) || roTheme) return;
    e.preventDefault();
    const cards = [...themeGrid.children];
    const i = cards.findIndex(c => c.dataset.key === selected());
    const next = cards[(i + (e.key === 'ArrowRight' || e.key === 'ArrowDown' ? 1 : cards.length - 1)) % cards.length];
    pickTheme(next.dataset.key);
    next.focus();
  });
  themeSave?.addEventListener('click', () => {
    themeErr.hide();
    busy(themeSave, async () => {
      try {
        const color = pendingColor();
        await api(tenantPath('/settings'), { method: 'PUT', body: {
          name: s.name, timeZone: s.timeZone, currency: s.currency, primaryColor: color ?? s.primaryColor,
          logoUrl: s.logoUrl, contactPhone: s.contactPhone, contactEmail: s.contactEmail, address: s.address,
          privacyNotice: s.privacyNotice, allowResourceChoice: s.allowResourceChoice, theme: selected()
        } });
        await ctx.loadReferenceData();
        view.theme = null;
        Object.assign(s, ctx.settings);
        syncThemeUi();
        mountPreview();
        toast('Tasarım kaydedildi. Yönetim paneli ve sitenizdeki widget yeni görünüme geçti.', 'success');
      } catch (ex) { themeErr.show(ex.message); }
    });
  });

  const themeCard = t => {
    const mini = h('span', { class: 'theme-mini', 'aria-hidden': 'true' },
      h('span', { class: 'theme-mini-head' }), h('span', { class: 'theme-mini-line' }), h('span', { class: 'theme-mini-line short' }),
      h('span', { class: 'theme-mini-dot' }));
    mini.style.setProperty('--sw-bg', t.swatch[0]);
    mini.style.setProperty('--sw-head', t.swatch[1]);
    mini.style.setProperty('--sw-accent', t.swatch[2]);
    mini.style.setProperty('--sw-ink', t.dark ? '#f4f4f5' : '#1f2937');
    const card = h('div', { class: 'theme-card', role: 'radio', 'data-key': t.key, 'aria-disabled': roTheme ? 'true' : null,
      onClick: () => { if (!roTheme) pickTheme(t.key); },
      onKeydown: e => { if (!roTheme && (e.key === ' ' || e.key === 'Enter')) { e.preventDefault(); pickTheme(t.key); } } },
      mini,
      h('span', { class: 'theme-text' }, h('strong', {}, t.name), h('span', { class: 'muted' }, t.description)));
    return card;
  };
  const loadThemes = async () => {
    themeList ??= await api('/api/widget-themes');
    themeGrid.replaceChildren(...themeList.map(themeCard));
    syncThemeUi();
    // Dar ekranda tasarımlar yatay sıradır: seçili olan görünür olsun (sayfa dikey kaymaz).
    requestAnimationFrame(() => {
      const on = themeGrid.querySelector('[aria-checked="true"]');
      if (on && themeGrid.scrollWidth > themeGrid.clientWidth)
        themeGrid.scrollLeft += on.getBoundingClientRect().left - themeGrid.getBoundingClientRect().left;
    });
  };
  loadThemes().catch(ex => themeErr.show(ex.message));

  slots.design.append(h('section', { class: 'card' },
    h('h2', {}, 'Tasarım'),
    h('p', { class: 'muted' }, 'Sektörünüze uygun bir tasarım seçin. Her tasarımın yazı tipi, köşeleri, başlık süslemesi ve ' +
      'saat düğmeleri farklıdır. Seçtiğiniz tasarım önizlemede hemen görünür; kaydedene kadar müşterileriniz eski görünümü görür.'),
    h('p', { class: 'callout callout-info' }, h('strong', {}, 'Yönetim paneliniz de bu tasarımı giyer. '),
      'Kaydettiğinizde panelin menü rengi, yazı tipi ve amblemi ile Bugün sayfasındaki karşılama alanı da seçtiğiniz tasarıma geçer.'),
    roTheme ? h('p', { class: 'hint' }, 'Tasarımı yalnızca işletme sahibi değiştirebilir.') : null,
    themeGrid,
    roTheme ? null : h('label', { class: 'check' }, useColor, colorNote),
    themeErr.el,
    themeSave ? h('div', { class: 'toolbar' }, themeSave) : null));

  // ---------------------------------------------------------------- Ayarlar (KVKK, kaynak seçimi)
  const ro = !ctx.canEdit;
  const allowChoice = h('input', { type: 'checkbox', checked: s.allowResourceChoice, disabled: ro });
  const notice = h('textarea', { rows: 7, maxlength: 8000, disabled: ro,
    placeholder: 'Boş bırakılırsa widget, işletme adınızla hazırlanmış genel bir metin gösterir.' }, s.privacyNotice ?? '');
  const version = h('span', {}, `Güncel sürüm: ${s.privacyNoticeVersion}`);
  const err = errorBox();
  const save = ro ? null : h('button', { class: 'btn btn-primary', type: 'submit' }, 'Kaydet');
  slots.settings.append(h('form', { class: 'card', novalidate: true, onSubmit: e => {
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
        Object.assign(s, ctx.settings);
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
  slots.preview.append(h('section', { class: 'card widget-preview-card' },
    h('div', { class: 'widget-preview-head' }, h('h2', {}, 'Önizleme'), previewNote),
    h('p', { class: 'callout' }, 'Önizleme gerçek widget\'tır: burada onaylanan rezervasyonlar takvime gerçekten eklenir.'),
    stage));

  /** Widget'ı baştan kurar (dil ya da kayıtlı ayar değişince): verisini sunucudan yeniden ister. */
  function mountPreview() {
    loadWidgetScript().then(() => {
      const el = document.createElement('openslot-booking');
      el.setAttribute('tenant', s.slug);
      el.setAttribute('lang', lang.value);
      el.setAttribute('api', origin);
      if (view.theme) el.setAttribute('theme', view.theme);
      const color = pendingColor();
      if (color) el.setAttribute('color', color);
      stage.replaceChildren(el);
    }).catch(ex => stage.replaceChildren(h('p', { class: 'form-error', role: 'alert' }, ex.message)));
  }
  /** Tasarım ya da renk seçimi: açık widget'ın görünümü yerinde değişir (beklemeden, form sıfırlanmadan). */
  function restylePreview() {
    const el = stage.querySelector('openslot-booking');
    if (!el) return mountPreview();
    const set = (k, v) => v ? el.setAttribute(k, v) : el.removeAttribute(k);
    set('theme', view.theme);
    set('color', pendingColor());
  }
  lang.addEventListener('change', () => { view.lang = lang.value; update(); mountPreview(); });
  mountPreview();
}
