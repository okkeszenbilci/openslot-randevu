// Paketler: deneme bildirimi, Paket sayfası, Ücretsiz pakette kapanan bölümler, kayıt adımı ve konsoldaki Paket kartı.
// Paket gerçek uçtan (yönetici) değiştirilir; kurallar entegrasyon testlerinde ayrıca sınanır.
const { test, expect } = require('@playwright/test');
const { createTenant } = require('./helpers');

test.describe.configure({ mode: 'serial' });

let t, session;
const setPlan = async (request, body) =>
  expect((await request.put(`/api/admin/tenants/${t.tenantId}/plan`, { headers: t.auth, data: body })).ok(), 'paket değişmedi').toBeTruthy();

test.beforeAll(async ({ request }) => {
  const password = `UiPaket-${Math.random().toString(36).slice(2)}-2026`;
  t = await createTenant(request, 'berber', password);
  const login = await request.post('/api/auth/login', { data: { email: t.ownerEmail, password } });
  expect(login.status(), 'sahip girişi').toBe(200);
  const res = await login.json();
  await request.post('/api/auth/onboarding', { headers: { Authorization: `Bearer ${res.token}` } });
  session = { token: res.token, expiresAt: res.expiresAt, user: { ...res.user, onboardedAt: new Date().toISOString() }, tenant: null };
});

async function open(page, route) {
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  await page.addInitScript(s => { if (!sessionStorage.getItem('openslot.session')) sessionStorage.setItem('openslot.session', s); }, JSON.stringify(session));
  await page.goto(`/panel/#/${route}`);
  await expect(page.locator('#main h1')).toBeVisible();
  return errors;
}
const noOverflow = async page => expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);

test('yeni işletme denemeyle başlar; paket istenir ve geri alınır', async ({ page }) => {
  const errors = await open(page, 'bugun');
  await expect(page.getByText(/Pro denemenizin bitmesine 1[34] gün var\./)).toBeVisible();
  await page.locator('#main .callout').getByRole('link', { name: 'Paketleri gör' }).click();
  await expect(page.getByRole('heading', { name: 'Pro denemesi' })).toBeVisible();
  await expect(page.locator('.plan-card')).toHaveCount(3);
  await page.getByRole('button', { name: 'Pro + Site istiyorum' }).click();
  await expect(page.getByText('Pro + Site paket talebiniz alındı', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Talebi geri al' }).click();
  await expect(page.getByRole('button', { name: 'Pro + Site istiyorum' })).toBeVisible();
  await noOverflow(page);
  expect(errors).toEqual([]);
});

test('Ücretsiz pakette raporlar kapanır, açık kaynak seçilir', async ({ page, request }) => {
  await setPlan(request, { plan: 'free' });
  const errors = await open(page, 'raporlar');
  await expect(page.getByRole('heading', { name: 'Raporlar Pro paketinde' })).toBeVisible();
  await expect(page.getByRole('button', { name: /rezervasyonlarını indir/ })).toBeVisible();
  await noOverflow(page);

  await page.goto('/panel/#/kaynaklar');
  const locked = page.getByText('Yeni randevu almıyor', { exact: true });
  await expect(locked.first()).toBeVisible();
  const count = await locked.count();
  const pick = page.getByRole('button', { name: /Yeni randevuları .+ alsın/ }).first();
  const label = await pick.getAttribute('aria-label');
  await pick.click();
  await expect(page.getByRole('button', { name: label })).toHaveCount(0);
  await expect(locked).toHaveCount(count);
  await noOverflow(page);
  expect(errors).toEqual([]);
});

test('Pro açılınca kilitler ve bildirimler kalkar', async ({ page, request }) => {
  await setPlan(request, { plan: 'pro' });
  await open(page, 'kaynaklar');
  await expect(page.locator('.res-grid')).toBeVisible();
  await expect(page.getByText('Yeni randevu almıyor')).toHaveCount(0);
  await page.goto('/panel/#/paket');
  await expect(page.locator('.plan-card.is-current h3')).toHaveText('Pro');
});

test('kayıt formunda paketler ve bağlantıyla seçim', async ({ page }) => {
  await page.goto('/panel/?#/kayit?paket=pro-site');
  await expect(page.locator('#su-name')).toBeVisible();
  const tile = page.locator('.plan-tile');
  await expect(tile).toHaveCount(3);
  await expect(tile.locator('.plan-tile-name')).toHaveText(['Ücretsiz', 'Pro', 'Pro + Site']);
  await expect(tile.nth(2).locator('input')).toBeChecked();
});
