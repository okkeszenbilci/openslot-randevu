// OpenSlot kullanım videosu: tanıtım sayfasındaki "Nasıl kullanılır?" videosunu yeniden üretir.
//
// Çalışan bir OpenSlot'a (docker compose up -d) karşı, gerçek tarayıcıda baştan sona bir işletme kurar:
// kayıt → e-posta doğrulama (Mailpit) → panel turu → kaynak → hizmet → ayarlar ve widget →
// müşterinin sitesinden randevu → panelde yönetim → paket ve destek → raporlar. Ekran 1920×1080 kareler hâlinde alınıp VP9 WebM olarak kodlanır;
// imleç, vurgu halkası ve altyazılar sayfanın üstüne çizilir. Bitince açtığı işletmeyi siler.
//
// Kullanım (tests/OpenSlot.UiTests içinde):  node video/kullanim-videosu.js
// Çıktı: wwwroot/site/media/kullanim.webm ve kullanim-poster.jpg; bölüm zamanları video/kullanim-bolumler.json'a yazılır.

const { chromium } = require('@playwright/test');
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');

const BASE = process.env.OPENSLOT_URL || 'http://localhost:5080';
const MAILPIT = process.env.MAILPIT_URL || 'http://localhost:8025';
const ADMIN = { email: process.env.OPENSLOT_ADMIN_EMAIL || 'admin@openslot.test', password: process.env.OPENSLOT_ADMIN_PASSWORD || 'Admin2026dev' };
const SAMPLE_TENANT = process.env.VIDEO_SAMPLE_TENANT || 'usta-berber'; // raporlar bölümünde gösterilen örnek işletme
const SAMPLE_PASSWORD = process.env.VIDEO_SAMPLE_PASSWORD || 'Demo2026pass'; // demo verisinin işletme sahibi şifresi (yalnızca yerel)
const OUT_DIR = path.resolve(__dirname, '../../../src/OpenSlot.Api/wwwroot/site/media');
const W = 1280, H = 720, SCALE = 1.5, FPS = 30;

// Videoda açılan işletme (yalnızca yerel demo kurulumu için; kayıt bitince silinir).
const BIZ = { name: 'Işıltı Kuaför', slug: 'isilti-kuafor', owner: 'Elif Kaya', email: 'elif@isilti-kuafor.test', password: 'Isilti2026kuafor' };

// ------------------------------------------------------------------ Sayfa üstü katman (imleç, halka, altyazı)
const OVERLAY = () => {
  const css = `
  .notify-banner { display: none !important; }
  #vt-root { position: fixed; inset: 0; width: 100vw; height: 100vh; max-width: none; max-height: none; margin: 0; padding: 0; border: 0; background: none; color: inherit; overflow: visible; pointer-events: none; z-index: 2147483647; font-family: system-ui, -apple-system, "Segoe UI", Roboto, sans-serif; }
  #vt-cursor { position: fixed; left: 640px; top: 360px; width: 26px; height: 26px; transition: left .75s cubic-bezier(.4,.1,.2,1), top .75s cubic-bezier(.4,.1,.2,1); filter: drop-shadow(0 3px 6px rgba(0,0,0,.35)); }
  #vt-ring { position: fixed; border: 3px solid #a855f7; border-radius: 12px; opacity: 0; transition: opacity .25s, left .3s, top .3s, width .3s, height .3s; box-shadow: 0 0 0 6px rgba(168,85,247,.22), 0 0 30px rgba(168,85,247,.45); }
  #vt-ring.on { opacity: 1; animation: vt-pulse 1.3s ease-in-out infinite; }
  @keyframes vt-pulse { 50% { box-shadow: 0 0 0 11px rgba(168,85,247,.10), 0 0 36px rgba(168,85,247,.55); } }
  .vt-ripple { position: fixed; width: 18px; height: 18px; margin: -9px 0 0 -9px; border-radius: 50%; background: rgba(219,39,119,.55); animation: vt-rip .55s ease-out forwards; }
  @keyframes vt-rip { to { transform: scale(3.4); opacity: 0; } }
  #vt-cap { position: fixed; left: 50%; bottom: 22px; transform: translate(-50%, 16px); width: min(880px, calc(100vw - 48px)); box-sizing: border-box;
    padding: 16px 22px 17px 26px; border-radius: 16px; background: rgba(16,11,34,.93); color: #fff; opacity: 0;
    box-shadow: 0 18px 50px rgba(10,5,30,.45); transition: opacity .35s, transform .35s; overflow: hidden; }
  #vt-cap::before { content: ""; position: absolute; left: 0; top: 0; bottom: 0; width: 6px; background: linear-gradient(180deg, #8b5cf6, #db2777); }
  #vt-cap.on { opacity: 1; transform: translate(-50%, 0); }
  #vt-cap.top { bottom: auto; top: 22px; transform: translate(-50%, -16px); }
  #vt-cap.top.on { transform: translate(-50%, 0); }
  #vt-root, #vt-root * { font-family: system-ui, -apple-system, "Segoe UI", Roboto, sans-serif !important; letter-spacing: normal; text-transform: none; }
  #vt-cap .k { font-size: 12px; font-weight: 800; letter-spacing: .12em; text-transform: uppercase; color: #f0abfc; }
  #vt-cap .t { margin-top: 3px; font-size: 21px; font-weight: 800; letter-spacing: -.01em; }
  #vt-cap .d { margin-top: 4px; font-size: 15.5px; line-height: 1.45; color: #ddd6fe; }
  #vt-card { position: fixed; inset: 0; display: grid; place-items: center; opacity: 0; transition: opacity .5s; color: #fff; text-align: center;
    background: radial-gradient(70% 90% at 100% 0%, rgba(219,39,119,.55), transparent 60%), radial-gradient(70% 90% at 0% 100%, rgba(124,58,237,.6), transparent 60%), #0e0b1c; }
  #vt-card.on { opacity: 1; }
  #vt-card .logo { width: 76px; height: 76px; margin: 0 auto 22px; border-radius: 22px; background: linear-gradient(135deg, #8b5cf6, #6d28d9 45%, #db2777); display: grid; place-items: center; box-shadow: 0 20px 50px rgba(219,39,119,.4); }
  #vt-card h1 { margin: 0; font-size: 52px; font-weight: 850; letter-spacing: -.03em; }
  #vt-card p { margin: 14px auto 0; max-width: 760px; font-size: 21px; line-height: 1.5; color: #ddd6fe; }
  #vt-card .chips { margin-top: 26px; display: flex; gap: 10px; justify-content: center; flex-wrap: wrap; max-width: 900px; }
  #vt-card .chips span { padding: 7px 14px; border-radius: 999px; background: rgba(255,255,255,.1); border: 1px solid rgba(255,255,255,.18); font-size: 15px; font-weight: 650; }`;
  const logo = '<svg width="40" height="40" viewBox="0 0 64 64"><rect x="16" y="18" width="32" height="30" rx="5" fill="none" stroke="#fff" stroke-width="4"/><rect x="16" y="18" width="32" height="9" rx="4" fill="#fff"/><path d="M24 13v8M40 13v8" stroke="#fff" stroke-width="4" stroke-linecap="round"/></svg>';
  const cursorSvg = '<svg viewBox="0 0 24 24" width="26" height="26"><path d="M4 2.5l15.5 9.2-6.6 1.5-3.4 6.3z" fill="#fff" stroke="#120d24" stroke-width="1.6" stroke-linejoin="round"/></svg>';
  // Panelin pencereleri (<dialog>) sayfanın en üst katmanındadır; altyazı ve imleç arkada kalmasın diye katman da oraya
  // (popover) konur, yeni pencere açılınca yeniden öne alınır.
  let above = null;
  function raise(r) {
    const top = [...document.querySelectorAll('dialog[open]')].at(-1) ?? null;
    if (r.matches(':popover-open')) { if (top === above || !top) { above = top; return; } r.hidePopover(); }
    above = top;
    r.showPopover();
  }
  function root() {
    let r = document.getElementById('vt-root');
    if (r) { raise(r); return r; }
    const st = document.createElement('style'); st.textContent = css; (document.head || document.documentElement).append(st);
    r = document.createElement('div'); r.id = 'vt-root'; r.popover = 'manual';
    r.innerHTML = `<div id="vt-card"></div><div id="vt-ring"></div><div id="vt-cap"><div class="k"></div><div class="t"></div><div class="d"></div></div><div id="vt-cursor">${cursorSvg}</div>`;
    document.documentElement.append(r);
    raise(r);
    const last = sessionStorage.getItem('vt-cursor');
    if (last) { const [x, y] = JSON.parse(last); const c = r.querySelector('#vt-cursor'); c.style.transition = 'none'; c.style.left = x + 'px'; c.style.top = y + 'px'; }
    return r;
  }
  window.__vt = {
    ensure: () => { root(); },
    move(x, y) { const c = root().querySelector('#vt-cursor'); c.style.transition = ''; c.style.left = x + 'px'; c.style.top = y + 'px'; sessionStorage.setItem('vt-cursor', JSON.stringify([x, y])); },
    ripple(x, y) { const d = document.createElement('div'); d.className = 'vt-ripple'; d.style.left = x + 'px'; d.style.top = y + 'px'; root().append(d); setTimeout(() => d.remove(), 700); },
    ring(b) { const g = root().querySelector('#vt-ring'); if (!b) { g.classList.remove('on'); return; } const p = 6;
      Object.assign(g.style, { left: b.x - p + 'px', top: b.y - p + 'px', width: b.width + 2 * p + 'px', height: b.height + 2 * p + 'px' }); g.classList.add('on'); },
    capTop(on) { root().querySelector('#vt-cap').classList.toggle('top', !!on); },
    caption(k, t, d) { const c = root().querySelector('#vt-cap'); if (!t) { c.classList.remove('on'); return; }
      c.querySelector('.k').textContent = k; c.querySelector('.t').textContent = t; c.querySelector('.d').textContent = d || ''; c.classList.add('on'); },
    card(title, text, chips) { const el = root().querySelector('#vt-card'); if (!title) { el.classList.remove('on'); return; }
      el.innerHTML = `<div><div class="logo">${logo}</div><h1></h1><p></p><div class="chips"></div></div>`;
      el.querySelector('h1').textContent = title; el.querySelector('p').textContent = text || '';
      el.querySelector('.chips').append(...(chips || []).map(s => { const x = document.createElement('span'); x.textContent = s; return x; }));
      el.classList.add('on'); },
  };
  new MutationObserver(() => { const r = document.getElementById('vt-root'); if (r) raise(r); }).observe(document, { subtree: true, childList: true, attributes: true, attributeFilter: ['open'] });
  if (document.readyState !== 'loading') root(); else document.addEventListener('DOMContentLoaded', root);
};

// ------------------------------------------------------------------ Yardımcılar
// VIDEO_DENEME=1: senaryoyu hızlıca baştan sona dener; video ve kapak dosyalarına dokunmaz. VIDEO_KARE=klasör verilirse
// her altyazının ekran görüntüsü oraya yazılır (uzun kayıttan önce gözle kontrol için).
const DENEME = process.env.VIDEO_DENEME === '1';
const sleep = ms => new Promise(r => setTimeout(r, DENEME ? Math.min(ms, 350) : ms));
let page, t0, shot = 0;
const chapters = [];
let chapterNo = 0, chapterTitle = '';

async function vt(fn, ...args) {
  await page.evaluate(([f, a]) => { window.__vt.ensure(); return window.__vt[f](...a); }, [fn, args]);
}
/** Yeni bölüm: altyazıdaki numara ve tanıtım sayfasındaki bölüm kartı (başlık + kısa açıklama) buradan gelir. */
async function chapter(title, desc) {
  chapterNo++; chapterTitle = title;
  chapters.push({ t: Math.max(0, (Date.now() - t0) / 1000 - 0.3), title, desc });
}
/** Altyazı gösterir ve okuma süresi kadar bekler (yaklaşık 14 karakter/saniye, en az 2,6 sn). */
let lastBox = null;
async function say(title, text = '', min = 2600) {
  await vt('capTop', lastBox && lastBox.y + lastBox.height > H - 200);
  await vt('caption', `${chapterNo} · ${chapterTitle}`, title, text);
  await sleep(Math.max(min, (title.length + text.length) * 58));
  if (DENEME && process.env.VIDEO_KARE) await page.screenshot({ path: path.join(process.env.VIDEO_KARE, `${String(++shot).padStart(2, '0')}.jpg`), type: 'jpeg', quality: 70, scale: 'css' });
}
async function hide() { await vt('caption', '', ''); await sleep(300); }
async function box(loc) {
  await loc.scrollIntoViewIfNeeded();
  await sleep(150);
  const b = await loc.boundingBox();
  if (!b) throw new Error('Öğe görünmüyor: ' + loc);
  return b;
}
async function point(loc, { ring = true, wait = 850 } = {}) {
  const b = await box(loc);
  lastBox = b;
  await vt('capTop', b.y + b.height > H - 200);
  await vt('move', b.x + Math.min(b.width / 2, 60), b.y + b.height / 2 + 4);
  if (ring) await vt('ring', b);
  await sleep(wait);
  return b;
}
async function click(loc, opts = {}) {
  const b = await point(loc, opts);
  await vt('ripple', b.x + Math.min(b.width / 2, 60), b.y + b.height / 2);
  await vt('ring', null);
  await loc.click();
  await sleep(opts.after ?? 650);
}
async function type(loc, text, { delay = 55, clear = true } = {}) {
  await point(loc, { wait: 450 });
  await loc.click();
  if (clear) await loc.fill('');
  await loc.pressSequentially(text, { delay });
  await vt('ring', null);
  await sleep(350);
}
async function nav(name) {
  await hide();
  lastBox = null;
  await click(page.getByRole('navigation', { name: 'Ana menü' }).getByRole('link', { name, exact: true }), { after: 900 });
  await page.locator('main .loading, main .skeleton').first().waitFor({ state: 'detached', timeout: 5000 }).catch(() => {});
}
async function api(method, url, token, body) {
  const res = await fetch(BASE + url, { method, headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) }, body: body ? JSON.stringify(body) : undefined });
  return { status: res.status, json: res.headers.get('content-type')?.includes('json') ? await res.json() : null };
}
function nextOpenDay() {
  const d = new Date();
  d.setDate(d.getDate() + 2);
  while (d.getDay() === 0) d.setDate(d.getDate() + 1); // kadın kuaförü şablonu: pazar kapalı
  return d;
}

// Müşterinin sitesi: OpenSlot'tan ayrı bir kökende (127.0.0.1) çalışan basit bir kuaför sayfası.
function customerSite(slug) {
  const html = `<!doctype html><html lang="tr"><head><meta charset="utf-8"><title>${BIZ.name}</title>
<style>
  body { margin: 0; font-family: Georgia, "Times New Roman", serif; background: #f6efe6; color: #2b1d14; }
  header { display: flex; align-items: center; justify-content: space-between; padding: 18px 48px; background: #2b1d14; color: #f6efe6; }
  header b { font-size: 24px; letter-spacing: .04em; } header nav { display: flex; gap: 26px; font: 15px system-ui; opacity: .85; }
  .wrap { display: grid; grid-template-columns: 1fr 470px; gap: 40px; padding: 34px 48px; align-items: start; }
  h1 { font-size: 46px; line-height: 1.1; margin: 30px 0 14px; } p { font: 18px/1.6 system-ui; color: #5b4636; }
  .tag { display: inline-block; padding: 6px 12px; border-radius: 999px; background: #e8d9c6; font: 600 13px system-ui; }
</style></head><body>
<header><b>${BIZ.name}</b><nav><span>Hizmetler</span><span>Ekibimiz</span><span>Randevu</span><span>İletişim</span></nav></header>
<div class="wrap"><div><span class="tag">Moda Caddesi · Kadıköy</span><h1>Saçınız bizde,<br>randevunuz bir tıkta.</h1>
<p>İşletmenin kendi web sitesi. Sağdaki rezervasyon formu OpenSlot widget'ıdır ve siteye tek satır kodla eklendi.</p></div>
<div><script src="${BASE}/widget/openslot.js" data-tenant="${slug}" async></script></div></div>
</body></html>`;
  const pages = { '/': html };
  return new Promise(resolve => {
    const srv = http.createServer((req, res) => {
      const body = pages[req.url.split('?')[0]];
      res.writeHead(body ? 200 : 404, { 'Content-Type': 'text/html; charset=utf-8' });
      res.end(body ?? 'yok');
    });
    srv.listen(0, '127.0.0.1', () => {
      const origin = `http://127.0.0.1:${srv.address().port}`;
      resolve({ url: origin + '/', origin, set: (p, body) => { pages[p] = body; }, close: () => srv.close() });
    });
  });
}

// Doğrulama e-postası (Mailpit'e düşen gerçek ileti) sade bir e-posta kutusu görünümünde gösterilir.
function mailPage(m) {
  const esc = x => String(x).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const body = esc(m.Text.trim()).replace(/(https?:\/\/[^\s<]+)/g, '<a href="$1">$1</a>');
  const when = new Date(m.Date).toLocaleString('tr-TR', { dateStyle: 'medium', timeStyle: 'short' });
  return `<!doctype html><html lang="tr"><head><meta charset="utf-8"><title>Gelen kutusu</title><style>
  body { margin: 0; font: 15px/1.55 system-ui, -apple-system, "Segoe UI", sans-serif; background: #eef1f6; color: #1f2430; }
  .app { display: grid; grid-template-columns: 230px 1fr; height: 100vh; }
  aside { background: #fff; border-right: 1px solid #dde2ea; padding: 22px 16px; }
  aside b { display: block; font-size: 19px; margin: 0 8px 20px; } aside div { padding: 9px 12px; border-radius: 10px; color: #4b5563; }
  aside .on { background: #e8eefc; color: #1d4ed8; font-weight: 700; }
  main { padding: 26px 34px; overflow: auto; } .card { background: #fff; border: 1px solid #dde2ea; border-radius: 16px; padding: 26px 30px; max-width: 860px; }
  h1 { font-size: 22px; margin: 0 0 16px; } .meta { display: flex; gap: 12px; align-items: center; padding-bottom: 16px; border-bottom: 1px solid #eef0f4; margin-bottom: 18px; }
  .av { width: 40px; height: 40px; border-radius: 50%; background: linear-gradient(135deg, #8b5cf6, #db2777); color: #fff; display: grid; place-items: center; font-weight: 800; }
  .meta small { color: #6b7280; } .when { margin-left: auto; color: #6b7280; font-size: 13px; }
  pre { margin: 0; white-space: pre-wrap; font: inherit; } a { color: #1d4ed8; word-break: break-all; }
  </style></head><body><div class="app"><aside><b>E-posta</b><div class="on">Gelen kutusu</div><div>Yıldızlı</div><div>Gönderilenler</div><div>İstenmeyen</div></aside>
  <main><div class="card"><h1>${esc(m.Subject)}</h1><div class="meta"><span class="av">O</span><div><strong>${esc(m.From.Name)}</strong> <small>&lt;${esc(m.From.Address)}&gt;</small><br>
  <small>Alıcı: ${esc(m.To.map(t => t.Address).join(', '))}</small></div><span class="when">${esc(when)}</span></div><pre>${body}</pre></div></main></div></body></html>`;
}

// Playwright'ın kendi ffmpeg'i (VP9 kodlayıcılı) ile yeniden sıkıştırma: ham kayıt ~7 MB/dk, CRF 40 ile ~1 MB/dk.
function findFfmpeg() {
  if (process.env.FFMPEG) return process.env.FFMPEG;
  const os = require('node:os');
  const roots = [process.env.PLAYWRIGHT_BROWSERS_PATH, path.join(os.homedir(), 'Library/Caches/ms-playwright'),
    path.join(os.homedir(), '.cache/ms-playwright'), path.join(os.homedir(), 'AppData/Local/ms-playwright')].filter(Boolean);
  for (const r of roots) {
    if (!fs.existsSync(r)) continue;
    for (const d of fs.readdirSync(r).filter(x => x.startsWith('ffmpeg-')).sort().reverse())
      for (const f of ['ffmpeg-mac', 'ffmpeg-linux', 'ffmpeg-win64.exe']) if (fs.existsSync(path.join(r, d, f))) return path.join(r, d, f);
  }
  return null;
}
// Kayıt: Chrome DevTools screencast ile 1920×1080 JPEG kareler diske yazılır (yalnızca ekran değiştikçe gelir).
// Sonra sabit 30 fps'lik akışa çevrilip ekran içeriğine uygun VP9 ayarlarıyla tek seferde kodlanır.
// (Playwright'ın hazır video kaydı düşük bit hızlı 720p VP8 üretir; yazılar bulanıklaşır.)
async function startCapture(context, pg, dir) {
  fs.mkdirSync(dir, { recursive: true });
  const cdp = await context.newCDPSession(pg);
  const frames = [];
  let stoppedAt = 0;
  cdp.on('Page.screencastFrame', f => {
    const file = path.join(dir, `${String(frames.length).padStart(6, '0')}.jpg`);
    fs.writeFileSync(file, Buffer.from(f.data, 'base64'));
    frames.push({ t: Date.now(), file });
    cdp.send('Page.screencastFrameAck', { sessionId: f.sessionId }).catch(() => {});
  });
  return {
    start: () => cdp.send('Page.startScreencast', { format: 'jpeg', quality: 92, maxWidth: W * SCALE, maxHeight: H * SCALE, everyNthFrame: 1 }),
    async stop() { await sleep(200); stoppedAt = Date.now(); await cdp.send('Page.stopScreencast').catch(() => {}); },
    async encode(dst) {
      const ff = findFfmpeg();
      if (!ff) throw new Error('ffmpeg bulunamadı (Playwright ffmpeg: npx playwright install ffmpeg) ya da FFMPEG değişkenini verin.');
      if (!frames.length) throw new Error('Hiç kare alınamadı.');
      console.log(`${frames.length} kare kodlanıyor (birkaç dakika sürer)…`);
      const proc = require('node:child_process').spawn(ff, ['-hide_banner', '-loglevel', 'error', '-y',
        '-f', 'image2pipe', '-c:v', 'mjpeg', '-framerate', String(FPS), '-i', 'pipe:0',
        '-c:v', 'libvpx-vp9', '-b:v', '0', '-crf', '31', '-tune-content', 'screen', '-deadline', 'good', '-cpu-used', '3',
        '-row-mt', '1', '-g', String(FPS * 8), '-pix_fmt', 'yuv420p', '-an', dst], { stdio: ['pipe', 'inherit', 'inherit'] });
      const done = new Promise((res, rej) => proc.on('close', c => c === 0 ? res() : rej(new Error('ffmpeg çıkış kodu ' + c))));
      // Bilgisayar uykuya geçer ya da takılırsa görüntü dakikalarca donar: en uzun altyazıdan uzun duraklamalar kısaltılır.
      const first = frames[0].t, MAX_STILL = 13_000;
      const cuts = [];
      let removed = 0, prevRaw = first;
      const squeeze = raw => {
        const over = raw - prevRaw - MAX_STILL;
        if (over > 0) { removed += over; cuts.push({ from: prevRaw + MAX_STILL, over }); }
        prevRaw = raw;
        return raw - removed;
      };
      for (const f of frames) f.t = squeeze(f.t);
      const last = squeeze(stoppedAt || prevRaw);
      const cutBefore = raw => cuts.reduce((sum, c) => sum + Math.min(c.over, Math.max(0, raw - c.from)), 0);
      if (removed) console.log(`Donan ${(removed / 1000).toFixed(0)} sn çıkarıldı.`);
      let k = 0;
      for (let n = 0; first + (n * 1000) / FPS <= last; n++) {
        const t = first + (n * 1000) / FPS;
        while (k + 1 < frames.length && frames[k + 1].t <= t) k++;
        if (!proc.stdin.write(fs.readFileSync(frames[k].file))) await new Promise(r => proc.stdin.once('drain', r));
      }
      proc.stdin.end();
      await done;
      // Bölüm zamanları ilk kareye göre: kayıt kartın ekrana gelmesiyle başladı.
      for (const c of chapters) c.t = Math.max(0, c.t - (first - t0) / 1000 - cutBefore(t0 + c.t * 1000) / 1000);
    },
  };
}

async function deleteTenant(adminToken, slug) {
  const list = await api('GET', '/api/tenants', adminToken);
  const t = (list.json || []).find(x => x.slug === slug);
  if (!t) return false;
  await api('POST', `/api/tenants/${t.id}/suspend`, adminToken, { reason: 'Kullanım videosu kaydı bitti' });
  const del = await api('DELETE', `/api/tenants/${t.id}?confirm=${encodeURIComponent(slug)}`, adminToken);
  return del.status < 300;
}

// ------------------------------------------------------------------ Senaryo
(async () => {
  const adminLogin = await api('POST', '/api/auth/login', null, ADMIN);
  if (adminLogin.status !== 200) throw new Error('Yönetici girişi başarısız: ' + adminLogin.status);
  const adminToken = adminLogin.json.token;
  if (await deleteTenant(adminToken, BIZ.slug)) console.log('Önceki kayıttan kalan işletme silindi.');
  const sample = (await api('GET', '/api/tenants', adminToken)).json.find(x => x.slug === SAMPLE_TENANT);
  if (!sample) throw new Error('Örnek işletme bulunamadı: ' + SAMPLE_TENANT);

  const prev = (await (await fetch(`${MAILPIT}/api/v1/search?query=${encodeURIComponent('to:' + BIZ.email)}&limit=1`)).json()).messages?.[0];
  // Yarıda kalmış bir kayıt kısa adı tutuyor olabilir: bekleyen doğrulama bağlantısı kullanılır, açılan işletme silinir.
  if (prev) {
    const m = await (await fetch(`${MAILPIT}/api/v1/message/${prev.ID}`)).json();
    const token = m.Text?.match(/#\/dogrula\/([A-Za-z0-9_-]+)/)?.[1];
    if (token && (await api('POST', '/api/signup/verify', null, { token })).status === 200 && await deleteTenant(adminToken, BIZ.slug))
      console.log('Yarıda kalmış kayıt tamamlanıp silindi.');
  }
  const waitMs = prev ? 65_000 - (Date.now() - new Date(prev.Created).getTime()) : 0;
  if (waitMs > 0) { console.log(`Önceki doğrulama e-postasından bu yana 1 dakika dolmadı; ${Math.ceil(waitMs / 1000)} sn bekleniyor.`); await sleep(waitMs); }

  const rawDir = path.join(__dirname, '.kayit');
  fs.rmSync(rawDir, { recursive: true, force: true });
  // Tam Chromium (yeni headless): saat alanları Türkçe biçimde (17:00) çizilir; headless-shell 05:00 PM gösterir.
  // Sayfa 1280×720 düzeninde çizilir, 1,5 ölçekle 1920×1080 kare alınır: yazılar keskin kalır.
  const browser = await chromium.launch({ channel: 'chromium', args: ['--lang=tr-TR', `--force-device-scale-factor=${SCALE}`] });
  const context = await browser.newContext({
    viewport: { width: W, height: H }, deviceScaleFactor: SCALE, locale: 'tr-TR', timezoneId: 'Europe/Istanbul', bypassCSP: true,
  });
  await context.addInitScript(OVERLAY);
  // Randevu doğrulama penceresi örnek işletmenin eski randevularını sorup ekranı kapatmasın.
  await context.route('**/panel/js/attendance.js', r => r.fulfill({ contentType: 'text/javascript',
    body: 'export const startAttendance = () => {}, stopAttendance = () => {}, checkAttendance = () => {};' }));
  page = await context.newPage();
  const capture = await startCapture(context, page, rawDir);
  const site = await customerSite(BIZ.slug);
  let ok = false;

  try {
    // ---- 1. Giriş kartı + tanıtım sayfası
    await page.goto(BASE + '/');
    await vt('card', 'OpenSlot nasıl kullanılır?', 'Kayıttan ilk online randevuya kadar, adım adım. Bu videoda yeni bir kuaför işletmesi kuruyoruz.',
      ['Kayıt', 'Panel turu', 'Kaynaklar', 'Hizmetler', 'Widget', 'Müşteri randevusu', 'Yönetim', 'Paket ve destek', 'Raporlar']);
    await sleep(900);
    await capture.start();
    t0 = Date.now();
    await sleep(4300);
    await vt('card', null);
    await sleep(600);
    await chapter('Kayıt', 'İşletme adı, sektör ve yönetici hesabı');
    await say('Her şey tanıtım sayfasından başlar', 'Kredi kartı gerekmez. Sağ üstteki "Ücretsiz başlayın" düğmesine tıklayın.');
    await click(page.getByRole('navigation', { name: 'Ana menü' }).getByRole('link', { name: 'Ücretsiz başlayın' }), { after: 1200 });

    // ---- Kayıt sihirbazı
    await say('1. adım: İşletmenizi tanıtın', 'İşletme adını yazın. Kısa ad (rezervasyon adresiniz) addan otomatik oluşur ve uygunluğu hemen kontrol edilir.');
    await type(page.locator('#su-name'), BIZ.name, { delay: 75 });
    await point(page.locator('#su-slug'), { wait: 1600 });
    await click(page.getByRole('button', { name: 'Devam' }), { after: 900 });
    await say('2. adım: Sektörünüzü seçin', 'Seçtiğiniz sektörün kaynakları, hizmetleri ve çalışma saatleri hazır gelir. Soldaki önizleme panelinizin tasarımını gösterir.');
    await click(page.locator('label.sector-tile').filter({ hasText: 'Kadın kuaförü' }), { after: 1300 });
    await point(page.locator('.sector-detail'), { wait: 2600 });
    await click(page.getByRole('button', { name: 'Devam' }), { after: 900 });
    await say('3. adım: Paketinizi seçin', 'Her hesap 14 günlük kartsız Pro denemesiyle başlar. Web sitesi isterseniz Pro + Site paketini seçin; biz Ücretsiz ile devam ediyoruz.');
    await click(page.getByRole('button', { name: 'Devam' }), { after: 900 });
    await say('4. adım: Yönetici hesabınızı oluşturun', 'Adınızı, e-postanızı ve bir şifre girin. Şifre en az 8 karakter olmalı; harf ve rakam içermeli.');
    await type(page.getByLabel('Ad soyad'), BIZ.owner);
    await type(page.locator('#su-phone'), '0555 123 45 67', { delay: 40 });
    await type(page.getByLabel('E-posta', { exact: true }), BIZ.email, { delay: 40 });
    await type(page.locator('#su-pass'), BIZ.password, { delay: 40 });
    await click(page.locator('form.signup-card label.check input[type=checkbox]'), { after: 500 });
    await hide();
    await click(page.getByRole('button', { name: 'Hesabımı oluştur' }), { after: 1100 });
    lastBox = null;
    await say('Doğrulama e-postası gönderildi', 'Hesabınız, e-postadaki bağlantıya tıkladığınızda açılır. Bağlantı 24 saat geçerlidir.');

    // ---- 2. E-posta doğrulama (Mailpit)
    await chapter('E-posta doğrulama', 'Bağlantıya tıklayın, hesabınız açılsın');
    let msg;
    for (let i = 0; i < 20 && !msg; i++) {
      const r = await (await fetch(`${MAILPIT}/api/v1/search?query=${encodeURIComponent('to:' + BIZ.email)}&limit=1`)).json();
      msg = r.messages?.[0];
      if (!msg) await sleep(500);
    }
    if (!msg) throw new Error('Doğrulama e-postası Mailpit\'te bulunamadı.');
    const full = await (await fetch(`${MAILPIT}/api/v1/message/${msg.ID}`)).json();
    site.set('/posta', mailPage(full));
    await page.goto(site.origin + '/posta');
    await sleep(500);
    await say('E-posta kutunuzu açın', 'OpenSlot\'tan gelen "e-posta adresinizi doğrulayın" iletisindeki bağlantıya tıklayın.');
    const link = page.locator('a[href*="/panel/#/dogrula/"]').first();
    const href = await link.getAttribute('href');
    await point(link, { wait: 1200 });
    await vt('ripple', ...(await (async () => { const b = await link.boundingBox(); return [b.x + b.width / 2, b.y + b.height / 2]; })()));
    await sleep(300);
    await page.goto(href);
    await page.getByLabel('Şifre').waitFor();
    await sleep(500);
    await say('Hesabınız hazır', 'E-posta adresiniz doğrulandı ve işletmeniz açıldı. Şifrenizi yazıp giriş yapın.');
    await type(page.getByLabel('Şifre'), BIZ.password, { delay: 40 });
    await click(page.getByRole('button', { name: 'Giriş yap' }), { after: 1500 });

    // ---- 3. Panel turu
    await chapter('Panel turu', 'İlk girişte panelin kısa turu');
    const tour = page.getByRole('dialog').filter({ has: page.locator('#tour-title') });
    await tour.waitFor();
    await say('İlk girişte kısa bir tur açılır', 'Tur, panelin hangi bölümünde ne yapabileceğinizi tek tek gösterir. Birkaç adımına birlikte bakalım.');
    await click(tour.getByRole('button', { name: /Turu başlat/ }), { after: 1700 });
    for (let i = 0; i < 3; i++) {
      await hide();
      await sleep(1900);
      const next = tour.getByRole('button', { name: /^(İleri|Sonraki|Devam)/ });
      if (!(await next.count())) break;
      await click(next.first(), { after: 900, wait: 500 });
    }
    await say('Tura istediğiniz zaman dönebilirsiniz', 'Sol alttaki soru işareti simgesi turu yeniden başlatır. Şimdi turu kapatıp işletmeyi kendimiz düzenleyelim.');
    await page.keyboard.press('Escape');
    await sleep(900);
    await say('"Bugün" ekranı: günün özeti', 'Bugünkü rezervasyonlar, doluluk, gelmeyen ve iptal sayıları ile sıradaki randevular burada. Henüz randevu yok.');

    // ---- 4. Kaynaklar
    await chapter('Kaynaklar', 'Çalışan, oda ya da saha; çalışma saatleri');
    await nav('Kaynaklar');
    await say('Kaynaklar: randevuya atanan her şey', 'Kuaför, doktor, oda, saha ya da ekipman. Kadın kuaförü şablonu üç kuaförle geldi. Ekibe yeni birini ekleyelim.');
    await click(page.getByRole('button', { name: '+ Yeni kaynak' }), { after: 900 });
    const rmodal = page.getByRole('dialog');
    await type(rmodal.getByLabel('Ad', { exact: true }), 'Elif Kaya');
    await say('Kapasite ve tampon süre', 'Kapasite aynı anda kaç kişiye hizmet verildiği (kuaför 1, yoga salonu 20). Tampon, her randevudan sonra bırakılan boşluktur.');
    await type(rmodal.getByLabel('Tampon (dk)'), '10');
    await point(rmodal.locator('fieldset.group').first(), { wait: 600 });
    await say('Haftalık çalışma saatleri', 'Her gün için ayrı saat aralıkları girilebilir; öğle arası için "+ Aralık" ile ikinci aralık eklenir.');
    await click(rmodal.getByRole('button', { name: 'Kaydet' }), { after: 1400 });
    await say('Yeni kuaför listede', 'Kapalı dönemler sekmesinden izin ve tatilleri, Özel günler sekmesinden bayram gibi farklı saatleri girebilirsiniz.');
    await point(page.getByRole('tab', { name: 'Kapalı dönemler' }).or(page.getByRole('button', { name: 'Kapalı dönemler' })).first(), { wait: 1600 });
    await vt('ring', null);

    // ---- 5. Hizmetler
    await chapter('Hizmetler', 'Süre, fiyat ve gereken kaynak');
    await nav('Hizmetler');
    await say('Hizmetler: müşterinin seçtiği işlemler', 'Her hizmetin süresi, fiyatı ve hangi kaynağı gerektirdiği burada tanımlanır. Yeni bir hizmet ekleyelim.');
    await click(page.getByRole('button', { name: '+ Yeni hizmet' }), { after: 900 });
    const smodal = page.getByRole('dialog');
    await type(smodal.getByLabel('Ad', { exact: true }), 'Çocuk saç kesimi');
    await type(smodal.getByLabel('Süre (dk)'), '20');
    await type(smodal.getByLabel(/^Fiyat/), '250');
    await point(smodal.locator('fieldset.group').first(), { wait: 600 });
    await say('Kaynak gereksinimi', 'Bu hizmet 1 kuaför ister. Poliklinikte "1 doktor + 1 oda" gibi birden fazla kaynak da istenebilir.');
    await say('Rezervasyon kuralları', 'En az ne kadar önceden randevu alınacağı, en fazla kaç gün ileriye alınabileceği ve iptal süresi de bu formda.');
    await click(smodal.getByRole('button', { name: 'Kaydet' }), { after: 1400 });

    // ---- 6. Ayarlar ve widget
    await chapter('Ayarlar ve widget', 'İşletme bilgileri ve tek satırlık kod');
    await nav('Ayarlar');
    await say('İşletme bilgileri', 'Telefon ve adres, müşterinin gördüğü rezervasyon kartında görünür. Ana renk, rezervasyon formunuzun rengidir.');
    await type(page.getByLabel('Telefon').first(), '0216 555 12 34');
    await type(page.getByLabel('Adres').first(), 'Moda Cad. No: 12, Kadıköy / İstanbul', { delay: 35 });
    await click(page.getByRole('button', { name: 'Kaydet' }).first(), { after: 1200 });
    await click(page.getByRole('tab', { name: 'Tasarım ve widget' }).or(page.getByRole('button', { name: 'Tasarım ve widget' })).first(), { after: 1300 });
    await say('Tasarım ve widget', 'Formun tasarımını seçin; sağdaki önizleme hemen değişir. Aşağıda dil seçimi ve sitenize ekleyeceğiniz kod var.');
    const code = page.locator('main textarea.code-box').first();
    await hide();
    await point(code, { wait: 1500 });
    await say('Kodu kopyalayıp sitenize yapıştırın', 'Sitenizi yapan kişiye de gönderebilirsiniz. Web siteniz yoksa "Web sitem" bölümünden hazır site isteyebilirsiniz.');
    await vt('ring', null);

    // ---- 7. Müşteri randevu alır
    await chapter('Müşteri randevu alır', 'Sitenizdeki widget\'tan birkaç adımda');
    const panelUrl = page.url();
    await hide();
    lastBox = null;
    await page.goto(site.url);
    const widget = page.locator('openslot-booking');
    await widget.getByRole('heading', { name: 'Hizmet seçin' }).waitFor();
    await sleep(600);
    await say('Müşteri sizin sitenizde', 'Widget, kodu eklediğiniz sayfada görünür. Müşteri birkaç adımda randevu alır; uygulama indirmesi ya da üye olması gerekmez.');
    await click(widget.getByRole('button', { name: /Çocuk saç kesimi/ }), { after: 900 });
    await say('Kuaför seçimi', 'Müşteri kuaförünü seçebilir ya da "Fark etmez" diyerek ilk uygun kişiye bırakabilir.');
    await click(widget.getByRole('button', { name: /^Elif Kaya/ }), { after: 1000 });
    await say('Tarih ve saat', 'Yalnızca gerçekten boş günler ve saatler gösterilir. Çalışma saatleri, tampon süre ve diğer randevular hesaba katılır.');
    const target = nextOpenDay();
    const dayBtn = widget.locator('button.day:not([disabled]):not(.full)').filter({ hasText: new RegExp(`^\\s*${target.getDate()}\\s*$`) }).first();
    await widget.locator('button.day:not([disabled]):not(.full)').first().waitFor();
    const chosenDay = (await dayBtn.count()) ? dayBtn : widget.locator('button.day:not([disabled]):not(.today):not(.full)').first();
    const bookedDate = await chosenDay.getAttribute('data-date'); // yyyy-mm-dd: takvim bu güne açılır
    await click(chosenDay, { after: 1000 });
    const slot = widget.locator('button.slot').nth(2);
    await slot.waitFor();
    await click(slot, { after: 1000 });
    await say('Müşteri bilgileri ve KVKK onayı', 'Ad ve telefon yeterli. Aydınlatma metni onayı zorunludur; onay, metnin sürümüyle birlikte kaydedilir.');
    await type(widget.getByLabel('Ad soyad'), 'Zeynep Arslan');
    await type(widget.getByLabel('Telefon'), '0532 418 27 60', { delay: 45 });
    await click(widget.getByRole('checkbox'), { after: 500 });
    await click(widget.getByRole('button', { name: 'Rezervasyonu onayla' }), { after: 1500 });
    await widget.locator('.code').waitFor();
    await point(widget.locator('.code'), { wait: 600 });
    await say('Randevu alındı', 'Müşteri bir rezervasyon kodu alır ve randevuyu takvimine ekleyebilir. Kod ve telefon numarasıyla randevusunu görüntüleyip iptal edebilir.');
    await vt('ring', null);

    // ---- 8. Panelde yönetim
    await chapter('Randevuları yönetme', 'Liste, ayrıntı, takvim ve müşteriler');
    await hide();
    lastBox = null;
    await page.goto(panelUrl.replace(/#.*$/, '#/rezervasyonlar'));
    await page.getByRole('button', { name: /Zeynep Arslan rezervasyonunu aç/ }).first().waitFor();
    await sleep(700);
    await say('Randevu panelinize düştü', 'Rezervasyonlar ekranında tüm randevular tarih, hizmet, kaynak ve duruma göre süzülebilir. Müşteri e-posta bırakırsa onay e-postası da alır.');
    await click(page.getByRole('button', { name: /Zeynep Arslan rezervasyonunu aç/ }), { after: 1200 });
    await say('Rezervasyon ayrıntısı', 'Buradan saati değiştirebilir ya da iptal edebilirsiniz. Randevu saati gelince panel size sorar: Geldi, Gelmedi ya da İptal.');
    await page.keyboard.press('Escape');
    await sleep(700);
    await nav('Takvim');
    const dateInput = page.locator('main input[type=date]').first();
    await dateInput.fill(bookedDate);
    await dateInput.dispatchEvent('change');
    await sleep(1400);
    // Kapak görseli: randevunun düştüğü takvim (altyazısız), tanıtım sayfasında oynat düğmesinin arkasında durur.
    await hide();
    await vt('move', W - 40, H - 40);
    await sleep(500);
    fs.mkdirSync(OUT_DIR, { recursive: true });
    await page.evaluate(() => { document.getElementById('vt-root').style.visibility = 'hidden'; });
    await page.screenshot({ path: path.join(DENEME ? __dirname : OUT_DIR, DENEME ? 'deneme-kapak.jpg' : 'kullanim-poster.jpg'), type: 'jpeg', quality: 85 });
    await page.evaluate(() => { document.getElementById('vt-root').style.visibility = ''; });
    await say('Takvim görünümü', 'Her kuaför bir sütun. Boş bir alana tıklayarak telefonla gelen randevuları da buradan ekleyebilirsiniz.');
    await nav('Müşteriler');
    await say('Müşteri kartları kendiliğinden oluşur', 'Her müşterinin geçmiş randevuları, notları ve gelmeme sayısı burada. İsterseniz müşteriyi engelleyebilirsiniz.');

    // ---- 9. Paket ve destek
    await chapter('Paket ve destek', 'Deneme süresi, paketler ve yardım');
    await nav('Paket');
    await say('Paketiniz ve deneme süreniz', 'Deneme bitince Ücretsiz pakette devam edersiniz; hiçbir kaydınız silinmez.');
    await point(page.locator('.plan-cards'), { wait: 700 });
    await say('Ücretsiz, Pro ve Pro + Site', 'İhtiyacınız olan paketi buradan istersiniz, sizinle iletişime geçilir. Ödeme panelden alınmaz.');
    await vt('ring', null);
    await nav('Destek');
    await say('Takıldığınızda destek isteyin', 'Sorunuzu yazın, isterseniz ekran görüntüsü ya da PDF ekleyin. Yanıtı aynı sayfada görürsünüz.');

    // ---- 10. Raporlar (örnek işletme)
    await chapter('Raporlar', 'Doluluk, iptal, gelmeme ve ciro');
    const owner = await api('POST', '/api/auth/login', null, { email: `sahip@${SAMPLE_TENANT}.test`, password: SAMPLE_PASSWORD });
    if (owner.status !== 200) throw new Error('Örnek işletme sahibi girişi başarısız: ' + owner.status);
    // Telefonu olmayan hesaba panel girişte telefon sorar; pencere raporların önünü kapatmasın.
    const phone = await api('PUT', '/api/auth/me/phone', owner.json.token, { phone: '0555 000 00 00' });
    if (phone.status >= 300) throw new Error('Örnek işletme sahibinin telefonu kaydedilemedi: ' + phone.status);
    await page.evaluate(([token, t]) => sessionStorage.setItem('openslot.session', JSON.stringify({ token, tenant: t })),
      [owner.json.token, { id: sample.id, name: sample.name, slug: sample.slug }]);
    await hide();
    await page.goto(BASE + '/panel/#/raporlar');
    await page.reload(); // aynı belgede yalnızca adres değişti; yeni oturum yeniden yüklemeyle okunur
    await page.locator('.sidebar .tenant-name').filter({ hasText: sample.name }).waitFor();
    await page.locator('main h1').waitFor();
    lastBox = null;
    await sleep(1500);
    await say('Raporlar: veriler biriktikçe', 'Örnek verilerle dolu bir demo berberin son 30 günü. Raporlar Pro pakette ve deneme süresinde açıktır.');
    await page.mouse.wheel(0, 420);
    await sleep(1200);
    await say('Ciro ve hizmet dağılımı', 'Gerçekleşen ve beklenen ciro, günlük grafik ve hizmetlere göre dağılım. Hepsi CSV olarak indirilebilir.');
    await hide();

    // ---- Kapanış
    await vt('card', 'Hepsi bu kadar.', 'Kayıt, kurulum ve ilk online randevu birkaç dakikada tamam. Takıldığınız yerde paneldeki tur her zaman yanınızda.',
      ['14 gün Pro denemesi', 'Kredi kartı gerekmez', '20 sektör şablonu', 'KVKK araçları']);
    await sleep(5000);
    if (await page.locator('dialog[open]').count()) throw new Error('Kapanışta açık pencere kaldı.');
    if (DENEME && process.env.VIDEO_KARE) await page.screenshot({ path: path.join(process.env.VIDEO_KARE, '99.jpg'), type: 'jpeg', quality: 70, scale: 'css' });
    await capture.stop();
    ok = true;
  } catch (ex) {
    await page.screenshot({ path: path.join(__dirname, 'hata.png') }).catch(() => {});
    console.error('Kayıt yarıda kaldı:', ex.message);
  } finally {
    await context.close();
    await browser.close();
    site.close();
    const removed = await deleteTenant(adminToken, BIZ.slug);
    console.log(removed ? `"${BIZ.name}" işletmesi silindi.` : `"${BIZ.name}" işletmesi bulunamadı (silinecek bir şey yok).`);
    if (ok && DENEME) console.log('Deneme tamam: senaryo baştan sona çalıştı.');
    if (ok && !DENEME) {
      fs.mkdirSync(OUT_DIR, { recursive: true });
      await capture.encode(path.join(OUT_DIR, 'kullanim.webm'));
      fs.writeFileSync(path.join(__dirname, 'kullanim-bolumler.json'), JSON.stringify(chapters.map(c => ({ t: Math.round(c.t * 10) / 10, title: c.title, desc: c.desc })), null, 2) + '\n');
      console.log('Video:', path.join(OUT_DIR, 'kullanim.webm'), `${(fs.statSync(path.join(OUT_DIR, 'kullanim.webm')).size / 1e6).toFixed(1)} MB`,
        `· bölümler: ${chapters.map(c => `${c.title} ${c.t.toFixed(0)} sn`).join(', ')}`);
    }
    fs.rmSync(rawDir, { recursive: true, force: true });
    process.exit(ok ? 0 : 1);
  }
})();
