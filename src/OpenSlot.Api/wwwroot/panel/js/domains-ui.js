// Kendi alan adı: DNS talimatı ve ekleme penceresi. Platform konsolu (yönetici) ve "Web sitem" (işletme sahibi) ortak kullanır.
import { api } from './api.js';
import { h, field, errorBox, busy, toast, openModal } from './dom.js';

/**
 * Alan adını aldığı firmanın panelinde eklenecek DNS kayıtları.
 * @param setup  { addresses, cnameTarget } (sunucudan)
 * @param host   Belirli bir alan adı için açık gelir (www'li adreste yalnızca CNAME gösterilir); null ise kapalı.
 * @param owner  İşletme sahibine mi konuşuluyor (yoksa yöneticiye, müşteri adına).
 */
export function dnsHelp(setup, host = null, { owner = false } = {}) {
  if (!setup.addresses.length) return null;
  const v4 = setup.addresses.filter(a => !a.includes(':'));
  const v6 = setup.addresses.filter(a => a.includes(':'));
  const isWww = host?.startsWith('www.');
  const rec = (type, name, value) => h('tr', {}, h('td', { class: 'mono' }, type), h('td', { class: 'mono' }, name), h('td', { class: 'mono' }, value));
  const records = [
    ...(!isWww ? v4.map(a => rec('A', '@', a)) : []),
    ...(!isWww ? v6.map(a => rec('AAAA', '@', a)) : []),
    setup.cnameTarget ? rec('CNAME', 'www', setup.cnameTarget) : null,
    !setup.cnameTarget ? v4.map(a => rec('A', 'www', a)) : null
  ].flat().filter(Boolean);
  return h('details', { class: 'more dns-help', open: host !== null ? true : undefined },
    h('summary', {}, owner ? 'Yapmanız gereken DNS ayarı' : 'Müşterinin yapacağı DNS ayarı'),
    h('p', { class: 'hint' }, (owner ? 'Alan adınızı aldığınız firmanın panelinde (DNS yönetimi) şu kayıtları ekleyin. '
      : 'Müşteri, alan adını aldığı firmanın panelinde (DNS yönetimi) şu kayıtları ekler. ')
      + 'Aynı ad için başka A/AAAA kaydı varsa silinmeli; e-posta (MX) kayıtlarına dokunulmamalı.'),
    h('div', { class: 'table-wrap table-flat' }, h('table', { class: 'table' },
      h('thead', {}, h('tr', {}, ['Tür', 'Ad', 'Değer'].map(c => h('th', {}, c)))), h('tbody', {}, records))),
    h('p', { class: 'hint' }, 'Kayıtların yayılması birkaç dakika ile birkaç saat sürebilir. Sonra "Denetle" ile doğrulayın.'));
}

/** Alan adı ekleme penceresi. postUrl'e { host } gönderir. */
export function openAddDomain({ title, postUrl, setup, reload, owner = false }) {
  const input = h('input', { type: 'text', autocomplete: 'off', spellcheck: 'false', placeholder: 'isletmeniz.com', inputmode: 'url' });
  const err = errorBox();
  const save = h('button', { class: 'btn btn-primary', type: 'button', onClick: () => busy(save, async () => {
    err.hide();
    try {
      const d = await api(postUrl, { method: 'POST', body: { host: input.value } });
      m.close();
      if (d.status === 'active') toast(`${d.display} eklendi ve doğrulandı; site bu adreste yayında.`, 'success');
      else toast(`${d.display} eklendi. DNS ayarı bekleniyor: ${d.lastError ?? 'kayıt henüz doğru değil.'}`, 'warning');
      reload();
    } catch (ex) { err.show(ex.message); }
  }) }, 'Ekle');
  input.addEventListener('keydown', e => { if (e.key === 'Enter') save.click(); });
  const m = openModal({ title, body: [
    field('Alan adı', input),
    h('p', { class: 'hint' }, 'www\'li ve www\'siz adresi ayrı ayrı ekleyin (ör. isletmeniz.com ve www.isletmeniz.com). '
      + 'Eklenince DNS bir kez denetlenir; kayıt doğruysa site hemen yayına girer.'),
    dnsHelp(setup, '', { owner }),
    err.el],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => m.close() }, 'Vazgeç'), save] });
  input.focus();
}
