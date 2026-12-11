// OpenSlot · Swagger UI küçük Türkçeleştirmeler (Program.cs → InjectJavascript).
// Swagger UI React ile çizildiği için öğeler geldikçe güncellenir.
(function () {
  function apply() {
    var input = document.querySelector('.operation-filter-input');
    if (input && input.placeholder !== 'Bölüm ara…') {
      input.placeholder = 'Bölüm ara…';
      input.setAttribute('aria-label', 'Bölüm ara');
    }
  }
  new MutationObserver(apply).observe(document.documentElement, { childList: true, subtree: true });
  apply();
})();
