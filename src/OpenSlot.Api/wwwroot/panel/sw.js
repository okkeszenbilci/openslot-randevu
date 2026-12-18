// OpenSlot paneli service worker'ı: "uygulama olarak yükle", çevrimdışı açılış ekranı ve Web Push bildirimleri.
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

// ------------------------------------------------------------------ Web Push
// Sunucu müşteri işlemlerini şifreli gönderir ({ title, body, tag, url, id, slug }). Panel penceresi öndeyse
// bildirim gösterilmez; pencere kendi köşe mesajını gösterir. Değilse bilgisayarın bildirimi çıkar.
const ICON = '/panel/icons/icon-192.png';
const isPanel = c => new URL(c.url).pathname.startsWith('/panel/');
const panelWindows = async () => (await self.clients.matchAll({ type: 'window', includeUncontrolled: true })).filter(isPanel);

self.addEventListener('push', event => {
  let m = {};
  try { m = event.data?.json() ?? {}; } catch { /* boş ya da bozuk içerik: genel bildirim */ }
  event.waitUntil((async () => {
    const windows = await panelWindows();
    const front = windows.some(c => c.focused && c.visibilityState === 'visible');
    if (!front) {
      await self.registration.showNotification(m.title || 'OpenSlot', {
        body: m.body || 'Yeni bir müşteri işlemi var.', tag: m.tag || undefined, icon: ICON, badge: ICON,
        data: { url: m.url || '/panel/#/rezervasyonlar' }
      });
    }
    for (const c of windows) c.postMessage({ type: 'openslot-push', shown: !front, id: m.id ?? null, slug: m.slug ?? null });
  })());
});

self.addEventListener('notificationclick', event => {
  event.notification.close();
  const url = event.notification.data?.url || '/panel/#/rezervasyonlar';
  event.waitUntil((async () => {
    const [win] = await panelWindows();
    if (win) {
      await win.focus().catch(() => {});
      win.postMessage({ type: 'openslot-open' });
    } else {
      await self.clients.openWindow(url);
    }
  })());
});
