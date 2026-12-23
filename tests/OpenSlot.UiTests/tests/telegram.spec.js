// Konsol → Bildirimler: üç adım. Uçlar sahtedir (gerçek Telegram'a çıkılmaz); gerçek akış entegrasyon testinde.
const { test, expect } = require('@playwright/test');

test.afterEach(({ page }) => page.unrouteAll({ behavior: 'ignoreErrors' }));

test('bot bağlanır, sohbet seçilir, deneme gönderilir', async ({ page }) => {
  let s = { hasToken: false, botName: null, connected: false, chatName: null, signup: true, support: true, planRequest: true, lastSentAt: null, lastError: null };
  const sent = [];
  await page.route('**/api/admin/telegram**', r => {
    const what = new URL(r.request().url()).pathname.split('/telegram')[1], method = r.request().method();
    if (method !== 'GET') sent.push(`${method} ${what}`);
    if (what === '/chats') return r.fulfill({ json: [{ id: 42, name: 'Aras (@aras)', isGroup: false }, { id: -7, name: 'OpenSlot ekibi', isGroup: true }] });
    if (what === '/token') s = { ...s, hasToken: true, botName: 'openslot_bot' };
    if (what === '/chat') s = { ...s, connected: true, chatName: 'OpenSlot ekibi' };
    if (what === '/events') s = { ...s, ...r.request().postDataJSON() };
    return r.fulfill({ json: s });
  });
  await page.addInitScript(token => sessionStorage.setItem('openslot.session', JSON.stringify({ token, expiresAt: '2099-01-01T00:00:00Z',
    user: { role: 'PlatformAdmin', name: 'Yönetici', email: 'a@b.test', phone: '0555', onboardedAt: '2026-01-01T00:00:00Z' }, tenant: null })), process.env.OPENSLOT_ADMIN_TOKEN);
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await page.goto('/panel/#/admin/bildirimler');

  await expect(page.getByRole('heading', { name: '1. Telegram botu' })).toBeVisible();
  await expect(page.getByRole('heading', { name: /2\. / })).toHaveCount(0);
  await page.getByLabel('Bot anahtarı').fill('123456789:ornek');
  await page.getByRole('button', { name: 'Botu bağla' }).click();
  await expect(page.getByRole('heading', { name: /2\. / })).toBeVisible();
  await expect(page.getByLabel('Bot anahtarı')).toHaveValue('');
  await page.getByRole('button', { name: 'Sohbeti bul' }).click();
  await page.getByRole('button', { name: 'Bildirimler OpenSlot ekibi sohbetine gelsin' }).click();
  await page.getByRole('button', { name: 'Deneme mesajı gönder' }).click();
  await expect(page.getByText('Deneme mesajı gönderildi.', { exact: false })).toBeVisible();
  await page.getByLabel(/Destek talebi/).uncheck();
  await page.getByRole('button', { name: 'Kaydet', exact: true }).click();
  await expect.poll(() => s.support).toBe(false);
  expect(sent).toEqual(['PUT /token', 'PUT /chat', 'POST /test', 'PUT /events']);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  if (process.env.KARE) await page.screenshot({ path: `${process.env.KARE}-${test.info().project.name}.png`, fullPage: true });
  expect(errors).toEqual([]);
});
