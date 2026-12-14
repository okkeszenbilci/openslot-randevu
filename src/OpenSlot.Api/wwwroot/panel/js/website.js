// İşletme sahibinin web sitesi: adresler, siteyi açma ve site yönetimine (/yonetim) geçiş.
import { api, tenantPath } from './api.js';
import { h, replace, errorBox } from './dom.js';
import { icon } from './icons.js';

const external = (href, label, cls) => h('a', { href, target: '_blank', rel: 'noopener', class: cls }, label, ' ↗');

export async function renderWebsite(body) {
  const box = h('div', {}, h('p', { class: 'muted' }, 'Yükleniyor…'));
  body.append(box);
  let site;
  try {
    site = await api(tenantPath('/site/addresses'));
  } catch (ex) {
    const err = errorBox();
    err.show(ex.message);
    replace(box, err.el);
    return;
  }

  if (!site.url) {
    replace(box, h('section', { class: 'card' },
      h('h2', {}, 'Web siteniz'),
      h('p', { class: 'muted' }, 'Web siteniz henüz yayında değil. Platform yöneticisi site adresini ayarladığında burada görünür.')));
    return;
  }

  const addresses = [
    ...(site.subdomain ? [{ display: site.subdomain.host, url: site.subdomain.url, status: 'active', note: 'Kendiliğinden verilen adres' }] : []),
    ...site.domains.map(d => ({ ...d, note: 'Kendi alan adınız' }))
  ];

  replace(box,
    h('section', { class: 'card website-card' },
      h('div', { class: 'website-head' },
        h('span', { class: 'website-icon', 'aria-hidden': 'true' }, icon('globe')),
        h('div', {},
          h('h2', {}, 'Web siteniz yayında'),
          external(site.url, site.url.replace(/^https:\/\//, ''), 'website-url'))),
      h('div', { class: 'toolbar' },
        external(site.url, 'Siteyi aç', 'btn btn-primary'),
        external(site.adminUrl, 'Siteyi düzenle', 'btn btn-ghost')),
      h('ul', { class: 'website-facts' },
        h('li', {}, h('strong', {}, 'Kendiliğinden güncellenir: '),
          'işletme adı, logo ve renk, hizmetler ve fiyatlar, ekip, çalışma saatleri ve iletişim bilgileri bu panelden siteye yansır.'),
        h('li', {}, h('strong', {}, '"Siteyi düzenle" ile: '),
          'slogan, "Hakkımızda" metni, galeri fotoğrafları, Instagram, WhatsApp ve Google açıklaması. Bu panelin e-posta ve şifresiyle girersiniz.'),
        h('li', {}, h('strong', {}, 'Tasarım: '),
          '"Tasarım ve widget" sekmesinde seçtiğiniz sektöre ve renge göre belirlenir.'))),
    h('section', { class: 'card' },
      h('h2', {}, 'Adresler'),
      h('div', { class: 'table-wrap table-flat' }, h('table', { class: 'table' },
        h('thead', {}, h('tr', {}, ['Adres', 'Durum'].map(c => h('th', {}, c)))),
        h('tbody', {}, addresses.map(a => h('tr', {},
          h('td', {}, h('div', { class: 'stack' },
            a.status === 'active' ? external(a.url, a.display, 'label-link') : h('strong', {}, a.display),
            h('small', { class: 'muted' }, a.url === site.url ? `${a.note} · esas adres` : a.note))),
          h('td', {}, a.status === 'active'
            ? h('span', { class: 'chip chip-active' }, a.url === site.url ? 'Yayında' : 'Esas adrese yönlenir')
            : h('span', { class: 'chip chip-pending' }, 'DNS bekleniyor'))))))),
      h('p', { class: 'hint' }, 'Kendi alan adınızı (ör. isletmeniz.com) bağlatmak için platform yöneticisine başvurun.')));
}
