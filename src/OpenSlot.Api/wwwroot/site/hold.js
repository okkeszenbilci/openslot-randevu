// REZ-13: bekleme listesinde sıradaki kişiye ayrılan saatin onay sayfası.
// Anahtar adresin # kısmındadır (sunucu loglarına ve Referer'a düşmez).
const root = document.querySelector('[data-root]');
const token = decodeURIComponent(location.hash.slice(1));
const MONTHS = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];
const DAYS = ['Pazar', 'Pazartesi', 'Salı', 'Çarşamba', 'Perşembe', 'Cuma', 'Cumartesi'];

function el(tag, attrs = {}, ...children) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) {
    if (k.startsWith('on')) e.addEventListener(k.slice(2).toLowerCase(), v);
    else if (v != null && v !== false) e.setAttribute(k, v === true ? '' : v);
  }
  for (const c of children.flat()) if (c != null) e.append(c);
  return e;
}

const parts = s => { const [d, t] = s.split('T'); const [y, m, day] = d.split('-').map(Number); return { y, m, day, t: t.slice(0, 5) }; };
const fmtDay = s => { const p = parts(s); return `${p.day} ${MONTHS[p.m - 1]} ${p.y} ${DAYS[new Date(p.y, p.m - 1, p.day).getDay()]}`; };
const fmtTime = s => parts(s).t;

function done(icon, title, text) {
  root.replaceChildren(el('div', { class: 'rv-done' }, el('div', { class: 'rv-big', 'aria-hidden': 'true' }, icon),
    el('h1', {}, title), el('p', {}, text)));
}

async function start() {
  if (!/^([A-Za-z0-9_-]{43}|[A-Za-z0-9]{12})$/.test(token)) return done('🔗', 'Bağlantı geçersiz', 'Lütfen size gönderilen bağlantıyı eksiksiz açın.');
  let info;
  try {
    const res = await fetch(`/api/waitlist-holds/${encodeURIComponent(token)}`, { headers: { Accept: 'application/json' } });
    if (res.status === 404) return done('🔗', 'Bağlantı geçersiz', 'Bu bağlantı bulunamadı.');
    if (!res.ok) throw new Error();
    info = await res.json();
  } catch {
    return done('⚠️', 'Bir sorun oluştu', 'Sayfa yüklenemedi. Lütfen biraz sonra tekrar deneyin.');
  }
  if (/^#[0-9a-f]{6}$/i.test(info.primaryColor ?? '')) document.documentElement.style.setProperty('--brand', info.primaryColor);
  document.title = `${info.tenant} · Ayrılan randevunuz`;
  if (info.status === 'booked') return done('✅', 'Randevunuz alındı', 'Bu saat için randevunuz zaten oluşturuldu. Onay mesajı size gönderildi.');
  if (info.status !== 'active') return done('⌛', 'Süre doldu', 'Ayrılan saatin onay süresi geçti; yer bekleme listesindeki bir sonraki kişiye verildi.');
  form(info);
}

function form(info) {
  const submit = el('button', { class: 'rv-btn', type: 'submit' }, 'Randevuyu onayla');
  const error = el('p', { class: 'rv-error', role: 'alert', hidden: true });
  const f = el('form', { onSubmit: async e => {
    e.preventDefault();
    submit.disabled = true;
    error.hidden = true;
    try {
      const res = await fetch(`/api/waitlist-holds/${encodeURIComponent(token)}`, {
        method: 'POST', headers: { Accept: 'application/json' }
      });
      const data = await res.json().catch(() => ({}));
      if (data.code === 'already_booked') return done('✅', 'Randevunuz alındı', 'Bu saat için randevunuz zaten oluşturuldu.');
      if (data.code === 'expired') return done('⌛', 'Süre doldu', data.error);
      if (!res.ok) throw new Error(data.error || 'Onaylanamadı.');
      done(data.pending ? '⏳' : '✅', data.pending ? 'Talebiniz alındı' : 'Randevunuz alındı',
        `${fmtDay(data.start)} · ${fmtTime(data.start)}. Rezervasyon kodunuz: ${data.code}` +
        (data.pending ? '. İşletme onayladığında size bilgi verilecek.' : '. Onay mesajı size gönderildi.'));
    } catch (ex) {
      error.textContent = ex.message || 'Onaylanamadı. Lütfen tekrar deneyin.';
      error.hidden = false;
      submit.disabled = false;
    }
  } },
    el('ul', { class: 'rv-facts' },
      el('li', {}, el('span', {}, 'Hizmet'), el('strong', {}, info.service)),
      el('li', {}, el('span', {}, 'Tarih'), el('strong', {}, fmtDay(info.start))),
      el('li', {}, el('span', {}, 'Saat'), el('strong', {}, `${fmtTime(info.start)} – ${fmtTime(info.end)}`))),
    info.holdUntil ? el('p', { class: 'rv-timer' }, `Onay için son saat: ${fmtTime(info.holdUntil)}`) : null,
    submit, error,
    el('p', { class: 'rv-hint' }, 'Onaylamazsanız yer süre dolunca bekleme listesindeki bir sonraki kişiye verilir.'));

  root.replaceChildren(
    el('header', { class: 'rv-head' }, el('small', {}, info.tenant),
      el('h1', {}, info.firstName ? `${info.firstName}, yer açıldı!` : 'Yer açıldı!'),
      el('p', {}, 'Bekleme listesinde sıra size geldi.')),
    el('div', { class: 'rv-body' }, f));
}

start();
