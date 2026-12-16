// İşletme sitesi sayfalarının küçük betiği.
// Hizmet ve ekip sayfaları: "Önümüzdeki boş saatler" kartında bir saate tıklayınca randevu formu o günle açılır.
document.addEventListener('click', (e) => {
  const link = e.target instanceof Element ? e.target.closest('a[data-date]') : null;
  const form = link && document.querySelector('openslot-booking');
  if (form) form.setAttribute('date', link.dataset.date);
});

// İletişim düğmesi: dışarı tıklayınca, Esc'e basınca ya da bir seçenek seçilince kapanır.
const fab = document.querySelector('.fab');
if (fab) {
  document.addEventListener('click', (e) => {
    if (!fab.open) return;
    if (!fab.contains(e.target) || (e.target instanceof Element && e.target.closest('.fab-item'))) fab.open = false;
  });
  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && fab.open) { fab.open = false; fab.querySelector('summary').focus(); }
  });
}

// Mobil randevu düğmesi: randevu bölümü ekrandayken gizlenir (formun üstüne binmesin).
const booking = document.getElementById('randevu');
const dock = document.querySelector('.dock');
if (booking && dock && 'IntersectionObserver' in window) {
  new IntersectionObserver(([en]) => dock.classList.toggle('at-booking', en.isIntersecting), { threshold: 0.15 }).observe(booking);
}

const calm = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

// Üst bölüm: sayfa kayınca hafif gölge.
const header = document.querySelector('.site-header');
if (header) {
  const onScroll = () => header.classList.toggle('scrolled', window.scrollY > 8);
  onScroll();
  window.addEventListener('scroll', onScroll, { passive: true });
}

// Kaydırınca belirme: yalnızca ilk açılışta ekranın altında kalan öğelere uygulanır (üstteki içerik yanıp sönmesin).
if (!calm && 'IntersectionObserver' in window) {
  const sel = ['.section-head', '.card-service', '.rows li', '.menu li', '.menu-photo', '.about-statement', '.about-collage',
    '.about-text > *', '.tile', '.member', '.post-card', '.faq details', '.contact-panel', '.booking-grid > *', '.gallery li',
    '.page-main > *', '.side-card'].join(',');
  const io = new IntersectionObserver((entries) => {
    for (const en of entries) if (en.isIntersecting) { en.target.classList.add('in'); io.unobserve(en.target); }
  }, { rootMargin: '0px 0px -8% 0px', threshold: 0.08 });
  const fold = window.innerHeight;
  document.querySelectorAll(sel).forEach((el) => {
    if (el.getBoundingClientRect().top < fold) return;
    const sibs = el.parentElement ? [...el.parentElement.children] : [el];
    el.style.setProperty('--d', String(Math.min(sibs.indexOf(el), 5)));
    el.classList.add('rv');
    io.observe(el);
  });

  // Rakamlar: göründüğünde sıfırdan sayar.
  const counter = new IntersectionObserver((entries) => {
    for (const en of entries) {
      if (!en.isIntersecting) continue;
      const el = en.target; const to = Number(el.dataset.count); counter.unobserve(el);
      const t0 = performance.now(); const dur = 1100;
      const step = (t) => { const k = Math.min(1, (t - t0) / dur); el.textContent = String(Math.round(to * (1 - Math.pow(1 - k, 3)))); if (k < 1) requestAnimationFrame(step); };
      requestAnimationFrame(step);
    }
  }, { threshold: 0.6 });
  document.querySelectorAll('[data-count]').forEach((el) => counter.observe(el));
}

// Hizmet satırları: fare üzerindeyken yanında fotoğraf (yalnızca fareli geniş ekranda).
const rows = document.querySelector('.rows');
if (rows && !calm && window.matchMedia('(hover: hover) and (min-width: 981px)').matches) {
  const box = document.createElement('div'); box.className = 'row-preview'; box.setAttribute('aria-hidden', 'true');
  const img = document.createElement('img'); img.alt = ''; box.appendChild(img); document.body.appendChild(box);
  rows.addEventListener('mousemove', (e) => {
    const li = e.target instanceof Element ? e.target.closest('li[data-img]') : null;
    if (!li) { box.classList.remove('on'); return; }
    if (img.getAttribute('src') !== li.dataset.img) img.src = li.dataset.img;
    box.style.setProperty('--x', `${e.clientX + 28}px`);
    box.style.setProperty('--y', `${e.clientY - box.offsetHeight / 2}px`);
    box.classList.add('on');
  });
  rows.addEventListener('mouseleave', () => box.classList.remove('on'));
}

// Alt bölümdeki büyük işletme adı: uzun adlarda satıra sığacak kadar küçülür.
const mark = document.querySelector('.footer-mark');
if (mark) {
  const fit = () => {
    mark.style.fontSize = '';
    const over = mark.scrollWidth / mark.clientWidth;
    if (over > 1) mark.style.fontSize = `${parseFloat(getComputedStyle(mark).fontSize) / over * 0.98}px`;
  };
  fit();
  document.fonts?.ready.then(fit);
  window.addEventListener('resize', fit, { passive: true });
}

// Önizleme çubuğu varsa sahne açılışı ekranın kalanını kaplar (alt şerit görünür kalsın).
const pv = document.querySelector('.preview-bar');
if (pv) {
  const setPv = () => document.documentElement.style.setProperty('--pv-h', `${pv.offsetHeight}px`);
  setPv();
  window.addEventListener('resize', setPv, { passive: true });
}
