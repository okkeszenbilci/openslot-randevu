// Ortak yardımcılar: test işletmesi açma ve widget'ı başka bir siteye gömme.
const http = require('node:http');
const { expect } = require('@playwright/test');

// "Müşterinin sitesi": OpenSlot'tan farklı bir kökende (127.0.0.1:<rastgele port>) çalışan küçük bir sunucu.
// page.route ile uydurulmuş bir alan adı kullanılamaz: Chromium, genel (public) sayılan bir sayfanın
// localhost'a istek atmasını Private Network Access kuralıyla engeller. Her iki taraf da yerel olunca sorun yok.
let hostServer;
const hostPages = new Map();
function hostOrigin() {
  if (!hostServer) {
    hostServer = new Promise(resolve => {
      const srv = http.createServer((req, res) => {
        const body = hostPages.get(req.url.split('?')[0]);
        res.writeHead(body ? 200 : 404, { 'Content-Type': 'text/html; charset=utf-8' });
        res.end(body ?? 'yok');
      });
      srv.listen(0, '127.0.0.1', () => { srv.unref(); resolve(`http://127.0.0.1:${srv.address().port}`); });
    });
  }
  return hostServer;
}

/**
 * Şablonla yeni işletme açar. Platform yöneticisi her işletmede işletme sahibi yetkisine sahip olduğu için
 * global-setup'ta alınan yönetici token'ı kullanılır.
 */
async function createTenant(request, template = 'berber', ownerPassword = `UiTest-${Math.random().toString(36).slice(2)}-2026`) {
  const slug = `ui-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 6)}`;
  const admin = process.env.OPENSLOT_ADMIN_TOKEN;
  const auth = { Authorization: `Bearer ${admin}` };
  // Sahibin telefonu da verilir: telefonu olmayan kullanıcıdan panel girişte telefon ister.
  const res = await request.post('/api/tenants', {
    headers: auth,
    data: { name: `UI Test ${slug}`, slug, ownerEmail: `sahip@${slug}.test`, ownerName: 'UI Test',
      ownerPassword, template, ownerPhone: '0555 123 45 67' }
  });
  expect(res.status(), 'işletme açılamadı').toBe(201);
  return { slug, ownerEmail: `sahip@${slug}.test`, tenantId: (await res.json()).id, adminToken: admin, auth, path: p => `/api/t/${slug}${p}` };
}

/**
 * Widget'ı "başka bir site" gibi gömer: ayrı bir kökende (127.0.0.1:<port>) sayfa sunulur,
 * widget betiği OpenSlot sunucusundan yüklenir. Sayfa, widget'ı bozmaya çalışan saldırgan stiller içerir.
 */
async function openHostPage(page, baseURL, slug, { lang = 'tr', theme = null } = {}) {
  const html = `<!doctype html><html lang="${lang}"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Müşteri sitesi</title>
<style>
  body { font-family: Georgia, serif; margin: 0; padding: 12px; background: #fafafa; }
  button { text-transform: uppercase !important; border-radius: 0 !important; background: red !important; letter-spacing: 3px; }
  h2 { font-size: 40px; color: green; }
  input { border: 4px dashed orange; }
</style></head>
<body><h1>Müşterinin sitesi</h1>
<script src="${baseURL}/widget/openslot.js" data-tenant="${slug}" data-lang="${lang}"${theme ? ` data-theme="${theme}"` : ''} async></script>
</body></html>`;
  const pagePath = `/${slug}-${lang}-${Math.random().toString(36).slice(2, 8)}.html`;
  hostPages.set(pagePath, html);
  await page.goto(`${await hostOrigin()}${pagePath}`);
  const widget = page.locator('openslot-booking');
  await expect(widget).toBeVisible();
  return widget;
}

/**
 * Widget'ta görünen metin. Ekran okuyucu duyuru bölgesi (.sr, aria-live) aynı metni ~50 ms sonra yazar;
 * onu dışlamazsak getByText iki öğe bulur ve strict mode hatası rastgele oluşur.
 */
function visibleText(widget, text) {
  return widget.getByText(text).and(widget.locator(':not(.sr)'));
}

/**
 * Bugünden sonraki ilk boş gün. Bugün seçilmez: test gün içinde geç saatte çalışınca ilk boş saat, iptal süresinin
 * (ör. 1 saat) içinde kalabilir ve "iptal et" düğmesi hiç çıkmaz. Ay sonundaysa sonraki aya geçer.
 */
async function firstFutureDay(widget) {
  const days = widget.locator('button.day:not([disabled]):not(.today):not(.full)');
  // Günler önce devre dışı çizilir; müsaitlik gelince açılır. Önce herhangi bir günün açılmasını bekle.
  await expect(widget.locator('button.day:not([disabled])').first()).toBeVisible();
  if (await days.count() === 0) {
    await widget.getByRole('button', { name: /Sonraki ay|Next month/ }).click();
    await expect(days.first()).toBeVisible();
  }
  return days.first();
}

module.exports = { createTenant, openHostPage, visibleText, firstFutureDay };
