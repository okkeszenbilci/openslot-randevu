// @ts-check
// Tanıtım sayfası (/): menü, kayıt bağlantıları, fiyat yedeği, doğru olmayan iddia, taşma ve konsol hataları.
const { test, expect } = require('@playwright/test');

const pricing = (page, body) => page.route('**/api/pricing', r => r.fulfill({ json: { currency: 'TRY', ...body } }));

test('menü bağlantıları var olan bölümlere gider', async ({ page }) => {
  await page.goto('/');
  const hrefs = await page.locator('#top-nav > a').evaluateAll(as => as.map(a => a.getAttribute('href')));
  expect(hrefs).toEqual(['#neden', '#sektorler', '#nasil', '#web-sitesi', '#sss']);
  for (const h of [...hrefs, '#paketler', '#video']) await expect(page.locator(h)).toHaveCount(1);
});

test('kayıt düğmeleri kayda gider', async ({ page }) => {
  await page.goto('/');
  for (const href of await page.getByRole('link', { name: /Ücretsiz başlayın/ }).evaluateAll(as => as.map(a => a.getAttribute('href'))))
    expect(href).toBe('/panel/#/kayit');
  await expect(page.getByRole('link', { name: 'Temel ile kaydolun' })).toHaveAttribute('href', '/panel/#/kayit?paket=temel');
  await expect(page.getByRole('link', { name: 'Profesyonel ile kaydolun' })).toHaveAttribute('href', '/panel/#/kayit?paket=profesyonel');
});

test('fiyat yoksa Bilgi alın ve sabit görseller', async ({ page }) => {
  await pricing(page, { basicMonthly: null, professionalMonthly: null, previewUrl: null });
  await page.goto('/');
  await page.waitForLoadState('networkidle');
  await expect(page.locator('[data-price="basic"]')).toHaveText('Bilgi alın');
  await expect(page.locator('[data-live-fallback]')).toBeVisible();
  await expect(page.locator('[data-live]')).toBeHidden();
});

test('fiyat varsa rakam', async ({ page }) => {
  await pricing(page, { basicMonthly: 149, professionalMonthly: 499, previewUrl: null });
  await page.goto('/');
  await expect(page.locator('[data-price="basic"]')).toContainText('149');
  await expect(page.locator('[data-price="professional"]')).toContainText('499');
});

test('yeni özellikler ve doğru olmayan iddia yok', async ({ page }) => {
  await page.goto('/');
  await expect(page.locator('.tile-new')).toContainText('Tekrarlayan randevu');
  // Tek başına açılan randevu sayfası yok: bağlantıyı Instagram'a/Google'a koyun denmez.
  await expect(page.locator('main')).not.toContainText(/bağlantısını Instagram|Instagram bağlantı sayfanıza/);
  await expect(page.locator('#tutorial-chapters')).toHaveCount(0);
  await expect(page.locator('#gelistirici')).toHaveCount(0);
});

test('taşma ve konsol hatası yok', async ({ page }) => {
  const errors = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  page.on('pageerror', e => errors.push(e.message));
  await page.goto('/');
  for (let y = 0; y < 30; y++) { await page.mouse.wheel(0, 900); await page.waitForTimeout(40); }
  await page.waitForTimeout(400);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)).toBeLessThanOrEqual(0);
  expect(errors).toEqual([]);
});

test('geliştirici sayfası örnek webhook ile hatasız açılır', async ({ page }) => {
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  await page.goto('/gelistirici.html');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Kendi sisteminize bağlayın.');
  await expect(page.locator('.code-card pre')).toContainText('booking.created');
  expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)).toBeLessThanOrEqual(0);
  expect(errors).toEqual([]);
});

test('kayıt ekranı yalnızca doğru olanı söyler', async ({ page }) => {
  await page.goto('/panel/#/kayit');
  await page.waitForSelector('#su-name');
  // Tek başına açılan randevu sayfası yok: kısa ad bir adres öneki gibi gösterilmez.
  await expect(page.locator('.slug-prefix')).toHaveCount(0);
  await expect(page.locator('#su-slug-hint')).not.toContainText('Rezervasyon adresinizde');
  // Ücretsiz paket metni bağlantıyı Instagram/Google/WhatsApp'ta paylaşmayı vaat etmez.
  await expect(page.locator('.plan-tile', { hasText: 'Ücretsiz' })).not.toContainText('Instagram');
});
