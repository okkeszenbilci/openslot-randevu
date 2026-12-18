// OpenSlot paneli service worker'ı: yalnızca "uygulama olarak yükle" ve çevrimdışı açılış ekranı içindir.
// Panel dosyaları ve API istekleri buradan GEÇMEZ (her zaman ağdan gelir): güncellemeler anında yayılır,
// müşteri verisi bu bilgisayarda önbelleğe yazılmaz. Önbellekte yalnızca "Bağlantı yok" sayfası durur.
const CACHE = 'openslot-offline-v1';
const OFFLINE = '/panel/offline.html';
const ASSETS = [OFFLINE, '/panel/offline.css', '/panel/js/offline.js', '/panel/icons/icon-192.png'];

self.addEventListener('install', event => {
  event.waitUntil(caches.open(CACHE).then(c => c.addAll(ASSETS)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', event => {
  event.waitUntil((async () => {
    for (const key of await caches.keys())
      if (key.startsWith('openslot-offline-') && key !== CACHE) await caches.delete(key);
    await self.clients.claim();
  })());
});

self.addEventListener('fetch', event => {
  const req = event.request;
  if (req.mode === 'navigate') {
    event.respondWith(fetch(req).catch(async () => (await caches.match(OFFLINE)) ?? Response.error()));
    return;
  }
  // Çevrimdışı sayfasının kendi dosyaları: ağ yoksa önbellekten. Diğer her istek SW'ye dokunmadan ağa gider.
  const path = new URL(req.url).pathname;
  if (req.method === 'GET' && ASSETS.includes(path) && path !== OFFLINE)
    event.respondWith(fetch(req).catch(async () => (await caches.match(path)) ?? Response.error()));
});
