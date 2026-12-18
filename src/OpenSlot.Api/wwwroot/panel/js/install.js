// "Bilgisayara yükle": Edge/Chrome paneli uygulama olarak yüklemeye izin verdiğinde (beforeinstallprompt) düğme
// görünür ve tarayıcının kendi yükleme penceresini açar. Zaten yüklü pencerede ya da izin vermeyen tarayıcıda
// (ör. Safari) düğme görünmez.

let deferred = null;
let button = null; // panel kabuğu her çizildiğinde yeni düğme gelir; yalnızca sonuncusu güncellenir
const standalone = () => matchMedia('(display-mode: standalone)').matches || navigator.standalone === true;

function sync() {
  if (button) button.hidden = !deferred || standalone();
}

addEventListener('beforeinstallprompt', e => {
  e.preventDefault(); // tarayıcının kendi bilgi çubuğu yerine paneldeki düğme kullanılır
  deferred = e;
  sync();
});
addEventListener('appinstalled', () => { deferred = null; sync(); });

/** Düğmeyi yükleme akışına bağlar; varsayılan gizlidir. */
export function setupInstallButton(el) {
  button = el;
  el.addEventListener('click', async () => {
    const e = deferred;
    if (!e) return;
    deferred = null; // bir istem yalnızca bir kez kullanılabilir
    sync();
    await e.prompt();
  });
  sync();
}
