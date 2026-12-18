// Masaüstü uygulaması: panel Edge/Chrome'da "uygulama olarak yüklenebilir" (web manifest + service worker).
// Service worker yalnızca çevrimdışı sayfasını önbelleğe alır; panel dosyaları ve API her zaman ağdan gelir.
const { test, expect } = require('@playwright/test');

test.skip(({ isMobile }) => isMobile, 'masaüstü uygulaması');

async function swReady(page) {
  await page.goto('/panel/');
  const scope = await page.evaluate(async () => (await navigator.serviceWorker.ready).scope);
  expect(scope).toMatch(/\/panel\/$/);
  // İlk yüklemede sayfa henüz SW denetiminde değildir: bir kez yenileyince denetime girer.
  await page.reload();
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
}

test.describe('masaüstü uygulaması olarak yükleme', () => {
  test('manifest geçerli ve simgeler sunuluyor', async ({ request }) => {
    const res = await request.get('/panel/manifest.webmanifest');
    expect(res.status()).toBe(200);
    expect(res.headers()['content-type']).toContain('manifest+json');
    const m = await res.json();
    expect(m).toMatchObject({ name: 'OpenSlot Yönetim Paneli', short_name: 'OpenSlot', start_url: '/panel/',
      scope: '/panel/', display: 'standalone', lang: 'tr', theme_color: '#6d28d9' });
    for (const size of ['192x192', '512x512']) {
      const icon = m.icons.find(i => i.sizes === size && (i.purpose ?? 'any').includes('any'));
      expect(icon, size).toBeTruthy();
      const img = await request.get(new URL(icon.src, 'http://x/panel/').pathname);
      expect(img.status()).toBe(200);
      expect(img.headers()['content-type']).toBe('image/png');
    }
    expect(m.icons.some(i => i.purpose === 'maskable')).toBe(true);
  });

  test('panel sayfası manifesti bağlar', async ({ page }) => {
    await page.goto('/panel/');
    await expect(page.locator('link[rel="manifest"]')).toHaveAttribute('href', 'manifest.webmanifest');
    await expect(page.locator('meta[name="theme-color"]')).toHaveAttribute('content', '#6d28d9');
  });

  test('service worker kaydolur; panel dosyaları ve API ondan geçmez', async ({ page }) => {
    await swReady(page);
    const css = page.waitForResponse(r => r.url().endsWith('/panel/app.css'));
    const apiRes = page.waitForResponse(r => r.url().includes('/api/'));
    await page.reload();
    expect((await css).fromServiceWorker()).toBe(false);
    await page.evaluate(() => fetch('/api/t/olmayan-isletme/widget').catch(() => null));
    expect((await apiRes).fromServiceWorker()).toBe(false);
  });

  test('internet yokken açılışta "Bağlantı yok" ekranı, gelince panel döner', async ({ page, context }) => {
    await swReady(page);
    await context.setOffline(true);
    await page.reload();
    await expect(page.getByRole('heading', { name: 'Bağlantı yok' })).toBeVisible();
    await expect(page.getByText('İnternet bağlantınız gelince panel kendiliğinden açılacak.')).toBeVisible();
    await context.setOffline(false);
    await expect(page.getByRole('heading', { name: 'Tekrar hoş geldiniz' })).toBeVisible({ timeout: 15_000 });
  });

  test('"Bilgisayara yükle" düğmesi yalnızca tarayıcı yüklemeye izin verince görünür', async ({ page, request }) => {
    // Oturum: global-setup'taki yönetici token'ıyla bir işletmeye girilir (giriş hız sınırı harcanmaz).
    const { createTenant } = require('./helpers');
    const t = await createTenant(request);
    await page.addInitScript(s => {
      if (!sessionStorage.getItem('openslot.session')) sessionStorage.setItem('openslot.session', s);
    }, JSON.stringify({ token: t.adminToken, tenant: { id: t.tenantId, name: `UI Test ${t.slug}`, slug: t.slug } }));
    await page.goto('/panel/#/bugun');
    await expect(page.locator('.sidebar .tenant-name')).toHaveText(`UI Test ${t.slug}`);

    const button = page.getByRole('button', { name: 'Bilgisayara yükle' });
    await expect(button).toBeHidden();
    await page.evaluate(() => {
      const e = new Event('beforeinstallprompt', { cancelable: true });
      e.prompt = () => { window.__prompted = true; return Promise.resolve(); };
      e.userChoice = Promise.resolve({ outcome: 'accepted' });
      dispatchEvent(e);
    });
    await expect(button).toBeVisible();
    await button.click();
    expect(await page.evaluate(() => window.__prompted)).toBe(true);
    await expect(button).toBeHidden();
  });
});
