// WhatsApp ekranları: konsol sayfası, işletme kartı, widget ve paneldeki izin kutuları. Meta uçları sahtedir
// (gerçek Meta'ya çıkılmaz); gerçek akış entegrasyon testinde.
const { test, expect } = require('@playwright/test');
const { createTenant, openHostPage, firstFutureDay } = require('./helpers');

test.afterEach(({ page }) => page.unrouteAll({ behavior: 'ignoreErrors' }));

const session = (page, tenant = null) => page.addInitScript(([token, t]) => sessionStorage.setItem('openslot.session', JSON.stringify({ token, expiresAt: '2099-01-01T00:00:00Z',
  user: { role: 'PlatformAdmin', name: 'Yönetici', email: 'a@b.test', phone: '0555', onboardedAt: '2026-01-01T00:00:00Z' }, tenant: t })), [process.env.OPENSLOT_ADMIN_TOKEN, tenant]);
const noOverflow = async page => expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
const shot = (page, name) => process.env.KARE ? page.screenshot({ path: `${process.env.KARE}-${name}-${test.info().project.name}.png`, fullPage: true }) : null;
/** Sunucunun gerçek /widget yanıtına WhatsApp'ı açık ekler. */
const widgetOn = page => page.route('**/api/t/*/widget', async r => {
  const res = await r.fetch();
  await r.fulfill({ response: res, json: { ...await res.json(), whatsAppNotifications: true } });
});

test('konsol: numara bağlanır, şablon onaylanır, deneme gider ve gönderim açılır', async ({ page }) => {
  const names = ['Onay', 'Hatırlatma', 'Saat değişikliği', 'İptal'];
  const templates = status => names.map((title, i) => ({ title, name: `t${i}`, body: 'Merhaba {{1}}, {{2}} randevunuz onaylandı: {{3}}, saat {{4}}.\n\nMesaj almak istemiyorsanız DUR yazın.',
    status, category: status && 'UTILITY', reason: i === 3 && status ? 'INVALID_FORMAT' : null })).map((t, i) => i === 3 && status ? { ...t, status: 'REJECTED' } : t);
  let s = { connected: false, enabled: false, templates: templates(null), usage: [], tenantsEnabled: 0, optedOut: 0, limit: 1000, webhookUrl: 'https://ornek.test/api/whatsapp/webhook' };
  const sent = [];
  await page.route('**/api/admin/whatsapp**', r => {
    const what = new URL(r.request().url()).pathname.split('/whatsapp')[1], method = r.request().method();
    if (method !== 'GET') sent.push(`${method} ${what}`);
    if (what === '/connection') {
      expect(r.request().postDataJSON()).toEqual({ phoneNumberId: '106540352242922', businessAccountId: '102290129340398', accessToken: 'EAAornek', appSecret: 'abc123' });
      s = { ...s, connected: true, phoneNumberId: '106540352242922', businessAccountId: '102290129340398', displayPhone: '+90 850 000 00 00', verifiedName: 'OpenSlot', registered: false, verifyToken: 'kod123' };
    }
    if (what === '/register') s = { ...s, registered: true };
    if (what === '/templates') s = { ...s, templates: templates('PENDING') };
    if (what === '/refresh') s = { ...s, templates: templates('APPROVED'), webhookVerifiedAt: '2026-12-23T10:00:00Z' };
    if (what === '/enabled') s = { ...s, enabled: r.request().postDataJSON().enabled, usage: [{ id: 1, name: 'Örnek Kuaför', count: 12 }], tenantsEnabled: 1 };
    return r.fulfill({ json: s });
  });
  await session(page);
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await page.goto('/panel/#/admin/whatsapp');

  await expect(page.getByRole('heading', { name: '1. WhatsApp numarası' })).toBeVisible();
  await expect(page.getByRole('heading', { name: /2\. / })).toHaveCount(0);
  await page.getByLabel('Telefon numarası kimliği').fill('106540352242922');
  await page.getByLabel('WhatsApp hesap kimliği').fill('102290129340398');
  await page.getByLabel('Erişim anahtarı').fill('EAAornek');
  await page.getByLabel('Uygulama gizli anahtarı').fill('abc123');
  await page.getByRole('button', { name: 'Numarayı bağla' }).click();
  await page.getByLabel('PIN').fill('123456');
  await page.getByRole('button', { name: 'Numarayı etkinleştir' }).click();
  await expect(page.getByLabel('PIN')).toHaveCount(0);
  await expect(page.getByLabel('Erişim anahtarı')).toHaveValue('');
  await expect(page.getByLabel('Doğrulama kodu (Verify token)', { exact: true })).toHaveValue('kod123');
  await page.getByRole('button', { name: 'Meta onayına gönder' }).click();
  await expect(page.getByText('Meta inceliyor').first()).toBeVisible();
  await expect(page.getByRole('button', { name: 'WhatsApp gönderimini aç' })).toBeDisabled();
  await page.getByRole('button', { name: 'Durumu yenile' }).click();
  await expect(page.getByText("Meta'nın gerekçesi: INVALID_FORMAT", { exact: false })).toBeVisible();
  await page.getByLabel('Deneme telefonu').fill('0555 123 45 67');
  await page.getByRole('button', { name: 'Deneme mesajı gönder' }).click();
  await expect(page.getByText('Meta mesajı kabul etti', { exact: false })).toBeVisible();
  await page.getByRole('button', { name: 'WhatsApp gönderimini aç' }).click();
  await expect(page.getByRole('link', { name: 'Örnek Kuaför' })).toBeVisible();
  expect(sent).toEqual(['PUT /connection', 'POST /register', 'POST /templates', 'POST /refresh', 'POST /test', 'PUT /enabled']);
  await noOverflow(page);
  await shot(page, 'konsol');
  expect(errors).toEqual([]);
});

test('işletme: kart yalnızca platformda açıksa görünür; açılır ve panelde izin kutusu çıkar', async ({ page, request }) => {
  const t = await createTenant(request);
  let s = { available: false, enabled: false, active: false, hasPhone: true, notificationsEnabled: true, used: 12, limit: 1000,
    examples: [{ title: 'Onay', body: 'Merhaba Ayşe, Örnek Kuaför randevunuz onaylandı.' }] };
  await page.route('**/api/t/*/whatsapp', r => {
    if (r.request().method() !== 'PUT') return r.fulfill({ json: s });
    s = { ...s, enabled: r.request().postDataJSON().enabled, active: r.request().postDataJSON().enabled };
    return r.fulfill({ status: 204 });
  });
  await widgetOn(page);
  await session(page, { id: t.tenantId, slug: t.slug, name: 'UI Test' });
  await page.goto('/panel/#/ayarlar');
  await page.getByRole('tab', { name: 'Bildirimler' }).click();
  await expect(page.getByRole('heading', { name: 'SMS (Netgsm)' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'WhatsApp', exact: true })).toBeHidden();

  s = { ...s, available: true };
  await page.reload();
  await page.getByRole('tab', { name: 'Bildirimler' }).click();
  await page.getByRole('button', { name: 'WhatsApp bildirimini aç' }).click();
  await expect(page.getByRole('button', { name: 'WhatsApp bildirimini kapat' })).toBeVisible();
  await page.getByText('Mesaj örneklerini göster').click();
  await expect(page.getByText('Merhaba Ayşe, Örnek Kuaför randevunuz onaylandı.')).toBeVisible();
  await noOverflow(page);
  await shot(page, 'isletme');

  await page.goto('/panel/#/rezervasyonlar');
  await page.getByRole('button', { name: '+ Yeni rezervasyon' }).click();
  const box = page.getByRole('dialog', { name: 'Yeni rezervasyon' }).getByLabel('Müşteri WhatsApp mesajına izin verdi');
  await expect(box).toBeVisible();
  await expect(box).not.toBeChecked();
});

test('widget: ayrı ve isteğe bağlı izin kutusu; işaretlenirse gönderilir', async ({ page, request, baseURL }) => {
  const t = await createTenant(request);
  await widgetOn(page);
  let body;
  page.on('request', r => { if (r.method() === 'POST' && r.url().endsWith('/bookings')) body = r.postDataJSON(); });
  const widget = await openHostPage(page, baseURL, t.slug);
  await widget.getByRole('button', { name: /Saç kesimi/ }).click();
  await widget.getByRole('button', { name: /^Fark etmez/ }).click();
  await (await firstFutureDay(widget)).click();
  await widget.locator('button.slot').first().click();
  const whatsApp = widget.getByLabel('Randevu bilgilerim OpenSlot numarasından WhatsApp ile gönderilsin.');
  await expect(whatsApp).not.toBeChecked();
  await expect(widget.getByText('Meta\'ya (yurt dışına) aktarılır', { exact: false })).toBeVisible();
  await widget.getByLabel('Ad soyad').fill('Deniz Yılmaz');
  await widget.getByLabel('Telefon').fill('0555 321 00 00');
  await whatsApp.check();
  await shot(page, 'widget');
  // WhatsApp izni aydınlatma onayının yerine geçmez.
  await widget.getByRole('button', { name: 'Rezervasyonu onayla' }).click();
  await expect(widget.getByRole('alert')).toBeVisible();
  await widget.getByLabel(/Aydınlatma metnini okudum/).check();
  await widget.getByRole('button', { name: 'Rezervasyonu onayla' }).click();
  await expect(widget.locator('.code')).toBeVisible();
  expect(body.whatsAppConsent).toBe(true);
});
