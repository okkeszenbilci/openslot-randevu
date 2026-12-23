// Ayarlar → Bildirimler: müşteriye OpenSlot numarasından WhatsApp mesajı (Pro). İşletme yalnızca açar/kapatır;
// metinler Meta onaylı ve sabittir. Platformda WhatsApp açık değilse kart hiç görünmez.
import { api, tenantPath } from './api.js';
import { h, replace, errorBox, busy, toast } from './dom.js';

const num = new Intl.NumberFormat('tr-TR');

export function whatsAppCard(ctx, { onChange } = {}) {
  const card = h('section', { class: 'card card-narrow', hidden: true });
  const err = errorBox();

  function draw(s) {
    card.hidden = !s.available && !s.enabled;
    if (card.hidden) return;
    const toggle = h('button', { class: `btn ${s.enabled ? 'btn-ghost' : 'btn-primary'}`, type: 'button',
      disabled: !s.enabled && (!ctx.isPro || !s.hasPhone), onClick: e => busy(e.currentTarget, async () => {
        err.hide();
        try {
          await api(tenantPath('/whatsapp'), { method: 'PUT', body: { enabled: !s.enabled } });
          toast(s.enabled ? 'WhatsApp bildirimi kapatıldı.' : 'WhatsApp bildirimi açıldı. Randevu formunda izin kutusu görünecek.', 'success');
          await load();
          onChange?.();
        } catch (ex) { err.show(ex.message); }
      }) }, s.enabled ? 'WhatsApp bildirimini kapat' : 'WhatsApp bildirimini aç');
    const warning = !ctx.isPro ? [h('strong', {}, 'WhatsApp Pro paketinde. '), h('a', { href: '#/paket' }, 'Paketleri görün')]
      : !s.hasPhone ? [h('strong', {}, 'Önce işletme telefonunuzu yazın. '), 'Mesajlarda müşterinin arayacağı numara olarak görünür. Ayarlar → İşletme bölümünden ekleyebilirsiniz.']
      : !s.enabled ? null
      : !s.available ? 'WhatsApp bildirimi şu an kullanılamıyor. Müşterilerinize e-posta gitmeye devam ediyor.'
      : !s.notificationsEnabled ? 'Müşteri bildirimleri kapalı olduğu için WhatsApp mesajı da gitmiyor.'
      : s.used >= s.limit ? 'Bu ayın mesaj sınırına ulaşıldı. Yeni aya kadar WhatsApp gitmez; e-posta sürer.' : null;
    replace(card,
      h('div', { class: 'card-title-row' }, h('h2', {}, 'WhatsApp'),
        h('span', { class: `chip ${s.active ? 'chip-active' : 'chip-inactive'}` }, s.active ? 'Açık' : 'Kapalı')),
      h('p', { class: 'muted' }, 'Randevu alırken izin veren müşterilerinize onay, hatırlatma, saat değişikliği ve iptal mesajı WhatsApp\'tan gider. ' +
        'Kurulum gerekmez: mesajlar ortak OpenSlot numarasından, sizin işletme adınız ve telefonunuzla gönderilir.'),
      warning ? h('div', { class: 'callout callout-info' }, warning) : null,
      h('p', {}, 'Bu ay: ', h('strong', {}, `${num.format(s.used)} / ${num.format(s.limit)}`), ' mesaj'),
      h('details', { class: 'wa-examples' }, h('summary', {}, 'Mesaj örneklerini göster'),
        s.examples.map(x => h('div', {}, h('strong', {}, x.title), h('pre', { class: 'tpl-body' }, x.body)))),
      h('p', { class: 'hint' }, 'Metinler Meta onaylı olduğu için değiştirilemez. WhatsApp mesajı giden müşteriye aynı mesaj ayrıca SMS olarak gitmez; ' +
        'WhatsApp iletilemezse ve SMS hesabınız bağlıysa SMS gider. Müşteri bu numaraya yazarsa sizi araması istenir.'),
      err.el, h('div', { class: 'toolbar' }, toggle));
  }
  const load = async () => draw(await api(tenantPath('/whatsapp')));
  load().catch(() => { card.hidden = true; });
  return card;
}
