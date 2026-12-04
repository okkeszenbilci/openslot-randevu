// Tarih/saat yardımcıları. API saatleri işletmenin yerel "duvar saati" olarak, saat dilimi olmadan
// gönderir ("2026-12-08T09:00:00"). Tarayıcının saat dilimi kaymasın diye bunlar Date'e çevrilmeden,
// "YYYY-MM-DD" + gün içi dakika olarak işlenir.

export const pad = n => String(n).padStart(2, '0');

/** "2026-12-08T09:30:00" → { date: "2026-12-08", min: 570 } */
export function parseLocal(s) {
  const [date, time = '00:00:00'] = s.split('T');
  const [hh, mm] = time.split(':').map(Number);
  return { date, min: hh * 60 + mm };
}

export const toLocal = (date, min) => `${date}T${pad(Math.floor(min / 60))}:${pad(min % 60)}:00`;
export const fmtTime = min => `${pad(Math.floor(min / 60))}:${pad(min % 60)}`;

/** "09:30:00" veya "09:30" → 570 */
export function timeToMin(t) {
  const [hh, mm] = t.split(':').map(Number);
  return hh * 60 + mm;
}

function utc(date) {
  const [y, m, d] = date.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d));
}

export const addDays = (date, n) => {
  const d = utc(date);
  d.setUTCDate(d.getUTCDate() + n);
  return d.toISOString().slice(0, 10);
};

/** 0 = Pazar … 6 = Cumartesi (API'deki DayOfWeek ile aynı). */
export const dayOfWeek = date => utc(date).getUTCDay();

/** Haftanın Pazartesi'si. */
export const weekStart = date => addDays(date, -((dayOfWeek(date) + 6) % 7));

export function today() {
  const n = new Date();
  return `${n.getFullYear()}-${pad(n.getMonth() + 1)}-${pad(n.getDate())}`;
}

export function nowMinutes() {
  const n = new Date();
  return n.getHours() * 60 + n.getMinutes();
}

export const DAY_NAMES = ['Pazar', 'Pazartesi', 'Salı', 'Çarşamba', 'Perşembe', 'Cuma', 'Cumartesi'];
export const DAY_SHORT = ['Paz', 'Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt'];
const MONTHS = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];

/** API'nin DayOfWeek adı ("Monday") → 0..6 */
const EN_DAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
export const dayIndex = v => typeof v === 'number' ? v : EN_DAYS.indexOf(v);

/** "8 Aralık 2026 Salı" */
export function fmtDate(date, { weekday = true, year = true } = {}) {
  const [y, m, d] = date.split('-').map(Number);
  return `${d} ${MONTHS[m - 1]}${year ? ` ${y}` : ''}${weekday ? ` ${DAY_NAMES[dayOfWeek(date)]}` : ''}`;
}

export function fmtDateTime(s) {
  const p = parseLocal(s);
  return `${fmtDate(p.date, { weekday: false })} ${fmtTime(p.min)}`;
}

/** Yerel saat başlangıcı geçmişte mi? (Tarayıcı saatiyle; işletmeyle aynı saat dilimi varsayılır.) */
export function isPast(localDateTime) {
  const p = parseLocal(localDateTime);
  const t = today();
  return p.date < t || (p.date === t && p.min <= nowMinutes());
}
