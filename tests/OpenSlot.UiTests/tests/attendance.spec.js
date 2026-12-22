// Randevu doğrulama penceresi: saati gelen / yaklaşan randevu panelde kendiliğinden sorulur. Randevu saati testin
// çalıştığı saate bağlı kalmasın diye /today yanıtı ve durum istekleri sahtedir; gerçek uçlar entegrasyon testlerinde.
const { test, expect } = require('@playwright/test');
const { createTenant } = require('./helpers');

test.describe.configure({ mode: 'serial' });

let t, session;
test.beforeAll(async ({ request }) => {
  const password = `UiDogrula-${Math.random().toString(36).slice(2)}-2026`;
  t = await createTenant(request, 'berber', password);
  const login = await request.post('/api/auth/login', { data: { email: t.ownerEmail, password } });
  expect(login.status(), 'sahip girişi').toBe(200);
  const res = await login.json();
  await request.post('/api/auth/onboarding', { headers: { Authorization: `Bearer ${res.token}` } });
  session = { token: res.token, expiresAt: res.expiresAt, user: { ...res.user, onboardedAt: new Date().toISOString() }, tenant: null };
});

// Test biterken yarıda kalan yoklama hata sayılmasın.
test.afterEach(({ page }) => page.unrouteAll({ behavior: 'ignoreErrors' }));

const booking = (id, customerName, start, end) => ({ id, code: `KOD${id}`, start, end, status: 'Confirmed', customerName,
  customerPhone: '0555 000 00 00', serviceName: 'Saç kesimi', resources: ['Usta 1'] });
const DAY = '2030-05-14';

/** Paneli sahte günle açar. day: { inProgress, awaitingStatus, next }; istekler `sent` dizisine yazılır. */
async function openPanel(page, day, route = 'musteriler') {
  const sent = [];
  await page.addInitScript(s => { if (!sessionStorage.getItem('openslot.session')) sessionStorage.setItem('openslot.session', s); }, JSON.stringify(session));
  await page.route('**/api/t/*/today', async r => {
    const real = await (await r.fetch()).json();
    await r.fulfill({ json: { ...real, date: DAY, now: `${DAY}T10:00:00`, inProgress: [], awaitingStatus: [], next: [], ...day } });
  });
  const drop = id => { for (const k of Object.keys(day)) day[k] = day[k].filter(b => b.id !== id); };
  await page.route(/\/bookings\/\d+\/(status|cancel)$/, r => {
    const [, id, what] = r.request().url().match(/bookings\/(\d+)\/(\w+)$/);
    sent.push([Number(id), what === 'cancel' ? 'cancel' : r.request().postDataJSON().status]);
    drop(Number(id));
    return r.fulfill({ status: 204 });
  });
  await page.goto(`/panel/#/${route}`);
  await expect(page.locator('#main h1')).toBeVisible();
  return sent;
}
const dialog = page => page.locator('dialog.modal-attend');
const check = page => page.evaluate(async () => (await import('/panel/js/attendance.js')).checkAttendance());

test('girişte saati gelen ve yaklaşan randevular sorulur, hepsi işaretlenince pencere kapanır', async ({ page }) => {
  const sent = await openPanel(page, {
    inProgress: [booking(1, 'Ayşe Süren', `${DAY}T09:50:00`, `${DAY}T10:20:00`)],
    awaitingStatus: [booking(2, 'Burak Geçen', `${DAY}T09:00:00`, `${DAY}T09:30:00`), booking(3, 'Cem Dünkü', '2030-05-13T15:00:00', '2030-05-13T15:30:00')],
    next: [booking(4, 'Deniz Yaklaşan', `${DAY}T10:08:00`, `${DAY}T10:38:00`), booking(5, 'Ece Uzakta', `${DAY}T10:30:00`, `${DAY}T11:00:00`)]
  });
  const dlg = dialog(page);
  await expect(dlg).toBeVisible();
  await expect(dlg.locator('.attend-main > strong')).toHaveText(['Ayşe Süren', 'Burak Geçen', 'Cem Dünkü', 'Deniz Yaklaşan']);
  await expect(dlg.getByText('8 dk sonra')).toBeVisible();
  await expect(dlg.getByText(/13 Mayıs/)).toBeVisible();
  // Saati gelmemiş randevuda "Geldi / Gelmedi" yok.
  await expect(dlg.getByRole('button', { name: 'Deniz Yaklaşan: Geldi' })).toHaveCount(0);

  await dlg.getByRole('button', { name: 'Ayşe Süren: Geldi', exact: true }).click();
  await expect(dlg.getByRole('status')).toHaveText('Ayşe Süren: Geldi olarak işaretlendi.');
  await dlg.getByRole('button', { name: 'Burak Geçen: Gelmedi' }).click();
  // İptal ikinci tıklamayı ister.
  await dlg.getByRole('button', { name: 'Cem Dünkü: İptal et' }).click();
  await expect(dlg.getByRole('button', { name: 'Cem Dünkü: iptali onayla' })).toBeVisible();
  expect(sent).toEqual([[1, 'Completed'], [2, 'NoShow']]);
  await dlg.getByRole('button', { name: 'Cem Dünkü: iptali onayla' }).click();
  await dlg.getByRole('button', { name: 'Deniz Yaklaşan: Bekleniyor' }).click();
  await expect(dlg).toHaveCount(0);
  expect(sent).toEqual([[1, 'Completed'], [2, 'NoShow'], [3, 'cancel']]);

  // "Bekleniyor" denen randevu yaklaşırken yeniden sorulmaz.
  await check(page);
  await expect(dlg).toHaveCount(0);
});

test('"Sonra sor" erteler; saati yeni gelen randevu yine sorulur', async ({ page }) => {
  const day = { inProgress: [booking(11, 'Fatma Bekleyen', `${DAY}T09:55:00`, `${DAY}T10:25:00`)], next: [booking(12, 'Gül Sıradaki', `${DAY}T10:05:00`, `${DAY}T10:35:00`)] };
  await openPanel(page, day);
  const dlg = dialog(page);
  await dlg.getByRole('button', { name: 'Sonra sor' }).click();
  await expect(dlg).toHaveCount(0);
  await check(page);
  await expect(dlg).toHaveCount(0);

  // Sıradakinin saati gelir: yaklaşırken ertelenmiş olsa da sonucu sorulur, ertelenen diğer randevu sorulmaz.
  day.inProgress.push({ ...day.next.pop(), start: `${DAY}T10:00:00` });
  await check(page);
  await expect(dlg.locator('.attend-main > strong')).toHaveText(['Gül Sıradaki']);
  await expect(dlg.getByRole('button', { name: 'Gül Sıradaki: Geldi', exact: true })).toBeVisible();
});

test('yazı yazarken araya girmez', async ({ page }) => {
  const day = { inProgress: [] };
  await openPanel(page, day);
  await page.getByPlaceholder(/Ad, telefon/).fill('ay');
  day.inProgress.push(booking(21, 'Hale Gelen', `${DAY}T10:00:00`, `${DAY}T10:30:00`));
  await check(page);
  await expect(dialog(page)).toHaveCount(0);
});

test('kaydedilemezse randevu listede kalır ve hata pencerede yazar', async ({ page }) => {
  await openPanel(page, { inProgress: [booking(31, 'İnci Hatalı', `${DAY}T09:50:00`, `${DAY}T10:20:00`)] });
  await page.route(/\/bookings\/31\/status$/, r => r.fulfill({ status: 409, json: { error: 'İşaretlenemedi.' } }));
  const dlg = dialog(page), came = dlg.getByRole('button', { name: 'İnci Hatalı: Geldi', exact: true });
  await came.click();
  await expect(dlg.getByRole('status')).toHaveText('İşaretlenemedi.');
  await expect(came).toBeEnabled();
});
