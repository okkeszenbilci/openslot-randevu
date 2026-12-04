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
  constructor(status, message) { super(message); this.status = status; }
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
    throw new ApiError(res.status, message);
  }
  return raw ? { data, headers: res.headers } : data;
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
