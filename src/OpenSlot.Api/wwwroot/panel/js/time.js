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

// "Bugün" ve "şu an" işletmenin saat diliminde hesaplanır (İŞL-03); panel başka bir dilimden açılsa da
// takvimdeki şu an çizgisi ve geçmiş/gelecek ayrımı sunucuyla aynı olur.
let zoneFormat = null;
let utcFormat = null;

export function setTimeZone(timeZone) {
  try {
    utcFormat = new Intl.DateTimeFormat('tr-TR', { timeZone, day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
  } catch {
    utcFormat = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
  }
  try {
    zoneFormat = new Intl.DateTimeFormat('en-CA', {
      timeZone, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', hourCycle: 'h23'
    });
  } catch {
    zoneFormat = null; // tanınmayan dilim: tarayıcı saati
  }
}

function nowParts() {
  if (!zoneFormat) {
    const n = new Date();
    return { date: `${n.getFullYear()}-${pad(n.getMonth() + 1)}-${pad(n.getDate())}`, min: n.getHours() * 60 + n.getMinutes() };
  }
  const p = Object.fromEntries(zoneFormat.formatToParts(new Date()).map(x => [x.type, x.value]));
  return { date: `${p.year}-${p.month}-${p.day}`, min: Number(p.hour) * 60 + Number(p.minute) };
}

export const today = () => nowParts().date;
export const nowMinutes = () => nowParts().min;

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

/** İşletme saatine göre başlangıç geçmişte mi? */
export function isPast(localDateTime) {
  const p = parseLocal(localDateTime);
  const t = today();
  return p.date < t || (p.date === t && p.min <= nowMinutes());
}

/**
 * Sunucunun UTC zaman damgası (kayıt/gönderim zamanı) → işletme saatinde "7 Ara 2026 09:30".
 * Sunucu "Z" eki olmadan gönderebilir; eklenmezse tarayıcı yerel saat sanar.
 */
export function fmtUtc(s) {
  if (!s) return '—';
  const d = new Date(/[zZ]|[+-]\d\d:\d\d$/.test(s) ? s : `${s}Z`);
  return (utcFormat ?? new Intl.DateTimeFormat('tr-TR', { dateStyle: 'medium', timeStyle: 'short' })).format(d);
}
