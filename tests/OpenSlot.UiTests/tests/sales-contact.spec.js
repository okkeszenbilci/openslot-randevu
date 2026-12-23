// Konsol → Bildirimler: satış e-postası kartı. Uçlar sahtedir (gerçek kayıt değişmez); gerçek akış entegrasyon testinde.
const { test, expect } = require('@playwright/test');

test.afterEach(({ page }) => page.unrouteAll({ behavior: 'ignoreErrors' }));

test('satış e-postası girilir, hatalı adres uyarı verir', async ({ page }) => {
  let email = null;
  await page.route('**/api/admin/telegram', r => r.fulfill({ json: { hasToken: false, connected: false } }));
  await page.route('**/api/admin/sales-contact', r => {
    if (r.request().method() === 'PUT') {
      const next = r.request().postDataJSON().email;
      if (next && !next.includes('@')) return r.fulfill({ status: 400, json: { error: 'E-posta adresi geçerli değil.' } });
      email = next || null;
    }
    return r.fulfill({ json: { email } });
  });
  await page.addInitScript(token => sessionStorage.setItem('openslot.session', JSON.stringify({ token, expiresAt: '2099-01-01T00:00:00Z',
    user: { role: 'PlatformAdmin', name: 'Yönetici', email: 'a@b.test', phone: '0555', onboardedAt: '2026-01-01T00:00:00Z' }, tenant: null })), process.env.OPENSLOT_ADMIN_TOKEN);
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await page.goto('/panel/#/admin/bildirimler');

  const card = page.locator('form', { has: page.getByRole('heading', { name: 'Satış e-postası' }) });
  await expect(card.getByText('Girilmedi')).toBeVisible();
  await card.getByLabel('E-posta').fill('hatali');
  await card.getByRole('button', { name: 'Adresi kaydet' }).click();
  await expect(card.getByText('E-posta adresi geçerli değil.')).toBeVisible();
  await card.getByLabel('E-posta').fill('satis@ornek.test');
  await card.getByRole('button', { name: 'Adresi kaydet' }).click();
  await expect(card.getByText('Kayıtlı', { exact: true })).toBeVisible();
  await expect(card.getByText('E-posta adresi geçerli değil.')).toBeHidden();
  expect(email).toBe('satis@ornek.test');
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  if (process.env.KARE) await page.screenshot({ path: `${process.env.KARE}-${test.info().project.name}.png`, fullPage: true });
  expect(errors).toEqual([]);
});
