// Hizmet ve ekip sayfaları: "Önümüzdeki boş saatler" kartında bir saate tıklayınca randevu formu o günle açılır.
document.addEventListener('click', (e) => {
  const link = e.target instanceof Element ? e.target.closest('a[data-date]') : null;
  const form = link && document.querySelector('openslot-booking');
  if (form) form.setAttribute('date', link.dataset.date);
});
