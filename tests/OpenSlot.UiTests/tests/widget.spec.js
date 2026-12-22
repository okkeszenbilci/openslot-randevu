// Widget akışı uçtan uca (WİD-01..06, REZ-09, KVK-01). Her test "masaüstü" ve "mobil" projelerinde çalışır.
const { test, expect } = require('@playwright/test');
const { createTenant, openHostPage, visibleText, firstFutureDay } = require('./helpers');

/** Hizmet → usta → ilk boş gün → ilk boş saat adımlarını geçer; seçilen saatin metnini döner. */
async function pickSlot(widget, { service = 'Saç kesimi', resource = 'Fark etmez' } = {}) {
  await widget.getByRole('button', { name: new RegExp(service) }).click();
  await expect(widget.getByRole('heading', { name: 'Usta seçin' })).toBeVisible();
  await widget.getByRole('button', { name: new RegExp(`^${resource}`) }).click();
  await expect(widget.getByRole('heading', { name: 'Tarih seçin' })).toBeVisible();
  const day = await firstFutureDay(widget);
  await day.click();
  await expect(widget.getByRole('heading', { name: 'Saat seçin' })).toBeVisible();
  const slot = widget.locator('button.slot').first();
  await expect(slot).toBeVisible();
  const time = (await slot.textContent()).trim();
  await slot.click();
  await expect(widget.getByRole('heading', { name: 'Bilgileriniz' })).toBeVisible();
  return time;
}

async function fillInfo(widget, { name = 'Deniz Yılmaz', phone = '0555 321 00 00', consent = true } = {}) {
  await widget.getByLabel('Ad soyad').fill(name);
  await widget.getByLabel('Telefon').fill(phone);
  if (consent) await widget.getByRole('checkbox').check();
}

test('müşteri rezervasyon yapar, kodla bulur ve iptal eder', async ({ page, request, baseURL }) => {
  const t = await createTenant(request);
  const widget = await openHostPage(page, baseURL, t.slug);

  await expect(widget.getByRole('heading', { name: 'Hizmet seçin' })).toBeVisible();
  const time = await pickSlot(widget);
  // Özet seçilenleri gösterir.
  await expect(widget.locator('dl.summary')).toContainText('Saç kesimi');
  await expect(widget.locator('dl.summary')).toContainText(time);

  await fillInfo(widget);
  await widget.getByRole('button', { name: 'Rezervasyonu onayla' }).click();

  await expect(visibleText(widget, 'Rezervasyonunuz alındı')).toBeVisible();
  const code = (await widget.locator('.code').textContent()).trim();
  expect(code).toMatch(/^[A-Z0-9]{8}$/);
  await expect(widget.getByRole('link', { name: 'Takvime ekle (.ics)' })).toHaveAttribute('href', /^blob:/);

  // Rezervasyon sunucuda gerçekten var: işletme listesinde onaylı.
  const list = await (await request.get(t.path('/bookings?from=2020-01-01&to=2030-12-31'), { headers: t.auth })).json();
  expect(list.map(b => [b.code, b.status, b.customerName])).toContainEqual([code, 'Confirmed', 'Deniz Yılmaz']);

  // Yönet: kod + telefon (farklı yazımla) → iptal (iki adımlı).
  await widget.getByRole('button', { name: 'Rezervasyonumu yönet' }).click();
  await expect(widget.locator('dl.summary')).toContainText('Onaylı');
  const cancel = widget.getByRole('button', { name: 'Rezervasyonu iptal et' });
  await cancel.click();
  await widget.getByRole('button', { name: 'Emin misiniz? İptal et' }).click();
  await expect(visibleText(widget, 'Rezervasyonunuz iptal edildi.')).toBeVisible();

  const after = await (await request.get(t.path('/bookings?from=2020-01-01&to=2030-12-31'), { headers: t.auth })).json();
  expect(after.find(b => b.code === code).status).toBe('Cancelled');
});

test('KVKK onayı olmadan rezervasyon gönderilmez', async ({ page, request, baseURL }) => {
  const t = await createTenant(request);
  const widget = await openHostPage(page, baseURL, t.slug);
  await pickSlot(widget);
  await fillInfo(widget, { consent: false });
  await widget.getByRole('button', { name: 'Rezervasyonu onayla' }).click();
  await expect(widget.getByRole('alert')).toHaveText('Devam etmek için aydınlatma metnini onaylayın.');
  await expect(widget.getByRole('checkbox')).toBeFocused();

  const list = await (await request.get(t.path('/bookings?from=2020-01-01&to=2030-12-31'), { headers: t.auth })).json();
  expect(list).toHaveLength(0);
});

test('saat bu arada dolarsa "az önce doldu" denir ve güncel saatler gösterilir', async ({ page, request, baseURL }) => {
  const t = await createTenant(request);
  const widget = await openHostPage(page, baseURL, t.slug);
  await pickSlot(widget, { resource: 'Usta 1' });
  await fillInfo(widget);

  // Müşteri formu doldururken aynı saati işletme telefonla başkasına verir.
  const cfg = await (await request.get(t.path('/widget'))).json();
  const service = cfg.services.find(s => s.name === 'Saç kesimi');
  const usta1 = service.resourceChoice.resources.find(r => r.name === 'Usta 1').id;
  const startText = await widget.locator('dl.summary dd').nth(2).textContent(); // "10:00 – 10:30"
  const dateIso = await page.evaluate(() => document.querySelector('openslot-booking').state.date);
  const start = `${dateIso}T${startText.trim().slice(0, 5)}:00`;
  const taken = await request.post(t.path('/bookings'), { headers: t.auth, data: {
    serviceId: service.id, start, customerName: 'Telefondan Gelen', customerPhone: '0555 999 00 11', preferredResourceIds: [usta1]
  } });
  expect(taken.status()).toBe(201);

  await widget.getByRole('button', { name: 'Rezervasyonu onayla' }).click();
  await expect(visibleText(widget, 'Bu saat az önce doldu. Lütfen güncel boş saatlerden birini seçin.')).toBeVisible();
  await expect(widget.getByRole('heading', { name: 'Saat seçin' })).toBeVisible();
  await expect(widget.locator('button.slot').first()).toBeVisible();
  await expect(widget.getByRole('button', { name: startText.trim().slice(0, 5), exact: true })).toHaveCount(0);
});

test('sayfanın stilleri widget\'ı bozmaz (Shadow DOM)', async ({ page, request, baseURL }) => {
  const t = await createTenant(request);
  // Berber tasarımı köşeleri bilerek düz yapar; yalıtımı yuvarlak köşeli genel tasarımla ölçüyoruz.
  const widget = await openHostPage(page, baseURL, t.slug, { theme: 'modern' });
  const card = widget.getByRole('button', { name: /Saç kesimi/ });
  await expect(card).toBeVisible();
  const style = await card.evaluate(el => {
    const s = getComputedStyle(el);
    return { transform: s.textTransform, radius: s.borderTopLeftRadius, bg: s.backgroundColor };
  });
  expect(style.transform).toBe('none');
  expect(style.radius).not.toBe('0px');
  expect(style.bg).not.toBe('rgb(255, 0, 0)');
  // Widget'ın stilleri de sayfaya sızmaz.
  const hostH1 = await page.locator('h1').evaluate(el => getComputedStyle(el).fontFamily);
  expect(hostH1).toContain('Georgia');
});

test('işletmenin seçtiği sektör tasarımı uygulanır', async ({ page, request, baseURL }) => {
  const t = await createTenant(request);
  const widget = await openHostPage(page, baseURL, t.slug);
  await expect(widget.getByRole('button', { name: /Saç kesimi/ })).toBeVisible();
  const look = await widget.evaluate(el => {
    const box = el.shadowRoot.querySelector('.box');
    const h2 = el.shadowRoot.querySelector('h2');
    return { theme: box.dataset.theme, lang: box.lang, transform: getComputedStyle(h2).textTransform };
  });
  // Berber şablonuyla açılan işletme berber tasarımıyla gelir; büyük harfler Türkçe kurallarıyla (lang="tr").
  expect(look).toEqual({ theme: 'berber', lang: 'tr', transform: 'uppercase' });
});

test('fare saatin üzerindeyken yazı hiçbir tasarımda kaybolmaz', async ({ page, request, baseURL }) => {
  test.skip(!!test.info().project.use.isMobile, 'Dokunmatikte üzerine gelme yok');
  const t = await createTenant(request);
  const widget = await openHostPage(page, baseURL, t.slug);
  await widget.getByRole('button', { name: /Saç kesimi/ }).click();
  await widget.getByRole('button', { name: /Fark etmez/ }).click();
  await widget.locator('.day:not([disabled]):not(.full)').nth(1).click();
  await widget.locator('.group .slot').first().hover();
  const themes = await (await request.get('/api/widget-themes')).json();
  expect(themes.length).toBeGreaterThan(20);
  const weak = await widget.evaluate(async (el, keys) => {
    const box = el.shadowRoot.querySelector('.box'), slot = el.shadowRoot.querySelector('.group .slot');
    const lum = c => { const v = c.match(/[\d.]+/g).slice(0, 3).map(x => x / 255).map(x => x <= .03928 ? x / 12.92 : ((x + .055) / 1.055) ** 2.4); return .2126 * v[0] + .7152 * v[1] + .0722 * v[2]; };
    const own = [...box.classList].find(c => /^t-/.test(c)), out = [];
    slot.style.transition = 'none';
    for (const k of keys) {
      box.classList.replace([...box.classList].find(c => /^t-/.test(c)), `t-${k}`);
      const s = getComputedStyle(slot), a = lum(s.color), b = lum(s.backgroundColor);
      const ratio = (Math.max(a, b) + .05) / (Math.min(a, b) + .05);
      if (!slot.matches(':hover') || ratio < 3) out.push(`${k} ${ratio.toFixed(2)}`);
    }
    box.classList.replace([...box.classList].find(c => /^t-/.test(c)), own);
    return out;
  }, themes.map(x => x.key));
  expect(weak).toEqual([]);
});

test('İngilizce widget', async ({ page, request, baseURL }) => {
  const t = await createTenant(request);
  const widget = await openHostPage(page, baseURL, t.slug, { lang: 'en' });
  await expect(widget.getByRole('heading', { name: 'Choose a service' })).toBeVisible();
  await widget.getByRole('button', { name: /Saç kesimi/ }).click();
  await expect(widget.getByRole('button', { name: /^No preference/ })).toBeVisible();
});

test('askıdaki işletmede rezervasyon akışı açılmaz', async ({ page, request, baseURL }) => {
  const t = await createTenant(request);
  const res = await request.post(`/api/tenants/${t.tenantId}/suspend`, {
    headers: { Authorization: `Bearer ${t.adminToken}` }, data: { reason: 'UI testi' } });
  expect(res.ok()).toBeTruthy();
  const widget = await openHostPage(page, baseURL, t.slug);
  await expect(visibleText(widget, 'Bu işletme şu anda çevrim içi rezervasyon kabul etmiyor.')).toBeVisible();
  await expect(widget.getByRole('button', { name: /Saç kesimi/ })).toHaveCount(0);
  await expect(widget.getByRole('button', { name: 'Rezervasyon kodum var' })).toBeVisible();
});
