// Platform konsolu → Bildirimler: yeni üyelik, destek talebi ve paket isteği yöneticinin Telegram'ına gelir.
// Bot anahtarı yalnızca buradan girilir; sunucudan hiç geri gelmez.
import { api } from './api.js';
import { h, replace, field, errorBox, busy, toast, confirmButton } from './dom.js';
import { icon } from './icons.js';
import { fmtUtc } from './time.js';

const PATH = '/api/admin/telegram';

export async function renderTelegram(body) {
  let state = await api(PATH);
  const redraw = next => { state = next; draw(); };

  function draw() {
    replace(body, h('div', { class: 'tg-stack' }, botCard(), state.hasToken ? chatCard() : null, state.connected ? eventsCard() : null));
  }

  /** 1. adım: BotFather anahtarı. */
  function botCard() {
    const err = errorBox();
    const token = h('input', { type: 'password', maxlength: 200, autocomplete: 'off', spellcheck: 'false', required: true,
      placeholder: state.hasToken ? 'Kayıtlı — değiştirmek için yapıştırın' : '' });
    const save = h('button', { class: 'btn btn-primary', type: 'submit' }, state.hasToken ? 'Anahtarı değiştir' : 'Botu bağla');
    const remove = state.hasToken ? confirmButton('Bağlantıyı kaldır', 'Bildirim gelmeyecek, kaldır', b => busy(b, async () => {
      try {
        await api(PATH, { method: 'DELETE' });
        toast('Telegram bağlantısı kaldırıldı.', 'success');
        redraw(await api(PATH));
      } catch (ex) { err.show(ex.message); }
    }), 'btn-ghost') : null;
    return h('form', { class: 'card card-narrow', novalidate: true, onSubmit: e => {
      e.preventDefault();
      err.hide();
      if (!token.value.trim()) { token.focus(); return err.show('Bot anahtarını yapıştırın.'); }
      busy(save, async () => {
        try {
          const next = await api(`${PATH}/token`, { method: 'PUT', body: { token: token.value.trim() } });
          toast(`@${next.botName} bağlandı.`, 'success');
          redraw(next);
        } catch (ex) { err.show(ex.message); }
      });
    } },
      h('div', { class: 'card-title-row' }, h('h2', {}, '1. Telegram botu'),
        h('span', { class: `chip ${state.hasToken ? 'chip-active' : 'chip-inactive'}` }, state.hasToken ? `@${state.botName}` : 'Bağlı değil')),
      state.hasToken ? null : h('ol', { class: 'tg-steps' },
        h('li', {}, 'Telegram\'da ', h('a', { href: 'https://t.me/BotFather', target: '_blank', rel: 'noopener' }, '@BotFather'), '\'ı açıp ', h('code', {}, '/newbot'), ' yazın.'),
        h('li', {}, 'Bota bir ad ve "bot" ile biten bir kullanıcı adı verin.'),
        h('li', {}, 'BotFather\'ın verdiği anahtarı kopyalayıp buraya yapıştırın.')),
      field('Bot anahtarı', token, 'Şifreli saklanır ve bir daha gösterilmez. Kimseyle paylaşmayın.'),
      err.el, h('div', { class: 'toolbar' }, save, remove));
  }

  /** 2. adım: mesajların gideceği kişi ya da grup. */
  function chatCard() {
    const err = errorBox();
    const list = h('div', { 'aria-live': 'polite' });
    const search = h('button', { class: `btn ${state.connected ? 'btn-ghost' : 'btn-primary'}`, type: 'button', onClick: e => busy(e.currentTarget, async () => {
      err.hide();
      try {
        const chats = await api(`${PATH}/chats`);
        replace(list, chats.length
          ? h('ul', { class: 'tg-chats' }, chats.map(c => h('li', {},
              h('span', {}, h('strong', {}, c.name), h('small', { class: 'muted' }, c.isGroup ? 'Grup' : 'Kişi')),
              h('button', { class: 'btn btn-ghost btn-sm', type: 'button', 'aria-label': `Bildirimler ${c.name} sohbetine gelsin`, onClick: ev => busy(ev.currentTarget, async () => {
                try {
                  redraw(await api(`${PATH}/chat`, { method: 'PUT', body: { chatId: c.id } }));
                  toast(`Bildirimler artık buraya gelecek: ${c.name}`, 'success');
                } catch (ex) { err.show(ex.message); }
              }) }, 'Buraya gelsin'))))
          : h('p', { class: 'muted' }, 'Henüz sohbet görünmüyor. Botunuza bir mesaj yazıp yeniden arayın.'));
      } catch (ex) { err.show(ex.message); }
    }) }, state.connected ? 'Başka sohbet seç' : 'Sohbeti bul');
    const test = state.connected ? h('button', { class: 'btn btn-primary', type: 'button', onClick: e => busy(e.currentTarget, async () => {
      err.hide();
      try {
        redraw(await api(`${PATH}/test`, { method: 'POST' }));
        toast('Deneme mesajı gönderildi. Telegram\'ınıza bakın.', 'success');
      } catch (ex) { err.show(ex.message); }
    }) }, icon('send', 'icon icon-sm'), 'Deneme mesajı gönder') : null;

    return h('section', { class: 'card card-narrow' },
      h('div', { class: 'card-title-row' }, h('h2', {}, '2. Mesajların geleceği sohbet'),
        h('span', { class: `chip ${state.connected ? 'chip-active' : 'chip-inactive'}` }, state.connected ? state.chatName : 'Seçilmedi')),
      h('p', { class: 'muted' }, h('a', { href: `https://t.me/${state.botName}`, target: '_blank', rel: 'noopener' }, `@${state.botName}`),
        ' botunu açıp "merhaba" yazın, sonra sohbeti burada arayın. Ekipçe görmek için botu bir gruba ekleyin. Yalnızca tanıdığınız sohbeti seçin: botunuzu bulan herkes ona yazabilir.'),
      state.lastError ? h('div', { class: 'callout callout-danger', role: 'status' }, h('strong', {}, 'Son mesaj gönderilemedi. '), state.lastError) : null,
      state.lastSentAt ? h('p', { class: 'hint' }, `Son mesaj: ${fmtUtc(state.lastSentAt)}`) : null,
      list, err.el, h('div', { class: 'toolbar' }, test, search));
  }

  /** 3. adım: hangi olaylar bildirilsin. */
  function eventsCard() {
    const err = errorBox();
    const box = (key, title, text) => {
      const input = h('input', { type: 'checkbox', checked: state[key] });
      return { key, input, el: h('label', { class: 'check' }, input, h('span', {}, h('strong', {}, title), h('small', { class: 'tg-event-text' }, text))) };
    };
    const boxes = [
      box('signup', 'Yeni üyelik', 'Bir işletme kaydını tamamladığında'),
      box('support', 'Destek talebi', 'Yeni talepte ve müşteri mevcut talebine yazdığında'),
      box('planRequest', 'Paket isteği', 'Kayıtlı bir işletme ücretli paket istediğinde')
    ];
    const save = h('button', { class: 'btn btn-primary', type: 'submit' }, 'Kaydet');
    return h('form', { class: 'card card-narrow', onSubmit: e => {
      e.preventDefault();
      err.hide();
      busy(save, async () => {
        try {
          state = await api(`${PATH}/events`, { method: 'PUT', body: Object.fromEntries(boxes.map(b => [b.key, b.input.checked])) });
          toast('Bildirim seçenekleri kaydedildi.', 'success');
        } catch (ex) { err.show(ex.message); }
      });
    } },
      h('h2', {}, '3. Hangi olaylar bildirilsin?'), boxes.map(b => b.el),
      h('p', { class: 'hint' }, 'Mesajda işletme adı, paket ve destek başlığı yazar. Kişi adı, telefon ve destek mesajının içeriği Telegram\'a gönderilmez; bağlantıdan konsolda görürsünüz.'),
      err.el, save);
  }

  draw();
}
