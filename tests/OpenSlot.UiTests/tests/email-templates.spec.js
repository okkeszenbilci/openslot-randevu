// E-posta şablonlarının tasarımlı önizlemesi: işletme panelinde (Ayarlar → Bildirimler) ve platform konsolunda (E-postalar).
const { test, expect } = require('@playwright/test');
const { createTenant } = require('./helpers');

// Önizleme çerçevesi betik çalıştıramaz (sandbox). Playwright'ın sayfaya eklediği başlangıç betiği o çerçevede de
// denenir ve engellenir; bu mesajlar kısıtın çalıştığını gösterir, hata sayılmaz.
const fromPreview = m => (m.location()?.url ?? '').includes('/email-preview/') || /sandboxed/.test(m.text());
function watchErrors(page) {
  const errors = [];
  page.on('console', m => { if (m.type() === 'error' && !fromPreview(m)) errors.push(m.text()); });
  page.on('pageerror', e => { if (!/sandboxed/.test(e.message)) errors.push(e.message); });
  return errors;
}

async function start(page, session, route) {
  await page.addInitScript(s => {
    if (!sessionStorage.getItem('openslot.session')) sessionStorage.setItem('openslot.session', s);
  }, JSON.stringify(session));
  await page.goto(`/panel/#/${route}`);
}

test('işletme şablonunda e-posta önizlemesi çerçevede görünür', async ({ page, request }) => {
  const errors = watchErrors(page);
  const t = await createTenant(request, 'berber');
  await start(page, { token: t.adminToken, tenant: { id: t.tenantId, name: `UI Test ${t.slug}`, slug: t.slug } }, 'ayarlar');
  await page.getByRole('tab', { name: 'Bildirimler' }).click();
  // Şablonlar türlere bölünmüş: tür seçilince o türün kanal metinleri açılır.
  await page.getByRole('tab', { name: 'İptal' }).click();
  await expect(page.locator('.tpl-detail h3')).toHaveText('İptal');
  await expect(page.locator('.tpl-channel')).toHaveCount(2); // e-posta ve SMS; WhatsApp metinleri sabittir
  await page.getByRole('tab', { name: 'Onay', exact: true }).click();
  await page.getByRole('button', { name: 'Onay · E-posta şablonunu düzenle' }).click();

  const frame = page.locator('iframe.email-preview-frame');
  await expect(frame).toBeVisible();
  await expect(frame).toHaveAttribute('sandbox', '');
  const inside = page.frameLocator('iframe.email-preview-frame');
  await expect(inside.getByText(`UI Test ${t.slug}`, { exact: true }).first()).toBeVisible();
  await expect(inside.locator('p', { hasText: 'Ayşe Yılmaz' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Bana deneme gönder' })).toBeVisible();
  expect(errors).toEqual([]);
});

test('platform konsolunda e-postalar listelenir ve önizlenir', async ({ page }) => {
  const errors = watchErrors(page);
  await start(page, { token: process.env.OPENSLOT_ADMIN_TOKEN }, 'admin/epostalar');
  await expect(page.locator('main h1')).toHaveText('E-postalar');
  await expect(page.locator('main tbody tr')).toHaveCount(11); // destek ve paket e-postaları dahil
  await page.getByRole('button', { name: 'Kayıt doğrulama e-postasını düzenle' }).click();

  const frame = page.frameLocator('iframe.email-preview-frame');
  await expect(frame.getByText('OpenSlot', { exact: true }).first()).toBeVisible();
  await expect(frame.getByRole('link', { name: 'Kaydı tamamla' })).toBeVisible();

  // Yazdıkça önizleme yenilenir.
  await page.locator('textarea.template-body').fill('Merhaba {ad},\n\nYeni metin denemesi.\n\n{baglanti}');
  await expect(frame.locator('p', { hasText: 'Yeni metin denemesi.' })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(0);
  expect(errors).toEqual([]);
});
