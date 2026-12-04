/*!
 * OpenSlot rezervasyon widget'ı (WİD-01..06)
 *
 * Kullanım (tek satır):
 *   <script src="https://SUNUCU/widget/openslot.js" data-tenant="isletme-kisa-adi" data-lang="tr" async></script>
 * veya sayfanın istediği yerine:
 *   <openslot-booking tenant="isletme-kisa-adi" lang="en"></openslot-booking>
 *
 * Bağımlılık yoktur. Shadow DOM sayesinde sayfanın stilleri widget'ı, widget'ın stilleri sayfayı etkilemez.
 * Kullanıcı verisi her zaman metin düğümü olarak eklenir (innerHTML kullanılmaz).
 */
(() => {
  'use strict';

  const SCRIPT = document.currentScript;
  const SCRIPT_ORIGIN = SCRIPT?.src ? new URL(SCRIPT.src, location.href).origin : location.origin;

  // ------------------------------------------------------------------ Metinler (WİD-06)

  const T = {
    tr: {
      locale: 'tr-TR',
      loading: 'Yükleniyor…',
      loadError: 'Rezervasyon ekranı yüklenemedi.',
      retry: 'Tekrar dene',
      back: 'Geri',
      stepOf: (i, n) => `Adım ${i} / ${n}`,
      chooseService: 'Hizmet seçin',
      noServices: 'Şu anda çevrim içi rezervasyon alınmıyor.',
      minutes: n => `${n} dk`,
      chooseResource: type => `${type} seçin`,
      anyResource: 'Fark etmez',
      anyResourceHint: 'İlk uygun olan atanır',
      chooseDate: 'Tarih seçin',
      prevMonth: 'Önceki ay',
      nextMonth: 'Sonraki ay',
      noDaysInMonth: 'Bu ayda boş gün yok.',
      dayFull: 'dolu',
      chooseTime: 'Saat seçin',
      morning: 'Sabah',
      afternoon: 'Öğleden sonra',
      evening: 'Akşam',
      noSlots: 'Bu günde boş saat kalmadı. Başka bir gün seçin.',
      yourInfo: 'Bilgileriniz',
      name: 'Ad soyad',
      phone: 'Telefon',
      note: 'Not (isteğe bağlı)',
      privacyTitle: 'Kişisel verilerin işlenmesi hakkında aydınlatma metni',
      consent: 'Aydınlatma metnini okudum; kişisel verilerimin rezervasyon amacıyla işlenmesine açık rıza veriyorum.',
      defaultNotice: biz => `${biz} olarak, rezervasyonunuzu oluşturmak, yönetmek ve randevunuzla ilgili sizinle iletişim kurmak amacıyla adınızı, telefon numaranızı ve isteğe bağlı notunuzu işliyoruz. Bu bilgiler yalnızca bu amaçla kullanılır ve üçüncü kişilerle paylaşılmaz. Kişisel verilerinizin silinmesini veya düzeltilmesini işletmeden talep edebilirsiniz.`,
      confirm: 'Rezervasyonu onayla',
      required: 'Ad ve telefon zorunlu.',
      consentRequired: 'Devam etmek için aydınlatma metnini onaylayın.',
      slotTaken: 'Bu saat az önce doldu. Lütfen güncel boş saatlerden birini seçin.',
      noticeChanged: 'Aydınlatma metni güncellendi. Lütfen yeni metni okuyup tekrar onaylayın.',
      rateLimited: 'Çok fazla istek gönderildi. Lütfen biraz sonra tekrar deneyin.',
      network: 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.',
      doneTitle: 'Rezervasyonunuz alındı',
      codeLabel: 'Rezervasyon kodunuz',
      codeHint: 'Bu kodu saklayın: kod ve telefon numaranızla rezervasyonunuzu görüntüleyip iptal edebilirsiniz.',
      cancelPolicy: d => `Randevu saatinden ${d} öncesine kadar iptal edebilirsiniz.`,
      addToCalendar: 'Takvime ekle (.ics)',
      manage: 'Rezervasyonumu yönet',
      newBooking: 'Yeni rezervasyon',
      haveCode: 'Rezervasyon kodum var',
      manageTitle: 'Rezervasyonunuz',
      code: 'Rezervasyon kodu',
      find: 'Rezervasyonu bul',
      notFound: 'Bu kod ve telefonla eşleşen rezervasyon bulunamadı.',
      statusLabel: 'Durum',
      status: { Confirmed: 'Onaylı', Cancelled: 'İptal edildi', Completed: 'Tamamlandı', NoShow: 'Gelinmedi' },
      cancel: 'Rezervasyonu iptal et',
      cancelConfirm: 'Emin misiniz? İptal et',
      cancelled: 'Rezervasyonunuz iptal edildi.',
      tooLate: 'İptal süresi geçti. Lütfen işletmeyle iletişime geçin.',
      contact: 'İletişim',
      service: 'Hizmet',
      date: 'Tarih',
      time: 'Saat',
      with: 'Kaynak',
      duration: { d: 'gün', h: 'sa', m: 'dk' }
    },
    en: {
      locale: 'en-GB',
      loading: 'Loading…',
      loadError: 'The booking form could not be loaded.',
      retry: 'Try again',
      back: 'Back',
      stepOf: (i, n) => `Step ${i} of ${n}`,
      chooseService: 'Choose a service',
      noServices: 'Online booking is not available at the moment.',
      minutes: n => `${n} min`,
      chooseResource: type => `Choose: ${type}`,
      anyResource: 'No preference',
      anyResourceHint: 'First available is assigned',
      chooseDate: 'Choose a date',
      prevMonth: 'Previous month',
      nextMonth: 'Next month',
      noDaysInMonth: 'No available days this month.',
      dayFull: 'full',
      chooseTime: 'Choose a time',
      morning: 'Morning',
      afternoon: 'Afternoon',
      evening: 'Evening',
      noSlots: 'No times left on this day. Please choose another day.',
      yourInfo: 'Your details',
      name: 'Full name',
      phone: 'Phone',
      note: 'Note (optional)',
      privacyTitle: 'Privacy notice',
      consent: 'I have read the privacy notice and consent to the processing of my personal data for this booking.',
      defaultNotice: biz => `${biz} processes your name, phone number and optional note to create and manage your booking and to contact you about your appointment. This information is used only for this purpose and is not shared with third parties. You can ask the business to correct or delete your personal data.`,
      confirm: 'Confirm booking',
      required: 'Name and phone are required.',
      consentRequired: 'Please accept the privacy notice to continue.',
      slotTaken: 'This time was just taken. Please choose one of the available times.',
      noticeChanged: 'The privacy notice has been updated. Please read and accept it again.',
      rateLimited: 'Too many requests. Please try again shortly.',
      network: 'Could not reach the server. Please check your connection.',
      doneTitle: 'Your booking is confirmed',
      codeLabel: 'Your booking code',
      codeHint: 'Keep this code: with it and your phone number you can view or cancel your booking.',
      cancelPolicy: d => `You can cancel up to ${d} before your appointment.`,
      addToCalendar: 'Add to calendar (.ics)',
      manage: 'Manage my booking',
      newBooking: 'New booking',
      haveCode: 'I have a booking code',
      manageTitle: 'Your booking',
      code: 'Booking code',
      find: 'Find booking',
      notFound: 'No booking matches this code and phone number.',
      statusLabel: 'Status',
      status: { Confirmed: 'Confirmed', Cancelled: 'Cancelled', Completed: 'Completed', NoShow: 'Missed' },
      cancel: 'Cancel booking',
      cancelConfirm: 'Are you sure? Cancel',
      cancelled: 'Your booking has been cancelled.',
      tooLate: 'The cancellation period has passed. Please contact the business.',
      contact: 'Contact',
      service: 'Service',
      date: 'Date',
      time: 'Time',
      with: 'With',
      duration: { d: 'd', h: 'h', m: 'min' }
    }
  };

  // ------------------------------------------------------------------ Stiller (WİD-03, WİD-05)

  const CSS = `
:host { all: initial; display: block; font-family: system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif;
  font-size: 15px; line-height: 1.45; color: #1f2937; --os-primary: #2563eb; --os-on-primary: #fff; --os-accent: #2563eb; }
:host([hidden]) { display: none; }
*, *::before, *::after { box-sizing: border-box; }
.box, .box * { font-family: system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif; letter-spacing: normal;
  text-transform: none; }
.code { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace !important; }
.box { color: #1f2937; font-size: 15px; line-height: 1.45; text-align: left; }
.box { max-width: 520px; margin: 0 auto; background: #fff; border: 1px solid #e5e7eb; border-radius: 14px; overflow: hidden;
  box-shadow: 0 1px 3px rgb(0 0 0 / 8%); }
.head { display: flex; align-items: center; gap: .75rem; padding: .9rem 1.1rem; border-bottom: 1px solid #eef0f3; }
.logo { max-height: 40px; max-width: 120px; object-fit: contain; }
.biz { font-weight: 700; font-size: 1.05rem; }
.step { margin-left: auto; font-size: .8rem; color: #6b7280; white-space: nowrap; }
.body { padding: 1rem 1.1rem 1.2rem; }
h2 { font-size: 1.1rem; margin: 0 0 .85rem; outline: none; }
p { margin: 0 0 .75rem; }
.muted { color: #6b7280; font-size: .9rem; }
button { font: inherit; cursor: pointer; }
button:disabled { cursor: not-allowed; }
:focus-visible { outline: 3px solid #f59e0b; outline-offset: 2px; }
.list { display: grid; gap: .5rem; }
.card { display: block; width: 100%; text-align: left; background: #fff; border: 1px solid #d1d5db; border-radius: 10px; padding: .75rem .9rem; color: inherit; }
.card:hover { border-color: var(--os-accent); background: #f9fafb; }
.card[aria-pressed="true"] { border-color: var(--os-accent); box-shadow: inset 0 0 0 1px var(--os-accent); }
.card strong { display: block; }
.card .meta { display: flex; gap: .75rem; font-size: .85rem; color: #4b5563; margin-top: .15rem; }
.card .desc { display: block; font-size: .85rem; color: #6b7280; margin-top: .25rem; }
.btn { display: inline-flex; align-items: center; justify-content: center; gap: .4rem; min-height: 44px; padding: .55rem 1rem; border-radius: 10px;
  border: 1px solid transparent; font-weight: 600; text-decoration: none; }
.btn-primary { background: var(--os-primary); color: var(--os-on-primary); width: 100%; }
.btn-primary:hover:not(:disabled) { filter: brightness(.95); }
.btn-ghost { background: #fff; color: #1f2937; border-color: #d1d5db; }
.btn-danger { background: #b91c1c; color: #fff; }
.btn:disabled { opacity: .6; }
.link { background: none; border: 0; padding: .25rem 0; color: var(--os-accent); text-decoration: underline; font-weight: 600; }
.backbar { display: flex; align-items: center; gap: .5rem; margin-bottom: .5rem; }
.back { background: none; border: 0; padding: .35rem .25rem; color: #374151; font-weight: 600; min-height: 36px; }
.cal-head { display: flex; align-items: center; justify-content: space-between; margin-bottom: .5rem; }
.cal-head strong { text-transform: capitalize; }
.nav { width: 40px; height: 40px; border-radius: 10px; border: 1px solid #d1d5db; background: #fff; font-size: 1.1rem; }
.grid { display: grid; grid-template-columns: repeat(7, 1fr); gap: .3rem; }
.dow { text-align: center; font-size: .75rem; color: #6b7280; font-weight: 600; padding: .2rem 0; }
.day { aspect-ratio: 1; min-height: 40px; border-radius: 10px; border: 1px solid #d1d5db; background: #fff; font-weight: 600; color: #1f2937; }
.day:hover:not(:disabled) { border-color: var(--os-accent); }
.day:disabled { background: #f3f4f6; color: #9ca3af; border-color: transparent; text-decoration: line-through; }
.day.blank { visibility: hidden; }
.day.today { box-shadow: inset 0 0 0 2px #9ca3af; }
.group { margin-bottom: .8rem; }
.group h3 { font-size: .85rem; color: #4b5563; margin: 0 0 .35rem; font-weight: 600; }
.slots { display: grid; grid-template-columns: repeat(auto-fill, minmax(76px, 1fr)); gap: .4rem; }
.slot { min-height: 44px; border-radius: 10px; border: 1px solid #d1d5db; background: #fff; font-weight: 600; color: #1f2937; }
.slot:hover { border-color: var(--os-accent); }
.summary { background: #f9fafb; border: 1px solid #eef0f3; border-radius: 10px; padding: .65rem .8rem; margin-bottom: .9rem; display: grid;
  grid-template-columns: auto 1fr; gap: .2rem .75rem; font-size: .9rem; }
.summary dt { color: #6b7280; }
.summary dd { margin: 0; font-weight: 600; }
.f { display: block; font-weight: 600; font-size: .9rem; margin-bottom: .2rem; }
.field { margin-bottom: .75rem; }
input[type=text], input[type=tel], textarea { width: 100%; font: inherit; color: inherit; padding: .6rem .7rem; border: 1px solid #9ca3af;
  border-radius: 10px; background: #fff; min-height: 44px; }
textarea { min-height: 64px; resize: vertical; }
.notice { max-height: 140px; overflow: auto; white-space: pre-wrap; font-size: .82rem; color: #374151; background: #f9fafb;
  border: 1px solid #e5e7eb; border-radius: 10px; padding: .6rem .7rem; margin-bottom: .5rem; }
.check { display: flex; gap: .55rem; align-items: flex-start; font-size: .88rem; margin-bottom: .9rem; }
.check input { width: 20px; height: 20px; margin: .1rem 0 0; flex: none; accent-color: var(--os-primary); }
.alert { border-radius: 10px; padding: .6rem .75rem; margin-bottom: .8rem; font-size: .9rem; }
.alert-error { background: #fef2f2; color: #991b1b; border: 1px solid #fecaca; }
.alert-info { background: #eff6ff; color: #1e3a8a; border: 1px solid #bfdbfe; }
.alert-ok { background: #f0fdf4; color: #166534; border: 1px solid #bbf7d0; }
.code { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; font-size: 1.6rem; letter-spacing: .15em; font-weight: 700;
  text-align: center; background: #f9fafb; border: 1px dashed #9ca3af; border-radius: 10px; padding: .6rem; margin: .25rem 0 .5rem; user-select: all; }
.actions { display: grid; gap: .5rem; margin-top: .9rem; }
.foot { margin-top: 1rem; text-align: center; }
.contact { font-size: .85rem; color: #4b5563; margin-top: .75rem; }
.sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
.spinner { color: #6b7280; padding: 1rem 0; text-align: center; }
@media (max-width: 420px) { .body { padding: .85rem; } .head { padding: .75rem .85rem; } }
@media (prefers-reduced-motion: no-preference) { .card, .slot, .day { transition: border-color .12s, background .12s; } }
`;

  let sharedSheet = null;
  function applyStyles(root) {
    // Oluşturulmuş stil sayfası, sayfanın CSP'sinde 'unsafe-inline' olmasa da çalışır.
    try {
      if ('adoptedStyleSheets' in Document.prototype && 'replaceSync' in CSSStyleSheet.prototype) {
        if (!sharedSheet) { sharedSheet = new CSSStyleSheet(); sharedSheet.replaceSync(CSS); }
        root.adoptedStyleSheets = [sharedSheet];
        return;
      }
    } catch { /* eski tarayıcı: <style> ile devam */ }
    const style = document.createElement('style');
    style.textContent = CSS;
    root.append(style);
  }

  // ------------------------------------------------------------------ Yardımcılar

  function h(tag, attrs, ...children) {
    const el = document.createElement(tag);
    for (const [k, v] of Object.entries(attrs || {})) {
      if (v == null || v === false) continue;
      if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2).toLowerCase(), v);
      else if (k === 'class') el.className = v;
      else if (k === 'value') el.value = v;
      else if (k === 'checked') el.checked = !!v;
      else el.setAttribute(k, v === true ? '' : String(v));
    }
    for (const c of children.flat(Infinity)) {
      if (c == null || c === false) continue;
      el.append(c instanceof Node ? c : document.createTextNode(String(c)));
    }
    return el;
  }

  /** Element.append null'ı "null" metni olarak ekler; bu yardımcı boş değerleri atlar. */
  function add(el, ...children) {
    for (const c of children.flat(Infinity)) if (c != null && c !== false) el.append(c);
    return el;
  }

  const pad = n => String(n).padStart(2, '0');
  const ymd = (y, m, d) => `${y}-${pad(m)}-${pad(d)}`;
  const parseYmd = s => { const [y, m, d] = s.split('-').map(Number); return { y, m, d }; };
  const utcDate = s => { const { y, m, d } = parseYmd(s); return new Date(Date.UTC(y, m - 1, d)); };
  const addDays = (s, n) => { const d = utcDate(s); d.setUTCDate(d.getUTCDate() + n); return d.toISOString().slice(0, 10); };
  const timeOf = iso => iso.slice(11, 16);
  const minutesOf = iso => Number(iso.slice(11, 13)) * 60 + Number(iso.slice(14, 16));

  /** İşletmenin saat dilimindeki bugün (YYYY-MM-DD). */
  function todayIn(timeZone) {
    try {
      const p = Object.fromEntries(new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' })
        .formatToParts(new Date()).map(x => [x.type, x.value]));
      return `${p.year}-${p.month}-${p.day}`;
    } catch {
      const n = new Date();
      return ymd(n.getFullYear(), n.getMonth() + 1, n.getDate());
    }
  }

  /** WCAG göreli parlaklık; ana renk üzerinde beyaz mı koyu mu yazı okunur (≥ 4.5:1)? */
  function luminance(hex) {
    const v = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255)
      .map(c => c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4);
    return 0.2126 * v[0] + 0.7152 * v[1] + 0.0722 * v[2];
  }
  const contrast = (a, b) => (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);

  function icsEscape(s) { return String(s ?? '').replace(/\\/g, '\\\\').replace(/[;,]/g, m => `\\${m}`).replace(/\r?\n/g, '\\n'); }

  // ------------------------------------------------------------------ Bileşen

  class OpenSlotBooking extends HTMLElement {
    constructor() {
      super();
      this.root = this.attachShadow({ mode: 'open' });
      applyStyles(this.root);
      this.wrap = h('div', { class: 'box', part: 'container' });
      this.live = h('div', { class: 'sr', 'aria-live': 'polite' });
      this.root.append(this.wrap, this.live);
      this.state = null;
    }

    connectedCallback() {
      if (this.state) return;
      this.state = { step: 'loading' };
      this.load();
    }

    get t() { return T[(this.getAttribute('lang') || 'tr').toLowerCase().startsWith('en') ? 'en' : 'tr']; }
    get slug() { return (this.getAttribute('tenant') || '').trim(); }
    get apiBase() { return (this.getAttribute('api') || this.dataset.api || SCRIPT_ORIGIN).replace(/\/+$/, ''); }

    async api(path, { method = 'GET', body } = {}) {
      let res;
      try {
        res = await fetch(`${this.apiBase}/api/t/${encodeURIComponent(this.slug)}${path}`, {
          method,
          headers: body ? { 'Content-Type': 'application/json', Accept: 'application/json' } : { Accept: 'application/json' },
          body: body ? JSON.stringify(body) : undefined,
          credentials: 'omit'
        });
      } catch {
        throw Object.assign(new Error(this.t.network), { status: 0 });
      }
      const data = res.status === 204 ? null : await res.json().catch(() => null);
      if (!res.ok) {
        const message = res.status === 429 ? this.t.rateLimited : (data?.error || `${res.status}`);
        throw Object.assign(new Error(message), { status: res.status, data });
      }
      return data;
    }

    // ---------------------------------------------------------------- Yükleme

    async load() {
      this.show('loading');
      try {
        const cfg = await this.api('/widget');
        this.cfg = cfg;
        this.applyBrand(cfg.primaryColor);
        this.today = todayIn(cfg.timeZone);
        if (cfg.services.length === 1) {
          this.pickService(cfg.services[0], { skipped: true });
        } else {
          this.show('service');
        }
      } catch (ex) {
        this.cfg = null;
        this.renderFatal(ex.message);
      }
    }

    applyBrand(color) {
      if (!/^#[0-9a-f]{6}$/i.test(color || '')) return;
      const lum = luminance(color);
      const box = this.wrap;
      box.style.setProperty('--os-primary', color);
      // Ana renk üzerindeki yazı: beyaz okunmuyorsa koyu.
      box.style.setProperty('--os-on-primary', contrast(lum, 1) >= 4.5 ? '#ffffff' : '#111827');
      // Beyaz zemin üzerinde vurgu/bağlantı rengi: yeterli kontrast yoksa koyu gri.
      box.style.setProperty('--os-accent', contrast(lum, 1) >= 4.5 ? color : '#1f2937');
    }

    // ---------------------------------------------------------------- Adımlar

    steps() {
      const s = this.state;
      const list = [];
      if (this.cfg.services.length > 1) list.push('service');
      if (s.service?.resourceChoice) list.push('resource');
      list.push('date', 'time', 'info');
      return list;
    }

    show(step, extra = {}) {
      Object.assign(this.state, { step, error: null, info: null }, extra);
      this.render();
    }

    pickService(service, { skipped = false } = {}) {
      Object.assign(this.state, { service, resourceId: null, date: null, slot: null, serviceSkipped: skipped });
      this.state.month = this.today.slice(0, 7);
      this.show(service.resourceChoice ? 'resource' : 'date');
    }

    back() {
      const order = this.steps();
      const i = order.indexOf(this.state.step);
      if (i > 0) this.show(order[i - 1]);
      else this.show(this.cfg.services.length > 1 ? 'service' : 'date');
    }

    // ---------------------------------------------------------------- Çizim

    render() {
      const s = this.state;
      const t = this.t;
      const cfg = this.cfg;
      const head = h('div', { class: 'head' },
        cfg?.logoUrl && /^https:\/\//i.test(cfg.logoUrl) ? h('img', { class: 'logo', src: cfg.logoUrl, alt: '' }) : null,
        h('span', { class: 'biz' }, cfg?.name ?? 'OpenSlot'),
        this.stepLabel());
      const body = h('div', { class: 'body' });
      this.wrap.replaceChildren(head, body);

      if (s.step === 'loading') { add(body, h('p', { class: 'spinner', role: 'status' }, t.loading)); return; }

      if (s.error) add(body, h('div', { class: 'alert alert-error', role: 'alert' }, s.error));
      if (s.info) add(body, h('div', { class: 'alert alert-info', role: 'status' }, s.info));

      const view = {
        service: () => this.viewService(body),
        resource: () => this.viewResource(body),
        date: () => this.viewDate(body),
        time: () => this.viewTime(body),
        info: () => this.viewInfo(body),
        done: () => this.viewDone(body),
        manage: () => this.viewManage(body)
      }[s.step];
      view?.();

      // Yeni adımın başlığına odaklan: ekran okuyucu ve klavye kullanıcısı nerede olduğunu bilsin.
      const title = body.querySelector('h2');
      if (title && this.isConnected && this.focusOnRender) title.focus({ preventScroll: false });
      this.focusOnRender = true;
    }

    stepLabel() {
      const s = this.state;
      if (!this.cfg || !['service', 'resource', 'date', 'time', 'info'].includes(s.step)) return null;
      const order = this.steps();
      return h('span', { class: 'step' }, this.t.stepOf(order.indexOf(s.step) + 1, order.length));
    }

    title(text) { return h('h2', { tabindex: '-1' }, text); }

    backBar() {
      const order = this.steps();
      if (order.indexOf(this.state.step) <= 0 && this.state.step !== 'manage') return null;
      return h('div', { class: 'backbar' },
        h('button', { class: 'back', type: 'button', onClick: () => this.state.step === 'manage' ? this.restart() : this.back() }, `‹ ${this.t.back}`));
    }

    renderFatal(message) {
      const t = this.t;
      this.wrap.replaceChildren(h('div', { class: 'body' },
        h('div', { class: 'alert alert-error', role: 'alert' }, `${t.loadError} ${message || ''}`),
        h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => this.load() }, t.retry)));
    }

    money(v) {
      try { return new Intl.NumberFormat(this.t.locale, { style: 'currency', currency: this.cfg.currency }).format(v); }
      catch { return `${v} ${this.cfg.currency}`; }
    }

    duration(min) {
      const u = this.t.duration;
      const d = Math.floor(min / 1440), hh = Math.floor((min % 1440) / 60), mm = min % 60;
      return [d && `${d} ${u.d}`, hh && `${hh} ${u.h}`, mm && `${mm} ${u.m}`].filter(Boolean).join(' ') || `0 ${u.m}`;
    }

    fmtDate(dateStr, opts = { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }) {
      return new Intl.DateTimeFormat(this.t.locale, { ...opts, timeZone: 'UTC' }).format(utcDate(dateStr));
    }

    // 1) Hizmet
    viewService(body) {
      const t = this.t;
      add(body, this.title(t.chooseService));
      if (!this.cfg.services.length) { add(body, h('p', { class: 'muted' }, t.noServices)); }
      add(body, h('div', { class: 'list' }, this.cfg.services.map(sv => h('button', {
        class: 'card', type: 'button', onClick: () => this.pickService(sv)
      },
        h('strong', {}, sv.name),
        h('span', { class: 'meta' }, h('span', {}, t.minutes(sv.durationMinutes)), sv.price != null ? h('span', {}, this.money(sv.price)) : null),
        sv.description ? h('span', { class: 'desc' }, sv.description) : null))));
      add(body, h('div', { class: 'foot' }, h('button', { class: 'link', type: 'button', onClick: () => this.show('manage') }, t.haveCode)));
    }

    // 2) Kaynak (isteğe bağlı)
    viewResource(body) {
      const t = this.t;
      const choice = this.state.service.resourceChoice;
      add(body, this.backBar(), this.title(t.chooseResource(choice.typeName)));
      const pick = id => { this.state.resourceId = id; this.state.date = null; this.show('date'); };
      add(body, h('div', { class: 'list' },
        h('button', { class: 'card', type: 'button', 'aria-pressed': String(this.state.resourceId == null), onClick: () => pick(null) },
          h('strong', {}, t.anyResource), h('span', { class: 'desc' }, t.anyResourceHint)),
        choice.resources.map(r => h('button', {
          class: 'card', type: 'button', 'aria-pressed': String(this.state.resourceId === r.id), onClick: () => pick(r.id)
        }, h('strong', {}, r.name), r.description ? h('span', { class: 'desc' }, r.description) : null))));
    }

    maxDate() {
      const days = this.state.service.maxAdvanceDays ?? 180;
      return addDays(this.today, days);
    }

    // 3) Tarih: aylık takvim; boş yeri olmayan günler soluk.
    viewDate(body) {
      const t = this.t;
      const s = this.state;
      const { y, m } = parseYmd(`${s.month}-01`);
      const first = ymd(y, m, 1);
      const daysInMonth = new Date(Date.UTC(y, m, 0)).getUTCDate();
      const last = ymd(y, m, daysInMonth);
      const max = this.maxDate();
      const prevAllowed = first > this.today;
      const nextAllowed = addDays(last, 1) <= max;
      const monthName = new Intl.DateTimeFormat(t.locale, { month: 'long', year: 'numeric', timeZone: 'UTC' }).format(utcDate(first));

      const go = delta => {
        const d = utcDate(first);
        d.setUTCMonth(d.getUTCMonth() + delta);
        s.month = d.toISOString().slice(0, 7);
        this.focusOnRender = false;
        this.render();
        this.root.querySelector(delta < 0 ? '.nav-prev' : '.nav-next')?.focus();
      };

      add(body, this.backBar(), this.title(t.chooseDate),
        h('div', { class: 'cal-head' },
          h('button', { class: 'nav nav-prev', type: 'button', 'aria-label': t.prevMonth, disabled: !prevAllowed, onClick: () => go(-1) }, '‹'),
          h('strong', { 'aria-live': 'polite' }, monthName),
          h('button', { class: 'nav nav-next', type: 'button', 'aria-label': t.nextMonth, disabled: !nextAllowed, onClick: () => go(1) }, '›')));

      const grid = h('div', { class: 'grid', role: 'group', 'aria-label': monthName });
      // Pazartesi ile başlayan hafta başlıkları
      const fmtDow = new Intl.DateTimeFormat(t.locale, { weekday: 'short', timeZone: 'UTC' });
      for (let i = 0; i < 7; i++) grid.append(h('div', { class: 'dow', 'aria-hidden': 'true' }, fmtDow.format(new Date(Date.UTC(2024, 0, 1 + i)))));
      const offset = (utcDate(first).getUTCDay() + 6) % 7;
      for (let i = 0; i < offset; i++) grid.append(h('span', { class: 'day blank', 'aria-hidden': 'true' }));

      const buttons = [];
      for (let d = 1; d <= daysInMonth; d++) {
        const date = ymd(y, m, d);
        const inRange = date >= this.today && date <= max;
        const b = h('button', {
          class: `day${date === this.today ? ' today' : ''}`, type: 'button', disabled: true,
          'aria-label': this.fmtDate(date), onClick: () => { s.date = date; this.show('time'); }
        }, String(d));
        b.dataset.date = date;
        b.dataset.inRange = inRange ? '1' : '';
        buttons.push(b);
        grid.append(b);
      }
      const status = h('p', { class: 'muted', role: 'status' }, t.loading);
      add(body, grid, status);

      // Ayın uygun aralığı için boş günleri sor.
      const from = first < this.today ? this.today : first;
      const to = last > max ? max : last;
      if (from > to) { status.textContent = t.noDaysInMonth; return; }
      const req = (this.dateReq = (this.dateReq || 0) + 1);
      const rid = s.resourceId != null ? `&resourceId=${s.resourceId}` : '';
      this.api(`/services/${s.service.id}/available-days?from=${from}&to=${to}${rid}`).then(days => {
        if (req !== this.dateReq || s.step !== 'date') return;
        const open = new Set(days);
        for (const b of buttons) {
          const ok = b.dataset.inRange && open.has(b.dataset.date);
          b.disabled = !ok;
          if (!ok && b.dataset.inRange) b.setAttribute('aria-label', `${this.fmtDate(b.dataset.date)} (${t.dayFull})`);
        }
        status.textContent = open.size ? '' : t.noDaysInMonth;
        if (!open.size && nextAllowed) add(status, ' ', h('button', { class: 'link', type: 'button', onClick: () => go(1) }, t.nextMonth + ' ›'));
      }).catch(ex => {
        if (req === this.dateReq) { status.className = 'alert alert-error'; status.textContent = ex.message; }
      });
    }

    // 4) Saat: sabah / öğleden sonra / akşam
    viewTime(body) {
      const t = this.t;
      const s = this.state;
      add(body, this.backBar(), this.title(t.chooseTime), h('p', { class: 'muted' }, this.fmtDate(s.date)));
      const box = h('div', {}, h('p', { class: 'spinner', role: 'status' }, t.loading));
      add(body, box);
      const rid = s.resourceId != null ? `&resourceId=${s.resourceId}` : '';
      const req = (this.timeReq = (this.timeReq || 0) + 1);
      this.api(`/services/${s.service.id}/availability?date=${s.date}${rid}`).then(slots => {
        if (req !== this.timeReq || s.step !== 'time') return;
        if (!slots.length) { box.replaceChildren(h('p', { class: 'muted' }, t.noSlots)); return; }
        const groups = [[t.morning, x => x < 720], [t.afternoon, x => x >= 720 && x < 1020], [t.evening, x => x >= 1020]];
        box.replaceChildren(...groups.map(([label, test]) => {
          const items = slots.filter(sl => test(minutesOf(sl.start)));
          if (!items.length) return null;
          const id = `g-${label.length}-${items.length}-${minutesOf(items[0].start)}`;
          return h('div', { class: 'group', role: 'group', 'aria-labelledby': id },
            h('h3', { id }, label),
            h('div', { class: 'slots' }, items.map(sl => h('button', {
              class: 'slot', type: 'button', onClick: () => { s.slot = sl; this.show('info'); }
            }, timeOf(sl.start)))));
        }).filter(Boolean));
      }).catch(ex => {
        if (req === this.timeReq) box.replaceChildren(h('div', { class: 'alert alert-error', role: 'alert' }, ex.message));
      });
    }

    summary() {
      const t = this.t;
      const s = this.state;
      const resName = s.resourceId != null ? s.service.resourceChoice?.resources.find(r => r.id === s.resourceId)?.name : null;
      return h('dl', { class: 'summary' },
        h('dt', {}, t.service), h('dd', {}, s.service.name),
        h('dt', {}, t.date), h('dd', {}, this.fmtDate(s.date)),
        h('dt', {}, t.time), h('dd', {}, `${timeOf(s.slot.start)} – ${timeOf(s.slot.end)}`),
        resName ? [h('dt', {}, t.with), h('dd', {}, resName)] : null);
    }

    // 5) Bilgiler + KVKK onayı (KVK-01)
    viewInfo(body) {
      const t = this.t;
      const s = this.state;
      const form = s.form || (s.form = { name: '', phone: '', note: '' });
      const name = h('input', { type: 'text', id: 'os-name', autocomplete: 'name', maxlength: 200, required: true, value: form.name });
      const phone = h('input', { type: 'tel', id: 'os-phone', autocomplete: 'tel', inputmode: 'tel', maxlength: 30, required: true, value: form.phone });
      const note = h('textarea', { id: 'os-note', maxlength: 1000, rows: 2 }, form.note);
      const consent = h('input', { type: 'checkbox', id: 'os-consent', required: true });
      const err = h('div', { class: 'alert alert-error', role: 'alert', hidden: true });
      const submit = h('button', { class: 'btn btn-primary', type: 'submit' }, t.confirm);
      const noticeText = this.cfg.privacyNotice || t.defaultNotice(this.cfg.name);
      for (const [el, key] of [[name, 'name'], [phone, 'phone'], [note, 'note']]) el.addEventListener('input', () => { form[key] = el.value; });

      const formEl = h('form', { novalidate: true, onSubmit: async e => {
        e.preventDefault();
        err.hidden = true;
        if (!name.value.trim() || !phone.value.trim()) { err.textContent = t.required; err.hidden = false; (name.value.trim() ? phone : name).focus(); return; }
        if (!consent.checked) { err.textContent = t.consentRequired; err.hidden = false; consent.focus(); return; }
        submit.disabled = true;
        submit.setAttribute('aria-busy', 'true');
        try {
          const booking = await this.api('/bookings', { method: 'POST', body: {
            serviceId: s.service.id,
            start: s.slot.start,
            customerName: name.value.trim(),
            customerPhone: phone.value.trim(),
            note: note.value.trim() || null,
            preferredResourceIds: s.resourceId != null ? [s.resourceId] : null,
            consentVersion: this.cfg.privacyNoticeVersion
          } });
          s.booking = { ...booking, phone: phone.value.trim(), name: name.value.trim() };
          s.form = null;
          this.show('done');
          this.announce(t.doneTitle);
        } catch (ex) {
          submit.disabled = false;
          submit.removeAttribute('aria-busy');
          if (ex.status === 409) {
            // Yarış durumu: saat bu arada alındı. Güncel boş saatleri göster.
            this.show('time', { info: t.slotTaken });
          } else if (ex.data?.code === 'consent_required') {
            // Aydınlatma metni bu arada güncellendi: yeni metni al, tekrar onaylat.
            try { this.cfg = await this.api('/widget'); } catch { /* mevcut metinle devam */ }
            this.show('info', { info: t.noticeChanged });
          } else {
            err.textContent = ex.message;
            err.hidden = false;
          }
        }
      } },
        this.summary(),
        h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-name' }, t.name), name),
        h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-phone' }, t.phone), phone),
        h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-note' }, t.note), note),
        h('div', { class: 'f', id: 'os-notice-title' }, t.privacyTitle),
        h('div', { class: 'notice', tabindex: '0', role: 'region', 'aria-labelledby': 'os-notice-title' }, noticeText),
        h('label', { class: 'check' }, consent, h('span', {}, t.consent)),
        err, submit);
      add(body, this.backBar(), this.title(t.yourInfo), formEl);
    }

    // 6) Onay: kod, özet, .ics, yönet/iptal
    viewDone(body) {
      const t = this.t;
      const s = this.state;
      const b = s.booking;
      const cancelNotice = s.service.cancelNoticeMinutes;
      add(body, 
        h('div', { class: 'alert alert-ok', role: 'status' }, `✓ ${t.doneTitle}`),
        this.title(t.codeLabel),
        h('div', { class: 'code', 'aria-label': `${t.codeLabel}: ${b.code.split('').join(' ')}` }, b.code),
        h('p', { class: 'muted' }, t.codeHint),
        this.summary(),
        cancelNotice > 0 ? h('p', { class: 'muted' }, t.cancelPolicy(this.duration(cancelNotice))) : null,
        h('div', { class: 'actions' },
          this.icsLink(),
          h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => this.show('manage', { lookup: { code: b.code, phone: b.phone } }) }, t.manage),
          h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => this.restart() }, t.newBooking)),
        this.contactInfo());
    }

    icsLink() {
      const s = this.state;
      const b = s.booking;
      const cfg = this.cfg;
      const stamp = new Date().toISOString().replace(/[-:]/g, '').replace(/\.\d+Z$/, 'Z');
      const local = iso => iso.slice(0, 19).replace(/[-:]/g, '');
      const tz = cfg.timeZone;
      const lines = [
        'BEGIN:VCALENDAR', 'VERSION:2.0', 'PRODID:-//OpenSlot//Booking//TR', 'CALSCALE:GREGORIAN', 'METHOD:PUBLISH',
        'BEGIN:VEVENT',
        `UID:${b.code}-${cfg.slug}@openslot`,
        `DTSTAMP:${stamp}`,
        `DTSTART;TZID=${tz}:${local(b.start)}`,
        `DTEND;TZID=${tz}:${local(b.end)}`,
        `SUMMARY:${icsEscape(`${s.service.name} – ${cfg.name}`)}`,
        `DESCRIPTION:${icsEscape(`${this.t.codeLabel}: ${b.code}`)}`,
        cfg.address ? `LOCATION:${icsEscape(cfg.address)}` : null,
        'END:VEVENT', 'END:VCALENDAR'
      ].filter(Boolean);
      const blob = new Blob([lines.join('\r\n') + '\r\n'], { type: 'text/calendar;charset=utf-8' });
      if (this.icsUrl) URL.revokeObjectURL(this.icsUrl);
      this.icsUrl = URL.createObjectURL(blob);
      return h('a', { class: 'btn btn-primary', href: this.icsUrl, download: `rezervasyon-${b.code}.ics` }, this.t.addToCalendar);
    }

    contactInfo() {
      const c = this.cfg;
      const parts = [c.contactPhone, c.contactEmail, c.address].filter(Boolean);
      return parts.length ? h('p', { class: 'contact' }, `${this.t.contact}: ${parts.join(' · ')}`) : null;
    }

    restart() {
      this.state = { step: 'loading' };
      if (this.cfg.services.length === 1) this.pickService(this.cfg.services[0], { skipped: true });
      else this.show('service');
    }

    // Rezervasyonu yönet (REZ-09): kod + telefon → görüntüle / iptal et
    viewManage(body) {
      const t = this.t;
      const s = this.state;
      const lookup = s.lookup || (s.lookup = { code: '', phone: '' });
      const code = h('input', { type: 'text', id: 'os-code', autocomplete: 'off', autocapitalize: 'characters', spellcheck: 'false', maxlength: 12, value: lookup.code });
      const phone = h('input', { type: 'tel', id: 'os-mphone', autocomplete: 'tel', inputmode: 'tel', maxlength: 30, value: lookup.phone });
      const result = h('div', { 'aria-live': 'polite' });
      const findBtn = h('button', { class: 'btn btn-primary', type: 'submit' }, t.find);

      const find = async () => {
        lookup.code = code.value.trim();
        lookup.phone = phone.value.trim();
        if (!lookup.code || !lookup.phone) return;
        findBtn.disabled = true;
        try {
          const b = await this.api('/bookings/lookup', { method: 'POST', body: { code: lookup.code, customerPhone: lookup.phone } });
          result.replaceChildren(this.bookingCard(b, lookup));
        } catch (ex) {
          result.replaceChildren(h('div', { class: 'alert alert-error', role: 'alert' }, ex.status === 404 ? t.notFound : ex.message));
        } finally {
          findBtn.disabled = false;
        }
      };

      add(body, this.backBar(), this.title(t.manageTitle),
        h('form', { novalidate: true, onSubmit: e => { e.preventDefault(); find(); } },
          h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-code' }, t.code), code),
          h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-mphone' }, t.phone), phone),
          findBtn),
        result);
      if (lookup.code && lookup.phone) find();
    }

    bookingCard(b, lookup) {
      const t = this.t;
      const date = b.start.slice(0, 10);
      const box = h('div', {},
        h('dl', { class: 'summary' },
          h('dt', {}, t.code), h('dd', {}, b.code),
          h('dt', {}, t.service), h('dd', {}, b.serviceName),
          h('dt', {}, t.date), h('dd', {}, this.fmtDate(date)),
          h('dt', {}, t.time), h('dd', {}, `${timeOf(b.start)} – ${timeOf(b.end)}`),
          b.resources.length ? [h('dt', {}, t.with), h('dd', {}, b.resources.join(', '))] : null,
          h('dt', {}, t.statusLabel), h('dd', {}, t.status[b.status] ?? b.status)));

      if (b.status === 'Confirmed' && b.canCancel) {
        const cancel = h('button', { class: 'btn btn-danger', type: 'button' }, t.cancel);
        cancel.addEventListener('click', async () => {
          if (!cancel.dataset.confirm) { cancel.dataset.confirm = '1'; cancel.textContent = t.cancelConfirm; return; }
          cancel.disabled = true;
          try {
            await this.api('/bookings/customer-cancel', { method: 'POST', body: { code: lookup.code, customerPhone: lookup.phone } });
            box.replaceChildren(h('div', { class: 'alert alert-ok', role: 'status' }, t.cancelled));
            this.announce(t.cancelled);
          } catch (ex) {
            cancel.disabled = false;
            add(box, h('div', { class: 'alert alert-error', role: 'alert' }, ex.status === 409 ? t.tooLate : ex.message));
          }
        });
        add(box, h('div', { class: 'actions' }, cancel));
      } else if (b.status === 'Confirmed') {
        add(box, h('div', { class: 'alert alert-info' }, t.tooLate), this.contactInfo());
      }
      return box;
    }

    announce(text) { this.live.textContent = ''; setTimeout(() => { this.live.textContent = text; }, 50); }
  }

  if (!customElements.get('openslot-booking')) customElements.define('openslot-booking', OpenSlotBooking);

  // Tek satırlık kullanım: <script ... data-tenant="..."> etiketinin hemen ardına widget eklenir.
  if (SCRIPT?.dataset.tenant) {
    const el = document.createElement('openslot-booking');
    el.setAttribute('tenant', SCRIPT.dataset.tenant);
    if (SCRIPT.dataset.lang) el.setAttribute('lang', SCRIPT.dataset.lang);
    el.setAttribute('api', SCRIPT_ORIGIN);
    const target = SCRIPT.dataset.target ? document.querySelector(SCRIPT.dataset.target) : null;
    if (target) target.append(el);
    else if (SCRIPT.parentNode && SCRIPT.parentNode !== document.head) SCRIPT.after(el);
    else document.addEventListener('DOMContentLoaded', () => document.add(body, el), { once: true });
  }
})();
