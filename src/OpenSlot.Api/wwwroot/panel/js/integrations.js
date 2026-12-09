// Ayarlar → Entegrasyon: API anahtarları (ENT-01), webhook'lar (ENT-02) ve HMAC imzası / yeniden deneme (ENT-03).
// Yalnızca işletme sahibi.
import { api, tenantPath, qs } from './api.js';
import { h, replace, field, errorBox, busy, openModal, toast, confirmButton } from './dom.js';
import { fmtUtc } from './time.js';

const DELIVERY = {
  Pending: { label: 'Bekliyor', cls: 'st-confirmed' },
  Sent: { label: 'Gönderildi', cls: 'st-completed' },
  Failed: { label: 'Başarısız', cls: 'chip-locked' }
};

export async function renderIntegrations(body) {
  let options;
  try {
    options = await api(tenantPath('/integrations/options'));
  } catch (ex) {
    body.append(h('p', { class: 'form-error', role: 'alert' }, ex.message));
    return;
  }
  const scopeLabel = k => options.scopes.find(s => s.key === k)?.description ?? k;
  const eventLabel = k => options.events.find(e => e.key === k)?.description ?? (k === 'ping' ? 'Test' : k);

  const keysBox = h('div', { class: 'table-wrap' });
  const hooksBox = h('div', { class: 'table-wrap' });
  const logBox = h('div', { class: 'table-wrap' });
  const refresh = h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: e => busy(e.currentTarget, loadAll) }, 'Yenile');
  const apiBase = `${location.origin}${tenantPath('')}`;

  body.append(
    h('section', { class: 'card' },
      h('div', { class: 'page-head' }, h('h2', {}, 'API anahtarları'),
        h('button', { class: 'btn btn-primary', type: 'button', onClick: () => openNewKey(options, loadKeys) }, '+ Yeni anahtar')),
      h('p', { class: 'hint' },
        'İşletmenizin kendi yazılımı (HBYS, CRM, muhasebe…) rezervasyonlara bu anahtarla erişir. Anahtar yalnızca oluşturulduğunda bir kez gösterilir; ',
        'kaybolursa iptal edip yenisini oluşturun. Her anahtar yalnızca seçilen yetkilerle çalışır; panel ayarlarına erişemez.'),
      h('pre', { class: 'code-sample' }, `curl -H "${options.header}: osk_…" ${apiBase}/bookings?date=2026-12-08`),
      keysBox),
    h('section', { class: 'card' },
      h('div', { class: 'page-head' }, h('h2', {}, "Webhook'lar"),
        h('button', { class: 'btn btn-primary', type: 'button', onClick: () => openWebhookForm(options, null, loadAll) }, '+ Webhook')),
      h('p', { class: 'hint' },
        'Seçilen olaylarda adresinize JSON gövdeli bir POST isteği gönderilir (başlıklar: X-OpenSlot-Event, X-OpenSlot-Delivery, X-OpenSlot-Signature). ',
        'İstek, webhook\'a özel gizli anahtarla HMAC-SHA256 imzalanır: t=<zaman>,v1=HMAC("<zaman>.<gövde>"). ',
        'Ağ hatası, zaman aşımı, 5xx, 408 ve 429 yanıtlarında 1 dk, 5 dk, 30 dk, 2 sa ve 6 sa sonra otomatik yeniden denenir; ',
        'diğer 4xx yanıtlar ve deneme hakkı bitenler "Başarısız" olur ve aşağıdan elle yeniden gönderilebilir.'),
      location.hostname === 'localhost'
        ? h('p', { class: 'callout' }, h('strong', {}, 'Yerel demo: '),
          'örnek alıcı adresi http://localhost:8080/demo/webhook-inbox — gelenler ',
          h('a', { href: '/demo/webhook-inbox', target: '_blank', rel: 'noopener' }, '/demo/webhook-inbox ↗'), ' adresinde görünür.')
        : null,
      hooksBox),
    h('section', { class: 'card' },
      h('div', { class: 'page-head' }, h('h2', {}, 'Webhook gönderim kaydı'), h('div', { class: 'toolbar' }, refresh)),
      logBox));

  async function loadKeys() {
    try {
      const keys = await api(tenantPath('/api-keys'));
      replace(keysBox, keys.length ? h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, ['Ad', 'Anahtar', 'Yetkiler', 'Oluşturuldu', 'Son kullanım', 'Durum', ''].map(t => h('th', { scope: 'col' }, t)))),
        h('tbody', {}, keys.map(k => h('tr', { class: k.revokedAt ? 'is-inactive' : '' },
          h('td', {}, h('strong', {}, k.name)),
          h('td', {}, h('code', {}, `${k.prefix}_…`)),
          h('td', {}, h('div', { class: 'chips' }, k.scopes.map(s => h('span', { class: 'chip', title: scopeLabel(s) }, s)))),
          h('td', { class: 'nowrap' }, fmtUtc(k.createdAt)),
          h('td', { class: 'nowrap' }, k.lastUsedAt ? fmtUtc(k.lastUsedAt) : h('span', { class: 'muted' }, 'Hiç')),
          h('td', {}, k.revokedAt
            ? h('span', { class: 'chip chip-inactive', title: fmtUtc(k.revokedAt) }, 'İptal edildi')
            : h('span', { class: 'chip chip-active' }, 'Etkin')),
          h('td', {}, k.revokedAt ? null : confirmButton('İptal et', 'Emin misiniz?', async b => {
            await busy(b, async () => {
              try {
                await api(tenantPath(`/api-keys/${k.id}/revoke`), { method: 'POST' });
                toast(`"${k.name}" anahtarı iptal edildi; bu anahtarla gelen istekler artık reddedilir.`, 'success');
                await loadKeys();
              } catch (ex) { toast(ex.message, 'error'); }
            });
          }, 'btn-ghost btn-sm')))))) : h('p', { class: 'empty' }, 'Henüz API anahtarı yok.'));
    } catch (ex) { replace(keysBox, h('p', { class: 'form-error' }, ex.message)); }
  }

  async function loadHooks() {
    try {
      const hooks = await api(tenantPath('/webhooks'));
      replace(hooksBox, hooks.length ? h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, ['Adres', 'Olaylar', 'Durum', 'Son gönderim', ''].map(t => h('th', { scope: 'col' }, t)))),
        h('tbody', {}, hooks.map(w => h('tr', { class: w.isActive ? '' : 'is-inactive' },
          h('td', { class: 'url-cell' }, h('code', {}, w.url)),
          h('td', {}, h('div', { class: 'chips' }, w.events.map(e => h('span', { class: 'chip', title: eventLabel(e) }, e)))),
          h('td', {}, h('span', { class: `chip ${w.isActive ? 'chip-active' : 'chip-inactive'}` }, w.isActive ? 'Etkin' : 'Durduruldu')),
          h('td', { class: 'nowrap' }, w.lastDelivery
            ? [h('span', { class: `chip ${DELIVERY[w.lastDelivery.status]?.cls ?? ''}` }, DELIVERY[w.lastDelivery.status]?.label ?? w.lastDelivery.status),
              h('span', { class: 'sub' }, fmtUtc(w.lastDelivery.createdAt))]
            : h('span', { class: 'muted' }, '—')),
          h('td', {}, h('div', { class: 'row-actions' },
            h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: e => busy(e.currentTarget, async () => {
              try {
                await api(tenantPath(`/webhooks/${w.id}/test`), { method: 'POST' });
                toast('Test isteği kuyruğa alındı; birkaç saniye içinde gönderilir.', 'success');
                await loadLog();
                setTimeout(loadAll, 4000);
              } catch (ex) { toast(ex.message, 'error'); }
            }) }, 'Test gönder'),
            h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => openWebhookForm(options, w, loadAll) }, 'Düzenle'),
            confirmButton('Anahtarı yenile', 'Eski anahtar geçersiz olur — yenile', async b => {
              await busy(b, async () => {
                try {
                  const res = await api(tenantPath(`/webhooks/${w.id}/rotate-secret`), { method: 'POST' });
                  showSecretOnce(res.secret, w.url);
                } catch (ex) { toast(ex.message, 'error'); }
              });
            }, 'btn-ghost btn-sm'),
            confirmButton('Sil', 'Emin misiniz?', async b => {
              await busy(b, async () => {
                try {
                  await api(tenantPath(`/webhooks/${w.id}`), { method: 'DELETE' });
                  toast('Webhook ve gönderim kaydı silindi.', 'success');
                  await loadAll();
                } catch (ex) { toast(ex.message, 'error'); }
              });
            }, 'btn-ghost btn-sm'))))))) : h('p', { class: 'empty' }, 'Henüz webhook yok.'));
    } catch (ex) { replace(hooksBox, h('p', { class: 'form-error' }, ex.message)); }
  }

  async function loadLog() {
    try {
      const items = await api(tenantPath(`/webhooks/deliveries${qs({ limit: 50 })}`));
      replace(logBox, items.length ? h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, ['Zaman', 'Olay', 'Adres', 'Durum', 'Yanıt', 'Süre', ''].map(t => h('th', { scope: 'col' }, t)))),
        h('tbody', {}, items.map(d => {
          const retry = d.status === 'Failed'
            ? h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: e => {
                e.stopPropagation();
                busy(e.currentTarget, async () => {
                  try {
                    await api(tenantPath(`/webhooks/deliveries/${d.id}/retry`), { method: 'POST' });
                    toast('Yeniden gönderim kuyruğa alındı.', 'success');
                    await loadLog();
                    setTimeout(loadAll, 4000);
                  } catch (ex) { toast(ex.message, 'error'); }
                });
              } }, 'Yeniden gönder')
            : null;
          const tr = h('tr', { class: 'clickable', tabindex: 0, title: 'Gövdeyi göster' },
            h('td', { class: 'nowrap' }, fmtUtc(d.sentAt ?? d.createdAt)),
            h('td', {}, h('code', {}, d.event)),
            h('td', { class: 'url-cell' }, d.url),
            h('td', {}, h('span', { class: `chip ${DELIVERY[d.status]?.cls ?? ''}`, title: d.lastError ?? null }, DELIVERY[d.status]?.label ?? d.status),
              d.status === 'Pending' && d.attempts > 0
                ? h('span', { class: 'sub' }, `${d.attempts}. deneme başarısız · sıradaki ${fmtUtc(d.nextAttemptAt)}`) : null),
            h('td', {}, d.responseStatus != null ? String(d.responseStatus) : '—'),
            h('td', { class: 'nowrap' }, d.durationMs != null ? `${d.durationMs} ms` : '—'),
            h('td', {}, h('div', { class: 'row-actions' }, retry)));
          const open = () => showDelivery(d, eventLabel);
          tr.addEventListener('click', open);
          tr.addEventListener('keydown', e => { if (e.key === 'Enter') open(); });
          return tr;
        }))) : h('p', { class: 'empty' }, 'Henüz gönderim yok.'));
    } catch (ex) { replace(logBox, h('p', { class: 'form-error' }, ex.message)); }
  }

  async function loadAll() { await Promise.all([loadKeys(), loadHooks(), loadLog()]); }
  await loadAll();
}

function scopeChecks(list, selected) {
  return h('div', { class: 'check-list' }, list.map(o => h('label', { class: 'check' },
    h('input', { type: 'checkbox', value: o.key, checked: selected.includes(o.key) }),
    h('span', {}, h('code', {}, o.key), ' — ', o.description))));
}

const checkedValues = box => [...box.querySelectorAll('input:checked')].map(c => c.value);

function openNewKey(options, onSaved) {
  const name = h('input', { type: 'text', maxlength: 100, placeholder: 'ör. HBYS entegrasyonu', required: true });
  const scopes = scopeChecks(options.scopes, ['bookings:read']);
  const err = errorBox();
  const save = h('button', { class: 'btn btn-primary', type: 'button' }, 'Anahtar oluştur');
  const close = h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç');
  const bodyBox = h('div', {}, field('Ad', name, 'Anahtarı hangi sistemin kullandığını hatırlamak için.'),
    h('div', { class: 'field' }, h('span', { class: 'label' }, 'Yetkiler'), scopes), err.el);

  save.addEventListener('click', () => busy(save, async () => {
    err.hide();
    try {
      const res = await api(tenantPath('/api-keys'), { method: 'POST', body: { name: name.value, scopes: checkedValues(scopes) } });
      onSaved();
      showKeyOnce(res);
    } catch (ex) { err.show(ex.message); }
  }));

  const modal = openModal({ title: 'Yeni API anahtarı', body: [bodyBox], footer: [close, save] });
  name.focus();

  function showKeyOnce(res) {
    const keyInput = h('input', { type: 'text', id: 'new-api-key', readonly: true, value: res.key, class: 'mono' });
    const copy = h('button', { class: 'btn btn-primary btn-sm', type: 'button' }, 'Kopyala');
    copy.addEventListener('click', async () => {
      keyInput.select();
      try { await navigator.clipboard.writeText(res.key); } catch { document.execCommand?.('copy'); }
      copy.textContent = 'Kopyalandı ✓';
    });
    replace(bodyBox,
      h('p', { class: 'callout callout-danger' }, h('strong', {}, 'Anahtarı şimdi kopyalayın. '),
        'Güvenlik nedeniyle sunucuda yalnızca özeti saklanır; bu pencere kapandıktan sonra bir daha gösterilemez.'),
      h('div', { class: 'field' }, h('label', { for: 'new-api-key' }, `API anahtarı · ${res.name}`), h('div', { class: 'key-row' }, keyInput, copy)),
      h('p', { class: 'hint' }, `Yetkiler: ${res.scopes.join(', ')}`));
    save.remove();
    close.textContent = 'Kopyaladım, kapat';
    keyInput.select();
  }
}

function openWebhookForm(options, hook, onSaved) {
  const url = h('input', { type: 'url', maxlength: 500, required: true, placeholder: 'https://sistem.ornek.com/openslot', value: hook?.url ?? '' });
  const events = scopeChecks(options.events, hook?.events ?? options.events.map(e => e.key));
  const active = h('input', { type: 'checkbox', checked: hook?.isActive ?? true });
  const err = errorBox();
  const save = h('button', { class: 'btn btn-primary', type: 'button' }, hook ? 'Kaydet' : 'Ekle');
  save.addEventListener('click', () => busy(save, async () => {
    err.hide();
    try {
      const body = { url: url.value, events: checkedValues(events), isActive: active.checked };
      const res = await api(tenantPath(hook ? `/webhooks/${hook.id}` : '/webhooks'), { method: hook ? 'PUT' : 'POST', body });
      modal.close();
      toast(hook ? 'Webhook güncellendi.' : 'Webhook eklendi. "Test gönder" ile adresi deneyebilirsiniz.', 'success');
      onSaved();
      if (!hook && res?.secret) showSecretOnce(res.secret, body.url);
    } catch (ex) { err.show(ex.message); }
  }));
  const modal = openModal({
    title: hook ? 'Webhook düzenle' : 'Yeni webhook',
    body: [field('Adres', url, 'Üretimde yalnızca https:// adresler kabul edilir; yerel ağ adreslerine istek gönderilmez.'),
      h('div', { class: 'field' }, h('span', { class: 'label' }, 'Olaylar'), events),
      h('label', { class: 'check' }, active, 'Etkin (kapalıyken olay gönderilmez)'), err.el],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Vazgeç'), save]
  });
  url.focus();
}

/** ENT-03: imza anahtarı yalnızca oluşturulurken / yenilenirken gösterilir. */
function showSecretOnce(secret, url) {
  const input = h('input', { type: 'text', id: 'webhook-secret', readonly: true, value: secret, class: 'mono' });
  const copy = h('button', { class: 'btn btn-primary btn-sm', type: 'button' }, 'Kopyala');
  copy.addEventListener('click', async () => {
    input.select();
    try { await navigator.clipboard.writeText(secret); } catch { document.execCommand?.('copy'); }
    copy.textContent = 'Kopyalandı ✓';
  });
  const modal = openModal({
    title: 'Webhook imza anahtarı',
    body: [
      h('p', { class: 'callout callout-danger' }, h('strong', {}, 'Anahtarı şimdi kopyalayın. '),
        'Bu pencere kapandıktan sonra panelde bir daha gösterilmez; gerekirse "Anahtarı yenile" ile yenisini alırsınız.'),
      h('div', { class: 'field' }, h('label', { for: 'webhook-secret' }, url), h('div', { class: 'key-row' }, input, copy)),
      h('p', { class: 'hint' }, 'Alıcı tarafta doğrulama: X-OpenSlot-Signature başlığındaki t ve v1 değerlerini alın; ',
        'HMAC-SHA256(anahtar, t + "." + ham gövde) sonucunun onaltılık hali v1 ile aynı olmalı ve t 5 dakikadan eski olmamalı.')],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Kopyaladım, kapat')]
  });
  input.select();
}

function showDelivery(d, eventLabel) {
  let pretty = d.payload;
  try { pretty = JSON.stringify(JSON.parse(d.payload), null, 2); } catch { /* ham gövde */ }
  const modal = openModal({
    title: `${eventLabel(d.event)} · #${d.id}`,
    wide: true,
    body: [
      h('dl', { class: 'detail-list' },
        [h('dt', {}, 'Adres'), h('dd', {}, d.url)],
        [h('dt', {}, 'Durum'), h('dd', {}, `${DELIVERY[d.status]?.label ?? d.status} · ${d.attempts} deneme`)],
        d.responseStatus != null ? [h('dt', {}, 'Yanıt'), h('dd', {}, `HTTP ${d.responseStatus} · ${d.durationMs} ms`)] : null,
        [h('dt', {}, 'Oluşturuldu'), h('dd', {}, fmtUtc(d.createdAt))],
        d.sentAt ? [h('dt', {}, d.status === 'Sent' ? 'Gönderildi' : 'Son deneme'), h('dd', {}, fmtUtc(d.sentAt))] : null,
        d.status === 'Pending' && d.attempts > 0 ? [h('dt', {}, 'Sıradaki deneme'), h('dd', {}, fmtUtc(d.nextAttemptAt))] : null,
        d.lastError ? [h('dt', {}, 'Hata'), h('dd', { class: 'error-text' }, d.lastError)] : null),
      h('pre', { class: 'message-body' }, pretty)],
    footer: [h('button', { class: 'btn btn-ghost', type: 'button', onClick: () => modal.close() }, 'Kapat')]
  });
}
