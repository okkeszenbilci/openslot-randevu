// Site yönetimi (/yonetim) kolaylıkları. JS kapalıyken her şey düz formla çalışır; bu dosya yalnızca kolaylık ekler.
(function () {
  'use strict';
  var $$ = function (sel, root) { return Array.prototype.slice.call((root || document).querySelectorAll(sel)); };

  // Bildirimi kapat
  $$('.flash [data-close]').forEach(function (b) {
    b.addEventListener('click', function () { b.closest('.flash').hidden = true; });
  });

  // Silme onayı
  $$('form[data-confirm]').forEach(function (f) {
    f.addEventListener('submit', function (e) {
      if (!window.confirm(f.getAttribute('data-confirm'))) { e.preventDefault(); }
    });
  });

  // Şifreyi göster / gizle
  $$('[data-reveal]').forEach(function (b) {
    var input = document.getElementById(b.getAttribute('data-reveal'));
    if (!input) { return; }
    b.hidden = false;
    b.addEventListener('click', function () {
      var show = input.type === 'password';
      input.type = show ? 'text' : 'password';
      b.textContent = show ? 'Gizle' : 'Göster';
    });
  });

  // Karakter sayaçları
  var counters = $$('[data-count-for]').map(function (c) {
    var input = document.getElementById(c.getAttribute('data-count-for'));
    if (!input) { return null; }
    var max = parseInt(input.getAttribute('maxlength'), 10) || 0;
    var update = function () {
      var n = Array.from(input.value).length;
      c.textContent = n + '/' + max;
      c.classList.toggle('is-near', max > 0 && n >= max * 0.9);
    };
    input.addEventListener('input', update);
    update();
    return update;
  }).filter(Boolean);

  // Arama sonucu görünümü
  var serp = document.querySelector('#seo-preview .serp-desc');
  var seo = document.getElementById('f-seo_description');
  var tagline = document.getElementById('f-tagline');
  var renderSerp = function () {};
  if (serp && seo) {
    var fallback = serp.getAttribute('data-fallback');
    renderSerp = function () {
      serp.textContent = seo.value.trim() || (tagline && tagline.value.trim()) || fallback;
    };
    seo.addEventListener('input', renderSerp);
    if (tagline) { tagline.addEventListener('input', renderSerp); }
  }

  // Kaydedilmemiş değişiklikler: alttaki çubuk ve sayfadan ayrılırken uyarı
  $$('form[data-dirty]').forEach(function (form) {
    var bar = form.querySelector('.savebar');
    if (!bar) { return; }
    form.classList.add('has-savebar');
    var fields = $$('input, textarea, select', form).filter(function (el) { return el.type !== 'hidden' && el.name; });
    var snapshot = function () {
      return fields.map(function (el) { return (el.type === 'checkbox' || el.type === 'radio') ? String(el.checked) : el.value; }).join('\u0000');
    };
    var initial = snapshot();
    var submitting = false;
    var dirty = false;
    var check = function () {
      dirty = snapshot() !== initial;
      bar.hidden = !dirty;
    };
    form.addEventListener('input', check);
    form.addEventListener('change', check);
    form.addEventListener('reset', function () {
      setTimeout(function () { counters.forEach(function (u) { u(); }); renderSerp(); check(); }, 0);
    });
    form.addEventListener('submit', function () { submitting = true; });
    window.addEventListener('beforeunload', function (e) {
      if (dirty && !submitting) { e.preventDefault(); e.returnValue = ''; }
    });
    // Sunucu hatalı alanlarla geri döndüyse girilen değerler henüz kaydedilmedi: çubuk baştan görünür.
    var firstBad = form.querySelector('.has-error input, .has-error textarea');
    if (firstBad) {
      bar.hidden = false;
      dirty = true;
      firstBad.focus({ preventScroll: true });
      firstBad.scrollIntoView({ block: 'center' });
    }
  });

  // Görsel bırakma alanı
  $$('.dropzone').forEach(function (zone) {
    var input = zone.querySelector('input[type=file]');
    var out = zone.querySelector('.dropzone-file');
    var show = function () {
      var file = input.files && input.files[0];
      out.textContent = '';
      out.hidden = !file;
      if (!file) { return; }
      if (/^image\//.test(file.type)) {
        var img = document.createElement('img');
        img.alt = '';
        img.src = URL.createObjectURL(file);
        out.appendChild(img);
      }
      var name = document.createElement('span');
      name.textContent = file.name + ' · ' + (file.size / 1048576).toFixed(1).replace('.', ',') + ' MB';
      out.appendChild(name);
    };
    input.addEventListener('change', show);
    ['dragenter', 'dragover'].forEach(function (t) {
      zone.addEventListener(t, function (e) { e.preventDefault(); zone.classList.add('is-over'); });
    });
    ['dragleave', 'drop'].forEach(function (t) {
      zone.addEventListener(t, function () { zone.classList.remove('is-over'); });
    });
    zone.addEventListener('drop', function (e) {
      e.preventDefault();
      if (e.dataTransfer && e.dataTransfer.files.length) {
        input.files = e.dataTransfer.files;
        show();
      }
    });
  });

  // Yazı araç çubuğu: seçili satırlara bugünkü işaretleri ekler (## , - , 1. , **kalın**)
  $$('.md-toolbar').forEach(function (bar) {
    var ta = document.getElementById(bar.getAttribute('aria-controls'));
    if (!ta) { return; }
    bar.hidden = false;
    var put = function (start, end, text, selStart, selEnd) {
      ta.focus();
      ta.setSelectionRange(start, end);
      // execCommand geri almayı (Ctrl+Z) korur; desteklenmezse doğrudan yazılır.
      if (!document.execCommand || !document.execCommand('insertText', false, text)) {
        ta.setRangeText(text, start, end, 'end');
      }
      ta.setSelectionRange(selStart, selEnd);
      ta.dispatchEvent(new Event('input', { bubbles: true }));
    };
    bar.addEventListener('click', function (e) {
      var b = e.target.closest('[data-md]');
      if (!b) { return; }
      var kind = b.getAttribute('data-md');
      var v = ta.value, s = ta.selectionStart, en = ta.selectionEnd;
      if (kind === 'bold') {
        var inner = v.slice(s, en) || 'kalın yazı';
        put(s, en, '**' + inner + '**', s + 2, s + 2 + inner.length);
        return;
      }
      var ls = v.lastIndexOf('\n', s - 1) + 1;
      var le = v.indexOf('\n', en);
      if (le === -1) { le = v.length; }
      var n = 0;
      var out = v.slice(ls, le).split('\n').map(function (line) {
        var bare = line.replace(/^(## |- |\d+\. )/, '');
        if (kind === 'h2') { return '## ' + bare; }
        if (kind === 'ul') { return '- ' + bare; }
        n += 1;
        return n + '. ' + bare;
      }).join('\n');
      put(ls, le, out, ls, ls + out.length);
    });
  });
})();
