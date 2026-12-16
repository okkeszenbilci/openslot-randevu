// Önizleme vitrini: sektör grubu süzgeci. JS yoksa süzgeç gizli kalır ve tüm tasarımlar görünür.
(() => {
  const bar = document.querySelector('.pv-filter');
  const cards = document.querySelectorAll('.pv-grid > .pv-card');
  if (!bar || !cards.length) return;
  bar.hidden = false;
  bar.addEventListener('click', (e) => {
    const btn = e.target.closest('button[data-group]');
    if (!btn) return;
    const g = btn.dataset.group;
    bar.querySelectorAll('button').forEach((b) => b.setAttribute('aria-pressed', String(b === btn)));
    cards.forEach((c) => { c.hidden = g !== '' && c.dataset.group !== '*' && c.dataset.group !== g; });
  });
})();
