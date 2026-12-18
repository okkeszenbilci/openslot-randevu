// Çevrimdışı ekranı: bağlantı gelince paneli yeniden açar. Panel sunucusuna erişilebildiği an yeniden yüklenir.
(function () {
  let busy = false;
  async function tryAgain() {
    if (busy) return;
    busy = true;
    try {
      const res = await fetch('/panel/', { method: 'HEAD', cache: 'no-store' });
      if (res.ok) location.reload();
    } catch { /* hâlâ bağlantı yok */ }
    busy = false;
  }
  document.getElementById('retry').addEventListener('click', tryAgain);
  addEventListener('online', tryAgain);
  setInterval(tryAgain, 5000);
})();
