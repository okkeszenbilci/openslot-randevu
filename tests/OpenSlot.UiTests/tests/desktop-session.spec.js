// Masaüstü uygulaması: "Bu bilgisayarda beni hatırla" ve açık panelde oturumun kendiliğinden yenilenmesi.
// Giriş uç noktası IP başına dakikada 10 istekle sınırlı: bu dosya yalnız masaüstü projesinde ve az girişle çalışır.
const { test, expect } = require('@playwright/test');
const { createTenant } = require('./helpers');

const KEY = 'openslot.session';

test.skip(({ isMobile }) => isMobile, 'masaüstü uygulaması akışı');

async function tenantWithOwner(request) {
  const password = `UiMasa-${Math.random().toString(36).slice(2)}-2026`;
  return { ...await createTenant(request, 'berber', password), password };
}

/** İlk girişte açılan tanıtım turunu kapatır (yalnızca ilk sayfada açılır). */
async function closeTour(page) {
  const tour = page.getByRole('dialog').filter({ has: page.locator('#tour-title') });
  await expect(tour).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(tour).toBeHidden();
}

async function loginViaForm(page, t, remember) {
  await page.goto('/panel/');
  await page.getByLabel('E-posta').fill(t.ownerEmail);
  await page.getByLabel('Şifre', { exact: true }).fill(t.password);
  const box = page.getByLabel('Bu bilgisayarda beni hatırla');
  await expect(box).not.toBeChecked();
  if (remember) await box.check();
  await page.getByRole('button', { name: 'Giriş yap' }).click();
  await expect(page.locator('.sidebar .tenant-name')).toHaveText(`UI Test ${t.slug}`);
  await closeTour(page);
}

const stored = page => page.evaluate(k => ({ local: localStorage.getItem(k), session: sessionStorage.getItem(k) }), KEY);

test.describe('masaüstü oturumu', () => {
  test('beni hatırla işaretliyken yeni pencerede oturum sürer, çıkış iki depoyu da temizler', async ({ page, context, request }) => {
    const t = await tenantWithOwner(request);
    await loginViaForm(page, t, true);
    expect((await stored(page)).local).not.toBeNull();

    const second = await context.newPage();
    await second.goto('/panel/');
    await expect(second.locator('.sidebar .tenant-name')).toHaveText(`UI Test ${t.slug}`);

    await second.getByRole('button', { name: /Çıkış/ }).click();
    await expect(second.getByRole('heading', { name: 'Tekrar hoş geldiniz' })).toBeVisible();
    expect(await stored(second)).toEqual({ local: null, session: null });
    // Diğer pencere de giriş ekranına döner.
    await expect(page.getByRole('heading', { name: 'Tekrar hoş geldiniz' })).toBeVisible();
    expect(await stored(page)).toEqual({ local: null, session: null });
  });

  test('beni hatırla işaretsizken yeni pencere giriş ister', async ({ page, context, request }) => {
    const t = await tenantWithOwner(request);
    await loginViaForm(page, t, false);
    const s = await stored(page);
    expect(s.local).toBeNull();
    expect(s.session).not.toBeNull();

    const second = await context.newPage();
    await second.goto('/panel/');
    await expect(second.getByRole('heading', { name: 'Tekrar hoş geldiniz' })).toBeVisible();
  });

  test('bitmesine az kalan token kendiliğinden yenilenir', async ({ page, request }) => {
    const t = await tenantWithOwner(request);
    const login = await request.post('/api/auth/login', { data: { email: t.ownerEmail, password: t.password, rememberMe: true } });
    expect(login.status()).toBe(200);
    t.token = (await login.json()).token;
    const soon = new Date(Date.now() + 5 * 60_000).toISOString();
    const session = { token: t.token, expiresAt: soon, remember: true, user: null, tenant: null };
    await page.addInitScript(([k, s]) => {
      if (!localStorage.getItem(k)) localStorage.setItem(k, s);
    }, [KEY, JSON.stringify(session)]);

    const refreshed = page.waitForResponse(r => r.url().endsWith('/api/auth/refresh'));
    await page.goto('/panel/');
    expect((await refreshed).status()).toBe(200);
    await expect(page.locator('.sidebar .tenant-name')).toHaveText(`UI Test ${t.slug}`);
    // Token aynı saniyede üretildiyse birebir aynı olabilir; yenilendiğini süre gösterir (5 dk → ~60 dk).
    await expect.poll(async () => Date.parse(JSON.parse((await stored(page)).local).expiresAt))
      .toBeGreaterThan(Date.now() + 50 * 60_000);
  });
});
