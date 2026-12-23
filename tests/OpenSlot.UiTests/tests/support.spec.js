// Destek sayfası: işletme panelden talep açar (konu kartlarıyla), yazışma sohbet görünümünde açılır, Ctrl+Enter ile yanıtlanır.
const { test, expect } = require('@playwright/test');
const { createTenant } = require('./helpers');

// 1×1 piksellik geçerli PNG.
const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFBQIAX8jx0gAAAABJRU5ErkJggg==', 'base64');

test('destek talebi açılır, yazışma görünür ve yanıtlanır', async ({ page, request }) => {
  const errors = [];
  // SVG yüklemesinin reddi (400) beklenen bir hatadır.
  page.on('console', m => { if (m.type() === 'error' && !/status of 400/.test(m.text())) errors.push(m.text()); });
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

  // Dosya ekleme: görsel ve PDF yüklenir; SVG sunucuda reddedilir ve listeye girmez.
  const picker = main.locator('.sup-new input[type=file]');
  await picker.setInputFiles([
    { name: 'ekran.png', mimeType: 'image/png', buffer: PNG },
    { name: 'fatura.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.4\n%deneme\n') }
  ]);
  await expect(main.locator('.sup-file:not(.is-pending)')).toHaveCount(2);
  await picker.setInputFiles([{ name: 'resim.svg', mimeType: 'image/svg+xml', buffer: Buffer.from('<svg xmlns="http://www.w3.org/2000/svg"><script>alert(1)</script></svg>') }]);
  await expect(main.getByRole('alert')).toContainText('Yalnızca PDF ya da görsel');
  await expect(main.locator('.sup-file')).toHaveCount(2);
  await main.getByRole('button', { name: 'Talebi gönder' }).click();

  // Talep sayfası: başlık, durum ve ilk mesaj.
  await expect(page).toHaveURL(/#\/destek\/\d+$/);
  await expect(main.locator('.sup-ticket-title h2')).toHaveText('Galeriye fotoğraf yükleyemiyorum');
  await expect(main.locator('.sup-state')).toContainText('Açık');
  await expect(main.locator('.thread .msg')).toHaveCount(1);
  await expect(main.locator('.thread .msg.is-mine .msg-body')).toHaveText('Fotoğraf yükleniyor yazıyor ama görünmüyor.');
  await expect(main.locator('.msg-file')).toHaveCount(2);
  await expect(main.locator('.msg-file-thumb img')).toHaveCount(1); // görselin küçük resmi oturumla çekilir
  const pdf = main.locator('.msg-file', { hasText: 'fatura.pdf' });
  await expect(pdf).toContainText('PDF');
  // Tıklayınca inmez, sayfa içinde açılır; indirme pencerenin içindedir.
  let downloads = 0;
  page.on('download', () => downloads++);
  await main.locator('.msg-file', { hasText: 'ekran.png' }).click();
  const dlg = page.locator('dialog.modal-file');
  await expect(dlg.locator('img.file-img')).toBeVisible();
  await expect.poll(() => dlg.locator('img.file-img').evaluate(i => i.naturalWidth)).toBe(1);
  await expect(dlg).toContainText(/[12] \/ 2/); // sıra yüklemenin bitişine bağlı
  expect(downloads).toBe(0);
  await dlg.getByRole('button', { name: 'Sonraki ek' }).click();
  await expect(dlg.getByRole('heading')).toHaveText('fatura.pdf');
  // Test tarayıcısında PDF görüntüleyici olmayabilir: ya çerçeve ya da açıklama görünür.
  await expect(dlg.locator('iframe.file-pdf').or(dlg.getByText('PDF\'yi sayfa içinde gösteremiyor'))).toBeVisible();
  const dl = page.waitForEvent('download');
  await dlg.getByRole('button', { name: 'İndir' }).click();
  expect((await dl).suggestedFilename()).toBe('fatura.pdf');
  await dlg.getByRole('button', { name: 'Kapat' }).click();
  await expect(dlg).toHaveCount(0);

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
