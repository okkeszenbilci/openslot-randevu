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
      dayFullWaitlist: 'dolu, bekleme listesine yazılabilirsiniz',
      fullDaysHint: 'Çizgili günler dolu: birine dokunup bekleme listesine yazılabilirsiniz.',
      waitlistTitle: 'Bekleme listesi',
      waitlistIntro: d => `${d} dolu. Bu gün için bir iptal olursa size mesaj göndereceğiz; ilk rezervasyon yapan alır.`,
      waitlistJoin: 'Bekleme listesine yazıl',
      waitlistDone: n => `Bekleme listesine yazıldınız${n > 1 ? ` (sırada ${n}. kişisiniz)` : ''}. Yer açılırsa size haber vereceğiz.`,
      waitlistHasSlots: 'Bu gün için boş saat açıldı; hemen rezervasyon yapabilirsiniz.',
      waitlistConsent: 'Aydınlatma metnini okudum; yer açıldığında bilgilendirilmem için verilerimin işlenmesine açık rıza veriyorum.',
      chooseTime: 'Saat seçin',
      morning: 'Sabah',
      afternoon: 'Öğleden sonra',
      evening: 'Akşam',
      noSlots: 'Bu günde boş saat kalmadı. Başka bir gün seçin.',
      yourInfo: 'Bilgileriniz',
      name: 'Ad soyad',
      phone: 'Telefon',
      email: 'E-posta (isteğe bağlı)',
      emailHint: 'Onay ve hatırlatma e-postası için.',
      invalidEmail: 'Geçerli bir e-posta adresi girin.',
      emailSent: email => `Onay e-postası ${email} adresine gönderilecek.`,
      note: 'Not (isteğe bağlı)',
      privacyTitle: 'Kişisel verilerin işlenmesi hakkında aydınlatma metni',
      consent: 'Aydınlatma metnini okudum; kişisel verilerimin rezervasyon amacıyla işlenmesine açık rıza veriyorum.',
      defaultNotice: biz => `${biz} olarak, rezervasyonunuzu oluşturmak, yönetmek ve randevunuzla ilgili sizinle iletişim kurmak amacıyla adınızı, telefon numaranızı, isteğe bağlı e-posta adresinizi ve notunuzu işliyoruz. Bu bilgiler yalnızca bu amaçla kullanılır ve üçüncü kişilerle paylaşılmaz. Kişisel verilerinizin silinmesini veya düzeltilmesini işletmeden talep edebilirsiniz.`,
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
      status: { Confirmed: 'Onaylı', Cancelled: 'İptal edildi', Completed: 'Tamamlandı', NoShow: 'Gelinmedi', Pending: 'Onay bekliyor' },
      pendingTitle: 'Talebiniz alındı, işletmenin onayı bekleniyor',
      pendingText: 'Saatiniz sizin için ayrıldı. İşletme onayladığında bilgilendirileceksiniz; durumu kodunuzla buradan da görebilirsiniz.',
      approvalNote: 'Bu hizmet işletmenin onayıyla kesinleşir.',
      cancel: 'Rezervasyonu iptal et',
      cancelConfirm: 'Emin misiniz? İptal et',
      cancelled: 'Rezervasyonunuz iptal edildi.',
      tooLate: 'İptal süresi geçti. Lütfen işletmeyle iletişime geçin.',
      blocked: 'Bu telefon numarasıyla çevrimiçi rezervasyon yapılamıyor. Lütfen işletmeyle iletişime geçin.',
      contact: 'İletişim',
      service: 'Hizmet',
      date: 'Tarih',
      time: 'Saat',
      with: 'Kaynak',
      suspended: 'Bu işletme şu anda çevrim içi rezervasyon kabul etmiyor.',
      reschedule: 'Saati değiştir',
      rescheduleTitle: 'Yeni tarih ve saat',
      rescheduleConfirm: time => `${time} olarak değiştir`,
      rescheduleSame: 'Bu zaten mevcut saatiniz.',
      rescheduled: 'Rezervasyon saatiniz değiştirildi. Kodunuz aynı kaldı.',
      rescheduleTaken: 'Bu saat az önce doldu. Lütfen başka bir saat seçin.',
      closeReschedule: 'Vazgeç',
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
      dayFullWaitlist: 'full, you can join the waiting list',
      fullDaysHint: 'Striped days are full: tap one to join the waiting list.',
      waitlistTitle: 'Waiting list',
      waitlistIntro: d => `${d} is full. If someone cancels, we will message you; the first to book gets the spot.`,
      waitlistJoin: 'Join the waiting list',
      waitlistDone: n => `You are on the waiting list${n > 1 ? ` (number ${n} in line)` : ''}. We will let you know if a spot opens.`,
      waitlistHasSlots: 'A time has opened up for this day; you can book right away.',
      waitlistConsent: 'I have read the privacy notice and consent to the processing of my data to be notified when a spot opens.',
      chooseTime: 'Choose a time',
      morning: 'Morning',
      afternoon: 'Afternoon',
      evening: 'Evening',
      noSlots: 'No times left on this day. Please choose another day.',
      yourInfo: 'Your details',
      name: 'Full name',
      phone: 'Phone',
      email: 'Email (optional)',
      emailHint: 'For confirmation and reminder emails.',
      invalidEmail: 'Please enter a valid email address.',
      emailSent: email => `A confirmation email will be sent to ${email}.`,
      note: 'Note (optional)',
      privacyTitle: 'Privacy notice',
      consent: 'I have read the privacy notice and consent to the processing of my personal data for this booking.',
      defaultNotice: biz => `${biz} processes your name, phone number, optional email address and note to create and manage your booking and to contact you about your appointment. This information is used only for this purpose and is not shared with third parties. You can ask the business to correct or delete your personal data.`,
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
      status: { Confirmed: 'Confirmed', Cancelled: 'Cancelled', Completed: 'Completed', NoShow: 'Missed', Pending: 'Awaiting approval' },
      pendingTitle: 'Request received, awaiting approval',
      pendingText: 'Your time is held for you. You will be notified once the business approves; you can also check the status here with your code.',
      approvalNote: 'This service is confirmed after the business approves it.',
      cancel: 'Cancel booking',
      cancelConfirm: 'Are you sure? Cancel',
      cancelled: 'Your booking has been cancelled.',
      tooLate: 'The cancellation period has passed. Please contact the business.',
      blocked: 'Online booking is not available for this phone number. Please contact the business.',
      contact: 'Contact',
      service: 'Service',
      date: 'Date',
      time: 'Time',
      with: 'With',
      suspended: 'This business is not accepting online bookings at the moment.',
      reschedule: 'Change time',
      rescheduleTitle: 'New date and time',
      rescheduleConfirm: time => `Change to ${time}`,
      rescheduleSame: 'This is already your current time.',
      rescheduled: 'Your booking time has been changed. Your code stays the same.',
      rescheduleTaken: 'This time was just taken. Please choose another time.',
      closeReschedule: 'Cancel',
      duration: { d: 'd', h: 'h', m: 'min' }
    }
  };

  // ------------------------------------------------------------------ Stiller (WİD-03, WİD-05)

  const CSS = `
:host { all: initial; display: block; font-family: system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif;
  font-size: 15px; line-height: 1.45; color: #1e1b3a; --os-primary: #7c3aed; --os-on-primary: #fff; --os-accent: #7c3aed; }
:host([hidden]) { display: none; }
[hidden] { display: none !important; }
.reschedule { margin-top: 1rem; padding-top: .9rem; border-top: 1px solid var(--os-line); }
.reschedule h3 { margin: 0 0 .6rem; font-size: 1rem; }
.reschedule .slots { margin: .6rem 0; }
.slot[aria-pressed="true"] { background: var(--os-primary); color: var(--os-on-primary); border-color: transparent; }
.slot:disabled { opacity: .45; cursor: not-allowed; text-decoration: line-through; }
*, *::before, *::after { box-sizing: border-box; }
.box, .box * { font-family: system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif; letter-spacing: normal;
  text-transform: none; }
.box {
  --os-tint: color-mix(in srgb, var(--os-primary) 10%, #fff);
  --os-tint-2: color-mix(in srgb, var(--os-primary) 22%, #fff);
  --os-line: color-mix(in srgb, var(--os-primary) 18%, #e7e5f0);
  --os-primary-2: var(--os-primary);
  color: #1e1b3a; font-size: 15px; line-height: 1.45; text-align: left;
  max-width: 520px; margin: 0 auto; background: #fff; border-radius: 22px; overflow: hidden;
  box-shadow: 0 2px 6px rgb(30 27 58 / 6%), 0 18px 40px color-mix(in srgb, var(--os-primary) 22%, transparent);
  border: 1px solid var(--os-line);
}
.head {
  display: flex; align-items: center; gap: .75rem; padding: 1.05rem 1.25rem; color: var(--os-on-primary);
  background: linear-gradient(125deg, var(--os-primary) 0%, var(--os-primary-2) 100%);
  position: relative;
}
.head::after { content: ""; position: absolute; right: -30px; top: -40px; width: 130px; height: 130px; border-radius: 50%;
  background: rgb(255 255 255 / 12%); pointer-events: none; }
.logo { max-height: 40px; max-width: 120px; object-fit: contain; background: #fff; border-radius: 10px; padding: 3px; }
.biz { font-weight: 800; font-size: 1.12rem; letter-spacing: -.01em !important; }
.step { margin-left: auto; font-size: .78rem; font-weight: 700; white-space: nowrap; padding: .2rem .65rem; border-radius: 999px;
  background: rgb(255 255 255 / 22%); position: relative; z-index: 1; }
.progress { height: 5px; background: var(--os-tint); }
.progress-fill { display: block; height: 100%; border-radius: 0 999px 999px 0;
  background: linear-gradient(90deg, var(--os-primary), var(--os-primary-2)); }
.body { padding: 1.15rem 1.25rem 1.35rem; }
h2 { font-size: 1.2rem; font-weight: 800; margin: 0 0 .9rem; outline: none; letter-spacing: -.01em !important; }
p { margin: 0 0 .75rem; }
.muted { color: #5f5a7d; font-size: .9rem; }
button { font: inherit; cursor: pointer; }
button:disabled { cursor: not-allowed; }
:focus-visible { outline: 3px solid #f59e0b; outline-offset: 2px; }
.list { display: grid; gap: .6rem; }
.card { display: block; width: 100%; text-align: left; background: #fff; border: 1.5px solid #e7e5f0; border-radius: 16px;
  padding: .85rem 1rem .85rem 1.15rem; color: inherit; position: relative; overflow: hidden; }
.card::before { content: ""; position: absolute; left: 0; top: 0; bottom: 0; width: 5px; background: var(--os-tint-2); }
.card:hover { border-color: var(--os-accent); background: var(--os-tint); transform: translateY(-1px);
  box-shadow: 0 6px 16px color-mix(in srgb, var(--os-primary) 18%, transparent); }
.card:hover::before, .card[aria-pressed="true"]::before { background: var(--os-primary); }
.card[aria-pressed="true"] { border-color: var(--os-accent); background: var(--os-tint); }
.card strong { display: block; font-size: 1rem; }
.card .meta { display: flex; flex-wrap: wrap; gap: .4rem; font-size: .8rem; margin-top: .4rem; }
.card .meta > * { background: var(--os-tint); color: #2e2a4f; padding: .1rem .55rem; border-radius: 999px; font-weight: 700; }
.card .desc { display: block; font-size: .85rem; color: #5f5a7d; margin-top: .3rem; }
.card.has-photo { display: flex; align-items: center; gap: .85rem; }
.card .photo { width: 56px; height: 56px; flex: none; border-radius: 12px; object-fit: cover; background: #f1f0f5; }
.card-text { display: block; min-width: 0; }
.btn { display: inline-flex; align-items: center; justify-content: center; gap: .4rem; min-height: 48px; padding: .6rem 1.1rem; border-radius: 999px;
  border: 1.5px solid transparent; font-weight: 800; text-decoration: none; }
.btn-primary { color: var(--os-on-primary); width: 100%; background: linear-gradient(125deg, var(--os-primary), var(--os-primary-2));
  box-shadow: 0 6px 18px color-mix(in srgb, var(--os-primary) 35%, transparent); }
.btn-primary:hover:not(:disabled) { transform: translateY(-1px); box-shadow: 0 10px 22px color-mix(in srgb, var(--os-primary) 40%, transparent); }
.btn-ghost { background: #fff; color: #2e2a4f; border-color: var(--os-line); }
.btn-ghost:hover:not(:disabled) { background: var(--os-tint); border-color: var(--os-accent); }
.btn-danger { background: linear-gradient(125deg, #be123c, #e11d48); color: #fff; box-shadow: 0 6px 16px rgb(225 29 72 / 30%); }
.btn:disabled { opacity: .55; }
.link { background: none; border: 0; padding: .25rem 0; color: var(--os-accent); text-decoration: underline; text-underline-offset: 3px; font-weight: 700; }
.backbar { display: flex; align-items: center; gap: .5rem; margin-bottom: .4rem; }
.back { background: var(--os-tint); border: 0; padding: .3rem .8rem; color: #2e2a4f; font-weight: 700; min-height: 34px; border-radius: 999px; }
.back:hover { background: var(--os-tint-2); }
.cal-head { display: flex; align-items: center; justify-content: space-between; margin-bottom: .6rem; }
.cal-head strong { text-transform: capitalize !important; font-size: 1.05rem; }
.nav { width: 42px; height: 42px; border-radius: 50%; border: 0; background: var(--os-tint); color: #2e2a4f; font-size: 1.2rem; font-weight: 800; }
.nav:hover:not(:disabled) { background: var(--os-tint-2); }
.nav:disabled { opacity: .4; }
.grid { display: grid; grid-template-columns: repeat(7, 1fr); gap: .35rem; }
.dow { text-align: center; font-size: .72rem; color: #5f5a7d; font-weight: 800; padding: .2rem 0; }
.day { aspect-ratio: 1; min-height: 40px; border-radius: 14px; border: 1.5px solid var(--os-line); background: var(--os-tint); font-weight: 800; color: #1e1b3a; }
.day:hover:not(:disabled) { background: var(--os-primary); color: var(--os-on-primary); border-color: transparent; transform: scale(1.06); }
.day:disabled { background: transparent; color: #b4aecb; border-color: transparent; text-decoration: line-through; font-weight: 500; }
.day.blank { visibility: hidden; }
.day.full { background: repeating-linear-gradient(135deg, var(--os-tint) 0 4px, transparent 4px 8px); color: #6b6591; border-style: dashed; border-color: var(--os-line); font-weight: 600; }
.small { font-size: .85em; }
.day.today { box-shadow: inset 0 0 0 2px #f59e0b; }
.group { margin-bottom: .95rem; }
.group h3 { display: flex; align-items: center; gap: .4rem; font-size: .85rem; color: #2e2a4f; margin: 0 0 .45rem; font-weight: 800; }
.group h3::before { font-size: 1rem; }
.group.g0 h3::before { content: "🌅"; }
.group.g1 h3::before { content: "☀️"; }
.group.g2 h3::before { content: "🌙"; }
.slots { display: grid; grid-template-columns: repeat(auto-fill, minmax(78px, 1fr)); gap: .45rem; }
.slot { min-height: 46px; border-radius: 999px; border: 1.5px solid var(--os-line); background: #fff; font-weight: 800; color: #1e1b3a; }
.group.g0 .slot { background: #fff8e6; border-color: #fde4a8; }
.group.g1 .slot { background: #fff0f6; border-color: #fbcfe0; }
.group.g2 .slot { background: #eef2ff; border-color: #c7d2fe; }
.group .slot:hover { background: var(--os-primary); color: var(--os-on-primary); border-color: transparent; transform: translateY(-1px); }
.summary { background: linear-gradient(135deg, var(--os-tint), #fff); border: 1px solid var(--os-line); border-radius: 16px; padding: .8rem .95rem;
  margin-bottom: 1rem; display: grid; grid-template-columns: auto 1fr; gap: .25rem .85rem; font-size: .9rem; }
.summary dt { color: #5f5a7d; font-weight: 600; }
.summary dd { margin: 0; font-weight: 800; }
.f { display: block; font-weight: 800; font-size: .88rem; margin-bottom: .25rem; color: #2e2a4f; }
.field { margin-bottom: .8rem; }
.hint { display: block; font-size: .78rem; color: #5f5a7d; margin-top: .25rem; }
input[type=text], input[type=tel], input[type=email], input[type=date], textarea { width: 100%; font: inherit; color: inherit; padding: .65rem .8rem; border: 1.5px solid #c9c4dc;
  border-radius: 14px; background: #fff; min-height: 46px; }
input[type=text]:focus, input[type=tel]:focus, input[type=date]:focus, input[type=email]:focus, textarea:focus { outline: none; border-color: var(--os-accent);
  box-shadow: 0 0 0 4px color-mix(in srgb, var(--os-primary) 20%, transparent); }
textarea { min-height: 64px; resize: vertical; }
.notice { max-height: 140px; overflow: auto; white-space: pre-wrap; font-size: .82rem; color: #3b3563; background: #faf9fd;
  border: 1px solid #e7e5f0; border-radius: 14px; padding: .65rem .8rem; margin-bottom: .55rem; }
.check { display: flex; gap: .6rem; align-items: flex-start; font-size: .88rem; margin-bottom: 1rem; }
.check input { width: 20px; height: 20px; margin: .1rem 0 0; flex: none; accent-color: var(--os-primary); }
.alert { border-radius: 14px; padding: .7rem .85rem; margin-bottom: .85rem; font-size: .9rem; font-weight: 600; }
.alert-error { background: #fff1f2; color: #9f1239; border: 1px solid #fecdd3; }
.alert-info { background: #eff6ff; color: #1e3a8a; border: 1px solid #bfdbfe; }
.alert-ok { background: linear-gradient(135deg, #dcfce7, #ccfbf1); color: #14532d; border: 1px solid #86efac; font-size: 1rem; font-weight: 800; }
.code { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace !important; font-size: 1.75rem; letter-spacing: .2em !important; font-weight: 800;
  text-align: center; color: var(--os-on-primary); background: linear-gradient(125deg, var(--os-primary), var(--os-primary-2));
  border-radius: 16px; padding: .8rem; margin: .3rem 0 .6rem; user-select: all;
  box-shadow: 0 8px 20px color-mix(in srgb, var(--os-primary) 30%, transparent); }
.actions { display: grid; gap: .55rem; margin-top: 1rem; }
.foot { margin-top: 1.1rem; text-align: center; }
.contact { font-size: .83rem; color: #5f5a7d; margin-top: .85rem; text-align: center; }
.sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
.spinner { color: #5f5a7d; padding: 1.5rem 0; text-align: center; font-weight: 600; }
/* Degradenin ikinci rengi: ana rengin tonu kaydırılır, parlaklık aynı kalır (yazı kontrastı korunur). */
@supports (color: oklch(from red l c h)) { .box { --os-primary-2: oklch(from var(--os-primary) l calc(c + 0.07) calc(h + 60)); } }
@media (max-width: 420px) { .body { padding: .9rem; } .head { padding: .85rem .95rem; } .box { border-radius: 18px; } }
@media (prefers-reduced-motion: no-preference) {
  .card, .slot, .day, .btn, .nav, .back { transition: border-color .12s, background .12s, transform .12s, box-shadow .12s, color .12s; }
  .progress-fill { transition: width .3s ease; }
}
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
        if (cfg.suspended) {
          this.show('suspended');
        } else if (cfg.services.length === 1) {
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
      const progress = this.progressBar();
      if (progress) head.after(progress);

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
        waitlist: () => this.viewWaitlist(body),
        manage: () => this.viewManage(body),
        // Askıdaki işletme: yeni rezervasyon yok, ama müşteri mevcut rezervasyonunu görüp iptal edebilir.
        suspended: () => add(body, h('div', { class: 'alert alert-info', role: 'status' }, t.suspended), this.contactInfo(),
          h('div', { class: 'foot' }, h('button', { class: 'link', type: 'button', onClick: () => this.show('manage') }, t.haveCode)))
      }[s.step];
      view?.();

      // Yeni adımın başlığına odaklan: ekran okuyucu ve klavye kullanıcısı nerede olduğunu bilsin.
      const title = body.querySelector('h2');
      if (title && this.isConnected && this.focusOnRender) title.focus({ preventScroll: false });
      this.focusOnRender = true;
    }

    /** Adım ilerleme çubuğu (görsel; metin karşılığı stepLabel'da). */
    progressBar() {
      const s = this.state;
      if (!this.cfg || !['service', 'resource', 'date', 'time', 'info'].includes(s.step)) return null;
      const order = this.steps();
      const fill = h('span', { class: 'progress-fill' });
      fill.style.setProperty('width', `${Math.round(((order.indexOf(s.step) + 1) / order.length) * 100)}%`);
      return h('div', { class: 'progress', 'aria-hidden': 'true' }, fill);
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
          class: r.photoUrl ? 'card has-photo' : 'card', type: 'button', 'aria-pressed': String(this.state.resourceId === r.id), onClick: () => pick(r.id)
        },
          // KAY-05: fotoğraf süs amaçlıdır (ad zaten yazılı): alt boş. Yüklenemezse kaldırılır.
          r.photoUrl ? h('img', { class: 'photo', src: r.photoUrl, alt: '', loading: 'lazy', referrerpolicy: 'no-referrer',
            onError: e => { e.target.remove(); } }) : null,
          h('span', { class: 'card-text' }, h('strong', {}, r.name), r.description ? h('span', { class: 'desc' }, r.description) : null)))));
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
        // REZ-11: dolu günler tıklanabilir; bekleme listesine götürür (kaynak seçilmişse liste hizmet geneli içindir).
        if (!this.cfg.waitlist) return;
        this.api(`/services/${s.service.id}/full-days?from=${from}&to=${to}`).then(full => {
          if (req !== this.dateReq || s.step !== 'date' || !full.length) return;
          const set = new Set(full);
          for (const b of buttons) {
            if (!b.disabled || !b.dataset.inRange || !set.has(b.dataset.date)) continue;
            // Klon: takvimin "saat seç" dinleyicisi taşınmaz.
            const fb = b.cloneNode(true);
            fb.disabled = false;
            fb.classList.add('full');
            fb.setAttribute('aria-label', `${this.fmtDate(b.dataset.date)} (${t.dayFullWaitlist})`);
            fb.addEventListener('click', () => { s.date = fb.dataset.date; this.show('waitlist'); });
            b.replaceWith(fb);
          }
          add(body, h('p', { class: 'muted small' }, t.fullDaysHint));
        }).catch(() => { /* bekleme listesi isteğe bağlı */ });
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
        box.replaceChildren(...groups.map(([label, test], gi) => {
          const items = slots.filter(sl => test(minutesOf(sl.start)));
          if (!items.length) return null;
          const id = `g-${label.length}-${items.length}-${minutesOf(items[0].start)}`;
          return h('div', { class: `group g${gi}`, role: 'group', 'aria-labelledby': id },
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
      const form = s.form || (s.form = { name: '', phone: '', email: '', note: '' });
      const name = h('input', { type: 'text', id: 'os-name', autocomplete: 'name', maxlength: 200, required: true, value: form.name });
      const phone = h('input', { type: 'tel', id: 'os-phone', autocomplete: 'tel', inputmode: 'tel', maxlength: 30, required: true, value: form.phone });
      const email = h('input', { type: 'email', id: 'os-email', autocomplete: 'email', maxlength: 256, value: form.email ?? '',
        'aria-describedby': 'os-email-hint' });
      const note = h('textarea', { id: 'os-note', maxlength: 1000, rows: 2 }, form.note);
      const consent = h('input', { type: 'checkbox', id: 'os-consent', required: true });
      const err = h('div', { class: 'alert alert-error', role: 'alert', hidden: true });
      const submit = h('button', { class: 'btn btn-primary', type: 'submit' }, t.confirm);
      const withEmail = this.cfg.emailNotifications === true;
      const noticeText = this.cfg.privacyNotice || t.defaultNotice(this.cfg.name);
      for (const [el, key] of [[name, 'name'], [phone, 'phone'], [email, 'email'], [note, 'note']]) el.addEventListener('input', () => { form[key] = el.value; });

      const formEl = h('form', { novalidate: true, onSubmit: async e => {
        e.preventDefault();
        err.hidden = true;
        if (!name.value.trim() || !phone.value.trim()) { err.textContent = t.required; err.hidden = false; (name.value.trim() ? phone : name).focus(); return; }
        if (withEmail && email.value.trim() && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email.value.trim())) {
          err.textContent = t.invalidEmail; err.hidden = false; email.focus(); return;
        }
        if (!consent.checked) { err.textContent = t.consentRequired; err.hidden = false; consent.focus(); return; }
        submit.disabled = true;
        submit.setAttribute('aria-busy', 'true');
        try {
          const booking = await this.api('/bookings', { method: 'POST', body: {
            serviceId: s.service.id,
            start: s.slot.start,
            customerName: name.value.trim(),
            customerPhone: phone.value.trim(),
            customerEmail: withEmail ? email.value.trim() || null : null,
            note: note.value.trim() || null,
            preferredResourceIds: s.resourceId != null ? [s.resourceId] : null,
            consentVersion: this.cfg.privacyNoticeVersion
          } });
          s.booking = { ...booking, phone: phone.value.trim(), name: name.value.trim(), email: withEmail ? email.value.trim() || null : null };
          s.form = null;
          this.show('done');
          this.announce(booking.status === 'Pending' ? t.pendingTitle : t.doneTitle);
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
            err.textContent = ex.data?.code === 'customer_blocked' ? t.blocked : ex.message;
            err.hidden = false;
          }
        }
      } },
        this.summary(),
        s.service.requiresApproval ? h('p', { class: 'muted' }, t.approvalNote) : null,
        h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-name' }, t.name), name),
        h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-phone' }, t.phone), phone),
        withEmail ? h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-email' }, t.email), email,
          h('span', { class: 'hint', id: 'os-email-hint' }, t.emailHint)) : null,
        h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-note' }, t.note), note),
        h('div', { class: 'f', id: 'os-notice-title' }, t.privacyTitle),
        h('div', { class: 'notice', tabindex: '0', role: 'region', 'aria-labelledby': 'os-notice-title' }, noticeText),
        h('label', { class: 'check' }, consent, h('span', {}, t.consent)),
        err, submit);
      add(body, this.backBar(), this.title(t.yourInfo), formEl);
    }

    // REZ-11: dolu güne bekleme listesi. Yer tutulmaz; iptal olursa bekleyenlerin hepsine bir kez mesaj gider.
    viewWaitlist(body) {
      const t = this.t;
      const s = this.state;
      const form = s.form || (s.form = { name: '', phone: '', email: '', note: '' });
      const name = h('input', { type: 'text', id: 'os-wname', autocomplete: 'name', maxlength: 200, required: true, value: form.name });
      const phone = h('input', { type: 'tel', id: 'os-wphone', autocomplete: 'tel', inputmode: 'tel', maxlength: 30, required: true, value: form.phone });
      const withEmail = this.cfg.emailNotifications === true;
      const email = h('input', { type: 'email', id: 'os-wemail', autocomplete: 'email', maxlength: 256, value: form.email ?? '' });
      const consent = h('input', { type: 'checkbox', id: 'os-wconsent', required: true });
      const err = h('div', { class: 'alert alert-error', role: 'alert', hidden: true });
      const submit = h('button', { class: 'btn btn-primary', type: 'submit' }, t.waitlistJoin);
      const noticeText = this.cfg.privacyNotice || t.defaultNotice(this.cfg.name);
      const box = h('div');
      const formEl = h('form', { novalidate: true, onSubmit: async e => {
        e.preventDefault();
        err.hidden = true;
        Object.assign(form, { name: name.value, phone: phone.value, email: email.value });
        if (!name.value.trim() || !phone.value.trim()) { err.textContent = t.required; err.hidden = false; return; }
        if (withEmail && email.value.trim() && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email.value.trim())) { err.textContent = t.invalidEmail; err.hidden = false; return; }
        if (!consent.checked) { err.textContent = t.consentRequired; err.hidden = false; consent.focus(); return; }
        submit.disabled = true;
        try {
          const res = await this.api('/waitlist', { method: 'POST', body: {
            serviceId: s.service.id, date: s.date, customerName: name.value.trim(), customerPhone: phone.value.trim(),
            customerEmail: withEmail ? email.value.trim() || null : null, consentVersion: this.cfg.privacyNoticeVersion
          } });
          box.replaceChildren(h('div', { class: 'alert alert-ok', role: 'status' }, `✓ ${t.waitlistDone(res.waiting ?? 1)}`),
            h('div', { class: 'actions' }, h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => this.restart() }, t.newBooking)));
          this.announce(t.waitlistDone(res.waiting ?? 1));
        } catch (ex) {
          submit.disabled = false;
          if (ex.data?.code === 'has_slots') { this.show('time', { info: t.waitlistHasSlots }); return; }
          if (ex.data?.code === 'consent_required') { try { this.cfg = await this.api('/widget'); } catch { /* */ } }
          err.textContent = ex.data?.code === 'customer_blocked' ? t.blocked : ex.data?.code === 'consent_required' ? t.noticeChanged : ex.message;
          err.hidden = false;
        }
      } },
        h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-wname' }, t.name), name),
        h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-wphone' }, t.phone), phone),
        withEmail ? h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-wemail' }, t.email), email) : null,
        h('div', { class: 'f', id: 'os-wnotice-title' }, t.privacyTitle),
        h('div', { class: 'notice', tabindex: '0', role: 'region', 'aria-labelledby': 'os-wnotice-title' }, noticeText),
        h('label', { class: 'check' }, consent, h('span', {}, t.waitlistConsent)),
        err, submit);
      box.append(formEl);
      add(body,
        h('div', { class: 'backbar' }, h('button', { class: 'back', type: 'button', onClick: () => this.show('date') }, `‹ ${t.back}`)),
        this.title(t.waitlistTitle),
        h('p', { class: 'muted' }, t.waitlistIntro(this.fmtDate(s.date))),
        box);
    }

    // 6) Onay: kod, özet, .ics, yönet/iptal
    viewDone(body) {
      const t = this.t;
      const s = this.state;
      const b = s.booking;
      const cancelNotice = s.service.cancelNoticeMinutes;
      add(body, 
        b.status === 'Pending'
          ? h('div', { class: 'alert alert-info', role: 'status' }, h('strong', {}, t.pendingTitle), h('br'), t.pendingText)
          : h('div', { class: 'alert alert-ok', role: 'status' }, `✓ ${t.doneTitle}`),
        this.title(t.codeLabel),
        h('div', { class: 'code', 'aria-label': `${t.codeLabel}: ${b.code.split('').join(' ')}` }, b.code),
        h('p', { class: 'muted' }, t.codeHint),
        b.email ? h('p', { class: 'muted' }, t.emailSent(b.email)) : null,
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
      if (this.cfg.suspended) this.show('suspended');
      else if (this.cfg.services.length === 1) this.pickService(this.cfg.services[0], { skipped: true });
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

      const active = b.status === 'Confirmed' || b.status === 'Pending';
      if (b.status === 'Pending') add(box, h('div', { class: 'alert alert-info' }, t.pendingText));
      if (active && b.canCancel) {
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
        const service = this.cfg.services.find(sv => sv.id === b.serviceId);
        const move = service && !this.cfg.suspended
          ? h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => this.openReschedule(box, b, service, lookup) }, t.reschedule)
          : null;
        add(box, h('div', { class: 'actions' }, move, cancel));
      } else if (active) {
        add(box, h('div', { class: 'alert alert-info' }, t.tooLate), this.contactInfo());
      }
      return box;
    }

    /** REZ-07: müşteri saatini değiştirir. Kod aynı kalır; seçtiği kaynak (ör. doktoru) korunur. */
    openReschedule(box, b, service, lookup) {
      const t = this.t;
      // Müşterinin seçebildiği kaynak türünden rezervasyondaki kaynak: yeni saatte de o olsun.
      const chosen = service.resourceChoice?.resources.find(r => (b.resourceIds || []).includes(r.id))?.id ?? null;
      const rid = chosen != null ? `&resourceId=${chosen}` : '';
      const max = addDays(this.today, service.maxAdvanceDays ?? 180);
      const current = b.start.slice(0, 16);
      const date = h('input', { type: 'date', id: 'os-rdate', min: this.today, max, value: b.start.slice(0, 10) < this.today ? this.today : b.start.slice(0, 10) });
      const slotsBox = h('div', { 'aria-live': 'polite' });
      const err = h('div', { class: 'alert alert-error', role: 'alert', hidden: true });
      const confirm = h('button', { class: 'btn btn-primary', type: 'button', hidden: true });
      let picked = null;
      let req = 0;

      const loadSlots = async () => {
        picked = null;
        confirm.hidden = true;
        const my = ++req;
        if (!date.value) { slotsBox.replaceChildren(); return; }
        slotsBox.replaceChildren(h('p', { class: 'spinner', role: 'status' }, t.loading));
        try {
          const slots = await this.api(`/services/${service.id}/availability?date=${date.value}${rid}`);
          if (my !== req) return;
          if (!slots.length) { slotsBox.replaceChildren(h('p', { class: 'muted' }, t.noSlots)); return; }
          const buttons = slots.map(sl => {
            const same = sl.start.slice(0, 16) === current;
            const btn = h('button', { class: 'slot', type: 'button', 'aria-pressed': 'false', disabled: same, title: same ? t.rescheduleSame : null,
              onClick: () => {
                picked = sl;
                for (const x of buttons) x.setAttribute('aria-pressed', String(x === btn));
                confirm.textContent = t.rescheduleConfirm(`${this.fmtDate(date.value, { day: 'numeric', month: 'long' })} ${timeOf(sl.start)}`);
                confirm.hidden = false;
                err.hidden = true;
              } }, timeOf(sl.start));
            return btn;
          });
          slotsBox.replaceChildren(h('div', { class: 'slots' }, buttons));
        } catch (ex) {
          if (my === req) slotsBox.replaceChildren(h('div', { class: 'alert alert-error', role: 'alert' }, ex.message));
        }
      };

      confirm.addEventListener('click', async () => {
        if (!picked) return;
        confirm.disabled = true;
        err.hidden = true;
        try {
          await this.api('/bookings/customer-reschedule', { method: 'POST', body: {
            code: lookup.code, customerPhone: lookup.phone, start: picked.start, preferredResourceId: chosen
          } });
          const fresh = await this.api('/bookings/lookup', { method: 'POST', body: { code: lookup.code, customerPhone: lookup.phone } });
          const card = this.bookingCard(fresh, lookup);
          card.prepend(h('div', { class: 'alert alert-ok', role: 'status' }, `✓ ${t.rescheduled}`));
          box.replaceWith(card);
          this.announce(t.rescheduled);
        } catch (ex) {
          confirm.disabled = false;
          err.textContent = ex.data?.code === 'too_late' ? t.tooLate : ex.status === 409 ? t.rescheduleTaken : ex.message;
          err.hidden = false;
          if (ex.status === 409 && ex.data?.code !== 'too_late') loadSlots();
        }
      });

      date.addEventListener('change', loadSlots);
      const panel = h('div', { class: 'reschedule' },
        h('h3', {}, t.rescheduleTitle),
        h('div', { class: 'field' }, h('label', { class: 'f', for: 'os-rdate' }, t.date), date),
        slotsBox, err,
        h('div', { class: 'actions' }, confirm,
          h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => { panel.remove(); actions.hidden = false; } }, t.closeReschedule)));
      const actions = box.querySelector('.actions');
      if (actions) actions.hidden = true;
      add(box, panel);
      loadSlots();
      date.focus();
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
