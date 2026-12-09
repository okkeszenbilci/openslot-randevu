// Mobil görünüm: dar ekranda yatay kaydırma olmamalı, dokunma hedefleri yeterince büyük olmalı.
const { test, expect } = require('@playwright/test');
const { createTenant, openHostPage, visibleText } = require('./helpers');

test.describe('mobil görünüm', () => {
  test.skip(({ isMobile }) => !isMobile, 'yalnızca mobil projede');

  test('her adımda yatay taşma yok ve dokunma hedefleri en az 40px', async ({ page, request, baseURL }) => {
    const t = await createTenant(request);
    const widget = await openHostPage(page, baseURL, t.slug);

    const noOverflow = async step => {
      const { scroll, width } = await page.evaluate(() => ({ scroll: document.documentElement.scrollWidth, width: window.innerWidth }));
      expect(scroll, `${step}: sayfa yatay taşıyor`).toBeLessThanOrEqual(width);
    };
    const minHeight = async (locator, min, what) => {
      for (const box of await locator.evaluateAll(els => els.map(e => e.getBoundingClientRect().height)))
        expect(box, `${what} dokunma hedefi`).toBeGreaterThanOrEqual(min);
    };

    await expect(widget.getByRole('heading', { name: 'Hizmet seçin' })).toBeVisible();
    await noOverflow('hizmet');
    await minHeight(widget.locator('button.card'), 44, 'hizmet kartı');
    await widget.getByRole('button', { name: /Saç kesimi/ }).tap();

    await widget.getByRole('button', { name: /^Fark etmez/ }).tap();
    await expect(widget.getByRole('heading', { name: 'Tarih seçin' })).toBeVisible();
    await expect(widget.locator('button.day:not([disabled])').first()).toBeVisible();
    await noOverflow('tarih');
    await minHeight(widget.locator('button.day'), 40, 'gün');
    await widget.locator('button.day:not([disabled])').first().tap();

    await expect(widget.locator('button.slot').first()).toBeVisible();
    await noOverflow('saat');
    await minHeight(widget.locator('button.slot'), 44, 'saat');
    await widget.locator('button.slot').first().tap();

    await expect(widget.getByRole('heading', { name: 'Bilgileriniz' })).toBeVisible();
    await noOverflow('bilgiler');
    // Telefon alanı mobilde sayısal klavye açar.
    await expect(widget.getByLabel('Telefon')).toHaveAttribute('type', 'tel');
    await widget.getByLabel('Ad soyad').fill('Mobil Müşteri');
    await widget.getByLabel('Telefon').fill('0555 444 33 22');
    await widget.getByRole('checkbox').check();
    const submit = widget.getByRole('button', { name: 'Rezervasyonu onayla' });
    await minHeight(submit, 44, 'onay düğmesi');
    await submit.tap();

    await expect(visibleText(widget, 'Rezervasyonunuz alındı')).toBeVisible();
    await noOverflow('onay');
    await page.screenshot({ path: 'test-results/mobil-onay.png', fullPage: true });
  });
});
