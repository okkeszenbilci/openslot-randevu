/*!
 * OpenSlot rezervasyon widget'ı (WİD-01..06)
 *
 * Kullanım (tek satır):
 *   <script src="https://SUNUCU/widget/openslot.js" data-tenant="isletme-kisa-adi" data-lang="tr" async></script>
 * veya sayfanın istediği yerine:
 *   <openslot-booking tenant="isletme-kisa-adi" lang="en"></openslot-booking>
 * Tasarım işletmenin panelde seçtiği temadır; sayfada denemek için theme="berber" (veya data-theme) verilebilir.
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
      onlineBooking: 'Online randevu',
      secure: 'Güvenli rezervasyon',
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
      whatsApp: 'Randevu bilgilerim OpenSlot numarasından WhatsApp ile gönderilsin.',
      whatsAppHint: 'İsteğe bağlı. İşaretlerseniz adınız, telefon numaranız, işletmenin adı ve randevu zamanınız mesajı iletmek için WhatsApp\'ın sahibi Meta\'ya (yurt dışına) aktarılır. Mesaja DUR yazarak vazgeçebilirsiniz.',
      whatsAppNotice: 'WhatsApp izni verirseniz bunun için yapılan aktarım, izin kutusunun altında açıklanmıştır.',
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
      onlineBooking: 'Online booking',
      secure: 'Secure booking',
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
      whatsApp: 'Send my appointment details by WhatsApp from the OpenSlot number.',
      whatsAppHint: 'Optional. If you tick this, your name, phone number, the business name and your appointment time are transferred to Meta, the owner of WhatsApp (outside Türkiye), to deliver the message. Reply DUR to stop. Messages are in Turkish.',
      whatsAppNotice: 'If you allow WhatsApp messages, the transfer this requires is explained below that box.',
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
*, *::before, *::after { box-sizing: border-box; }
/* Tema değişkenleri: her tasarım (.t-…) aşağıda bunları ve gerekirse bileşenleri yeniden tanımlar. */
.box {
  --os-font: system-ui, -apple-system, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif;
  --os-head-font: var(--os-font); --os-head-weight: 800; --os-head-spacing: -.01em; --os-head-transform: none;
  --os-surface: #fff; --os-surface-2: #faf9fd; --os-text: #1e1b3a; --os-text-2: #2e2a4f; --os-muted: #5f5a7d; --os-faint: #b4aecb;
  --os-border: #e7e5f0; --os-input-border: #c9c4dc; --os-today: #f59e0b;
  --os-r-box: 22px; --os-r-card: 16px; --os-r-btn: 999px; --os-r-slot: 999px; --os-r-day: 14px; --os-r-input: 14px;
  --os-tint: color-mix(in srgb, var(--os-primary) 10%, var(--os-surface));
  --os-tint-2: color-mix(in srgb, var(--os-primary) 22%, var(--os-surface));
  --os-line: color-mix(in srgb, var(--os-primary) 18%, var(--os-border));
  --os-primary-2: var(--os-primary);
  --os-shadow: 0 2px 6px rgb(30 27 58 / 6%), 0 18px 40px color-mix(in srgb, var(--os-primary) 22%, transparent);
  color: var(--os-text); font-size: 15px; line-height: 1.45; text-align: left;
  max-width: 520px; margin: 0 auto; background: var(--os-surface); border-radius: var(--os-r-box); overflow: hidden;
  box-shadow: var(--os-shadow); border: 1px solid var(--os-line); position: relative;
}
.box, .box * { font-family: var(--os-font); letter-spacing: normal; text-transform: none; }
.box h2, .box .biz { font-family: var(--os-head-font); font-weight: var(--os-head-weight);
  letter-spacing: var(--os-head-spacing) !important; text-transform: var(--os-head-transform) !important; }
.reschedule { margin-top: 1rem; padding-top: .9rem; border-top: 1px solid var(--os-line); }
.reschedule h3 { margin: 0 0 .6rem; font-size: 1rem; }
.reschedule .slots { margin: .6rem 0; }
.slot[aria-pressed="true"] { background: var(--os-primary); color: var(--os-on-primary); border-color: transparent; }
.slot:disabled { opacity: .45; cursor: not-allowed; text-decoration: line-through; }
.head {
  display: flex; align-items: center; gap: .75rem; padding: 1.05rem 1.25rem; color: var(--os-on-primary);
  background: linear-gradient(125deg, var(--os-primary) 0%, var(--os-primary-2) 100%);
  position: relative; overflow: hidden;
}
.head::after { content: ""; position: absolute; right: -30px; top: -40px; width: 130px; height: 130px; border-radius: 50%;
  background: rgb(255 255 255 / 12%); pointer-events: none; }
.head > * { position: relative; z-index: 1; }
.logo { max-height: 40px; max-width: 120px; object-fit: contain; background: #fff; border-radius: 10px; padding: 3px; }
.biz { font-size: 1.12rem; }
.step { margin-left: auto; font-size: .78rem; font-weight: 700; white-space: nowrap; padding: .2rem .65rem; border-radius: 999px;
  background: rgb(255 255 255 / 22%); }
.progress { height: 5px; background: var(--os-tint); }
.progress-fill { display: block; height: 100%; border-radius: 0 999px 999px 0;
  background: linear-gradient(90deg, var(--os-primary), var(--os-primary-2)); }
.body { padding: 1.15rem 1.25rem 1.35rem; }
h2 { font-size: 1.2rem; margin: 0 0 .9rem; outline: none; }
p { margin: 0 0 .75rem; }
.muted { color: var(--os-muted); font-size: .9rem; }
button { font: inherit; cursor: pointer; }
button:disabled { cursor: not-allowed; }
:focus-visible { outline: 3px solid #f59e0b; outline-offset: 2px; }
.list { display: grid; gap: .6rem; }
.card { display: block; width: 100%; text-align: left; background: var(--os-surface); border: 1.5px solid var(--os-border); border-radius: var(--os-r-card);
  padding: .85rem 1rem .85rem 1.15rem; color: inherit; position: relative; overflow: hidden; }
.card::before { content: ""; position: absolute; left: 0; top: 0; bottom: 0; width: 5px; background: var(--os-tint-2); }
.card:hover { border-color: var(--os-accent); background: var(--os-tint); transform: translateY(-1px);
  box-shadow: 0 6px 16px color-mix(in srgb, var(--os-primary) 18%, transparent); }
.card:hover::before, .card[aria-pressed="true"]::before { background: var(--os-primary); }
.card[aria-pressed="true"] { border-color: var(--os-accent); background: var(--os-tint); }
.card strong { display: block; font-size: 1rem; }
.card .meta { display: flex; flex-wrap: wrap; gap: .4rem; font-size: .8rem; margin-top: .4rem; }
.card .meta > * { background: var(--os-tint); color: var(--os-text-2); padding: .1rem .55rem; border-radius: 999px; font-weight: 700; }
.card .desc { display: block; font-size: .85rem; color: var(--os-muted); margin-top: .3rem; }
.card.has-photo { display: flex; align-items: center; gap: .85rem; }
.card .photo { width: 56px; height: 56px; flex: none; border-radius: 12px; object-fit: cover; background: #f1f0f5; }
.card-text { display: block; min-width: 0; }
.btn { display: inline-flex; align-items: center; justify-content: center; gap: .4rem; min-height: 48px; padding: .6rem 1.1rem;
  border-radius: var(--os-r-btn); border: 1.5px solid transparent; font-weight: 800; text-decoration: none; }
.btn-primary { color: var(--os-on-primary); width: 100%; background: linear-gradient(125deg, var(--os-primary), var(--os-primary-2));
  box-shadow: 0 6px 18px color-mix(in srgb, var(--os-primary) 35%, transparent); }
.btn-primary:hover:not(:disabled) { transform: translateY(-1px); box-shadow: 0 10px 22px color-mix(in srgb, var(--os-primary) 40%, transparent); }
.btn-ghost { background: var(--os-surface); color: var(--os-text-2); border-color: var(--os-line); }
.btn-ghost:hover:not(:disabled) { background: var(--os-tint); border-color: var(--os-accent); }
.btn-danger { background: linear-gradient(125deg, #be123c, #e11d48); color: #fff; box-shadow: 0 6px 16px rgb(225 29 72 / 30%); }
.btn:disabled { opacity: .55; }
.link { background: none; border: 0; padding: .25rem 0; color: var(--os-accent); text-decoration: underline; text-underline-offset: 3px; font-weight: 700; }
.backbar { display: flex; align-items: center; gap: .5rem; margin-bottom: .4rem; }
.back { background: var(--os-tint); border: 0; padding: .3rem .8rem; color: var(--os-text-2); font-weight: 700; min-height: 34px; border-radius: var(--os-r-btn); }
.back:hover { background: var(--os-tint-2); }
.cal-head { display: flex; align-items: center; justify-content: space-between; margin-bottom: .6rem; }
.cal-head strong { text-transform: capitalize !important; font-size: 1.05rem; font-family: var(--os-head-font); }
.nav { width: 42px; height: 42px; border-radius: 50%; border: 0; background: var(--os-tint); color: var(--os-text-2); font-size: 1.2rem; font-weight: 800; }
.nav:hover:not(:disabled) { background: var(--os-tint-2); }
.nav:disabled { opacity: .4; }
.grid { display: grid; grid-template-columns: repeat(7, 1fr); gap: .35rem; }
.dow { text-align: center; font-size: .72rem; color: var(--os-muted); font-weight: 800; padding: .2rem 0; }
.day { aspect-ratio: 1; min-height: 40px; border-radius: var(--os-r-day); border: 1.5px solid var(--os-line); background: var(--os-tint); font-weight: 800; color: var(--os-text); }
.day:hover:not(:disabled) { background: var(--os-primary); color: var(--os-on-primary); border-color: transparent; transform: scale(1.06); }
.day:disabled { background: transparent; color: var(--os-faint); border-color: transparent; text-decoration: line-through; font-weight: 500; }
.day.blank { visibility: hidden; }
.day.full { background: repeating-linear-gradient(135deg, var(--os-tint) 0 4px, transparent 4px 8px); color: var(--os-muted); border-style: dashed; border-color: var(--os-line); font-weight: 600; }
.small { font-size: .85em; }
.day.today { box-shadow: inset 0 0 0 2px var(--os-today); }
.group { margin-bottom: .95rem; }
.group h3 { display: flex; align-items: center; gap: .4rem; font-size: .85rem; color: var(--os-text-2); margin: 0 0 .45rem; font-weight: 800; }
.group h3::before { font-size: 1rem; }
.group.g0 h3::before { content: "🌅"; }
.group.g1 h3::before { content: "☀️"; }
.group.g2 h3::before { content: "🌙"; }
.slots { display: grid; grid-template-columns: repeat(auto-fill, minmax(78px, 1fr)); gap: .45rem; }
.slot { min-height: 46px; border-radius: var(--os-r-slot); border: 1.5px solid var(--os-line); background: var(--os-surface); font-weight: 800; color: var(--os-text);
  font-variant-numeric: tabular-nums; }
.box .group .slot:hover { background: var(--os-primary); color: var(--os-on-primary); border-color: transparent; transform: translateY(-1px); }
.summary { background: linear-gradient(135deg, var(--os-tint), var(--os-surface)); border: 1px solid var(--os-line); border-radius: var(--os-r-card); padding: .8rem .95rem;
  margin-bottom: 1rem; display: grid; grid-template-columns: auto 1fr; gap: .25rem .85rem; font-size: .9rem; }
.summary dt { color: var(--os-muted); font-weight: 600; }
.summary dd { margin: 0; font-weight: 800; }
.f { display: block; font-weight: 800; font-size: .88rem; margin-bottom: .25rem; color: var(--os-text-2); }
.field { margin-bottom: .8rem; }
.hint { display: block; font-size: .78rem; color: var(--os-muted); margin-top: .25rem; }
input[type=text], input[type=tel], input[type=email], input[type=date], textarea { width: 100%; font: inherit; color: inherit; padding: .65rem .8rem;
  border: 1.5px solid var(--os-input-border); border-radius: var(--os-r-input); background: var(--os-surface); min-height: 46px; }
input[type=text]:focus, input[type=tel]:focus, input[type=date]:focus, input[type=email]:focus, textarea:focus { outline: none; border-color: var(--os-accent);
  box-shadow: 0 0 0 4px color-mix(in srgb, var(--os-primary) 20%, transparent); }
textarea { min-height: 64px; resize: vertical; }
.notice { max-height: 140px; overflow: auto; white-space: pre-wrap; font-size: .82rem; color: var(--os-text-2); background: var(--os-surface-2);
  border: 1px solid var(--os-border); border-radius: var(--os-r-input); padding: .65rem .8rem; margin-bottom: .55rem; }
.check { display: flex; gap: .6rem; align-items: flex-start; font-size: .88rem; margin-bottom: 1rem; }
.check input { width: 20px; height: 20px; margin: .1rem 0 0; flex: none; accent-color: var(--os-primary); }
.alert { border-radius: var(--os-r-input); padding: .7rem .85rem; margin-bottom: .85rem; font-size: .9rem; font-weight: 600; }
.alert-error { background: #fff1f2; color: #9f1239; border: 1px solid #fecdd3; }
.alert-info { background: #eff6ff; color: #1e3a8a; border: 1px solid #bfdbfe; }
.alert-ok { background: linear-gradient(135deg, #dcfce7, #ccfbf1); color: #14532d; border: 1px solid #86efac; font-size: 1rem; font-weight: 800; }
.code { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace !important; font-size: 1.75rem; letter-spacing: .2em !important; font-weight: 800;
  text-align: center; color: var(--os-on-primary); background: linear-gradient(125deg, var(--os-primary), var(--os-primary-2));
  border-radius: var(--os-r-card); padding: .8rem; margin: .3rem 0 .6rem; user-select: all;
  box-shadow: 0 8px 20px color-mix(in srgb, var(--os-primary) 30%, transparent); }
.actions { display: grid; gap: .55rem; margin-top: 1rem; }
.foot { margin-top: 1.1rem; text-align: center; }
.contact { font-size: .83rem; color: var(--os-muted); margin-top: .85rem; text-align: center; }
.sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
.spinner { color: var(--os-muted); padding: 1.5rem 0; text-align: center; font-weight: 600; }
/* ---------------------------------------------------------------- Görünüm katmanı (tüm tasarımlar)
   Temel düzen ve ayrıntılar; sektör tasarımları aşağıda bunların üstüne yazar. */
.head { padding: 1.1rem 1.25rem; gap: .8rem;
  background: radial-gradient(120% 160% at 100% 0%, rgb(255 255 255 / 20%), transparent 55%),
    linear-gradient(125deg, var(--os-primary) 0%, var(--os-primary-2) 100%); }
.mono { flex: none; width: 42px; height: 42px; border-radius: 13px; display: grid; place-items: center; font-weight: 800; font-size: .95rem;
  letter-spacing: .02em; background: rgb(255 255 255 / 18%); border: 1px solid rgb(255 255 255 / 32%);
  box-shadow: inset 0 1px 0 rgb(255 255 255 / 25%), 0 6px 14px -6px rgb(0 0 0 / 35%); }
.t-berber .mono, .t-danisman .mono, .t-dis .mono, .t-dovme .mono, .t-foto .mono, .t-guzellik .mono, .t-halisaha .mono,
.t-hukuk .mono, .t-klinik .mono, .t-kort .mono, .t-ofis .mono, .t-oto .mono, .t-spa .mono { display: none; }
.head-text { display: grid; min-width: 0; gap: .05rem; justify-items: inherit; }
.biz { line-height: 1.2; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.head-sub { font-size: .74rem; font-weight: 600; opacity: .82; letter-spacing: .02em; }
.step { backdrop-filter: blur(6px); }
.progress { height: 4px; }
.body { padding: 1.25rem 1.3rem 1.4rem; }
h2 { font-size: 1.22rem; letter-spacing: -.015em; }

/* Adım geçişi: içerik hafifçe yükselerek gelir; kartlar sırayla. */
@keyframes os-rise { from { opacity: 0; transform: translateY(8px); } to { opacity: 1; transform: none; } }
@keyframes os-pop { 0% { opacity: 0; transform: scale(.4); } 100% { opacity: 1; transform: scale(1); } }
.body > * { animation: os-rise .32s cubic-bezier(.2, .7, .2, 1) both; }
.list > .card { animation: os-rise .36s cubic-bezier(.2, .7, .2, 1) both; }
.list > .card:nth-child(2) { animation-delay: .04s; } .list > .card:nth-child(3) { animation-delay: .08s; }
.list > .card:nth-child(4) { animation-delay: .12s; } .list > .card:nth-child(n+5) { animation-delay: .16s; }
@media (prefers-reduced-motion: reduce) { .box *, .box *::before, .box *::after { animation: none !important; transition: none !important; } }
.card, .btn, .slot, .day, .nav, .back, .chev { transition: background-color .15s, border-color .15s, box-shadow .2s, transform .15s, color .15s; }

/* Kartlar: metin + sağda ok; kaynaklarda fotoğraf ya da baş harfler */
.card.has-chev { display: flex; align-items: center; gap: .9rem; padding: .95rem 1rem .95rem 1.15rem; }
.card-text { flex: 1; }
.card .meta { margin-top: .5rem; }
.card .meta .m-price { color: var(--os-accent); }
.chev { flex: none; position: relative; width: 34px; height: 34px; border-radius: min(50%, var(--os-r-btn)); background: var(--os-tint); color: var(--os-accent); }
.chev::before { content: ""; position: absolute; left: 11px; top: 12.5px; width: 8px; height: 8px;
  border-top: 2px solid currentColor; border-right: 2px solid currentColor; transform: rotate(45deg); }
.card:hover .chev, .card[aria-pressed="true"] .chev { background: var(--os-primary); color: var(--os-on-primary); transform: translateX(2px); }
.avatar { flex: none; width: 48px; height: 48px; border-radius: 50%; display: grid; place-items: center; font-weight: 800; font-size: 1rem;
  color: var(--os-accent); background: linear-gradient(135deg, var(--os-tint-2), var(--os-tint)); border: 1px solid var(--os-line); }
.avatar-any { font-size: 1.15rem; }
.card .photo { width: 48px; height: 48px; border-radius: 50%; }

/* Takvim: seçilebilir günler beyaz zeminde altı noktalı, bugün halkalı */
.cal-head { padding: .3rem; border-radius: 999px; background: var(--os-surface-2); border: 1px solid var(--os-border); margin-bottom: .8rem; }
.nav { width: 38px; height: 38px; background: var(--os-surface); box-shadow: 0 1px 3px rgb(0 0 0 / 8%); }
.grid { gap: .4rem; }
.day { position: relative; background: var(--os-surface); border-color: var(--os-line); }
.day:not(:disabled):not(.full)::after { content: ""; position: absolute; left: 50%; bottom: 14%; width: 4px; height: 4px; margin-left: -2px;
  border-radius: 50%; background: var(--os-primary); }
.day:hover:not(:disabled)::after { background: var(--os-on-primary); }
.day:hover:not(:disabled) { box-shadow: 0 8px 16px -8px color-mix(in srgb, var(--os-primary) 60%, transparent); }

/* Saatler: sade, dönemler ince çizgiyle ayrılır */
.group h3 { color: var(--os-muted); font-size: .78rem; text-transform: uppercase; letter-spacing: .06em; }
.group h3::after { content: ""; flex: 1; height: 1px; background: var(--os-line); margin-left: .3rem; }
.slot:hover { box-shadow: 0 8px 16px -8px color-mix(in srgb, var(--os-primary) 60%, transparent); }

/* Özet: bilet görünümü */
.summary { position: relative; background: var(--os-surface-2); box-shadow: inset 4px 0 0 var(--os-primary);
  padding: .9rem 1rem .9rem 1.2rem; gap: .4rem 1rem; }
.summary dd { overflow-wrap: anywhere; }

/* Form */
input[type=text]:hover, input[type=tel]:hover, input[type=email]:hover, textarea:hover { border-color: var(--os-accent); }
.btn-primary { letter-spacing: .01em; }

/* Onay ekranı */
.success { display: grid; justify-items: center; gap: .7rem; text-align: center; padding: .4rem 0 1.1rem; }
.success strong { font-size: 1.12rem; }
.success-mark { width: 64px; height: 64px; border-radius: 50%; display: grid; place-items: center;
  background: linear-gradient(135deg, #22c55e, #15803d); animation: os-pop .5s cubic-bezier(.2, 1.4, .4, 1) both;
  box-shadow: 0 0 0 8px rgb(34 197 94 / 14%), 0 14px 26px -10px rgb(21 128 61 / 70%); }
.success-tick { width: 24px; height: 13px; border-left: 4px solid #fff; border-bottom: 4px solid #fff; border-radius: 1px;
  transform: translateY(-3px) rotate(-45deg); }
.code { position: relative; border: 2px dashed rgb(255 255 255 / 45%); outline: 0; }

/* Alt bilgi */
.brand { display: flex; align-items: center; justify-content: center; gap: .1rem; padding: .6rem 1rem; font-size: .72rem; font-weight: 600;
  color: var(--os-muted); background: var(--os-surface-2); border-top: 1px solid var(--os-border); }
.brand-lock { position: relative; display: inline-block; width: 9px; height: 7px; margin: 3px .4rem 0 0; border-radius: 2px; background: currentColor; }
.brand-lock::before { content: ""; position: absolute; left: 1.5px; bottom: 6px; width: 6px; height: 5px; box-sizing: border-box;
  border: 1.5px solid currentColor; border-bottom: 0; border-radius: 4px 4px 0 0; }
@media (max-width: 420px) { .body { padding: 1.1rem 1rem 1.2rem; } .head { padding: 1rem; } .chev { width: 30px; height: 30px; }
  .chev::before { left: 9.5px; top: 11px; } }
/* Degradenin ikinci rengi: ana rengin tonu kaydırılır, parlaklık aynı kalır (yazı kontrastı korunur). */
@supports (color: oklch(from red l c h)) { .box { --os-primary-2: oklch(from var(--os-primary) l calc(c + 0.07) calc(h + 60)); } }
/* ================================================================ Sektör tasarımları
   Her tema yalnızca kendi kutusunu (.box.t-…) etkiler. Renk işletmenin ana renginden gelir (--os-primary);
   tema yazı tipini, köşeleri, zemini, başlık süslemesini ve düğme/saat biçimlerini belirler. */

/* ---- Koyu temalar için ortak düzeltmeler */
.box.dark { --os-today: #fbbf24; }
.dark .alert-error { background: #3b0d14; color: #fecdd3; border-color: #7f1d1d; }
.dark .alert-info { background: #0c1a33; color: #bfdbfe; border-color: #1e3a8a; }
.dark .alert-ok { background: #052e16; color: #bbf7d0; border-color: #166534; }
.dark .card .photo { background: #27272a; }
.dark .group .slot { background: var(--os-surface-2); border-color: var(--os-border); color: var(--os-text); }

/* ---- Klinik: beyaz, ferah, tıbbi artı; köşeli ve gölgesi hafif */
.box.t-klinik { --os-surface-2: #f5f9fa; --os-text: #0f2830; --os-text-2: #17414c; --os-muted: #4b6670; --os-faint: #a9bcc2;
  --os-border: #dbe7ea; --os-input-border: #b5c9cf; --os-r-box: 10px; --os-r-card: 8px; --os-r-btn: 8px; --os-r-slot: 6px; --os-r-day: 8px;
  --os-r-input: 8px; --os-head-weight: 700; --os-primary-2: var(--os-primary);
  --os-shadow: 0 1px 2px rgb(15 40 48 / 8%), 0 10px 28px rgb(15 40 48 / 9%); border-color: var(--os-border); }
.t-klinik .head { background: #fff; color: var(--os-text); border-bottom: 3px solid var(--os-primary); }
.t-klinik .head::before { content: ""; width: 24px; height: 24px; flex: none; order: -1;
  background: linear-gradient(var(--os-primary), var(--os-primary)) center / 100% 34% no-repeat,
              linear-gradient(var(--os-primary), var(--os-primary)) center / 34% 100% no-repeat; }
.t-klinik .head::after { display: none; }
.t-klinik .step { background: var(--os-surface-2); color: var(--os-text-2); border: 1px solid var(--os-border); border-radius: 6px; }
.t-klinik .progress { height: 3px; } .t-klinik .progress-fill { border-radius: 0; }
.t-klinik .card { border-width: 1px; border-left: 4px solid var(--os-line); }
.t-klinik .card::before { display: none; }
.t-klinik .card:hover, .t-klinik .card[aria-pressed="true"] { border-left-color: var(--os-primary); transform: none; box-shadow: none; }
.t-klinik .card .meta > * { border-radius: 4px; background: var(--os-surface-2); }
.t-klinik .btn-primary { background: var(--os-primary); box-shadow: none; }
.t-klinik .group h3 { text-transform: uppercase !important; letter-spacing: .08em !important; font-size: .72rem; color: var(--os-muted); }
.t-klinik .group h3::before { content: none; }
.t-klinik .group .slot { background: #fff; border: 1px solid var(--os-border); }
.t-klinik .day { background: #fff; border-width: 1px; }
.t-klinik .code { background: var(--os-surface-2); color: var(--os-text); border: 2px dashed var(--os-primary); box-shadow: none; }

/* ---- Diş kliniği: nane yeşili, kabarcık köşeler, dalgalı başlık, yuvarlak günler */
.box.t-dis { --os-font: ui-rounded, "SF Pro Rounded", "Nunito", "Varela Round", "Arial Rounded MT Bold", system-ui, sans-serif;
  --os-surface-2: #f0fdfa; --os-text: #083b37; --os-text-2: #0b4f49; --os-muted: #3f6b66; --os-faint: #9cc9c2; --os-border: #c9efe8;
  --os-input-border: #9fd8cf; --os-r-box: 34px; --os-r-card: 24px; --os-r-slot: 18px; --os-r-day: 50%; --os-r-input: 18px;
  --os-primary-2: var(--os-primary); --os-shadow: 0 14px 40px color-mix(in srgb, var(--os-primary) 20%, transparent); }
.t-dis .head { padding: 1.2rem 1.4rem 1.9rem; background: var(--os-primary); }
.t-dis .head::after { top: auto; right: 0; left: 0; bottom: -1px; width: auto; height: 16px; border-radius: 0;
  background: radial-gradient(circle at 12px 0, transparent 11px, var(--os-surface) 12px) 0 0 / 24px 16px repeat-x; }
.t-dis .head::before { content: ""; position: absolute; right: 18px; top: 10px; width: 56px; height: 56px; border-radius: 50%;
  background: radial-gradient(circle at 30% 30%, rgb(255 255 255 / 45%), rgb(255 255 255 / 8%) 60%), transparent;
  box-shadow: -34px 26px 0 -14px rgb(255 255 255 / 22%), -70px -6px 0 -20px rgb(255 255 255 / 25%); }
.t-dis .step { background: rgb(255 255 255 / 25%); }
.t-dis .progress { margin: .35rem 1.4rem 0; height: 8px; border-radius: 999px; overflow: hidden; }
.t-dis .card { border: 0; background: var(--os-surface-2); box-shadow: inset 0 0 0 1.5px var(--os-border); }
.t-dis .card::before { display: none; }
.t-dis .card:hover, .t-dis .card[aria-pressed="true"] { box-shadow: inset 0 0 0 2px var(--os-primary), 0 8px 18px color-mix(in srgb, var(--os-primary) 18%, transparent); }
.t-dis .btn-primary { background: var(--os-primary); box-shadow: 0 6px 0 color-mix(in srgb, var(--os-primary) 60%, #000); }
.t-dis .group h3::before { content: "🦷"; }
.t-dis .group .slot { background: #fff; border: 2px solid var(--os-border); }
.t-dis .day { border-width: 2px; background: var(--os-surface-2); }
.t-dis .day.today { box-shadow: 0 0 0 3px #fff, 0 0 0 5px var(--os-primary); }

/* ---- Veteriner: sıcak krem, pati izleri, tombul düğmeler, kesikli kartlar */
.box.t-veteriner { --os-font: ui-rounded, "SF Pro Rounded", "Nunito", "Arial Rounded MT Bold", system-ui, sans-serif;
  --os-surface: #fffaf3; --os-surface-2: #fdf0de; --os-text: #3b2314; --os-text-2: #4a2e1b; --os-muted: #7a5a44; --os-faint: #cdb49c;
  --os-border: #efdcc2; --os-input-border: #d9bf9e; --os-r-box: 26px; --os-r-card: 20px; --os-r-btn: 16px; --os-r-slot: 12px;
  --os-r-day: 12px; --os-r-input: 14px; --os-primary-2: var(--os-primary); --os-shadow: 0 18px 40px rgb(122 65 20 / 16%); }
.t-veteriner .head { background: var(--os-primary); }
.t-veteriner .head::after { content: "🐾"; background: none; width: auto; height: auto; top: -14px; right: 10px; font-size: 4.4rem;
  opacity: .22; transform: rotate(-22deg); border-radius: 0; filter: grayscale(1) brightness(3); }
.t-veteriner .body { background: radial-gradient(circle, rgb(194 65 12 / 7%) 2.5px, transparent 3px) 0 0 / 26px 26px; }
.t-veteriner .card { border: 2px dashed var(--os-border); background: var(--os-surface); }
.t-veteriner .card::before { display: none; }
.t-veteriner .card:hover, .t-veteriner .card[aria-pressed="true"] { border-style: solid; border-color: var(--os-primary); background: var(--os-surface); }
.t-veteriner .btn { box-shadow: 0 4px 0 color-mix(in srgb, var(--os-primary) 55%, #000); }
.t-veteriner .btn-primary { background: var(--os-primary); }
.t-veteriner .btn-ghost { box-shadow: 0 4px 0 var(--os-border); }
.t-veteriner .btn:active:not(:disabled) { transform: translateY(3px); box-shadow: none; }
.t-veteriner .group h3::before { content: "🐶"; }
.t-veteriner .group.g1 h3::before { content: "🐱"; } .t-veteriner .group.g2 h3::before { content: "🦉"; }
.t-veteriner .group .slot { background: var(--os-surface); border: 2px solid var(--os-border); box-shadow: 0 3px 0 var(--os-border); }
.t-veteriner .day { border-width: 2px; background: var(--os-surface); }

/* ---- Diyetisyen: taze yeşil, limon vurgusu, yaprak motifi, yuvarlak ve ferah */
.box.t-diyetisyen { --os-font: ui-rounded, "SF Pro Rounded", "Nunito", "Arial Rounded MT Bold", system-ui, sans-serif;
  --os-surface: #fbfdf6; --os-surface-2: #f1f7e4; --os-text: #1f2a10; --os-text-2: #34421f; --os-muted: #5d6a49; --os-faint: #b9c7a0;
  --os-border: #e1ead0; --os-input-border: #c9d8ad; --os-r-box: 24px; --os-r-card: 18px; --os-r-btn: 999px; --os-r-slot: 999px;
  --os-r-day: 14px; --os-r-input: 12px; --os-shadow: 0 18px 40px rgb(63 98 18 / 14%); }
.t-diyetisyen .head { background: radial-gradient(260px 140px at 90% 0%, rgb(250 204 21 / 40%), transparent 70%), linear-gradient(135deg, #3f6212, var(--os-primary)); }
.t-diyetisyen .head::after { content: "🍃"; background: none; width: auto; height: auto; top: -10px; right: 12px; font-size: 3.6rem;
  opacity: .25; transform: rotate(-18deg); border-radius: 0; filter: grayscale(1) brightness(3); }
.t-diyetisyen .card { border: 1.5px solid var(--os-border); background: var(--os-surface); }
.t-diyetisyen .card::before { display: none; }
.t-diyetisyen .card:hover, .t-diyetisyen .card[aria-pressed="true"] { border-color: var(--os-primary); background: #fff; }
.t-diyetisyen .group h3::before { content: "🥗"; }
.t-diyetisyen .group .slot { background: #fff; border: 1.5px solid var(--os-border); }
.t-diyetisyen .day { background: var(--os-surface); }

/* ---- Fizyoterapi: açık mavi, hareket çizgileri, düzenli kartlar ve ilerleme hissi */
.box.t-fizyoterapi { --os-surface: #f5fafd; --os-surface-2: #e9f3fa; --os-text: #0d2233; --os-text-2: #1f3b52; --os-muted: #4f6779;
  --os-faint: #a9bfd0; --os-border: #dbe7f0; --os-input-border: #c1d4e3; --os-r-box: 18px; --os-r-card: 12px; --os-r-btn: 10px;
  --os-r-slot: 8px; --os-r-day: 10px; --os-r-input: 9px; --os-shadow: 0 18px 40px rgb(7 89 133 / 14%); }
.t-fizyoterapi .head { background: repeating-linear-gradient(115deg, rgb(255 255 255 / 8%) 0 2px, transparent 2px 20px), linear-gradient(120deg, #075985, var(--os-primary) 55%, #0891b2); }
.t-fizyoterapi .head::after { display: none; }
.t-fizyoterapi .progress { height: 6px; } .t-fizyoterapi .progress-fill { background: linear-gradient(90deg, #38bdf8, var(--os-primary)); }
.t-fizyoterapi .card { border: 1px solid var(--os-border); border-left: 4px solid #7dd3fc; background: #fff; }
.t-fizyoterapi .card::before { display: none; }
.t-fizyoterapi .card:hover, .t-fizyoterapi .card[aria-pressed="true"] { border-left-color: var(--os-primary); }
.t-fizyoterapi .group h3::before { content: "🏃"; }
.t-fizyoterapi .group .slot { background: #fff; border: 1px solid var(--os-border); }

/* ---- Kadın kuaförü: sıcak fildişi, bakır, saç teli gibi akan çizgiler */
.box.t-kuafor { --os-head-font: "Iowan Old Style", "Palatino Linotype", Palatino, Georgia, serif; --os-head-weight: 500;
  --os-surface: #fdf9f5; --os-surface-2: #f8ede4; --os-text: #35201a; --os-text-2: #4d3027; --os-muted: #7b5c50; --os-faint: #cfb5a6;
  --os-border: #eddccf; --os-input-border: #d9bfae; --os-r-box: 22px; --os-r-card: 16px; --os-r-btn: 999px; --os-r-slot: 999px;
  --os-r-day: 12px; --os-r-input: 12px; --os-primary-2: var(--os-primary); --os-shadow: 0 18px 40px rgb(122 58 40 / 15%); }
.t-kuafor .head { background: repeating-radial-gradient(ellipse 60% 140% at 100% 0%, transparent 0 9px, rgb(255 255 255 / 11%) 9px 10.5px), var(--os-primary); }
.t-kuafor .head::after { display: none; }
.t-kuafor .biz { font-size: 1.3rem; }
.t-kuafor .card { border: 1px solid var(--os-border); background: #fff; }
.t-kuafor .card::before { display: none; }
.t-kuafor .card:hover, .t-kuafor .card[aria-pressed="true"] { border-color: var(--os-primary); background: var(--os-surface-2); }
.t-kuafor .btn-primary { background: var(--os-primary); }
.t-kuafor .group h3::before { content: "✂"; color: var(--os-primary); }
.t-kuafor .group .slot { background: #fff; border: 1px solid var(--os-border); }
.t-kuafor .day { background: #fff; border-width: 1px; }

/* ---- Avukat: lacivert, pirinç çizgi, serif; ölçülü ve sade */
.box.t-hukuk { --os-head-font: "Iowan Old Style", "Palatino Linotype", Palatino, Georgia, serif; --os-head-weight: 600;
  --os-surface: #fcfbf8; --os-surface-2: #f3f1ea; --os-text: #172233; --os-text-2: #2b394d; --os-muted: #596475; --os-faint: #b6bbc4;
  --os-border: #e2dfd6; --os-input-border: #c9c6bb; --os-r-box: 6px; --os-r-card: 4px; --os-r-btn: 4px; --os-r-slot: 3px; --os-r-day: 3px;
  --os-r-input: 4px; --os-primary-2: var(--os-primary); --os-shadow: 0 14px 34px rgb(23 34 51 / 13%); }
.t-hukuk .head { background: var(--os-primary); border-bottom: 3px solid #a98549; padding: 1.35rem 1.4rem; }
.t-hukuk .head::after { display: none; }
.t-hukuk .biz { font-size: 1.3rem; }
.t-hukuk .card { border: 1px solid var(--os-border); background: #fff; }
.t-hukuk .card::before { display: none; }
.t-hukuk .card:hover, .t-hukuk .card[aria-pressed="true"] { border-color: var(--os-primary); transform: none; box-shadow: inset 3px 0 0 #a98549; }
.t-hukuk .card strong { font-family: var(--os-head-font); font-size: 1.08rem; font-weight: 600; }
.t-hukuk .btn { font-weight: 700; }
.t-hukuk .btn-primary { background: var(--os-primary); box-shadow: none; }
.t-hukuk .group h3 { font-family: var(--os-head-font); font-weight: 600; }
.t-hukuk .group h3::before { content: none; }
.t-hukuk .group .slot { background: #fff; border: 1px solid var(--os-border); font-weight: 600; }
.t-hukuk .day { background: #fff; border-width: 1px; font-weight: 600; }
.t-hukuk .code { background: var(--os-surface-2); color: var(--os-text); border: 1px solid #a98549; box-shadow: none; }

/* ---- Mali müşavir: koyu yeşil, defter satırları, düzenli kartlar */
.box.t-musavir { --os-surface: #fafcfb; --os-surface-2: #edf4f1; --os-text: #12271f; --os-text-2: #284238; --os-muted: #52685f; --os-faint: #abc0b7;
  --os-border: #d9e6e0; --os-input-border: #bcd1c8; --os-r-box: 12px; --os-r-card: 8px; --os-r-btn: 8px; --os-r-slot: 6px; --os-r-day: 6px;
  --os-r-input: 7px; --os-primary-2: var(--os-primary); --os-shadow: 0 16px 36px rgb(18 60 45 / 13%); }
.t-musavir .head { background: repeating-linear-gradient(180deg, transparent 0 13px, rgb(255 255 255 / 9%) 13px 14px), var(--os-primary); }
.t-musavir .head::after { display: none; }
.t-musavir .card { border: 1px solid var(--os-border); background: #fff; }
.t-musavir .card::before { display: none; }
.t-musavir .card:hover, .t-musavir .card[aria-pressed="true"] { border-color: var(--os-primary); background: var(--os-surface-2); }
.t-musavir .btn-primary { background: var(--os-primary); }
.t-musavir .group h3 { border-bottom: 1px solid var(--os-border); padding-bottom: .3rem; }
.t-musavir .group h3::before { content: none; }
.t-musavir .group .slot { background: #fff; border: 1px solid var(--os-border); }
.t-musavir .day { background: #fff; border-width: 1px; }

/* ---- Danışmanlık: sakin kum, serif, gölgesiz, ince çizgiler, bol boşluk */
.box.t-danisman { --os-head-font: "Iowan Old Style", "Palatino Linotype", Palatino, Georgia, serif; --os-head-weight: 400;
  --os-surface: #fbfaf7; --os-surface-2: #f3efe7; --os-text: #26302a; --os-text-2: #34403a; --os-muted: #5d6a62; --os-faint: #b8b3a6;
  --os-border: #e4ded2; --os-input-border: #cdc4b4; --os-r-box: 4px; --os-r-card: 2px; --os-r-btn: 2px; --os-r-slot: 2px; --os-r-day: 50%;
  --os-r-input: 2px; --os-primary-2: var(--os-primary); --os-shadow: none; border-color: var(--os-border); }
.t-danisman .head { background: transparent; color: var(--os-text); flex-direction: column; gap: .3rem; padding: 1.6rem 1.25rem 1.1rem;
  text-align: center; border-bottom: 1px solid var(--os-border); }
.t-danisman .head::after { display: none; }
.t-danisman .head::before { content: ""; width: 34px; height: 2px; background: var(--os-primary); order: 2; }
.t-danisman .biz { font-size: 1.45rem; }
.t-danisman .step { margin: 0; order: 3; background: none; color: var(--os-muted); font-style: italic; font-weight: 400; }
.t-danisman .progress { height: 2px; background: transparent; }
.t-danisman .body { padding: 1.5rem 1.6rem 1.7rem; }
.t-danisman h2 { font-size: 1.35rem; }
.t-danisman .list { gap: 0; border-top: 1px solid var(--os-border); }
.t-danisman .card { border: 0; border-bottom: 1px solid var(--os-border); background: transparent; padding: 1rem .25rem; }
.t-danisman .card::before { display: none; }
.t-danisman .card:hover, .t-danisman .card[aria-pressed="true"] { background: var(--os-surface-2); transform: none; box-shadow: none; }
.t-danisman .card strong { font-family: var(--os-head-font); font-size: 1.1rem; font-weight: 400; }
.t-danisman .card .meta > * { background: none; padding: 0; font-weight: 400; color: var(--os-muted); }
.t-danisman .card .meta > * + *::before { content: "· "; }
.t-danisman .btn { font-weight: 600; letter-spacing: .06em !important; text-transform: uppercase !important; font-size: .85rem; }
.t-danisman .btn-primary { background: var(--os-primary); box-shadow: none; }
.t-danisman .btn-primary:hover:not(:disabled) { box-shadow: none; filter: brightness(1.1); }
.t-danisman .group h3 { font-weight: 400; font-style: italic; color: var(--os-muted); }
.t-danisman .group h3::before { content: none; }
.t-danisman .group .slot { background: transparent; border: 1px solid var(--os-border); font-weight: 500; }
.t-danisman .day { background: transparent; border-color: transparent; font-weight: 500; }
.t-danisman .day:not(:disabled):not(.full) { text-decoration: underline; text-decoration-color: var(--os-primary); text-underline-offset: 4px; }
.t-danisman .back, .t-danisman .nav { background: transparent; border: 1px solid var(--os-border); }
.t-danisman .summary { background: transparent; }
.t-danisman .code { background: transparent; color: var(--os-text); border: 1px solid var(--os-text); box-shadow: none; font-weight: 400; }

/* ---- Berber: kömür başlık, berber direği şeridi, eski usul büyük harfler, keskin gölgeli kartlar */
.box.t-berber { --os-head-font: Rockwell, "Roboto Slab", "Courier New", Georgia, serif; --os-head-transform: uppercase; --os-head-spacing: .06em;
  --os-surface: #f7f1e6; --os-surface-2: #efe5d3; --os-text: #1c1917; --os-text-2: #292524; --os-muted: #57534e; --os-faint: #b5a891;
  --os-border: #d6c9b3; --os-input-border: #a8977a; --os-r-box: 4px; --os-r-card: 0; --os-r-btn: 0; --os-r-slot: 0; --os-r-day: 0;
  --os-r-input: 0; --os-primary-2: var(--os-primary); --os-shadow: 8px 8px 0 #1c1917; border: 2px solid #1c1917; }
.t-berber .head { background: #1c1917; color: #f7f1e6; padding-bottom: 1.6rem; }
.t-berber .head::after { top: auto; right: 0; left: 0; bottom: 0; width: auto; height: 10px; border-radius: 0;
  background: repeating-linear-gradient(-45deg, #b91c1c 0 9px, #f7f1e6 9px 18px, #1d4ed8 18px 27px, #f7f1e6 27px 36px); }
.t-berber .head::before { content: "✂"; font-size: 1.4rem; color: #f7f1e6; order: -1; }
.t-berber .step { background: transparent; border: 1px solid #a8a29e; border-radius: 0; font-family: var(--os-head-font); }
.t-berber .progress { background: var(--os-surface-2); } .t-berber .progress-fill { border-radius: 0; }
.t-berber h2 { font-size: 1.15rem; border-bottom: 2px solid #1c1917; padding-bottom: .35rem; }
.t-berber .card { border: 2px solid #1c1917; background: #fffdf8; box-shadow: 4px 4px 0 #1c1917; }
.t-berber .card::before { display: none; }
.t-berber .card:hover, .t-berber .card[aria-pressed="true"] { background: #fffdf8; transform: translate(-2px, -2px); box-shadow: 6px 6px 0 var(--os-primary); border-color: #1c1917; }
.t-berber .card strong { font-family: var(--os-head-font); text-transform: uppercase !important; letter-spacing: .04em !important; }
.t-berber .card .meta > * { border-radius: 0; background: #1c1917; color: #f7f1e6; }
.t-berber .btn { text-transform: uppercase !important; letter-spacing: .08em !important; font-family: var(--os-head-font); }
.t-berber .btn-primary { background: var(--os-primary); box-shadow: 4px 4px 0 #1c1917; border: 2px solid #1c1917; }
.t-berber .btn-primary:hover:not(:disabled) { transform: translate(-2px, -2px); box-shadow: 6px 6px 0 #1c1917; }
.t-berber .btn-ghost { border: 2px solid #1c1917; }
.t-berber .back, .t-berber .nav { border-radius: 0; background: transparent; border: 2px solid #1c1917; }
.t-berber .group h3 { font-family: var(--os-head-font); text-transform: uppercase !important; letter-spacing: .1em !important; }
.t-berber .group h3::before { content: "✂"; }
.t-berber .group .slot { background: #fffdf8; border: 2px solid #1c1917; }
.t-berber .day { background: #fffdf8; border: 2px solid #d6c9b3; }
.t-berber .summary { background: #fffdf8; border: 2px dashed #1c1917; }
.t-berber .code { border: 2px solid #1c1917; box-shadow: 4px 4px 0 #1c1917; background: var(--os-primary); }

/* ---- Güzellik merkezi: pudra pembesi, altın çizgiler, zarif italik başlık, yuvarlak saatler */
.box.t-guzellik { --os-head-font: Didot, "Bodoni 72", "Playfair Display", "Times New Roman", Georgia, serif; --os-head-weight: 400;
  --os-surface: #fffafb; --os-surface-2: #fdf2f5; --os-text: #3f1d2b; --os-text-2: #4c2433; --os-muted: #7d5566; --os-faint: #d6b3c1;
  --os-border: #f3d9e2; --os-input-border: #e2b8c8; --os-gold: #b08d57; --os-r-box: 28px; --os-r-card: 22px; --os-r-day: 50%; --os-r-input: 999px;
  --os-shadow: 0 20px 50px rgb(190 24 93 / 12%); border: 1px solid #ead9bf; }
.t-guzellik .head { background: linear-gradient(135deg, #fdf2f8, #fbe4ee 60%, #f8e7d6); color: var(--os-text); flex-direction: column;
  gap: .25rem; padding: 1.5rem 1.25rem 1.2rem; text-align: center; border-bottom: 1px solid #ead9bf; }
.t-guzellik .head::before { content: "✦  ✧  ✦"; color: var(--os-gold); font-size: .8rem; letter-spacing: .3em; }
.t-guzellik .head::after { display: none; }
.t-guzellik .biz { font-size: 1.6rem; font-style: italic; }
.t-guzellik .step { margin: 0; background: transparent; color: var(--os-muted); letter-spacing: .14em !important; text-transform: uppercase !important;
  font-size: .68rem; font-weight: 600; }
.t-guzellik .progress { height: 2px; background: #f3e6d4; }
.t-guzellik .progress-fill { background: linear-gradient(90deg, var(--os-gold), var(--os-primary)); }
.t-guzellik h2 { font-style: italic; font-size: 1.45rem; text-align: center; }
.t-guzellik .card { border: 1px solid #ead9bf; text-align: center; }
.t-guzellik .card::before { display: none; }
.t-guzellik .card.has-photo { text-align: left; }
.t-guzellik .card:hover, .t-guzellik .card[aria-pressed="true"] { border-color: var(--os-gold); background: var(--os-surface-2);
  box-shadow: 0 10px 26px rgb(190 24 93 / 14%); }
.t-guzellik .card strong { font-family: var(--os-head-font); font-size: 1.2rem; font-weight: 400; }
.t-guzellik .card .meta { justify-content: center; }
.t-guzellik .card .meta > * { background: transparent; border: 1px solid #ead9bf; font-weight: 600; }
.t-guzellik .btn { letter-spacing: .12em !important; text-transform: uppercase !important; font-size: .82rem; font-weight: 700; }
.t-guzellik .btn-primary { background: var(--os-primary); box-shadow: inset 0 0 0 1px rgb(255 255 255 / 40%), 0 0 0 1px var(--os-gold),
  0 10px 24px rgb(190 24 93 / 22%); }
.t-guzellik .group h3 { justify-content: center; font-family: var(--os-head-font); font-style: italic; font-weight: 400; font-size: 1rem; }
.t-guzellik .group h3::before { content: "❀"; color: var(--os-gold); }
.t-guzellik .group .slot { background: var(--os-surface); border: 1px solid #ead9bf; font-weight: 600; }
.t-guzellik .day { background: var(--os-surface); border: 1px solid var(--os-border); font-weight: 600; }
.t-guzellik .day.today { box-shadow: inset 0 0 0 1.5px var(--os-gold); }
.t-guzellik .summary { border-color: #ead9bf; }
.t-guzellik .code { background: var(--os-surface-2); color: var(--os-text); border: 1px solid var(--os-gold); box-shadow: none; font-weight: 400;
  font-family: var(--os-head-font) !important; }

/* ---- Spa & masaj: toprak tonları, yaprak, çakıl taşı köşeler */
.box.t-spa { --os-head-font: "Optima", "Candara", "Segoe UI", system-ui, sans-serif; --os-head-weight: 500; --os-head-spacing: .04em;
  --os-surface: #f6f3ec; --os-surface-2: #ede8dc; --os-text: #2f3426; --os-text-2: #3b4130; --os-muted: #606652; --os-faint: #b9b39f;
  --os-border: #ddd6c4; --os-input-border: #c2b9a0; --os-r-box: 36px 36px 28px 28px; --os-r-card: 26px 16px 24px 14px; --os-r-btn: 26px;
  --os-r-slot: 16px 22px 14px 20px; --os-r-day: 42% 58% 50% 46%; --os-r-input: 16px; --os-primary-2: var(--os-primary);
  --os-shadow: 0 24px 60px rgb(64 58 40 / 16%); border: 0; }
.t-spa .head { background: var(--os-primary); padding: 1.4rem 1.4rem; }
.t-spa .head::after { width: 110px; height: 110px; top: -30px; right: -10px; border-radius: 0 100% 0 100%; transform: rotate(18deg);
  background: rgb(255 255 255 / 13%); }
.t-spa .head::before { content: ""; position: absolute; width: 70px; height: 70px; right: 74px; bottom: -42px; border-radius: 0 100% 0 100%;
  transform: rotate(-30deg); background: rgb(255 255 255 / 10%); }
.t-spa .step { background: rgb(255 255 255 / 16%); font-weight: 500; letter-spacing: .06em !important; }
.t-spa .progress { height: 4px; background: var(--os-surface-2); }
.t-spa .body { padding: 1.4rem 1.5rem 1.6rem; }
.t-spa .card { border: 0; background: #fbf9f4; box-shadow: 0 2px 0 var(--os-border), 0 10px 24px rgb(64 58 40 / 7%); }
.t-spa .card::before { display: none; }
.t-spa .card:hover, .t-spa .card[aria-pressed="true"] { background: #fff; box-shadow: 0 0 0 2px var(--os-primary), 0 14px 30px rgb(64 58 40 / 12%); }
.t-spa .card strong { font-family: var(--os-head-font); font-weight: 500; letter-spacing: .03em !important; }
.t-spa .card .meta > * { background: var(--os-surface-2); font-weight: 500; }
.t-spa .btn-primary { background: var(--os-primary); box-shadow: 0 12px 26px color-mix(in srgb, var(--os-primary) 30%, transparent); font-weight: 600;
  letter-spacing: .05em !important; }
.t-spa .group h3 { font-weight: 500; letter-spacing: .05em !important; }
.t-spa .group h3::before { content: "🌿"; }
.t-spa .group .slot { background: #fbf9f4; border: 1px solid var(--os-border); font-weight: 600; }
.t-spa .day { background: #fbf9f4; border: 1px solid var(--os-border); font-weight: 600; }
.t-spa .summary { background: #fbf9f4; }

/* ---- Spor salonu: koyu, neon, eğik düğmeler, kalın büyük harfler */
.box.t-spor { --os-font: "Helvetica Neue", Arial, system-ui, sans-serif;
  --os-head-font: Impact, "Haettenschweiler", "Arial Narrow Bold", "Arial Black", sans-serif; --os-head-weight: 400; --os-head-transform: uppercase;
  --os-head-spacing: .04em; --os-surface: #0b0b0f; --os-surface-2: #17171f; --os-text: #f4f4f5; --os-text-2: #e4e4e7; --os-muted: #a1a1aa;
  --os-faint: #52525b; --os-border: #2a2a33; --os-input-border: #45454f; --os-r-box: 6px; --os-r-card: 4px; --os-r-btn: 3px; --os-r-slot: 3px;
  --os-r-day: 3px; --os-r-input: 3px; --os-primary-2: var(--os-primary);
  --os-tint: color-mix(in srgb, var(--os-primary) 14%, var(--os-surface-2)); --os-tint-2: color-mix(in srgb, var(--os-primary) 26%, var(--os-surface-2));
  --os-line: var(--os-border); --os-shadow: 0 0 0 1px #000, 0 24px 60px rgb(0 0 0 / 45%); border-color: var(--os-border); color-scheme: dark; }
.t-spor .head { background: #0b0b0f; color: #fff; border-bottom: 2px solid var(--os-primary); }
.t-spor .head::after { right: -24px; top: 0; bottom: 0; height: auto; width: 150px; border-radius: 0;
  background: repeating-linear-gradient(115deg, var(--os-primary) 0 9px, transparent 9px 22px); opacity: .85;
  -webkit-mask-image: linear-gradient(90deg, transparent, #000 60%); mask-image: linear-gradient(90deg, transparent, #000 60%); }
.t-spor .biz { font-size: 1.5rem; }
.t-spor .step { background: var(--os-primary); color: var(--os-on-primary); border-radius: 0; transform: skewX(-12deg); font-weight: 900;
  text-transform: uppercase !important; }
.t-spor .progress { background: var(--os-surface-2); height: 4px; } .t-spor .progress-fill { border-radius: 0; box-shadow: 0 0 12px var(--os-primary); }
.t-spor h2 { font-size: 1.55rem; }
.t-spor .card { background: var(--os-surface-2); border: 1px solid var(--os-border); border-left: 4px solid #3f3f46; }
.t-spor .card::before { display: none; }
.t-spor .card:hover, .t-spor .card[aria-pressed="true"] { background: #1d1d27; border-color: var(--os-border); border-left-color: var(--os-primary);
  box-shadow: -6px 0 18px -6px var(--os-primary); }
.t-spor .card strong { font-family: var(--os-head-font); font-weight: 400; text-transform: uppercase !important; letter-spacing: .05em !important; font-size: 1.15rem; }
.t-spor .card .meta > * { background: #26262f; color: #e4e4e7; border-radius: 2px; }
.t-spor .btn { transform: skewX(-10deg); text-transform: uppercase !important; letter-spacing: .08em !important; font-weight: 900; }
.t-spor .btn-primary { background: var(--os-primary); box-shadow: 0 0 22px color-mix(in srgb, var(--os-primary) 45%, transparent); }
.t-spor .btn-primary:hover:not(:disabled) { transform: skewX(-10deg) translateY(-1px); box-shadow: 0 0 30px var(--os-primary); }
.t-spor .btn-ghost { background: transparent; color: #f4f4f5; border-color: #52525b; }
.t-spor .btn-ghost:hover:not(:disabled) { background: #1d1d27; border-color: var(--os-primary); }
.t-spor .back, .t-spor .nav { background: var(--os-surface-2); color: #f4f4f5; border-radius: 3px; }
.t-spor .group h3 { text-transform: uppercase !important; letter-spacing: .12em !important; font-size: .75rem; color: var(--os-muted); }
.t-spor .group h3::before { content: "⚡"; }
.t-spor .group .slot { border-left: 3px solid var(--os-primary); }
.t-spor .group .slot:hover { box-shadow: 0 0 16px var(--os-primary); }
.t-spor .day { background: var(--os-surface-2); border: 1px solid var(--os-border); }
.t-spor .day:hover:not(:disabled) { box-shadow: 0 0 14px var(--os-primary); }
.t-spor input[type=text], .t-spor input[type=tel], .t-spor input[type=email], .t-spor input[type=date], .t-spor textarea { background: var(--os-surface-2); }
.t-spor .summary { background: var(--os-surface-2); border-color: var(--os-border); }
.t-spor .code { transform: skewX(-6deg); }

/* ---- Halı saha: saha çizgili başlık, skorbord saatler */
.box.t-halisaha { --os-head-font: "Arial Narrow", "Roboto Condensed", "Helvetica Neue", Arial, sans-serif; --os-head-transform: uppercase;
  --os-head-spacing: .03em; --os-surface: #f7faf5; --os-surface-2: #ecf3e8; --os-text: #0f2a17; --os-text-2: #183a22; --os-muted: #4d6455;
  --os-faint: #a7bba9; --os-border: #d3e3d3; --os-input-border: #a9c3ab; --os-board: #0b1f12; --os-led: #fde047;
  --os-r-box: 14px; --os-r-card: 8px; --os-r-btn: 8px; --os-r-slot: 4px; --os-r-day: 6px; --os-r-input: 8px; --os-primary-2: var(--os-primary);
  --os-shadow: 0 16px 36px rgb(15 42 23 / 18%); }
.t-halisaha .head { padding: 1.3rem 1.25rem; box-shadow: inset 0 0 0 3px rgb(255 255 255 / 55%), inset 0 0 0 7px var(--os-primary);
  background: repeating-linear-gradient(90deg, rgb(255 255 255 / 0) 0 38px, rgb(255 255 255 / 9%) 38px 76px), var(--os-primary); }
.t-halisaha .head::after { width: 74px; height: 74px; left: 50%; top: 50%; right: auto; transform: translate(-50%, -50%);
  background: transparent; border: 2px solid rgb(255 255 255 / 40%); }
.t-halisaha .head::before { content: ""; position: absolute; left: 50%; top: 0; bottom: 0; width: 2px; background: rgb(255 255 255 / 40%); }
.t-halisaha .biz { font-size: 1.3rem; text-shadow: 0 2px 0 rgb(0 0 0 / 25%); }
.t-halisaha .step { background: var(--os-board); color: var(--os-led); border-radius: 4px; font-family: ui-monospace, Menlo, Consolas, monospace;
  border: 1px solid #27412f; }
.t-halisaha .progress { height: 6px; background: var(--os-board); } .t-halisaha .progress-fill { border-radius: 0; background: var(--os-led); }
.t-halisaha .card { border: 1px solid var(--os-border); border-left: 6px solid var(--os-primary); background: #fff; }
.t-halisaha .card::before { display: none; }
.t-halisaha .card:hover, .t-halisaha .card[aria-pressed="true"] { background: #fff; border-color: var(--os-primary); }
.t-halisaha .card strong { font-family: var(--os-head-font); text-transform: uppercase !important; letter-spacing: .03em !important; font-size: 1.08rem; }
.t-halisaha .card .meta > * { border-radius: 3px; background: var(--os-board); color: #e2f5e7; font-weight: 700; }
.t-halisaha .btn { text-transform: uppercase !important; letter-spacing: .06em !important; }
.t-halisaha .btn-primary { background: var(--os-primary); box-shadow: 0 4px 0 color-mix(in srgb, var(--os-primary) 55%, #000); }
.t-halisaha .group h3 { text-transform: uppercase !important; letter-spacing: .08em !important; font-size: .75rem; }
.t-halisaha .group h3::before { content: "⚽"; }
.t-halisaha .group .slot { background: var(--os-board); color: var(--os-led); border: 1px solid #27412f; font-family: ui-monospace, Menlo, Consolas, monospace;
  font-size: 1.05rem; text-shadow: 0 0 8px rgb(253 224 71 / 45%); }
.t-halisaha .group .slot:hover { background: var(--os-primary); color: #fff; text-shadow: none; }
.t-halisaha .day { background: #fff; border: 1.5px solid var(--os-border); }
.t-halisaha .code { background: var(--os-board); color: var(--os-led); box-shadow: inset 0 0 0 2px #27412f; text-shadow: 0 0 10px rgb(253 224 71 / 50%); }

/* ---- Tenis / padel kortu: mavi kort, beyaz çizgiler, top sarısı */
.box.t-kort { --os-head-font: Futura, "Century Gothic", "Avenir Next", "Trebuchet MS", sans-serif; --os-head-weight: 700;
  --os-surface-2: #eef3fb; --os-text: #0f1d3a; --os-text-2: #1b2b50; --os-muted: #4a5878; --os-faint: #a9b4cb; --os-border: #d8e0f0;
  --os-input-border: #b4c2de; --os-ball: #d4ff3a; --os-r-box: 18px; --os-r-card: 12px; --os-r-btn: 12px; --os-r-slot: 10px; --os-r-day: 50%;
  --os-r-input: 10px; --os-primary-2: var(--os-primary); --os-today: #84cc16; }
.t-kort .head { padding: 1.2rem 1.35rem; }
.t-kort .head::after { inset: 8px; width: auto; height: auto; border-radius: 0; border: 2px solid rgb(255 255 255 / 45%);
  background: linear-gradient(rgb(255 255 255 / 45%), rgb(255 255 255 / 45%)) 50% 100% / 2px 7px no-repeat,
              linear-gradient(rgb(255 255 255 / 45%), rgb(255 255 255 / 45%)) 50% 0 / 2px 7px no-repeat; }
.t-kort .head::before { content: ""; order: -1; flex: none; width: 26px; height: 26px; border-radius: 50%; z-index: 1;
  background: radial-gradient(circle at -4px 50%, transparent 10px, #fff 10.5px 12px, transparent 12.5px),
              radial-gradient(circle at 30px 50%, transparent 10px, #fff 10.5px 12px, transparent 12.5px), var(--os-ball);
  box-shadow: 0 2px 6px rgb(0 0 0 / 30%); }
.t-kort .biz { font-style: italic; font-size: 1.2rem; }
.t-kort .step { background: var(--os-ball); color: #0f1d3a; }
.t-kort .progress-fill { background: var(--os-ball); box-shadow: inset 0 -1px 0 rgb(0 0 0 / 15%); }
.t-kort .progress { background: color-mix(in srgb, var(--os-primary) 85%, #000); height: 6px; }
.t-kort h2 { font-style: italic; }
.t-kort .card::before { width: 100%; height: 4px; bottom: auto; background: var(--os-border); }
.t-kort .card { padding-top: 1rem; }
.t-kort .card:hover::before, .t-kort .card[aria-pressed="true"]::before { background: var(--os-ball); }
.t-kort .card strong { font-family: var(--os-head-font); font-style: italic; }
.t-kort .btn-primary { background: var(--os-primary); box-shadow: 0 6px 16px color-mix(in srgb, var(--os-primary) 35%, transparent); font-style: italic; }
.t-kort .group h3::before { content: "🎾"; }
.t-kort .group .slot { background: #fff; border: 1.5px solid var(--os-border); }
.t-kort .group .slot:hover, .t-kort .day:hover:not(:disabled) { background: var(--os-ball); color: #0f1d3a; }
.t-kort .day { background: #fff; }
.t-kort .code { background: var(--os-primary); box-shadow: inset 0 0 0 3px var(--os-primary), inset 0 0 0 5px rgb(255 255 255 / 60%); }

/* ---- Dövme stüdyosu: siyah mürekkep, gotik başlık, çift çerçeve, damga saatler */
.box.t-dovme { --os-head-font: "Luminari", "Old English Text MT", "UnifrakturCook", "Blackadder ITC", Georgia, serif; --os-head-weight: 400;
  --os-font: Georgia, "Times New Roman", serif; --os-surface: #121010; --os-surface-2: #1c1918; --os-text: #f5efe6; --os-text-2: #e9e1d4;
  --os-muted: #b3a89a; --os-faint: #5a514b; --os-border: #3a3330; --os-input-border: #5a504a; --os-bone: #f5efe6;
  --os-r-box: 0; --os-r-card: 0; --os-r-btn: 0; --os-r-slot: 0; --os-r-day: 0; --os-r-input: 0; --os-primary-2: var(--os-primary);
  --os-tint: #1f1b1a; --os-tint-2: #2a2423; --os-line: var(--os-border); --os-shadow: 0 0 0 6px #121010, 0 0 0 7px #3a3330, 0 30px 60px rgb(0 0 0 / 50%);
  border-color: #3a3330; color-scheme: dark; margin: 8px auto; }
.t-dovme .head { background: #121010; color: var(--os-bone); justify-content: center; text-align: center; flex-wrap: wrap; gap: .3rem .8rem;
  padding: 1.4rem 1rem 1.1rem; border-bottom: 3px double var(--os-primary); }
.t-dovme .head::before, .t-dovme .head::after { content: "✠"; position: static; width: auto; height: auto; background: none; border-radius: 0;
  color: var(--os-primary); font-size: 1.1rem; }
.t-dovme .head::after { order: 2; }
.t-dovme .biz { font-size: 1.65rem; }
.t-dovme .head-text { order: 1; }
.t-dovme .step { order: 3; flex-basis: 100%; margin: 0; background: none; color: var(--os-muted); font-style: italic; font-weight: 400; }
.t-dovme .progress { height: 2px; background: #2a2423; } .t-dovme .progress-fill { border-radius: 0; }
.t-dovme h2 { font-size: 1.5rem; text-align: center; }
.t-dovme .card { background: transparent; border: 1px solid var(--os-border); outline: 1px solid var(--os-border); outline-offset: -6px; padding: 1rem 1.2rem; }
.t-dovme .card::before { display: none; }
.t-dovme .card:hover, .t-dovme .card[aria-pressed="true"] { background: #1a1615; border-color: var(--os-primary); outline-color: var(--os-primary); box-shadow: none; }
.t-dovme .card strong { font-size: 1.1rem; letter-spacing: .03em !important; }
.t-dovme .card .meta > * { background: transparent; border: 1px solid var(--os-border); border-radius: 0; color: var(--os-muted); font-weight: 400; font-style: italic; }
.t-dovme .btn { text-transform: uppercase !important; letter-spacing: .18em !important; font-size: .8rem; }
.t-dovme .btn-primary { background: var(--os-primary); box-shadow: 0 0 0 1px #121010, 0 0 0 2px var(--os-primary); }
.t-dovme .btn-ghost { background: transparent; color: var(--os-bone); border: 1px solid var(--os-bone); }
.t-dovme .back, .t-dovme .nav { background: transparent; color: var(--os-bone); border: 1px solid var(--os-border); }
.t-dovme .group h3 { justify-content: center; font-family: var(--os-head-font); font-weight: 400; font-size: 1.05rem; color: var(--os-bone); }
.t-dovme .group h3::before { content: "✦"; color: var(--os-primary); font-size: .8rem; }
.t-dovme .group .slot { background: transparent; border: 1px dashed #5a504a; color: var(--os-bone); font-family: ui-monospace, Menlo, monospace; }
.t-dovme .group .slot:hover { transform: rotate(-3deg) scale(1.04); background: var(--os-primary); border-style: solid; }
.t-dovme .day { background: transparent; border: 1px solid var(--os-border); color: var(--os-bone); }
.t-dovme input[type=text], .t-dovme input[type=tel], .t-dovme input[type=email], .t-dovme input[type=date], .t-dovme textarea {
  background: transparent; border-width: 0 0 1px; }
.t-dovme .summary { background: transparent; border: 1px solid var(--os-border); }
.t-dovme .code { background: transparent; color: var(--os-bone); border: 2px solid var(--os-primary); box-shadow: none; transform: rotate(-1.5deg); }

/* ---- Fotoğraf stüdyosu: film şeridi, polaroid kartlar, daktilo */
.box.t-foto { --os-head-font: "American Typewriter", "Courier New", Courier, monospace; --os-head-weight: 700;
  --os-surface: #f4f4f5; --os-surface-2: #e9e9ec; --os-text: #111111; --os-text-2: #27272a; --os-muted: #52525b; --os-faint: #a1a1aa;
  --os-border: #d4d4d8; --os-input-border: #a1a1aa; --os-r-box: 2px; --os-r-card: 2px; --os-r-btn: 2px; --os-r-slot: 0; --os-r-day: 0;
  --os-r-input: 2px; --os-primary-2: var(--os-primary); --os-tint: #ececef; --os-tint-2: #dedee2; --os-line: var(--os-border);
  --os-shadow: 0 20px 44px rgb(0 0 0 / 22%); border-color: #111; }
.t-foto .head { background: #111; color: #fafafa; padding: 1.55rem 1.25rem; }
.t-foto .head::before, .t-foto .head::after { content: ""; position: absolute; left: 0; right: 0; width: auto; height: 8px; border-radius: 0;
  background: repeating-linear-gradient(90deg, transparent 0 6px, #fafafa 6px 14px, transparent 14px 20px); opacity: .85; }
.t-foto .head::before { top: 5px; } .t-foto .head::after { top: auto; bottom: 5px; }
.t-foto .step { background: var(--os-primary); color: var(--os-on-primary); border-radius: 0; font-family: var(--os-head-font); }
.t-foto .progress { background: #27272a; height: 4px; } .t-foto .progress-fill { border-radius: 0; }
.t-foto h2::before { content: "▸ "; color: var(--os-primary); }
.t-foto .list { gap: .9rem; }
.t-foto .card { background: #fff; border: 0; padding: .8rem .9rem 1.4rem; box-shadow: 0 2px 6px rgb(0 0 0 / 14%); }
.t-foto .card::before { display: none; }
.t-foto .card:nth-child(odd) { transform: rotate(-.6deg); } .t-foto .card:nth-child(even) { transform: rotate(.5deg); }
.t-foto .card:hover, .t-foto .card[aria-pressed="true"] { transform: rotate(0) scale(1.01); background: #fff; box-shadow: 0 10px 24px rgb(0 0 0 / 22%), 0 0 0 2px var(--os-primary); }
.t-foto .card strong { font-family: var(--os-head-font); }
.t-foto .card .meta > * { background: #111; color: #fafafa; border-radius: 0; font-family: ui-monospace, Menlo, monospace; font-weight: 500; }
.t-foto .card .photo { border-radius: 0; filter: grayscale(1); }
.t-foto .btn { font-family: var(--os-head-font); text-transform: lowercase !important; letter-spacing: .03em !important; }
.t-foto .btn-primary { background: #111; color: #fafafa; box-shadow: 4px 4px 0 var(--os-primary); }
.t-foto .btn-primary:hover:not(:disabled) { box-shadow: 6px 6px 0 var(--os-primary); transform: translate(-1px, -1px); }
.t-foto .group h3 { font-family: var(--os-head-font); font-weight: 400; }
.t-foto .group h3::before { content: "🎞"; }
.t-foto .group .slot { background: #fff; border: 1px solid #111; font-family: ui-monospace, Menlo, monospace; font-weight: 600; }
.t-foto .group .slot:hover { background: #111; color: #fafafa; box-shadow: inset 0 -3px 0 var(--os-primary); }
.t-foto .day { background: #fff; border: 1px solid var(--os-border); font-family: ui-monospace, Menlo, monospace; }
.t-foto .day:hover:not(:disabled) { background: #111; color: #fafafa; }
.t-foto .code { background: #111; color: #fafafa; box-shadow: 6px 6px 0 var(--os-primary); }

/* ---- Oto servis: çelik gri, ikaz şeridi, plaka saatler */
.box.t-oto { --os-head-font: "Arial Narrow", "DIN Alternate", "Roboto Condensed", "Helvetica Neue", Arial, sans-serif; --os-head-transform: uppercase;
  --os-head-spacing: .05em; --os-surface: #f3f4f6; --os-surface-2: #e5e7eb; --os-text: #111827; --os-text-2: #1f2937; --os-muted: #4b5563;
  --os-faint: #9ca3af; --os-border: #d1d5db; --os-input-border: #9ca3af; --os-r-box: 6px; --os-r-card: 4px; --os-r-btn: 4px; --os-r-slot: 5px;
  --os-r-day: 4px; --os-r-input: 4px; --os-primary-2: var(--os-primary); --os-hazard: repeating-linear-gradient(-45deg, #facc15 0 12px, #111827 12px 24px);
  --os-shadow: 0 16px 36px rgb(17 24 39 / 22%); border: 1px solid #9ca3af; }
.t-oto .head { background: linear-gradient(180deg, #374151, #1f2937); color: #f9fafb; padding-bottom: 1.55rem; }
.t-oto .head::after { top: auto; left: 0; right: 0; bottom: 0; width: auto; height: 10px; border-radius: 0; background: var(--os-hazard); }
.t-oto .head::before { content: "🔧"; order: -1; font-size: 1.25rem; }
.t-oto .step { background: #facc15; color: #111827; border-radius: 3px; font-family: ui-monospace, Menlo, monospace; }
.t-oto .progress { background: #d1d5db; height: 6px; } .t-oto .progress-fill { border-radius: 0; background: var(--os-hazard); }
.t-oto h2 { font-size: 1.25rem; }
.t-oto .card { background: linear-gradient(180deg, #ffffff, #f3f4f6); border: 1px solid #9ca3af; padding-left: 1.5rem; }
.t-oto .card::before { width: 8px; background: #d1d5db; }
.t-oto .card:hover::before, .t-oto .card[aria-pressed="true"]::before { background: var(--os-hazard); }
.t-oto .card:hover, .t-oto .card[aria-pressed="true"] { background: #fff; border-color: #111827; }
.t-oto .card strong { font-family: var(--os-head-font); text-transform: uppercase !important; letter-spacing: .04em !important; }
.t-oto .card .meta > * { border-radius: 3px; background: #111827; color: #f9fafb; font-family: ui-monospace, Menlo, monospace; font-weight: 600; }
.t-oto .btn { text-transform: uppercase !important; letter-spacing: .08em !important; font-family: var(--os-head-font); }
.t-oto .btn-primary { background: var(--os-primary); border: 2px solid #111827; box-shadow: 0 4px 0 #111827; }
.t-oto .btn-primary:hover:not(:disabled) { box-shadow: 0 6px 0 #111827; }
.t-oto .group h3 { text-transform: uppercase !important; letter-spacing: .1em !important; font-size: .74rem; }
.t-oto .group h3::before { content: "🚗"; }
.t-oto .group .slot { background: #fff; color: #111827; border: 2px solid #111827; border-left: 9px solid #1d4ed8;
  font-family: ui-monospace, Menlo, Consolas, monospace; font-size: 1rem; letter-spacing: .04em !important; }
.t-oto .group .slot:hover { background: #facc15; color: #111827; border-color: #111827; border-left-color: #1d4ed8; }
.t-oto .day { background: #fff; border: 1px solid #9ca3af; }
.t-oto .code { background: #fff; color: #111827; border: 3px solid #111827; border-left: 16px solid #1d4ed8; box-shadow: none; }

/* ---- Eğitim: kara tahta başlık, çizgili defter, yapışkan not kartları */
.box.t-egitim { --os-head-font: "Chalkboard SE", "Chalkboard", "Comic Sans MS", "Segoe Print", "Marker Felt", cursive; --os-head-weight: 700;
  --os-surface: #fffef8; --os-surface-2: #fefce8; --os-text: #1e293b; --os-text-2: #334155; --os-muted: #57637a; --os-faint: #b4bccb;
  --os-border: #e2e8f0; --os-input-border: #b6c0d3; --os-r-box: 12px; --os-r-card: 3px; --os-r-btn: 10px; --os-r-slot: 8px; --os-r-day: 6px;
  --os-r-input: 8px; --os-primary-2: var(--os-primary); --os-shadow: 0 16px 36px rgb(30 41 59 / 18%); border: 1px solid #cbd5e1; }
.t-egitim .head { background: radial-gradient(ellipse at 30% 20%, #2f5640, #1f3b2c 70%); color: #f8fafc; border-bottom: 9px solid #8b5a2b;
  padding: 1.2rem 1.35rem; }
.t-egitim .head::after { width: 46px; height: 9px; top: auto; bottom: 6px; right: 30px; border-radius: 2px; background: #f8fafc; opacity: .85;
  box-shadow: -60px 1px 0 -2px #fca5a5; }
.t-egitim .biz { font-size: 1.3rem; text-shadow: 0 0 1px rgb(255 255 255 / 60%); }
.t-egitim .step { background: transparent; border: 2px dashed rgb(248 250 252 / 60%); font-family: var(--os-head-font); }
.t-egitim .progress { background: #e2e8f0; }
.t-egitim .body { background: linear-gradient(90deg, transparent 13px, #fca5a5 13px 15px, transparent 15px),
  repeating-linear-gradient(180deg, transparent 0 27px, #dbeafe 27px 28px); padding-left: 1.6rem; }
.t-egitim h2 { font-size: 1.35rem; }
.t-egitim .list { gap: .85rem; }
.t-egitim .card { border: 0; background: #fef08a; box-shadow: 0 6px 12px rgb(30 41 59 / 14%); }
.t-egitim .card:nth-child(3n+2) { background: #bbf7d0; } .t-egitim .card:nth-child(3n) { background: #fbcfe8; }
.t-egitim .card:nth-child(odd) { transform: rotate(-.7deg); } .t-egitim .card:nth-child(even) { transform: rotate(.6deg); }
.t-egitim .card::before { left: 50%; top: -6px; bottom: auto; width: 60px; height: 16px; transform: translateX(-50%) rotate(-2deg);
  background: rgb(255 255 255 / 55%); }
.t-egitim .card:hover, .t-egitim .card[aria-pressed="true"] { transform: rotate(0) translateY(-2px); box-shadow: 0 12px 22px rgb(30 41 59 / 22%), 0 0 0 2px var(--os-primary); }
.t-egitim .card:hover::before, .t-egitim .card[aria-pressed="true"]::before { background: rgb(255 255 255 / 70%); }
.t-egitim .card[aria-pressed="true"], .t-egitim .card:hover { background: #fef08a; }
.t-egitim .card strong { font-family: var(--os-head-font); font-size: 1.08rem; }
.t-egitim .card .meta > * { background: rgb(255 255 255 / 60%); color: #1e293b; }
.t-egitim .card .desc { color: #334155; }
.t-egitim .btn-primary { background: var(--os-primary); box-shadow: 0 4px 0 color-mix(in srgb, var(--os-primary) 55%, #000); font-family: var(--os-head-font); }
.t-egitim .group h3 { font-family: var(--os-head-font); font-size: .95rem; }
.t-egitim .group h3::before { content: "✏️"; }
.t-egitim .group .slot { background: #fff; border: 1.5px solid #b6c0d3; }
.t-egitim .day { background: #fff; border: 1px solid #b6c0d3;
  background-image: linear-gradient(#e0e7ff 1px, transparent 1px), linear-gradient(90deg, #e0e7ff 1px, transparent 1px); background-size: 8px 8px; }
.t-egitim .day:disabled { background-image: none; }
.t-egitim .code { background: radial-gradient(ellipse at 30% 20%, #2f5640, #1f3b2c 70%); color: #f8fafc; font-family: var(--os-head-font) !important;
  box-shadow: inset 0 0 0 5px #8b5a2b; }

/* ---- Ofis / toplantı odası: mavi kopya ızgara, düz kurumsal, bölmeli ilerleme */
.box.t-ofis { --os-head-weight: 600; --os-head-spacing: -.02em; --os-text: #0f172a; --os-text-2: #1e293b; --os-muted: #475569; --os-faint: #b0bccd;
  --os-border: #e2e8f0; --os-input-border: #cbd5e1; --os-r-box: 8px; --os-r-card: 6px; --os-r-btn: 6px; --os-r-slot: 4px; --os-r-day: 4px;
  --os-r-input: 6px; --os-primary-2: var(--os-primary); --os-shadow: 0 1px 3px rgb(15 23 42 / 10%), 0 12px 32px rgb(15 23 42 / 10%);
  border-color: var(--os-border); }
.t-ofis .head { background: var(--os-primary); }
.t-ofis .head::before { content: ""; order: -1; width: 18px; height: 18px; flex: none; border: 2px solid currentColor; border-radius: 3px;
  background: linear-gradient(currentColor, currentColor) 3px 3px / 4px 4px no-repeat, linear-gradient(currentColor, currentColor) 9px 9px / 4px 4px no-repeat; }
.t-ofis .head::after { inset: 0; width: auto; height: auto; border-radius: 0;
  background: linear-gradient(rgb(255 255 255 / 9%) 1px, transparent 1px) 0 0 / 14px 14px,
              linear-gradient(90deg, rgb(255 255 255 / 9%) 1px, transparent 1px) 0 0 / 14px 14px; }
.t-ofis .biz { font-size: 1.05rem; }
.t-ofis .step { background: rgb(0 0 0 / 20%); border-radius: 4px; font-variant-numeric: tabular-nums; font-weight: 600; }
.t-ofis .progress { height: 6px; background: var(--os-border); }
.t-ofis .progress-fill { border-radius: 0; background: repeating-linear-gradient(90deg, var(--os-primary) 0 22px, transparent 22px 25px); }
.t-ofis .body { background: linear-gradient(color-mix(in srgb, var(--os-primary) 6%, transparent) 1px, transparent 1px) 0 0 / 16px 16px,
  linear-gradient(90deg, color-mix(in srgb, var(--os-primary) 6%, transparent) 1px, transparent 1px) 0 0 / 16px 16px, #fff; }
.t-ofis h2 { font-size: 1.1rem; }
.t-ofis .card { border-width: 1px; }
.t-ofis .card::before { display: none; }
.t-ofis .card:hover, .t-ofis .card[aria-pressed="true"] { transform: none; box-shadow: 0 0 0 1px var(--os-primary); background: #fff; }
.t-ofis .card strong { font-weight: 600; }
.t-ofis .card .meta > * { border-radius: 4px; background: var(--os-surface-2); border: 1px solid var(--os-border); font-weight: 500;
  font-variant-numeric: tabular-nums; }
.t-ofis .btn { font-weight: 600; }
.t-ofis .btn-primary { background: var(--os-primary); box-shadow: 0 1px 2px rgb(15 23 42 / 20%); }
.t-ofis .group h3 { font-weight: 600; font-size: .78rem; color: var(--os-muted); }
.t-ofis .group h3::before { content: "▦"; color: var(--os-primary); }
.t-ofis .group .slot { background: #fff; border: 1px solid var(--os-border); font-weight: 600; }
.t-ofis .day { background: #fff; border-width: 1px; font-weight: 600; }
.t-ofis .code { box-shadow: none; background: var(--os-primary); }

@media (max-width: 420px) { .body { padding: .9rem; } .head { padding: .85rem .95rem; }
  .t-egitim .body { padding-left: 1.4rem; } .t-dis .head { padding-bottom: 1.6rem; } }
@media (prefers-reduced-motion: no-preference) {
  .card, .slot, .day, .btn, .nav, .back { transition: border-color .12s, background .12s, transform .12s, box-shadow .12s, color .12s; }
  .progress-fill { transition: width .3s ease; }
}
`;

  /** CSS'teki .t-… tasarımları. surface: vurgu renginin kontrastı bu zemine göre hesaplanır. */
  const THEMES = {
    modern: { surface: '#ffffff' }, klinik: { surface: '#ffffff' }, dis: { surface: '#ffffff' }, veteriner: { surface: '#fffaf3' },
    danisman: { surface: '#fbfaf7' }, diyetisyen: { surface: '#fbfdf6' }, fizyoterapi: { surface: '#f5fafd' }, berber: { surface: '#f7f1e6' }, guzellik: { surface: '#fffafb' }, spa: { surface: '#f6f3ec' },
    spor: { surface: '#0b0b0f', dark: true }, halisaha: { surface: '#f7faf5' }, kort: { surface: '#ffffff' },
    dovme: { surface: '#121010', dark: true }, foto: { surface: '#f4f4f5' }, oto: { surface: '#f3f4f6' }, egitim: { surface: '#fffef8' },
    ofis: { surface: '#ffffff' }, kuafor: { surface: '#fdf9f5' }, hukuk: { surface: '#fcfbf8' }, musavir: { surface: '#fafcfb' }
  };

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
  /** Ad baş harfleri (avatar ve logo yerine monogram): "Dr. Ayşe Yılmaz" → "AY". Unvanlar atlanır. */
  function initials(name) {
    const words = String(name || '').split(/\s+/).filter(w => w && !/\.$/.test(w) && /\p{L}/u.test(w[0]));
    const pick = words.length > 1 ? [words[0], words[words.length - 1]] : words;
    return pick.map(w => w[0].toLocaleUpperCase('tr-TR')).join('').slice(0, 2) || '•';
  }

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
    /** Panelden yüklenen görsel ("/api/images/…") API sunucusundan, diğerleri yalnızca https ise yüklenir. */
    imageUrl(u) {
      if (!u) return null;
      if (/^\/api\/images\/[0-9a-f-]{36}$/i.test(u)) return this.apiBase + u;
      return /^https:\/\//i.test(u) ? u : null;
    }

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
      this.applyBrand(this.getAttribute('color'));
      this.show('loading');
      try {
        const cfg = await this.api('/widget');
        this.cfg = cfg;
        // `color` / `theme` öznitelikleri (panel önizlemesi, tema vitrini) kayıtlı değerlerin önüne geçer.
        const override = this.getAttribute('color');
        this.applyBrand(/^#[0-9a-f]{6}$/i.test(override || '') ? override : cfg.primaryColor, cfg.theme);
        this.today = todayIn(cfg.timeZone);
        if (cfg.suspended) {
          this.show('suspended');
        } else if (this.applyPreset()) {
          // `service` / `resource` / `date` öznitelikleriyle ön seçim (işletme sitesinin hizmet ve ekip sayfaları).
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

    /**
     * Sektör tasarımı (tema) ve ana renk. `theme` özniteliği verilmişse işletmenin kayıtlı temasını geçersiz kılar
     * (panelde kaydetmeden önizleme ve tema vitrini için).
     */
    applyBrand(color, savedTheme) {
      const box = this.wrap;
      const key = [this.getAttribute('theme'), savedTheme].map(k => (k || '').trim().toLowerCase()).find(k => THEMES[k]) || 'modern';
      const theme = THEMES[key];
      box.className = `box t-${key}${theme.dark ? ' dark' : ''}`;
      box.dataset.theme = key;
      // Büyük harfli tasarımlarda doğru dönüşüm için (Türkçe: i → İ).
      box.setAttribute('lang', this.t === T.en ? 'en' : 'tr');
      if (!/^#[0-9a-f]{6}$/i.test(color || '')) {
        // Tasarım yerinde değişince önceki seçimin rengi kalmasın.
        for (const p of ['--os-primary', '--os-on-primary', '--os-accent']) box.style.removeProperty(p);
        return;
      }
      const lum = luminance(color);
      box.style.setProperty('--os-primary', color);
      // Ana renk üzerindeki yazı: beyaz okunmuyorsa koyu.
      box.style.setProperty('--os-on-primary', contrast(lum, 1) >= 4.5 ? '#ffffff' : '#111827');
      // Zemin üzerinde vurgu/bağlantı rengi: temanın zeminine göre yeterli kontrast yoksa nötr bir renk.
      const surface = luminance(theme.surface);
      box.style.setProperty('--os-accent', contrast(lum, surface) >= 4.5 ? color : (theme.dark ? '#f4f4f5' : '#1f2937'));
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

    static get observedAttributes() { return ['service', 'resource', 'date', 'theme', 'color']; }

    /**
     * Ön seçim öznitelikleri sonradan değişirse (sitede gün düğmesine tıklama) form o adıma geçer.
     * `theme` / `color` değişirse (panelde tasarım seçimi) görünüm yerinde değişir: veri yeniden istenmez, form sıfırlanmaz.
     */
    attributeChangedCallback(name, oldValue, newValue) {
      if (oldValue === newValue || !this.cfg) return;
      if (name === 'theme' || name === 'color') {
        const override = this.getAttribute('color');
        this.applyBrand(/^#[0-9a-f]{6}$/i.test(override || '') ? override : this.cfg.primaryColor, this.cfg.theme);
        return;
      }
      if (this.cfg.suspended || this.state?.step === 'done') return;
      this.applyPreset();
    }

    /**
     * Ön seçim: `service` (hizmet no), isteğe bağlı `resource` (ekipten kişi no) ve `date` (YYYY-MM-DD).
     * Geçersiz değerler yok sayılır; hizmet bulunamazsa false döner ve form her zamanki gibi başlar.
     */
    applyPreset() {
      const sid = Number(this.getAttribute('service'));
      const service = sid ? this.cfg.services.find(x => x.id === sid) : null;
      if (!service) return false;
      this.pickService(service);
      const rid = Number(this.getAttribute('resource'));
      if (rid && service.resourceChoice?.resources.some(r => r.id === rid)) this.state.resourceId = rid;
      if (service.resourceChoice && this.state.resourceId == null && !rid) { this.show('resource'); return true; }
      const date = this.getAttribute('date') || '';
      if (/^\d{4}-\d{2}-\d{2}$/.test(date) && date >= this.today) {
        Object.assign(this.state, { date, month: date.slice(0, 7) });
        this.show('time');
      } else {
        this.show('date');
      }
      return true;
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
      const logoSrc = this.imageUrl(cfg?.logoUrl);
      const hasLogo = !!logoSrc;
      const bizName = cfg?.name ?? 'OpenSlot';
      const head = h('div', { class: 'head' },
        hasLogo ? h('img', { class: 'logo', src: logoSrc, alt: '' })
          : h('span', { class: 'mono', 'aria-hidden': 'true' }, initials(bizName)),
        h('span', { class: 'head-text' }, h('span', { class: 'biz' }, bizName), h('span', { class: 'head-sub' }, t.onlineBooking)),
        this.stepLabel());
      const body = h('div', { class: 'body' });
      const brand = h('div', { class: 'brand', 'aria-hidden': 'true' }, h('span', { class: 'brand-lock' }), t.secure, ' · OpenSlot');
      this.wrap.replaceChildren(head, body, brand);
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
        class: 'card has-chev', type: 'button', onClick: () => this.pickService(sv)
      },
        h('span', { class: 'card-text' },
          h('strong', {}, sv.name),
          sv.description ? h('span', { class: 'desc' }, sv.description) : null,
          h('span', { class: 'meta' }, h('span', { class: 'm-time' }, t.minutes(sv.durationMinutes)),
            sv.price != null ? h('span', { class: 'm-price' }, this.money(sv.price)) : null)),
        h('span', { class: 'chev', 'aria-hidden': 'true' })))));
      add(body, h('div', { class: 'foot' }, h('button', { class: 'link', type: 'button', onClick: () => this.show('manage') }, t.haveCode)));
    }

    // 2) Kaynak (isteğe bağlı)
    viewResource(body) {
      const t = this.t;
      const choice = this.state.service.resourceChoice;
      add(body, this.backBar(), this.title(t.chooseResource(choice.typeName)));
      const pick = id => { this.state.resourceId = id; this.state.date = null; this.show('date'); };
      add(body, h('div', { class: 'list' },
        h('button', { class: 'card has-photo has-chev', type: 'button', 'aria-pressed': String(this.state.resourceId == null), onClick: () => pick(null) },
          h('span', { class: 'avatar avatar-any', 'aria-hidden': 'true' }, '✦'),
          h('span', { class: 'card-text' }, h('strong', {}, t.anyResource), h('span', { class: 'desc' }, t.anyResourceHint)),
          h('span', { class: 'chev', 'aria-hidden': 'true' })),
        choice.resources.map(r => h('button', {
          class: 'card has-photo has-chev', type: 'button', 'aria-pressed': String(this.state.resourceId === r.id), onClick: () => pick(r.id)
        },
          // KAY-05: fotoğraf süs amaçlıdır (ad zaten yazılı): alt boş. Yoksa ya da yüklenemezse baş harfler gösterilir.
          this.imageUrl(r.photoUrl) ? h('img', { class: 'photo', src: this.imageUrl(r.photoUrl), alt: '', loading: 'lazy', referrerpolicy: 'no-referrer',
            onError: e => { e.target.replaceWith(h('span', { class: 'avatar', 'aria-hidden': 'true' }, initials(r.name))); } })
            : h('span', { class: 'avatar', 'aria-hidden': 'true' }, initials(r.name)),
          h('span', { class: 'card-text' }, h('strong', {}, r.name), r.description ? h('span', { class: 'desc' }, r.description) : null),
          h('span', { class: 'chev', 'aria-hidden': 'true' })))));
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
      // Ayrı ve isteğe bağlı WhatsApp izni: boş gelir, işaretlenmezse randevu yine alınır.
      const withWhatsApp = this.cfg.whatsAppNotifications === true;
      const whatsApp = h('input', { type: 'checkbox', id: 'os-whatsapp', checked: form.whatsApp === true, 'aria-describedby': 'os-whatsapp-hint' });
      whatsApp.addEventListener('change', () => { form.whatsApp = whatsApp.checked; });
      const err = h('div', { class: 'alert alert-error', role: 'alert', hidden: true });
      const submit = h('button', { class: 'btn btn-primary', type: 'submit' }, t.confirm);
      const withEmail = this.cfg.emailNotifications === true;
      const noticeText = (this.cfg.privacyNotice || t.defaultNotice(this.cfg.name)) + (withWhatsApp ? `\n\n${t.whatsAppNotice}` : '');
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
            consentVersion: this.cfg.privacyNoticeVersion,
            whatsAppConsent: withWhatsApp && whatsApp.checked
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
        withWhatsApp ? h('div', { class: 'field' }, h('label', { class: 'check' }, whatsApp, h('span', {}, t.whatsApp)),
          h('span', { class: 'hint', id: 'os-whatsapp-hint' }, t.whatsAppHint)) : null,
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
          : h('div', { class: 'success', role: 'status' },
              h('span', { class: 'success-mark', 'aria-hidden': 'true' }, h('span', { class: 'success-tick' })),
              h('strong', {}, t.doneTitle)),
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
    if (SCRIPT.dataset.theme) el.setAttribute('theme', SCRIPT.dataset.theme);
    for (const k of ['service', 'resource', 'date']) if (SCRIPT.dataset[k]) el.setAttribute(k, SCRIPT.dataset[k]);
    el.setAttribute('api', SCRIPT_ORIGIN);
    const target = SCRIPT.dataset.target ? document.querySelector(SCRIPT.dataset.target) : null;
    if (target) target.append(el);
    else if (SCRIPT.parentNode && SCRIPT.parentNode !== document.head) SCRIPT.after(el);
    else document.addEventListener('DOMContentLoaded', () => document.body.append(el), { once: true });
  }
})();
