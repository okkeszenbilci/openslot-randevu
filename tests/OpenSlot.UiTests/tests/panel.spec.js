// Panel ekranları: işletme sahibinin günlük işleri uçtan uca. Her test kendi işletmesini açar (demo verisine dokunmaz).
const { test, expect } = require('@playwright/test');
const { createTenant } = require('./helpers');

/**
 * Test işletmesini açar ve paneli o işletmeyle başlatır. Giriş uç noktası IP başına dakikada 10 istekle sınırlı
 * olduğundan testler, global-setup'ta alınan yönetici oturumuyla işletmeye girer (yönetici her işletmede sahip
 * yetkisindedir). Yalnızca ilk açılış turunu deneyen test, işletme sahibi olarak giriş yapar.
 */
async function openPanel(page, request, { template = 'berber', route = 'bugun', asOwner = false } = {}) {
  const password = `UiPanel-${Math.random().toString(36).slice(2)}-2026`;
  const t = await createTenant(request, template, password);
  t.owner = t.auth;
  let session = { token: t.adminToken, tenant: { id: t.tenantId, name: `UI Test ${t.slug}`, slug: t.slug } };
  if (asOwner) {
    const login = await request.post('/api/auth/login', { data: { email: t.ownerEmail, password } });
    expect(login.status(), 'sahip girişi').toBe(200);
    session = { token: (await login.json()).token };
  }
  await page.addInitScript(s => {
    if (!sessionStorage.getItem('openslot.session')) sessionStorage.setItem('openslot.session', s);
  }, JSON.stringify(session));
  await page.goto(`/panel/#/${route}`);
  await expect(page.locator('.sidebar .tenant-name')).toHaveText(`UI Test ${t.slug}`);
  return t;
}

/** Mobilde menü çekmecededir: önce açılır. */
async function go(page, isMobile, name) {
  if (isMobile) await page.getByRole('button', { name: 'Menüyü aç' }).click();
  const link = page.getByRole('navigation', { name: 'Ana menü' }).getByRole('link', { name, exact: true });
  await link.click();
  await expect(link).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('main h1')).toBeVisible();
  await expect(page.locator('main .loading, main .skeleton')).toHaveCount(0);
}

function nextWeekday() {
  const d = new Date();
  d.setDate(d.getDate() + 2);
  while (d.getDay() === 1) d.setDate(d.getDate() + 1); // berber şablonundaki ustalar pazartesi çalışmaz
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

test.describe('panel', () => {
  test('ilk girişte tur açılır, kapatılınca bir daha açılmaz', async ({ page, request }) => {
    await openPanel(page, request, { asOwner: true });
    const tour = page.getByRole('dialog').filter({ has: page.locator('#tour-title') });
    await expect(tour).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(tour).toBeHidden();
    await page.reload();
    await expect(page.locator('main h1')).toBeVisible();
    await page.waitForTimeout(800);
    await expect(tour).toBeHidden();
  });

  test('menüden tüm ekranlar hatasız açılır', async ({ page, request, isMobile }) => {
    const errors = [];
    page.on('pageerror', e => errors.push(e.message));
    page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
    await openPanel(page, request);
    for (const name of ['Takvim', 'Rezervasyonlar', 'Müşteriler', 'Raporlar', 'Kaynaklar', 'Hizmetler', 'Ayarlar', 'Bugün']) {
      await go(page, isMobile, name);
      await expect(page.locator('main .form-error:visible')).toHaveCount(0);
      const { scroll, width } = await page.evaluate(() => ({ scroll: document.documentElement.scrollWidth, width: window.innerWidth }));
      expect(scroll, `${name}: yatay taşma`).toBeLessThanOrEqual(width + 1);
    }
    expect(errors).toEqual([]);
  });

  test('rezervasyon eklenir, listede süzülür ve iptal edilir', async ({ page, request, isMobile }) => {
    await openPanel(page, request, { route: 'rezervasyonlar' });
    await page.getByRole('button', { name: '+ Yeni rezervasyon' }).click();
    const modal = page.getByRole('dialog', { name: 'Yeni rezervasyon' });
    await modal.getByLabel('Tarih').fill(nextWeekday());
    const chip = modal.locator('.slot-chip:not([disabled])').first();
    await expect(chip).toBeVisible();
    await chip.click();
    await expect(modal.getByLabel('Saat')).not.toHaveValue('');
    await modal.getByLabel('Müşteri adı').fill('Panel Müşterisi');
    await modal.getByLabel('Telefon').fill('0555 909 00 01');
    await modal.getByRole('button', { name: 'Rezervasyonu oluştur' }).click();
    await expect(modal).toBeHidden();
    await expect(page.locator('.toast').filter({ hasText: 'oluşturuldu' })).toBeVisible();

    const rows = page.locator('main .agenda-item');
    await expect(rows.filter({ hasText: 'Panel Müşterisi' })).toHaveCount(1);
    const search = page.getByPlaceholder('Ad veya telefon');
    const filter = async q => {
      if (isMobile && !(await search.isVisible())) await page.getByRole('button', { name: /^Filtreler/ }).click(); // mobilde katlanır
      await search.fill(q);
      await search.press('Enter');
    };
    await filter('Olmayan Kişi');
    await expect(rows.filter({ hasText: 'Panel Müşterisi' })).toHaveCount(0);
    await filter('909 00 01');
    await expect(rows.filter({ hasText: 'Panel Müşterisi' })).toHaveCount(1);

    await page.getByRole('button', { name: 'Panel Müşterisi rezervasyonunu aç' }).click();
    const detail = page.getByRole('dialog');
    await detail.getByRole('button', { name: 'İptal et', exact: true }).click();
    await detail.getByRole('button', { name: 'Emin misiniz? İptal et' }).click();
    await expect(page.locator('.toast').filter({ hasText: 'iptal edildi' })).toBeVisible();
    await expect(rows.filter({ hasText: 'Panel Müşterisi' })).toHaveClass(/is-cancelled/);
  });

  test('ayarlar kaydedilir ve yeniden açınca korunur', async ({ page, request }) => {
    const t = await openPanel(page, request, { route: 'ayarlar' });
    const name = page.getByLabel('İşletme adı');
    await name.fill(`UI Test ${t.slug} Yeni`);
    await page.getByRole('button', { name: 'Kaydet' }).first().click();
    await expect(page.locator('.toast')).toContainText(/kaydedildi/i);
    await page.reload();
    await expect(page.getByLabel('İşletme adı')).toHaveValue(`UI Test ${t.slug} Yeni`);
  });

  test('kaynağın takvim penceresinde dış takvim bağlanabilir, geçersiz adres reddedilir', async ({ page, request }) => {
    await openPanel(page, request, { route: 'kaynaklar' });
    const row = page.locator('main .res-card').first();
    await expect(row).toBeVisible();
    await row.getByRole('button', { name: /takvim bağlantısı$/ }).click();
    const modal = page.getByRole('dialog');
    await expect(modal.getByRole('heading', { name: '2. Dış takvim → OpenSlot' })).toBeVisible();
    await expect(modal.getByLabel('Gizli iCal adresi')).toBeVisible();
    await modal.getByLabel('Gizli iCal adresi').fill('ftp://olmaz.test/a.ics');
    await modal.getByRole('button', { name: 'Bağla ve eşitle' }).click();
    await expect(modal.locator('.form-error:visible')).toContainText('https://');
  });

  test('müşteri arama ve raporlar çalışır', async ({ page, request, isMobile }) => {
    const t = await openPanel(page, request, { route: 'musteriler' });
    const services = await (await request.get(t.path('/services'), { headers: t.owner })).json();
    const date = nextWeekday();
    const slots = await (await request.get(t.path(`/services/${services[0].id}/availability?date=${date}`), { headers: t.owner })).json();
    expect((await request.post(t.path('/bookings'), { headers: t.owner,
      data: { serviceId: services[0].id, start: slots[0].start, customerName: 'Rapor Müşterisi', customerPhone: '0555 909 00 02' } })).status()).toBe(201);
    await page.reload();
    await page.getByPlaceholder('Ad, telefon veya e-posta').fill('Rapor');
    await expect(page.getByText('Rapor Müşterisi').first()).toBeVisible();
    await go(page, isMobile, 'Raporlar');
    await expect(page.locator('main')).toContainText(/Doluluk/);
  });

  test('müşteri kartı açılır, geçmişteki randevu detayı açılır', async ({ page, request }) => {
    const t = await openPanel(page, request, { route: 'musteriler' });
    const services = await (await request.get(t.path('/services'), { headers: t.owner })).json();
    const date = nextWeekday();
    const slots = await (await request.get(t.path(`/services/${services[0].id}/availability?date=${date}`), { headers: t.owner })).json();
    expect((await request.post(t.path('/bookings'), { headers: t.owner,
      data: { serviceId: services[0].id, start: slots[0].start, customerName: 'Kart Müşterisi', customerPhone: '0555 909 00 03' } })).status()).toBe(201);
    await page.reload();
    await page.getByRole('button', { name: 'Kart Müşterisi' }).first().click();
    const card = page.getByRole('dialog', { name: 'Müşteri kartı' });
    await expect(card.locator('.cc-hero')).toContainText('Kart Müşterisi');
    await expect(card.getByRole('heading', { name: 'Rezervasyon geçmişi (1)' })).toBeVisible();
    await card.locator('.cc-tl-item').first().click();
    await expect(page.getByRole('dialog').last()).toContainText(services[0].name);
  });

  test('ayarlar menüsünde bölümler arasında geçilir', async ({ page, request }) => {
    await openPanel(page, request, { route: 'ayarlar' });
    await expect(page.getByRole('heading', { name: 'İşletme', exact: true })).toBeVisible();
    await page.getByRole('tab', { name: 'Kullanıcılar' }).click();
    await expect(page.getByRole('heading', { name: 'Kullanıcılar', exact: true })).toBeVisible();
    await expect(page.locator('.user-card').first()).toBeVisible();
    await page.getByRole('tab', { name: 'Kullanıcılar' }).press('ArrowDown');
    await expect(page.getByRole('tab', { name: 'Entegrasyon' })).toHaveAttribute('aria-selected', 'true');
    // Sondaki bölüm seçiliyken sayfaya yeniden girilince şerit o bölüme kaymış olur.
    await page.getByRole('tab', { name: 'Hesabım' }).click();
    await page.evaluate(() => { location.hash = '#/hizmetler'; });
    await expect(page.locator('main h1')).toHaveText('Hizmetler');
    await page.evaluate(() => { location.hash = '#/ayarlar'; });
    await expect(page.getByRole('tab', { name: 'Hesabım' })).toHaveAttribute('aria-selected', 'true');
    await expect(page.getByRole('tab', { name: 'Hesabım' })).toBeInViewport({ ratio: 0.95 });
  });
});
