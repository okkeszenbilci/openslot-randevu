// İşletme sahibinin web sitesi: adresler, paket, kendi alan adı (Pro + Site; eski koşullarda Profesyonel), siteyi açma ve site yönetimine (/yonetim) geçiş.
import { api, tenantPath } from './api.js';
import { h, replace, errorBox, busy, toast, confirmButton } from './dom.js';
import { icon } from './icons.js';
import { dnsHelp, openAddDomain } from './domains-ui.js';
import { REQUEST_LABEL } from './plan.js';

const external = (href, label, cls) => h('a', { href, target: '_blank', rel: 'noopener', class: cls }, label, ' ↗');

export async function renderWebsite(body) {
  const box = h('div', {}, h('p', { class: 'muted' }, 'Yükleniyor…'));
  body.append(box);
  const reload = async () => {
    let site;
    try {
      site = await api(tenantPath('/site/addresses'));
    } catch (ex) {
      const err = errorBox();
      err.show(ex.message);
      replace(box, err.el);
      return;
    }
    replace(box, ...view(site, reload));
  };
  await reload();
}

function view(site, reload) {
  if (site.plan === 'none') return [closed(site, reload)];
  if (!site.url) {
    return [h('section', { class: 'card' },
      h('h2', {}, 'Web siteniz'),
      h('p', { class: 'muted' }, 'Web siteniz henüz yayında değil. Platform yöneticisi site adresini ayarladığında burada görünür.'))];
  }
  return [overview(site), addresses(site, reload)];
}

function overview(site) {
  return h('section', { class: 'card website-card' },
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
        '"Tasarım ve widget" sekmesinde seçtiğiniz sektöre ve renge göre belirlenir.',
        site.previewUrl ? [' ', external(site.previewUrl, 'Sektör tasarımlarını önizleyin')] : null)));
}

/** Site kapalı: paket satın alınınca platform yöneticisi açar (ödeme sistem dışında). */
const dateFmt = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' });

/** Paket talebi gönderir ya da geri alır (plan: 'prosite', eski koşullarda 'basic' | 'professional'; 'none' geri alır). */
function requestButton(label, plan, cls, reload, done) {
  return h('button', { class: cls, type: 'button', onClick: e => busy(e.currentTarget, async () => {
    try {
      await api(tenantPath('/site/request'), { method: 'PUT', body: { plan } });
      toast(done, 'success');
      reload();
    } catch (ex) { toast(ex.message, 'error'); }
  }) }, label);
}

/** Bekleyen talep: ne istendiği, ne zaman ve geri alma. */
function requestStatus(site, reload) {
  return h('div', { class: 'callout', role: 'status' },
    h('strong', {}, `${REQUEST_LABEL[site.requested]} paket talebiniz alındı`),
    site.requestedAt ? ` (${dateFmt.format(new Date(site.requestedAt))}). ` : '. ',
    'Sizinle iletişime geçeceğiz; ödemeden sonra paketiniz açılır ve bu sekmede görünür. ',
    requestButton('Talebi geri al', 'none', 'btn btn-ghost btn-sm', reload, 'Paket talebiniz geri alındı.'));
}

function closed(site, reload) {
  const money = v => v == null ? 'Bilgi alın'
    : `${new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY', maximumFractionDigits: 0 }).format(v)} / ay`;
  const { basic, professional, proSite, contactEmail } = site.prices ?? {};
  const asked = label => `${label} paket talebiniz alındı; sizinle iletişime geçeceğiz.`;
  const contact = site.requested ? null : !site.legacy ? requestButton('Pro + Site istiyorum', 'prosite', 'btn btn-primary', reload, asked('Pro + Site')) : [
    requestButton('Temel paketi istiyorum', 'basic', 'btn btn-primary', reload, asked('Temel')),
    requestButton('Profesyonel paketi istiyorum', 'professional', 'btn btn-ghost', reload, asked('Profesyonel'))];
  const mail = contactEmail
    ? h('a', { class: 'btn btn-ghost', href: `mailto:${contactEmail}?subject=${encodeURIComponent('OpenSlot web sitesi paketi')}` }, 'Soru sorun')
    : null;
  return h('section', { class: 'card website-card' },
    h('div', { class: 'website-head' },
      h('span', { class: 'website-icon', 'aria-hidden': 'true' }, icon('globe')),
      h('div', {},
        h('h2', {}, 'Web siteniz henüz açık değil'),
        h('p', { class: 'muted' }, site.legacy ? 'Sektörünüze göre hazırlanmış bir web sitesi, paketlerden birini aldığınızda açılır.' : 'Sektörünüze göre hazırlanmış web sitesi Pro + Site paketiyle açılır.'))),
    site.requested ? requestStatus(site, reload) : null,
    h('div', { class: 'toolbar' },
      contact,
      site.previewUrl ? external(site.previewUrl, 'Sektör tasarımlarını önizleyin', 'btn btn-ghost') : null,
      mail),
    h('ul', { class: 'website-facts' },
      site.legacy ? [
        h('li', {}, h('strong', {}, `Temel · ${money(basic)}: `),
          'size verilen alt alan adında hazır site; hizmetler, fiyatlar, ekip ve saatler bu panelden kendiliğinden gelir, sayfada online randevu vardır.'),
        h('li', {}, h('strong', {}, `Profesyonel · ${money(professional)}: `),
          'Temel paketteki her şey, ayrıca kendi alan adınız (ör. isletmeniz.com) ve sertifikası.')
      ] : h('li', {}, h('strong', {}, `Pro + Site · ${proSite == null ? 'Bilgi alın' : money(proSite).replace(' / ay', ' + KDV / ay')}: `),
        'Pro\'daki her şey ve hazır site; hizmetler, fiyatlar, ekip ve saatler bu panelden kendiliğinden gelir. İsterseniz kendi alan adınızda (ör. isletmeniz.com) açılır.'),
      h('li', {}, h('strong', {}, 'Nasıl açılır: '),
        'ödeme bu panelden alınmaz. Paketi istediğinizde talebiniz bize iletilir; ödemeden sonra siteniz açılır, bu sekmede adresiniz ve "Siteyi aç" görünür.')));
}

function addresses(site, reload) {
  const pro = site.plan === 'professional';
  const proName = site.legacy ? 'Profesyonel' : 'Pro + Site';
  const full = site.domains.length >= site.setup.maxDomains;
  const add = pro ? h('button', { class: 'btn btn-primary btn-sm', type: 'button', disabled: full,
    title: full ? `En fazla ${site.setup.maxDomains} alan adı eklenebilir` : '',
    onClick: () => openAddDomain({ title: 'Kendi alan adınızı ekleyin', postUrl: tenantPath('/site/domains'), setup: site.setup, reload, owner: true }) },
    icon('plus', 'icon icon-sm'), 'Alan adı ekle')
    : site.requested ? null
    : requestButton(`Kendi alan adımı istiyorum (${proName})`, site.legacy ? 'professional' : 'prosite', 'btn btn-ghost btn-sm', reload,
      `${proName} paket talebiniz alındı; sizinle iletişime geçeceğiz.`);

  const rows = [
    ...(site.subdomain ? [row(site, { display: site.subdomain.host, url: site.subdomain.url, status: 'active' }, 'Kendiliğinden verilen adres', null)] : []),
    ...site.domains.map(d => row(site, d, 'Kendi alan adınız', domainActions(d, reload)))
  ];

  return h('section', { class: 'card' },
    h('div', { class: 'card-title-row' },
      h('div', { class: 'toolbar' },
        h('h2', { class: 'card-title' }, 'Adresler'),
        h('span', { class: `chip ${pro ? 'chip-active' : 'chip-inactive'}` }, `${pro ? proName : 'Temel'} paket`),
        site.paidUntil ? h('span', { class: 'muted small' }, `Ödenen dönem bitişi: ${dateFmt.format(new Date(`${site.paidUntil}T12:00:00`))}`) : null),
      add),
    h('div', { class: 'table-wrap table-flat' }, h('table', { class: 'table' },
      h('thead', {}, h('tr', {}, ['Adres', 'Durum', ''].map(c => h('th', {}, c)))),
      h('tbody', {}, rows))),
    pro
      ? dnsHelp(site.setup, null, { owner: true })
      : site.requested ? requestStatus(site, reload)
      : h('div', { class: 'callout' },
        h('strong', {}, 'Kendi alan adınızı mı kullanmak istiyorsunuz? '),
        `Siteniz isletmeniz.com gibi kendi adresinizde de açılabilir (${proName} paket). Yukarıdaki düğmeyle isteyin; sizinle iletişime geçeriz.`));
}

function row(site, a, note, actions) {
  const primary = a.url === site.url;
  return h('tr', {},
    h('td', {}, h('div', { class: 'stack' },
      a.status === 'active' ? external(a.url, a.display, 'label-link') : h('strong', {}, a.display),
      h('small', { class: 'muted' }, primary ? `${note} · esas adres` : note),
      a.status !== 'active' && a.lastError ? h('small', { class: 'text-danger' }, a.lastError) : null)),
    h('td', {}, a.status === 'active'
      ? h('span', { class: 'chip chip-active' }, primary ? 'Yayında' : 'Esas adrese yönlenir')
      : h('span', { class: 'chip chip-pending' }, 'DNS bekleniyor')),
    h('td', { class: 'actions' }, actions));
}

function domainActions(d, reload) {
  return h('div', { class: 'toolbar' },
    h('button', { class: 'btn btn-ghost btn-sm', type: 'button', 'aria-label': `${d.display} DNS kaydını denetle`,
      onClick: e => busy(e.currentTarget, async () => {
        try {
          const r = await api(tenantPath(`/site/domains/${d.id}/verify`), { method: 'POST' });
          if (r.status === 'active' && !r.lastError) toast(d.status === 'active' ? `${r.display} doğru sunucuyu gösteriyor.` : `${r.display} doğrulandı; siteniz bu adreste yayında.`, 'success');
          else toast(r.lastError ?? 'DNS kaydı henüz doğru değil.', 'warning');
          reload();
        } catch (ex) { toast(ex.message, 'error'); }
      }) }, 'Denetle'),
    confirmButton('Kaldır', 'Emin misiniz?', b => busy(b, async () => {
      try {
        await api(tenantPath(`/site/domains/${d.id}`), { method: 'DELETE' });
        toast(`${d.display} kaldırıldı; siteniz bu adreste artık açılmaz.`, 'success');
        reload();
      } catch (ex) { toast(ex.message, 'error'); }
    }), 'btn-ghost btn-sm'));
}
