// API istemcisi ve oturum. Token sessionStorage'da tutulur: sekme kapanınca oturum biter.

const KEY = 'openslot.session';
let session = JSON.parse(sessionStorage.getItem(KEY) || 'null');
let onUnauthorized = () => {};

export const getSession = () => session;

export function setSession(s) {
  session = s;
  if (s) sessionStorage.setItem(KEY, JSON.stringify(s));
  else sessionStorage.removeItem(KEY);
}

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
