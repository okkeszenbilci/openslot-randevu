// Web Push (pencere kapalıyken masaüstü bildirimi).
// 1) Bildirim izni olan panel bilgisayarı sunucuya kaydeder, çıkışta kaydı siler. Test tarayıcısının gerçek bir push
//    servisi olmadığı için PushManager sarmalanır: abonelik geçerli P-256 anahtarlarıyla sahte bir FCM adresi döner.
// 2) Service worker'a push, Chromium'un kendi aracıyla (CDP ServiceWorker.deliverPushMessage) teslim edilir:
//    panel penceresi yokken bilgisayar bildirimi oluşur, panel öndeyse oluşmaz ve pencereye haber verilir.
const { test, expect } = require('@playwright/test');
const { createTenant } = require('./helpers');

test.skip(({ isMobile, browserName }) => isMobile || browserName !== 'chromium', 'masaüstü Chromium');
test.describe.configure({ mode: 'serial' });
// Eski başsız kabuk (chromium-headless-shell) bildirim iznini her zaman reddeder; tam Chromium'un başsız kipi verir.
test.use({ channel: 'chromium' });

let t;
let session;

test.beforeAll(async ({ request }) => {
  const password = `UiPush-${Math.random().toString(36).slice(2)}-2026`;
  t = await createTenant(request, 'berber', password);
  const login = await request.post('/api/auth/login', { data: { email: t.ownerEmail, password } });
  expect(login.status(), 'sahip girişi').toBe(200);
  const res = await login.json();
  await request.post('/api/auth/onboarding', { headers: { Authorization: `Bearer ${res.token}` } }); // tur açılmasın
  session = { token: res.token, expiresAt: res.expiresAt, user: res.user, tenant: null };
});

test('izin varsa bilgisayar push için kaydedilir, çıkışta kayıt silinir', async ({ page, context, baseURL }) => {
  await context.grantPermissions(['notifications'], { origin: new URL(baseURL).origin });
  const endpoint = `https://fcm.googleapis.com/fcm/send/ui-test-${Date.now()}`;
  await page.addInitScript(([s, ep]) => {
    if (!sessionStorage.getItem('openslot.session')) sessionStorage.setItem('openslot.session', s);
    localStorage.setItem('openslot.notify', 'on');
    window.__unsubscribed = false;
    const b64 = buf => btoa(String.fromCharCode(...new Uint8Array(buf))).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
    let sub = null;
    const make = async options => {
      const pair = await crypto.subtle.generateKey({ name: 'ECDH', namedCurve: 'P-256' }, true, ['deriveBits']);
      const raw = await crypto.subtle.exportKey('raw', pair.publicKey);
      const keys = { p256dh: b64(raw), auth: b64(crypto.getRandomValues(new Uint8Array(16))) };
      window.__serverKey = b64(options.applicationServerKey);
      return {
        endpoint: ep, options,
        toJSON: () => ({ endpoint: ep, expirationTime: null, keys }),
        unsubscribe: async () => { window.__unsubscribed = true; sub = null; return true; }
      };
    };
    PushManager.prototype.getSubscription = async () => sub;
    PushManager.prototype.subscribe = async options => (sub = await make(options));
  }, [JSON.stringify(session), endpoint]);

  const put = page.waitForRequest(r => r.url().endsWith('/push/subscription') && r.method() === 'PUT');
  await page.goto('/panel/#/bugun');
  await expect(page.locator('.sidebar .tenant-name')).toHaveText(`UI Test ${t.slug}`);
  const req = await put;
  const body = req.postDataJSON();
  expect(body.endpoint).toBe(endpoint);
  expect(body.keys.p256dh).toMatch(/^[A-Za-z0-9_-]{87}$/);
  expect((await req.response()).status()).toBe(204);
  // Abonelik sunucunun anahtarıyla alındı.
  const key = await (await page.request.get(t.path('/push/key'), { headers: { Authorization: `Bearer ${session.token}` } })).json();
  expect(await page.evaluate(() => window.__serverKey)).toBe(key.publicKey);

  const unsubscribe = page.waitForRequest(r => r.url().endsWith('/push/unsubscribe') && r.method() === 'POST');
  await page.getByRole('button', { name: 'Çıkış yap' }).first().click();
  const out = await unsubscribe;
  expect(out.postDataJSON().endpoint).toBe(endpoint);
  expect(out.headers()['authorization']).toBe(`Bearer ${session.token}`);
  expect((await out.response()).status()).toBe(204);
  await expect.poll(() => page.evaluate(() => window.__unsubscribed)).toBe(true);
});

test('push gelince pencere yoksa bildirim gösterilir, panel öndeyse gösterilmez', async ({ page, context, baseURL }) => {
  await context.grantPermissions(['notifications'], { origin: new URL(baseURL).origin });
  const cdp = await context.newCDPSession(page);
  const registrations = [];
  cdp.on('ServiceWorker.workerRegistrationUpdated', e => registrations.push(...e.registrations));
  await cdp.send('ServiceWorker.enable');

  await page.goto('/panel/');
  await page.evaluate(() => navigator.serviceWorker.ready);
  await expect.poll(() => registrations.find(r => r.scopeURL.endsWith('/panel/') && !r.isDeleted)).toBeTruthy();
  const reg = registrations.find(r => r.scopeURL.endsWith('/panel/') && !r.isDeleted);
  const origin = new URL(baseURL).origin;
  const deliver = data => cdp.send('ServiceWorker.deliverPushMessage', { origin, registrationId: reg.registrationId, data: JSON.stringify(data) });
  const notifications = () => page.evaluate(async () =>
    (await (await navigator.serviceWorker.getRegistration('/panel/')).getNotifications()).map(n => ({ title: n.title, body: n.body, tag: n.tag })));

  // Panel penceresi yok (aynı sitenin panel dışı sayfası açık): bilgisayar bildirimi.
  await page.goto('/');
  await deliver({ title: 'Yeni randevu', body: 'Push Müşterisi · Saç kesimi · 20 Aralık Cumartesi 14:30', tag: 'openslot-ui-1', id: 1, url: '/panel/#/rezervasyonlar' });
  await expect.poll(notifications).toContainEqual({ title: 'Yeni randevu', body: 'Push Müşterisi · Saç kesimi · 20 Aralık Cumartesi 14:30', tag: 'openslot-ui-1' });

  // Panel önde: bildirim yok, pencereye "gösterilmedi" haberi gider (panel kendi köşe mesajını gösterir).
  await page.goto('/panel/');
  await page.bringToFront();
  await page.evaluate(() => {
    window.__msgs = [];
    navigator.serviceWorker.addEventListener('message', e => window.__msgs.push(e.data));
  });
  expect(await page.evaluate(() => document.hasFocus() && document.visibilityState)).toBe('visible');
  await deliver({ title: 'Randevu iptal edildi', body: 'Ön Pencere · Saç kesimi', tag: 'openslot-ui-2', id: 2, url: '/panel/#/rezervasyonlar' });
  await expect.poll(() => page.evaluate(() => window.__msgs)).toContainEqual({ type: 'openslot-push', shown: false, id: 2, slug: null });
  expect((await notifications()).map(n => n.tag)).not.toContain('openslot-ui-2');
});
