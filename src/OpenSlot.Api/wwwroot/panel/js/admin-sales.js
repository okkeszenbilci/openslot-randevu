// Platform konsolu → Bildirimler: satış e-postası. Paket istekleri buraya gelir, işletmeler panelde bu adresi görür.
import { api } from './api.js';
import { h, field, errorBox, busy, toast } from './dom.js';

const PATH = '/api/admin/sales-contact';

export async function salesCard() {
  let { email: saved } = await api(PATH);
  const err = errorBox();
  const email = h('input', { type: 'email', maxlength: 200, autocomplete: 'email', value: saved ?? '' });
  const chip = h('span');
  const showState = () => {
    chip.className = `chip ${saved ? 'chip-active' : 'chip-inactive'}`;
    chip.textContent = saved ? 'Kayıtlı' : 'Girilmedi';
  };
  showState();
  const save = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Adresi kaydet');
  return h('form', { class: 'card card-narrow', novalidate: true, onSubmit: e => {
    e.preventDefault();
    err.hide();
    busy(save, async () => {
      try {
        ({ email: saved } = await api(PATH, { method: 'PUT', body: { email: email.value.trim() } }));
        email.value = saved ?? '';
        showState();
        toast(saved ? 'Satış e-postası kaydedildi.' : 'Satış e-postası kaldırıldı.', 'success');
      } catch (ex) { err.show(ex.message); }
    });
  } },
    h('div', { class: 'card-title-row' }, h('h2', {}, 'Satış e-postası'), chip),
    h('p', { class: 'muted' }, 'Paket istekleri bu adrese de gelir. İşletmeler adresi panelde görür ve soru sormak için buraya yazar; ayrı bir destek adresi yoksa destek talepleri de buraya bildirilir.'),
    field('E-posta', email, 'Boş bırakırsanız istekler yalnızca konsolda ve bağlıysa Telegram\'da görünür.'),
    err.el, h('div', { class: 'toolbar' }, save));
}
