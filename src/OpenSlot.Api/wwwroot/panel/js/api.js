// API istemcisi ve oturum. Token varsayılan olarak sessionStorage'da tutulur: pencere/sekme kapanınca oturum biter.
// "Bu bilgisayarda beni hatırla" seçildiyse (session.remember) localStorage'da tutulur: aynı gün içinde
// kapatılıp açılan pencerede de oturum sürer (sunucu en fazla Jwt:MaxSessionHours yeniler).

const KEY = 'openslot.session';
const read = store => { try { return JSON.parse(store.getItem(KEY) || 'null'); } catch { return null; } };
let session = read(sessionStorage) ?? read(localStorage);
let onUnauthorized = () => {};

export const getSession = () => session;

export function setSession(s) {
  session = s;
  if (s) {
    const [keep, drop] = s.remember ? [localStorage, sessionStorage] : [sessionStorage, localStorage];
    keep.setItem(KEY, JSON.stringify(s));
    drop.removeItem(KEY);
  } else {
    sessionStorage.removeItem(KEY);
    localStorage.removeItem(KEY);
  }
}

// Başka bir pencerede "beni hatırla" oturumundan çıkış yapıldıysa bu pencere de giriş ekranına döner.
addEventListener('storage', e => {
  if (e.key === KEY && e.newValue === null && session?.remember) location.reload();
});

export function setUnauthorizedHandler(fn) { onUnauthorized = fn; }

export class ApiError extends Error {
  constructor(status, message, code, data = null) { super(message); this.status = status; this.code = code; this.data = data; }
}

/**
 * fetch sarmalayıcı. Hata durumunda sunucunun { error } mesajıyla ApiError fırlatır.
 * raw: true ise { data, headers } döner (ör. X-Truncated başlığı için).
 */
export async function api(path, { method = 'GET', body, auth = true, raw = false } = {}) {
  const headers = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (auth && session?.token) headers.Authorization = `Bearer ${session.token}`;

  let res;
  try {
    res = await fetch(path, { method, headers, body: body !== undefined ? JSON.stringify(body) : undefined });
  } catch {
    throw new ApiError(0, 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.');
  }

  if (res.status === 401 && auth && session) {
    onUnauthorized();
    throw new ApiError(401, 'Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.');
  }

  const data = res.status === 204 ? null : await res.json().catch(() => null);
  if (!res.ok) {
    const message = data?.error ?? data?.title ?? (res.status === 400
      ? 'Gönderilen bilgiler geçersiz.'
      : `Beklenmeyen bir hata oluştu (${res.status}).`);
    throw new ApiError(res.status, message, data?.code, data);
  }
  return raw ? { data, headers: res.headers } : data;
}

// ------------------------------------------------------------------ Oturumu yenileme (günde bir giriş)

const REFRESH_BEFORE_MS = 15 * 60_000;
let refreshing = null;

/** Oturumun süresi dolmuş mu (sunucunun verdiği expiresAt'e göre)? */
export const sessionExpired = () => !session?.expiresAt || Date.parse(session.expiresAt) <= Date.now();

/**
 * Token'ı /api/auth/refresh ile yeniler. Başarıda true; sunucu reddederse ya da bağlantı yoksa false
 * (oturumu silmez, karar çağıranındır). Aynı anda gelen çağrılar tek isteğe iner.
 */
export function refreshSession() {
  if (!session?.token) return Promise.resolve(false);
  refreshing ??= (async () => {
    try {
      const res = await fetch('/api/auth/refresh', {
        method: 'POST',
        headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
        body: JSON.stringify({ token: session.token })
      });
      if (!res.ok || !session) return false;
      const data = await res.json();
      // Yerinde güncellenir: panelin tuttuğu oturum nesnesi (ctx.session) de yeni token'ı görür.
      Object.assign(session, { token: data.token, expiresAt: data.expiresAt });
      setSession(session);
      return true;
    } catch {
      return false;
    } finally {
      refreshing = null;
    }
  })();
  return refreshing;
}

let keepAlive = null;

/**
 * Açık panelde dakikada bir (ve pencere yeniden görünür olduğunda) bakar: token'ın bitmesine 15 dakikadan az
 * kaldıysa yeniler. Sunucu yenilemeyi reddederse (16 saat doldu, şifre değişti…) giriş ekranına dönülür.
 */
export function startSessionKeepAlive() {
  if (keepAlive) return;
  const check = async () => {
    if (!session?.token || !session.expiresAt) return;
    if (Date.parse(session.expiresAt) - Date.now() > REFRESH_BEFORE_MS) return;
    if (await refreshSession()) return;
    // Bağlantı yoksa token henüz geçerliyken bir sonraki denemeye kalır; süresi dolduysa giriş ekranı.
    if (session && sessionExpired()) onUnauthorized();
  };
  keepAlive = setInterval(check, 60_000);
  addEventListener('visibilitychange', () => { if (document.visibilityState === 'visible') check(); });
  check();
}

/**
 * Dosya indirme (RAP-04 CSV): yetkili istekle alınır, tarayıcıya sunucunun verdiği adla kaydettirilir.
 * Doğrudan <a href> kullanılamaz çünkü token başlıkta gider.
 */
export async function download(path) {
  let res;
  try {
    res = await fetch(path, { headers: session?.token ? { Authorization: `Bearer ${session.token}` } : {} });
  } catch {
    throw new ApiError(0, 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.');
  }
  if (res.status === 401 && session) { onUnauthorized(); throw new ApiError(401, 'Oturumunuzun süresi doldu.'); }
  if (!res.ok) {
    const data = await res.json().catch(() => null);
    throw new ApiError(res.status, data?.error ?? `İndirilemedi (${res.status}).`);
  }
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(res.headers.get('Content-Disposition') ?? '')?.[1] ?? 'openslot.csv';
  const url = URL.createObjectURL(await res.blob());
  const a = Object.assign(document.createElement('a'), { href: url, download: decodeURIComponent(name) });
  document.body.append(a); a.click(); a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

/** Seçili işletmenin uç noktası: tenantPath('/bookings') → /api/t/{slug}/bookings */
export const tenantPath = path => `/api/t/${encodeURIComponent(session.tenant.slug)}${path}`;

/** Sorgu dizesi: boş değerler atlanır. */
export function qs(params) {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) if (v !== '' && v != null) p.set(k, v);
  const s = p.toString();
  return s ? `?${s}` : '';
}

/** Destek eki gibi dosya yükleme: ham gövde, ad X-File-Name başlığında (yüzde kodlu); sunucunun yanıtını döner. */
export async function uploadFile(path, file) {
  let res;
  try {
    res = await fetch(path, {
      method: 'POST',
      headers: { 'Content-Type': 'application/octet-stream', Accept: 'application/json', 'X-File-Name': encodeURIComponent(file.name || ''),
        ...(session?.token ? { Authorization: `Bearer ${session.token}` } : {}) },
      body: file
    });
  } catch {
    throw new ApiError(0, 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.');
  }
  if (res.status === 401 && session) { onUnauthorized(); throw new ApiError(401, 'Oturumunuzun süresi doldu.'); }
  const data = await res.json().catch(() => null);
  if (!res.ok) throw new ApiError(res.status, data?.error ?? `Yüklenemedi (${res.status}).`, data?.code);
  return data;
}

/** Oturumla korunan bir dosyayı Blob olarak getirir (ör. destek ekinin küçük resmi). */
export async function fetchBlob(path) {
  const res = await fetch(path, { headers: session?.token ? { Authorization: `Bearer ${session.token}` } : {} });
  if (!res.ok) throw new ApiError(res.status, `Dosya alınamadı (${res.status}).`);
  return res.blob();
}

/** Görsel yükleme (logo, kaynak fotoğrafı): dosya ham gövde olarak gider; sunucu { url } döner. */
export async function uploadImage(blob) {
  let res;
  try {
    res = await fetch(tenantPath('/images'), {
      method: 'POST',
      headers: { 'Content-Type': blob.type || 'application/octet-stream', Accept: 'application/json',
        ...(session?.token ? { Authorization: `Bearer ${session.token}` } : {}) },
      body: blob
    });
  } catch {
    throw new ApiError(0, 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.');
  }
  if (res.status === 401 && session) { onUnauthorized(); throw new ApiError(401, 'Oturumunuzun süresi doldu.'); }
  const data = await res.json().catch(() => null);
  if (!res.ok) throw new ApiError(res.status, data?.error ?? `Yüklenemedi (${res.status}).`, data?.code);
  return data.url;
}
