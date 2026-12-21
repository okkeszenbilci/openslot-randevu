// Ayarlar → Bildirimler: işletmenin kendi Netgsm hesabı. Müşteri SMS'leri bu hesaptan, işletmenin onaylı
// gönderici adıyla gider; ücret işletmenin Netgsm hesabından düşer. Şifre sunucudan hiç geri gelmez.
import { api, tenantPath } from './api.js';
import { h, replace, field, errorBox, busy, toast, confirmButton } from './dom.js';

export function smsCard({ onChange } = {}) {
  const status = h('p', { class: 'sms-status' });
  const userCode = h('input', { type: 'text', maxlength: 50, autocomplete: 'off', spellcheck: 'false', required: true });
  const password = h('input', { type: 'password', maxlength: 200, autocomplete: 'new-password' });
  const header = h('input', { type: 'text', maxlength: 11, autocomplete: 'off', spellcheck: 'false', required: true });
  const enabled = h('input', { type: 'checkbox', checked: true });
  const err = errorBox();
  const save = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Kaydet');
  // İki adımlı: ilk tıklama "Emin misiniz? Kaldır" olur. Kaldırınca müşterilere SMS gitmez, e-posta gitmeye devam eder.
  const remove = confirmButton('Bağlantıyı kaldır', 'SMS gitmeyecek, kaldır', b => busy(b, async () => {
    try {
      await api(tenantPath('/sms'), { method: 'DELETE' });
      await load();
      onChange?.();
      toast('SMS bağlantısı kaldırıldı. Müşterilerinize e-posta gitmeye devam eder.', 'success');
    } catch (ex) { err.show(ex.message); }
  }), 'btn-ghost');
  remove.hidden = true;

  const testPhone = h('input', { type: 'tel', maxlength: 30, autocomplete: 'off', inputmode: 'tel', placeholder: '0555 123 45 67' });
  const testErr = errorBox();
  const testBtn = h('button', { class: 'btn btn-ghost', type: 'button' }, 'Deneme SMS\'i gönder');
  const testBox = h('div', { class: 'sms-test', hidden: true },
    h('h3', {}, 'Deneme'),
    h('p', { class: 'hint' }, 'Yazdığınız numaraya gerçek bir SMS gider ve Netgsm hesabınızdan 1 SMS düşer.'),
    h('div', { class: 'inline-form' }, field('Telefon', testPhone), testBtn),
    testErr.el);

  let current = null;
  function show(a) {
    current = a;
    replace(status, a.connected
      ? [h('span', { class: `chip ${a.enabled ? 'chip-active' : 'chip-inactive'}` }, a.enabled ? 'Bağlı' : 'Bağlı · SMS kapalı'),
         ' Gönderici adı: ', h('strong', {}, a.header)]
      : [h('span', { class: 'chip chip-inactive' }, 'Bağlı değil'), ' Müşterilerinize şu an SMS gitmiyor; e-posta gitmeye devam ediyor.']);
    userCode.value = a.userCode ?? '';
    header.value = a.header ?? '';
    enabled.checked = a.connected ? a.enabled : true;
    password.value = '';
    password.placeholder = a.hasPassword ? 'Kayıtlı — değiştirmek için yazın' : '';
    password.required = !a.hasPassword;
    remove.hidden = !a.connected;
    testBox.hidden = !a.connected;
  }
  const load = async () => show(await api(tenantPath('/sms')));

  const form = h('form', { class: 'card card-narrow', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    if (!userCode.value.trim()) { userCode.focus(); return err.show('Netgsm kullanıcı kodunu yazın.'); }
    if (!current?.hasPassword && !password.value) { password.focus(); return err.show('Netgsm şifresini yazın.'); }
    if (!header.value.trim()) { header.focus(); return err.show('Onaylı gönderici adını (başlık) yazın.'); }
    busy(save, async () => {
      try {
        await api(tenantPath('/sms'), { method: 'PUT', body: {
          userCode: userCode.value.trim(), password: password.value || null, header: header.value.trim(), enabled: enabled.checked } });
        await load();
        onChange?.();
        toast('SMS hesabı kaydedildi. Doğru çalıştığını görmek için deneme SMS\'i gönderin.', 'success');
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('h2', {}, 'SMS (Netgsm)'),
    h('p', { class: 'muted' }, 'Müşterilerinize onay, hatırlatma ve iptal mesajlarını SMS olarak da göndermek için kendi Netgsm hesabınızı bağlayın. ' +
      'SMS\'ler sizin onaylı gönderici adınızla gider; ücreti Netgsm hesabınızdan düşer.'),
    status,
    field('Kullanıcı kodu', userCode, 'Netgsm\'e giriş yaptığınız kullanıcı kodu.'),
    field('Şifre', password, 'Netgsm API şifreniz. Kaydettikten sonra burada gösterilmez.'),
    field('Gönderici adı (başlık)', header, 'Netgsm\'de onaylanmış başlığınız, en fazla 11 karakter. Müşteri SMS\'i bu adla görür.'),
    h('label', { class: 'check' }, enabled, 'Müşterilerime SMS gönder'),
    err.el,
    h('div', { class: 'toolbar' }, save, remove),
    testBox);

  testBtn.addEventListener('click', () => {
    testErr.hide();
    const phone = testPhone.value.trim();
    if (phone.replace(/\D/g, '').length < 10) { testPhone.focus(); return testErr.show('Deneme için geçerli bir telefon numarası yazın.'); }
    busy(testBtn, async () => {
      try {
        await api(tenantPath('/sms/test'), { method: 'POST', body: { phone } });
        toast('Netgsm mesajı kabul etti. Birkaç saniye içinde telefona ulaşır.', 'success');
      } catch (ex) { testErr.show(ex.message); }
    });
  });

  load().catch(ex => err.show(ex.message));
  return form;
}
