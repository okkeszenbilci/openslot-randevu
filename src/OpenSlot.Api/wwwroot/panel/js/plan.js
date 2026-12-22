// Randevu sisteminin paketi: Paket sayfası, Bugün ekranındaki kalan gün / sınır bildirimi ve Pro önerisi kutusu.
// Kurallar sunucuda (Plans/PlanRules.cs); buradaki metinler yalnızca bilgilendirir.
import { api, tenantPath } from './api.js';
import { h, busy, toast } from './dom.js';
import { icon } from './icons.js';

export const REQUEST_LABEL = { basic: 'Temel', professional: 'Profesyonel', pro: 'Pro', prosite: 'Pro + Site' };
const dateFmt = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' });
/** "2027-01-14" ya da UTC zaman → "14 Ocak 2027". */
const day = d => dateFmt.format(new Date(d.length === 10 ? `${d}T12:00:00` : d));
const money = v => new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY', maximumFractionDigits: 0 }).format(v);

/** İşletme yeni paketlerden birini kullanıyor mu ya da hangi durumda? Kart vurgusu ve başlık için. */
const currentKey = p => p.plan === 'pro' ? (p.site === 'none' ? 'pro' : 'prosite') : p.isPro ? null : 'free';

/** Paket talebi gönderir ya da geri alır (plan: 'pro' | 'prosite' | 'none'). */
export function planRequestButton(label, plan, cls, onDone) {
  return h('button', { class: cls, type: 'button', onClick: e => busy(e.currentTarget, async () => {
    try {
      await api(tenantPath('/site/request'), { method: 'PUT', body: { plan } });
      toast(plan === 'none' ? 'Paket talebiniz geri alındı.' : `${REQUEST_LABEL[plan]} paket talebiniz alındı; sizinle iletişime geçeceğiz.`, 'success');
      await onDone();
    } catch (ex) { toast(ex.message, 'error'); }
  }) }, label);
}

/** Pro'da açık olan bir bölümün yerine gösterilen kutu. */
export function proNotice(ctx, title, text) {
  return h('section', { class: 'card pro-notice' },
    h('span', { class: 'pro-notice-ic', 'aria-hidden': 'true' }, icon('star')),
    h('div', {}, h('h2', {}, title), h('p', { class: 'muted' }, text)),
    ctx.canEdit ? h('a', { class: 'btn btn-primary', href: '#/paket' }, 'Paketleri gör') : null);
}

/** Bugün ekranının üstündeki bildirim (yalnızca işletme sahibi); söylenecek bir şey yoksa null. */
export function planBanner(ctx) {
  const p = ctx.plan;
  if (!p || !ctx.canEdit) return null;
  const link = h('a', { class: 'label-link', href: '#/paket' }, 'Paketleri gör');
  const box = (cls, strong, ...rest) => h('div', { class: `callout ${cls}`, role: 'status' }, h('strong', {}, strong), ' ', ...rest, ' ', link);
  if (p.plan === 'trial' && p.isPro)
    return box(p.daysLeft <= 3 ? '' : 'callout-info', p.daysLeft === 0 ? 'Pro denemenizin son günü.' : `Pro denemenizin bitmesine ${p.daysLeft} gün var.`,
      'Sonrasında Ücretsiz pakette devam edersiniz; hiçbir kayıt silinmez.');
  if (p.plan === 'legacy' && p.daysLeft <= 30)
    return box('callout-info', `Bugünkü koşullarınız ${day(p.until)} günü bitiyor.`, 'Hiçbir özellik kendiliğinden kapanmaz.');
  if (p.isPro) return null;
  if (p.bookingsThisMonth > p.monthlyLimit)
    return box('', `Bu ay ${p.bookingsThisMonth} randevu aldınız.`,
      `Ücretsiz paket ayda ${p.monthlyLimit} randevu içindir. Müşterileriniz randevu almaya devam edebilir; hiçbir şey durdurulmadı.`);
  if (p.lockedResources)
    return box('', `${p.lockedResources} kaynağınız yeni randevu almıyor.`,
      'Ücretsiz pakette her türden bir kaynak açıktır. Hangisinin açık kalacağını ', h('a', { class: 'label-link', href: '#/kaynaklar' }, 'Kaynaklar'), ' sayfasından seçin.');
  return null;
}

function statusText(p) {
  if (p.plan === 'trial' && p.isPro) return ['Pro denemesi', `${day(p.until)} gününe kadar tüm Pro özellikleri açık. Sonrasında Ücretsiz pakette devam edersiniz; hiçbir kayıt silinmez.`];
  if (p.plan === 'trial') return ['Ücretsiz', 'Pro denemeniz bitti. Kayıtlarınız duruyor, alınmış randevular geçerli.'];
  if (p.plan === 'legacy') return ['Eski koşullar', `Paketlerden önce kaydoldunuz: ${day(p.until)} gününe kadar sınırsız kullanım ve web sitesi için eski fiyatınız geçerli. O gün hiçbir özellik kendiliğinden kapanmaz.`];
  if (p.plan === 'pro') return [p.site === 'none' ? 'Pro' : 'Pro + Site', p.paidUntil ? `Ödenen dönem ${day(p.paidUntil)} günü bitiyor.` : 'Tüm Pro özellikleri açık.'];
  return ['Ücretsiz', `Ayda ${p.monthlyLimit} randevu ve her türden bir kaynak.`];
}

export async function renderPlan(main, ctx) {
  main.append(h('div', { class: 'page-head' }, h('h1', {}, 'Paket')));
  const p = ctx.plan = await api(tenantPath('/plan'));
  const reload = async () => { main.replaceChildren(); await renderPlan(main, ctx); ctx.decorate?.(); };
  const [name, text] = statusText(p);
  const over = !p.isPro && p.bookingsThisMonth > p.monthlyLimit;
  const usage = p.isPro ? `Bu ay ${p.bookingsThisMonth} randevu` : `Bu ay ${p.bookingsThisMonth} / ${p.monthlyLimit} randevu`;

  main.append(h('section', { class: 'card plan-now' },
    h('div', {}, h('p', { class: 'plan-now-kicker' }, 'Paketiniz'), h('h2', {}, name), h('p', { class: 'muted' }, text)),
    h('span', { class: `chip ${over ? 'chip-pending' : 'chip-active'}` }, usage)));
  if (p.requested)
    main.append(h('div', { class: 'callout callout-info', role: 'status' },
      h('strong', {}, `${REQUEST_LABEL[p.requested]} paket talebiniz alındı`), p.requestedAt ? ` (${day(p.requestedAt)}). ` : '. ',
      'Sizinle iletişime geçeceğiz; ödemeden sonra paketiniz açılır. ',
      ctx.canEdit ? planRequestButton('Talebi geri al', 'none', 'btn btn-ghost btn-sm', reload) : null));

  const current = currentKey(p);
  const price = v => v == null ? 'Bilgi alın' : [money(v), h('small', {}, ' + KDV / ay')];
  const card = (key, title, cost, lead, items) => h('li', { class: `plan-card${key === current ? ' is-current' : ''}` },
    h('h3', {}, title), h('p', { class: 'plan-card-price' }, cost), h('p', { class: 'muted' }, lead),
    h('ul', { class: 'plan-card-list' }, items.map(x => h('li', {}, icon('check', 'icon icon-xs'), x))),
    key === current ? h('span', { class: 'chip chip-active' }, 'Şu anki paketiniz')
      : key === 'free' || !ctx.canEdit || p.requested === key ? null
      : planRequestButton(`${title} istiyorum`, key, `btn ${key === 'pro' ? 'btn-primary' : 'btn-ghost'}`, reload));
  main.append(h('ul', { class: 'plan-cards', 'aria-label': 'Paketler' },
    card('free', 'Ücretsiz', money(0), 'Tek başına çalışanlar için.', ['Her türden 1 kaynak (ör. 1 kişi ve 1 oda)', `Ayda ${p.monthlyLimit} randevu`,
      'Online randevu formu, takvim, müşteri listesi', 'E-postayla onay, iptal ve saat değişikliği']),
    card('pro', 'Pro', price(p.prices.pro), 'Birden fazla kişi, oda ya da sahayla çalışanlar için.', ['Sınırsız kaynak ve randevu',
      'E-posta ve SMS hatırlatma', 'Raporlar', 'Seans paketi tanımlama']),
    card('prosite', 'Pro + Site', price(p.prices.proSite), 'Web sitesi de isteyenler için.', ['Pro\'daki her şey', 'Sektörünüze göre hazır web sitesi',
      'Kendi alan adınız (ör. isletmeniz.com)'])),
    h('p', { class: 'hint' }, 'SMS ücreti kendi Netgsm hesabınızdan ödenir; alan adı ücreti fiyata dahil değildir. Ödeme bu panelden alınmaz: talebinizden sonra sizinle iletişime geçeriz. ',
      h('a', { href: '/yasal/mesafeli-satis', target: '_blank', rel: 'noopener' }, 'Ön bilgilendirme ve mesafeli satış sözleşmesi'),
      p.prices.contactEmail ? [' · ', h('a', { href: `mailto:${p.prices.contactEmail}?subject=${encodeURIComponent('OpenSlot paketleri')}` }, 'Soru sorun')] : null));
}
