// Masaüstü bildirimleri: müşteri widget'tan randevu alınca açık panel bilgisayar bildirimi (ya da öndeyse köşe mesajı)
// gösterir. Notification API sarmalanır: gösterilen bildirimler window.__shown'a yazılır, izin window.__perm'den gelir.
// Yoklama 30 sn'de bir; testler modülün pollNow() kancasını çağırır (ES modülü tekildir, panelle aynı örnek).
// Giriş hız sınırı (dakikada 10) nedeniyle dosyadaki testler tek işletme ve tek sahip girişi paylaşır.
const { test, expect } = require('@playwright/test');
const { createTenant } = require('./helpers');

test.skip(({ isMobile }) => isMobile, 'masaüstü bildirimleri');
test.describe.configure({ mode: 'serial' });

let t;
let session;
let phoneSeq = 0;

test.beforeAll(async ({ request }) => {
  const password = `UiBildirim-${Math.random().toString(36).slice(2)}-2026`;
  t = await createTenant(request, 'berber', password);
  const login = await request.post('/api/auth/login', { data: { email: t.ownerEmail, password } });
  expect(login.status(), 'sahip girişi').toBe(200);
  const res = await login.json();
  await request.post('/api/auth/onboarding', { headers: { Authorization: `Bearer ${res.token}` } }); // tur açılmasın
  session = { token: res.token, expiresAt: res.expiresAt, user: res.user, tenant: null };
});

/** Paneli sarmalanmış Notification ile açar. perm: 'granted' | 'default' | 'denied'; focused: pencere önde mi. */
async function openPanel(page, { perm = 'granted', focused = false, notify = 'on', route = 'bugun' } = {}) {
  await page.addInitScript(([s, p, f, n]) => {
    if (!sessionStorage.getItem('openslot.session')) sessionStorage.setItem('openslot.session', s);
    if (n && !localStorage.getItem('openslot.notify')) localStorage.setItem('openslot.notify', n);
    window.__shown = [];
    window.__perm = p;
    window.__focused = f;
    document.hasFocus = () => window.__focused;
    window.Notification = class {
      constructor(title, options = {}) { window.__shown.push({ title, body: options.body, tag: options.tag }); }
      close() {}
      static get permission() { return window.__perm; }
      static requestPermission() { return Promise.resolve(window.__perm); }
    };
  }, [JSON.stringify(session), perm, focused, notify]);
  await page.goto(`/panel/#/${route}`);
  await expect(page.locator('.sidebar .tenant-name')).toHaveText(`UI Test ${t.slug}`);
}

/** Müşteri widget'tan (girişsiz, rızalı) randevu alır. */
async function bookAsCustomer(request, name) {
  const widget = await (await request.get(t.path('/widget'))).json();
  const service = widget.services.find(s => s.name === 'Saç kesimi') ?? widget.services[0];
  const d = new Date(Date.now() + 3 * 86_400_000);
  for (let i = 0; i < 14; i++, d.setDate(d.getDate() + 1)) {
    const date = d.toISOString().slice(0, 10);
    const slots = await (await request.get(t.path(`/services/${service.id}/availability?date=${date}`))).json();
    if (!slots.length) continue;
    const res = await request.post(t.path('/bookings'), { data: {
      serviceId: service.id, start: slots[phoneSeq % slots.length].start, customerName: name,
      customerPhone: `0555 77${String(++phoneSeq).padStart(2, '0')} 00 00`, consentVersion: widget.privacyNoticeVersion
    } });
    expect(res.status(), 'widget rezervasyonu').toBe(201);
    return service.name;
  }
  throw new Error('boş saat bulunamadı');
}

const pollNow = page => page.evaluate(async () => (await import('/panel/js/desktop-notify.js')).pollNow());
const shown = page => page.evaluate(() => window.__shown);

test.describe('masaüstü bildirimleri', () => {
  test('pencere arkadayken widget rezervasyonu bilgisayar bildirimi gösterir, ikinci pencere tekrar göstermez', async ({ page, context, request }) => {
    await openPanel(page);
    const service = await bookAsCustomer(request, 'Bildirim Müşterisi');
    await pollNow(page);
    await expect.poll(() => shown(page)).toHaveLength(1);
    const [n] = await shown(page);
    expect(n.title).toBe('Yeni randevu');
    expect(n.body).toContain('Bildirim Müşterisi');
    expect(n.body).toContain(service);

    // Aynı bilgisayardaki ikinci pencere (ortak localStorage) aynı olayı yeniden göstermez.
    const second = await context.newPage();
    await openPanel(second);
    await pollNow(second);
    expect(await shown(second)).toEqual([]);
  });

  test('pencere öndeyken bildirim yerine köşe mesajı', async ({ page, request }) => {
    await openPanel(page, { focused: true });
    await bookAsCustomer(request, 'Önde Müşteri');
    await pollNow(page);
    await expect(page.locator('.toast').filter({ hasText: 'Yeni randevu: Önde Müşteri' })).toBeVisible();
    expect(await shown(page)).toEqual([]);
  });

  test('şerit: Şimdi değil kalıcıdır, izin reddedilmişse hiç görünmez', async ({ page, browser }) => {
    await openPanel(page, { perm: 'default', notify: null });
    const banner = page.getByRole('region', { name: 'Masaüstü bildirimleri' });
    await expect(banner).toContainText('Yeni randevularda bu bilgisayarda bildirim göster');
    await banner.getByRole('button', { name: 'Şimdi değil' }).click();
    await expect(banner).toBeHidden();
    await page.reload();
    await expect(page.locator('.sidebar .tenant-name')).toBeVisible();
    await expect(banner).toBeHidden();

    const ctx2 = await browser.newContext();
    const denied = await ctx2.newPage();
    await openPanel(denied, { perm: 'denied', notify: null });
    await expect(denied.getByRole('region', { name: 'Masaüstü bildirimleri' })).toBeHidden();
    await ctx2.close();
  });

  test('ayarlardan bu bilgisayar için kapatılınca bildirim gösterilmez', async ({ page, request }) => {
    await openPanel(page, { route: 'ayarlar' });
    await page.getByRole('tab', { name: 'Bildirimler' }).click();
    const box = page.getByLabel('Bu bilgisayarda masaüstü bildirimi göster');
    await expect(box).toBeChecked();
    await box.uncheck();
    expect(await page.evaluate(() => localStorage.getItem('openslot.notify'))).toBe('off');

    await bookAsCustomer(request, 'Kapalı Ayar');
    await pollNow(page);
    await expect(page.locator('.toast').filter({ hasText: 'Kapalı Ayar' })).toBeVisible();
    expect(await shown(page)).toEqual([]);
  });
});
