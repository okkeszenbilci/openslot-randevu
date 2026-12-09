// Panel tanıtım turu: yeni kaydolan işletme ilk girişte menüyü adım adım tanır.
// Bitirilince ya da atlanınca sunucuya kaydedilir; menünün altındaki "?" düğmesiyle istenince yeniden açılır.
import { api, getSession, setSession } from './api.js';
import { h, css } from './dom.js';
import { icon } from './icons.js';

const nav = route => `.sidebar .nav a[data-route="${route}"]`;

function buildSteps(ctx) {
  const s = ctx.session;
  const first = s.user.name.trim().split(/\s+/)[0] || '';
  const edit = ctx.canEdit;
  const empty = !ctx.resources.length || !ctx.services.length;
  return [
    { icon: 'modern', title: `Hoş geldiniz${first ? `, ${first}` : ''}!`,
      text: [`${s.tenant.name} paneliniz hazır. Bir dakikalık bu turda hangi bölümde ne yapabileceğinizi gösterelim.`,
        edit ? null : 'Personel hesabıyla kayıtları görebilir, rezervasyonlarla çalışabilirsiniz; işletme ayarlarını sahibi değiştirir.'] },
    { target: nav('bugun'), title: 'Bugün', text: ['Güne buradan başlayın: bugünkü rezervasyonlar, doluluk ve bekleyen işler tek bakışta. Telefonla gelen rezervasyonu da buradan hızlıca eklersiniz.'] },
    { target: nav('takvim'), title: 'Takvim', text: ['Gün ve hafta görünümünde kaynaklarınızın dolu ve boş saatlerini görün. Boş bir alana tıklayarak o saate rezervasyon ekleyebilirsiniz.'] },
    { target: nav('rezervasyonlar'), title: 'Rezervasyonlar', text: ['Tüm rezervasyonları tarih, durum ve müşteriye göre süzün; onaylayın, iptal edin. Dolu saatler için bekleme listesi de burada.'] },
    { target: nav('musteriler'), title: 'Müşteriler', text: ['Rezervasyon yapan herkes burada: iletişim bilgileri ve geçmişi. Gelmeyen ya da sorun çıkaran müşteriyi engelleyebilirsiniz.'] },
    { target: nav('raporlar'), title: 'Raporlar', text: ['Seçtiğiniz dönem için kaynak ve gün bazında doluluk, iptal oranları. Raporları dışa aktarabilirsiniz.'] },
    { target: nav('kaynaklar'), title: 'Kaynaklar', text: ['Rezervasyonu yapılan her şey bir kaynaktır: personel, oda, saha, koltuk… Çalışma saatlerini ve kapalı dönemleri burada tanımlarsınız.',
        empty ? 'Önce buradan başlayın: rezervasyon alabilmek için en az bir kaynak gerekir.' : 'Seçtiğiniz şablonla hazır kaynaklar geldi; adlarını ve saatlerini kendinize göre düzenleyin.'] },
    { target: nav('hizmetler'), title: 'Hizmetler', text: ['Müşterinin seçeceği hizmetler: süresi, fiyatı ve hangi kaynaklarda verildiği. Widget\'ta müşteriler bu listeyi görür.'] },
    { target: nav('ayarlar'), title: 'Ayarlar', text: ['İşletme bilgileri ve çalışma kuralları, panel ve widget tasarımı, bildirimler, kullanıcılar ve KVKK.',
        edit ? '"Tasarım ve widget" sekmesindeki kodu sitenize eklediğinizde müşterileriniz doğrudan sitenizden rezervasyon yapar.' : null] },
    { target: '.sidebar .tour-help', title: 'Bu turu yeniden açın', text: ['Takıldığınızda menünün altındaki bu düğmeyle turu istediğiniz zaman yeniden başlatabilirsiniz.'] },
    { icon: 'check', title: 'Hazırsınız!', final: true, text: ['Önerilen ilk adımlar:'],
      todo: edit ? ['Kaynak ve hizmetlerinizi kontrol edin', 'Ayarlar › Tasarım ve widget\'tan kodu sitenize ekleyin', 'Takvimden bir deneme rezervasyonu yapın']
        : ['Bugün sayfasından günün rezervasyonlarına bakın', 'Takvimde boş saatleri inceleyin'] }
  ];
}

let active = null;

/** İlk girişte (tur hiç bitirilmemişse) kendiliğinden açar. Yalnızca işletme kullanıcıları için. */
export function maybeStartTour(ctx) {
  const u = ctx.session?.user;
  if (!u || u.role === 'PlatformAdmin' || u.onboardedAt) return;
  setTimeout(() => startTour(ctx), 400);
}

export function startTour(ctx) {
  active?.close(false);
  const steps = buildSteps(ctx);
  const mobile = () => matchMedia('(max-width: 900px)').matches;
  let i = 0, settle;
  const opener = document.activeElement;

  const spot = h('div', { class: 'tour-spot', 'aria-hidden': 'true' });
  const shade = h('div', { class: 'tour-shade', 'aria-hidden': 'true' });
  const count = h('span', { class: 'tour-count' });
  const dots = h('div', { class: 'tour-dots', 'aria-hidden': 'true' }, steps.map(() => h('i')));
  const badge = h('span', { class: 'tour-badge', 'aria-hidden': 'true' });
  const title = h('h2', { class: 'tour-title', id: 'tour-title' });
  const body = h('div', { class: 'tour-body', id: 'tour-body' });
  const skip = h('button', { class: 'tour-skip', type: 'button', onClick: () => close(true) }, 'Turu geç');
  const prev = h('button', { class: 'btn btn-ghost btn-sm', type: 'button', onClick: () => show(i - 1) }, 'Geri');
  const next = h('button', { class: 'btn btn-primary btn-sm', type: 'button', onClick: () => i === steps.length - 1 ? close(true) : show(i + 1) });
  const pop = h('div', { class: 'tour-pop', role: 'dialog', 'aria-modal': 'true', 'aria-labelledby': 'tour-title', 'aria-describedby': 'tour-body' },
    h('div', { class: 'tour-top' }, badge, count, skip),
    title, body,
    h('div', { class: 'tour-foot' }, dots, h('div', { class: 'tour-btns' }, prev, next)));
  const layer = h('div', { class: 'tour' }, shade, spot, pop);
  document.body.append(layer);
  document.body.classList.add('tour-open');
  requestAnimationFrame(() => layer.classList.add('is-in'));

  function show(n) {
    i = Math.max(0, Math.min(steps.length - 1, n));
    const st = steps[i];
    count.textContent = `${i + 1} / ${steps.length}`;
    [...dots.children].forEach((d, j) => d.className = j === i ? 'is-on' : j < i ? 'is-done' : '');
    title.textContent = st.title;
    body.replaceChildren(...st.text.filter(Boolean).map(t => h('p', {}, t)),
      st.todo ? h('ol', { class: 'tour-todo' }, st.todo.map(t => h('li', {}, t))) : '');
    badge.replaceChildren(icon(st.icon ?? 'arrow'));
    badge.hidden = !!st.target;
    prev.hidden = i === 0;
    skip.hidden = !!st.final;
    next.replaceChildren(i === 0 ? 'Turu başlat' : st.final ? 'Panele başla' : 'İleri', st.final ? '' : icon('arrow', 'icon icon-sm'));
    // Mobilde hedefler çekmecedeki menüde: hedefli adımlarda çekmece açık tutulur.
    if (mobile()) document.body.classList.toggle('nav-open', !!st.target);
    place();
    // Çekmece kayarak açılır: animasyon bitince hedefin son konumuna göre yeniden yerleştir.
    clearTimeout(settle); settle = setTimeout(place, 320);
    next.focus({ preventScroll: true });
  }

  function place() {
    const st = steps[i];
    const el = st.target && document.querySelector(st.target);
    const r = el?.getBoundingClientRect();
    const visible = r && r.width > 0 && r.height > 0;
    layer.classList.toggle('is-center', !visible);
    if (!visible) { spot.hidden = true; css(pop, { left: '', top: '' }); return; }
    el.scrollIntoView({ block: 'nearest' });
    const pad = 6;
    spot.hidden = false;
    css(spot, { left: `${r.left - pad}px`, top: `${r.top - pad}px`, width: `${r.width + pad * 2}px`, height: `${r.height + pad * 2}px` });
    if (mobile()) { css(pop, { left: '', top: '' }); layer.classList.add('is-bottom'); return; }
    layer.classList.remove('is-bottom');
    const pw = pop.offsetWidth, ph = pop.offsetHeight;
    const left = Math.min(r.right + 22, innerWidth - pw - 16);
    const top = Math.max(16, Math.min(r.top + r.height / 2 - 40, innerHeight - ph - 16));
    css(pop, { left: `${left}px`, top: `${top}px`, '--arrow-y': `${Math.max(18, Math.min(ph - 18, r.top + r.height / 2 - top))}px` });
  }

  function onKey(e) {
    if (e.key === 'Escape') { e.preventDefault(); close(true); }
    else if (e.key === 'ArrowRight' && i < steps.length - 1) show(i + 1);
    else if (e.key === 'ArrowLeft' && i > 0) show(i - 1);
    else if (e.key === 'Tab') {
      // Odak turun içinde kalsın.
      const f = [...pop.querySelectorAll('button:not([hidden])')];
      const k = f.indexOf(document.activeElement);
      if (e.shiftKey && k <= 0) { e.preventDefault(); f.at(-1).focus(); }
      else if (!e.shiftKey && k === f.length - 1) { e.preventDefault(); f[0].focus(); }
    }
  }
  document.addEventListener('keydown', onKey, true);
  addEventListener('resize', place);

  function close(save) {
    clearTimeout(settle);
    document.removeEventListener('keydown', onKey, true);
    removeEventListener('resize', place);
    document.body.classList.remove('tour-open', 'nav-open');
    layer.remove();
    active = null;
    if (save) {
      const s = getSession();
      if (s?.user && !s.user.onboardedAt) {
        s.user.onboardedAt = new Date().toISOString();
        setSession(s);
        api('/api/auth/onboarding', { method: 'POST' }).catch(() => {});
      }
    }
    if (opener?.isConnected) opener.focus({ preventScroll: true });
  }

  active = { close };
  show(0);
}
