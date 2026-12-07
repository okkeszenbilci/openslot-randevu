// @ts-check
// OpenSlot arayüz testleri. Çalışan bir OpenSlot'a karşı koşar (varsayılan: docker compose ile açılan
// http://localhost:5080). Her test kendi işletmesini açtığı için demo verisini değiştirmez.
const { defineConfig, devices } = require('@playwright/test');

module.exports = defineConfig({
  testDir: './tests',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: true,
  reporter: [['list'], ['html', { open: 'never' }]],
  globalSetup: require.resolve('./global-setup.js'),
  globalTeardown: require.resolve('./global-teardown.js'),
  use: {
    baseURL: process.env.OPENSLOT_URL || 'http://localhost:5080',
    locale: 'tr-TR',
    timezoneId: 'Europe/Istanbul',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure'
  },
  projects: [
    { name: 'masaustu', use: { ...devices['Desktop Chrome'] } },
    // Mobil görünüm: dokunmatik, dar ekran (Chromium motoruyla).
    { name: 'mobil', use: { ...devices['Pixel 7'] } }
  ]
});
