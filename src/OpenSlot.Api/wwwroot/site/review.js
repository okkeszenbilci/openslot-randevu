// DEĞ-01: randevu sonrası değerlendirme. Anahtar adresin # kısmındadır (sunucu loglarına ve Referer'a düşmez).
const root = document.querySelector('[data-root]');
const token = decodeURIComponent(location.hash.slice(1));
const LABELS = ['', 'Hiç memnun kalmadım', 'Pek memnun kalmadım', 'İdare eder', 'Memnun kaldım', 'Çok memnun kaldım'];
const MONTHS = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];

function el(tag, attrs = {}, ...children) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) {
    if (k.startsWith('on')) e.addEventListener(k.slice(2).toLowerCase(), v);
    else if (v != null && v !== false) e.setAttribute(k, v === true ? '' : v);
  }
  for (const c of children.flat()) if (c != null) e.append(c);
  return e;
}

const fmt = s => {
  const [d, t] = s.split('T');
  const [y, m, day] = d.split('-').map(Number);
  return `${day} ${MONTHS[m - 1]} ${y} · ${t.slice(0, 5)}`;
};

function done(icon, title, text) {
  root.replaceChildren(el('div', { class: 'rv-done' }, el('div', { class: 'rv-big', 'aria-hidden': 'true' }, icon),
    el('h1', {}, title), el('p', {}, text)));
}

async function start() {
  if (!/^([A-Za-z0-9_-]{43}|[A-Za-z0-9]{12})$/.test(token)) return done('🔗', 'Bağlantı geçersiz', 'Lütfen size gönderilen bağlantıyı eksiksiz açın.');
  let info;
  try {
    const res = await fetch(`/api/reviews/${encodeURIComponent(token)}`, { headers: { Accept: 'application/json' } });
    if (res.status === 404) return done('🔗', 'Bağlantı geçersiz', 'Bu değerlendirme bağlantısı bulunamadı.');
    if (!res.ok) throw new Error();
    info = await res.json();
  } catch {
    return done('⚠️', 'Bir sorun oluştu', 'Sayfa yüklenemedi. Lütfen biraz sonra tekrar deneyin.');
  }
  if (/^#[0-9a-f]{6}$/i.test(info.primaryColor ?? '')) document.documentElement.style.setProperty('--brand', info.primaryColor);
  document.title = `${info.tenant} · Değerlendirme`;
  if (info.reviewed) return done('💛', 'Teşekkürler!', `Bu randevuyu zaten değerlendirdiniz (${info.rating} yıldız).`);
  if (info.notYet) return done('⏳', 'Randevunuz henüz bitmedi', 'Randevunuz tamamlandıktan sonra bu bağlantıdan değerlendirebilirsiniz.');
  if (!info.open) return done('⌛', 'Süre doldu', 'Bu randevu için değerlendirme süresi geçti.');
  form(info);
}

function form(info) {
  let rating = 0;
  const label = el('p', { class: 'rv-label' }, 'Yıldıza dokunarak puan verin');
  const stars = [1, 2, 3, 4, 5].map(n => el('button', {
    class: 'rv-star', type: 'button', role: 'radio', 'aria-checked': 'false', 'aria-label': `${n} yıldız — ${LABELS[n]}`,
    onClick: () => set(n), onMouseenter: () => paint(n), onMouseleave: () => paint(rating)
  }, '★'));
  const comment = el('textarea', { maxlength: 1000, placeholder: 'Neleri beğendiniz, neyi daha iyi yapabiliriz? (isteğe bağlı)', 'aria-label': 'Yorumunuz' });
  const submit = el('button', { class: 'rv-btn', type: 'submit', disabled: true }, 'Gönder');
  const error = el('p', { class: 'rv-error', role: 'alert', hidden: true });

  function paint(n) { stars.forEach((s, i) => s.classList.toggle('is-on', i < n)); label.textContent = n ? LABELS[n] : 'Yıldıza dokunarak puan verin'; }
  function set(n) {
    rating = n;
    stars.forEach((s, i) => s.setAttribute('aria-checked', String(i === n - 1)));
    paint(n);
    submit.disabled = false;
  }

  const f = el('form', { onSubmit: async e => {
    e.preventDefault();
    if (!rating) return;
    submit.disabled = true;
    error.hidden = true;
    try {
      const res = await fetch(`/api/reviews/${encodeURIComponent(token)}`, {
        method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
        body: JSON.stringify({ rating, comment: comment.value.trim() || null })
      });
      const data = await res.json().catch(() => ({}));
      if (!res.ok && data.code !== 'already_reviewed') throw new Error(data.error || 'Gönderilemedi.');
      done('💛', 'Teşekkür ederiz!', `Değerlendirmeniz ${info.tenant} ekibine iletildi.`);
    } catch (ex) {
      error.textContent = ex.message || 'Gönderilemedi. Lütfen tekrar deneyin.';
      error.hidden = false;
      submit.disabled = false;
    }
  } },
    el('p', { class: 'rv-q' }, 'Deneyiminizi nasıl değerlendirirsiniz?'),
    el('div', { class: 'rv-stars', role: 'radiogroup', 'aria-label': 'Puan' }, stars),
    label, comment,
    el('p', { class: 'rv-hint' }, 'Yorumunuz yalnızca işletme tarafından görülür.'),
    submit, error);

  root.replaceChildren(
    el('header', { class: 'rv-head' }, el('small', {}, info.tenant),
      el('h1', {}, info.firstName ? `${info.firstName}, randevunuz nasıldı?` : 'Randevunuz nasıldı?'),
      el('p', {}, `${info.service} · ${fmt(info.start)}`)),
    el('div', { class: 'rv-body' }, f));
}

start();
