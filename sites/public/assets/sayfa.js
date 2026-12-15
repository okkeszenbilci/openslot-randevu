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
