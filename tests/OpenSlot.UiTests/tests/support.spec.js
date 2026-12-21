// Destek sayfası: işletme panelden talep açar (konu kartlarıyla), yazışma sohbet görünümünde açılır, Ctrl+Enter ile yanıtlanır.
const { test, expect } = require('@playwright/test');
const { createTenant } = require('./helpers');

test('destek talebi açılır, yazışma görünür ve yanıtlanır', async ({ page, request }) => {
  const errors = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  page.on('pageerror', e => errors.push(e.message));
  const t = await createTenant(request, 'berber');
  await page.addInitScript(s => {
    if (!sessionStorage.getItem('openslot.session')) sessionStorage.setItem('openslot.session', s);
  }, JSON.stringify({ token: t.adminToken, tenant: { id: t.tenantId, name: `UI Test ${t.slug}`, slug: t.slug } }));
  await page.goto('/panel/#/destek');

  const main = page.locator('main');
  await expect(main.getByText('Henüz talebiniz yok')).toBeVisible();
  await expect(main.locator('.sup-steps li')).toHaveCount(3);

  // Konu seçilmeden gönderilmez; konu kartla seçilir.
  await main.getByRole('button', { name: 'Talebi gönder' }).click();
  await expect(main.getByRole('alert')).toHaveText('Konu seçin.');
  await main.getByRole('radio', { name: 'Web sitesi' }).check({ force: true });
  await expect(main.locator('.sup-cat:has(input:checked)')).toHaveText('Web sitesi');
  await main.getByLabel('Başlık').fill('Galeriye fotoğraf yükleyemiyorum');
  await main.getByLabel('Mesaj').fill('Fotoğraf yükleniyor yazıyor ama görünmüyor.');
  await expect(main.locator('.sup-count')).toHaveText('43 / 4000');
  await main.getByRole('button', { name: 'Talebi gönder' }).click();

  // Talep sayfası: başlık, durum ve ilk mesaj.
  await expect(page).toHaveURL(/#\/destek\/\d+$/);
  await expect(main.locator('.sup-ticket-title h2')).toHaveText('Galeriye fotoğraf yükleyemiyorum');
  await expect(main.locator('.sup-state')).toContainText('Açık');
  await expect(main.locator('.thread .msg')).toHaveCount(1);
  await expect(main.locator('.thread .msg.is-mine .msg-body')).toHaveText('Fotoğraf yükleniyor yazıyor ama görünmüyor.');

  // Ctrl+Enter ile yanıt gönderilir.
  const reply = main.getByLabel('Yanıtınız');
  await reply.fill('Telefondan da denedim.');
  await reply.press('Control+Enter');
  await expect(main.locator('.thread .msg')).toHaveCount(2);

  // Listeye dönünce talep görünür.
  await main.getByRole('link', { name: 'Tüm talepler' }).click();
  await expect(main.locator('.sup-ticket')).toHaveCount(1);
  await expect(main.locator('.sup-ticket')).toContainText('Galeriye fotoğraf yükleyemiyorum');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  expect(errors).toEqual([]);
});
