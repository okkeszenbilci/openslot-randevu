// Panelin çizgi ikonları (24×24, currentColor). SVG DOM ile kurulur: innerHTML ve satır içi stil yok (CSP).

const NS = 'http://www.w3.org/2000/svg';

const p = d => ['path', { d }];
const c = (cx, cy, r, fill) => ['circle', { cx, cy, r, ...(fill ? { fill: 'currentColor', stroke: 'none' } : {}) }];

const ICONS = {
  // Menü
  download: [p('M12 4v11'), p('m7.5 10.5 4.5 4.5 4.5-4.5'), p('M5 19.5h14')],
  home: [p('M3 10.5 12 3l9 7.5'), p('M5 9.5V20h14V9.5'), p('M10 20v-5.5h4V20')],
  calendar: [['rect', { x: 3, y: 5, width: 18, height: 16, rx: 2.5 }], p('M3 10h18'), p('M8 3v4M16 3v4'), p('M7.5 14h2M11 14h2M14.5 14h2M7.5 17.5h2M11 17.5h2')],
  list: [p('M9 6h11M9 12h11M9 18h11'), c(4.5, 6, 1.2, true), c(4.5, 12, 1.2, true), c(4.5, 18, 1.2, true)],
  users: [c(9, 8, 3.5), p('M2.5 20c.8-3.6 3.4-5.5 6.5-5.5s5.7 1.9 6.5 5.5'), p('M15.5 4.7a3.5 3.5 0 0 1 0 6.6'), p('M18 14.8c1.8.7 3 2.4 3.5 5.2')],
  chart: [p('M4 4v16h16'), p('M8.5 16v-4M12.5 16V8M16.5 16v-6')],
  layers: [p('M12 3 3 7.5 12 12l9-4.5L12 3Z'), p('M3 12l9 4.5 9-4.5'), p('M3 16.5 12 21l9-4.5')],
  tag: [p('M20.6 13.4 13.4 20.6a2 2 0 0 1-2.8 0L3 13V3h10l7.6 7.6a2 2 0 0 1 0 2.8Z'), c(7.5, 7.5, 1.4, true)],
  settings: [p('M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1'), c(15, 6, 2), c(9, 12, 2), c(17, 18, 2)],
  logout: [p('M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3'), p('M10 8l-4 4 4 4'), p('M6 12h10')],
  swap: [p('M7 4 3 8l4 4'), p('M3 8h14'), p('M17 20l4-4-4-4'), p('M21 16H7')],
  menu: [p('M4 7h16M4 12h16M4 17h16')],
  close: [p('M6 6l12 12M18 6 6 18')],
  check: [p('M5 12.5l4.5 4.5L19 7.5')],
  globe: [c(12, 12, 9), p('M3 12h18'), p('M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3Z')],
  help: [c(12, 12, 9), p('M9.5 9.5a2.5 2.5 0 1 1 3.6 2.2c-.7.4-1.1 1-1.1 1.8v.5'), c(12, 17, 1, true)],
  arrow: [p('M5 12h14M13 6l6 6-6 6')],
  building: [p('M4 21V5.5A1.5 1.5 0 0 1 5.5 4h8A1.5 1.5 0 0 1 15 5.5V21'), p('M15 10h3.5a1.5 1.5 0 0 1 1.5 1.5V21'), p('M3 21h18'), p('M8 8h3M8 12h3M8 16h3')],
  inbox: [p('M3 13.5 5.5 5h13l2.5 8.5V19a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1Z'), p('M3 13.5h5l1.5 2.5h5l1.5-2.5h5')],
  shield: [p('M12 3 4.5 6v5.5c0 4.6 3.2 8.2 7.5 9.5 4.3-1.3 7.5-4.9 7.5-9.5V6Z'), p('M9 12l2.2 2.2L15.5 10')],
  login: [p('M14 4h4a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-4'), p('M10 16l4-4-4-4'), p('M14 12H4')],
  search: [c(11, 11, 6.5), p('M20 20l-4.2-4.2')],
  back: [p('M19 12H5M11 6l-6 6 6 6')],
  // Sayı kutuları ve küçük işaretler
  clock: [c(12, 12, 9), p('M12 7.5V12l3 2')],
  gauge: [p('M4.5 17a8.5 8.5 0 1 1 15 0'), p('M12 13l3.5-4')],
  userx: [c(9, 8, 3.5), p('M2.5 20c.8-3.6 3.4-5.5 6.5-5.5 1.6 0 3 .5 4.1 1.4'), p('M16.5 14.5l4.5 4.5M21 14.5 16.5 19')],
  ban: [c(12, 12, 9), p('M5.6 5.6l12.8 12.8')],
  hourglass: [p('M7 3h10M7 21h10'), p('M8 3c0 4.5 8 5.5 8 9s-8 4.5-8 9'), p('M16 3c0 4.5-8 5.5-8 9s8 4.5 8 9')],
  plus: [p('M12 5v14M5 12h14')],
  phone: [p('M5 4h3.5l1.5 4-2 1.3a11 11 0 0 0 6.7 6.7L16 14l4 1.5V19a1.5 1.5 0 0 1-1.6 1.5C10.6 20 4 13.4 3.5 5.6A1.5 1.5 0 0 1 5 4Z')],
  mail: [['rect', { x: 3, y: 5, width: 18, height: 14, rx: 2.5 }], p('M3.5 7l8.5 6 8.5-6')],
  send: [p('M21 3 10 14'), p('M21 3l-7 18-4-7-7-4 18-7Z')],
  edit: [p('M4 20h4L19 9l-4-4L4 16v4Z'), p('m13.5 6.5 4 4')],
  eye: [p('M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12Z'), c(12, 12, 3)],
  clip: [p('m20.5 11.5-8.3 8.3a5.3 5.3 0 0 1-7.5-7.5l8.6-8.6a3.5 3.5 0 0 1 5 5l-8.6 8.6a1.8 1.8 0 0 1-2.5-2.5l7.9-7.9')],
  file: [p('M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8Z'), p('M14 3v5h5'), p('M9 13h6M9 17h4')],
  image: [['rect', { x: 3, y: 4, width: 18, height: 16, rx: 2.5 }], ['circle', { cx: 8.5, cy: 9.5, r: 1.8 }], p('m21 15-5-5-9 10')],
  chat: [p('M4 18.5V6.5A2.5 2.5 0 0 1 6.5 4h11A2.5 2.5 0 0 1 20 6.5v7a2.5 2.5 0 0 1-2.5 2.5H8l-4 2.5Z'), p('M8 9h8M8 12.5h5')],
  support: [c(12, 12, 9), c(12, 12, 3.6), p('M5.6 5.6l3.9 3.9M14.5 14.5l3.9 3.9M18.4 5.6l-3.9 3.9M9.5 14.5l-3.9 3.9')],
  pin: [p('M12 21s-6.5-5.6-6.5-11a6.5 6.5 0 0 1 13 0c0 5.4-6.5 11-6.5 11Z'), c(12, 10, 2.3)],
  wallet: [p('M4 7.5A2.5 2.5 0 0 1 6.5 5H18v3'), p('M4 7.5V18a2 2 0 0 0 2 2h14V8H6.5A2.5 2.5 0 0 1 4 7.5Z'), c(16.5, 14, 1.2, true)],
  star: [p('M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.8L12 16.8l-5.2 2.8 1-5.8-4.3-4.1 5.9-.8Z')],
  trend: [p('M3 17l6-6 4 4 8-8'), p('M15 7h6v6')],
  package: [p('M12 3 4 7v10l8 4 8-4V7Z'), p('M4 7l8 4 8-4M12 11v10'), p('M8 5l8 4')],
  percent: [p('M19 5 5 19'), c(7, 7, 2.3), c(17, 17, 2.3)],
  filter: [p('M4 5h16l-6 7.5V19l-4 1.5v-8Z')],

  // Sektör amblemleri (işletmenin tasarım anahtarıyla aynı adlar)
  modern: [p('M12 3l2.1 5.4L19.5 10.5l-5.4 2.1L12 18l-2.1-5.4L4.5 10.5l5.4-2.1Z'), p('M19 15v4M17 17h4')],
  klinik: [p('M9.5 3.5h5v6h6v5h-6v6h-5v-6h-6v-5h6Z')],
  dis: [p('M7.5 3.5C5 3.5 3.5 5.5 3.5 8c0 2.8 1.4 4.2 1.9 6.6.5 2.4 1 5.9 2.8 5.9 1.9 0 1.9-3.8 3.8-3.8s1.9 3.8 3.8 3.8c1.8 0 2.3-3.5 2.8-5.9.5-2.4 1.9-3.8 1.9-6.6 0-2.5-1.5-4.5-4-4.5-2 0-2.8 1-4.5 1s-2.5-1-4.5-1Z')],
  veteriner: [p('M12 12.5c-3 0-5.5 3.3-5.5 5.4 0 1.6 1.4 2.4 2.8 2 1-.3 1.8-.6 2.7-.6s1.7.3 2.7.6c1.4.4 2.8-.4 2.8-2 0-2.1-2.5-5.4-5.5-5.4Z'),
    c(4.8, 10.5, 1.8), c(8.6, 6, 1.9), c(15.4, 6, 1.9), c(19.2, 10.5, 1.8)],
  danisman: [p('M20.5 11.5a8 8 0 0 1-11.6 7.2L4 20l1.2-4.4a8 8 0 1 1 15.3-4.1Z'), p('M8.5 11.5h7M8.5 14.5h4')],
  diyetisyen: [p('M12 8c-1.7-1.5-4.8-1.6-6.4.5-2 2.6-1.2 6.9.9 10 1.3 1.9 2.7 2.9 4 2.5.6-.2 1-.5 1.5-.5s.9.3 1.5.5c1.3.4 2.7-.6 4-2.5 2.1-3.1 2.9-7.4.9-10-1.6-2.1-4.7-2-6.4-.5Z'),
    p('M12 8c0-2 .7-3.6 2.6-4.5'), p('M13.2 5.9c1.7.3 3.2-.2 4-1.6-1.7-.5-3.2 0-4 1.6Z')],
  fizyoterapi: [c(15.5, 4.5, 1.8), p('M5 20.5l4-5.5 3.5 1.5v4'), p('M9 15l2-6 4 1.8 3.5-2.3'), p('M11 9 7.5 7.5 4.5 9.5')],
  berber: [c(6, 6.5, 2.7), c(6, 17.5, 2.7), p('M8.2 8.1 20 18M8.2 15.9 20 6')],
  guzellik: [p('M10 3.5l1.6 4.4 4.4 1.6-4.4 1.6L10 15.5l-1.6-4.4L4 9.5l4.4-1.6Z'), p('M17.5 13l.9 2.4 2.4.9-2.4.9-.9 2.4-.9-2.4-2.4-.9 2.4-.9Z')],
  spa: [p('M12 20.5c-4.8 0-8-3.4-8.5-8.2 4.6 0 8.5 3.3 8.5 8.2Zm0 0c4.8 0 8-3.4 8.5-8.2-4.6 0-8.5 3.3-8.5 8.2Zm0 0c-2.3-3.2-2.3-9.6 0-14 2.3 4.4 2.3 10.8 0 14Z')],
  spor: [p('M6.5 6.5v11M17.5 6.5v11M3.5 9.5v5M20.5 9.5v5M6.5 12h11')],
  halisaha: [c(12, 12, 9), p('M12 8l3.6 2.6-1.4 4.2H9.8l-1.4-4.2Z'), p('M12 3v5M15.6 10.6l4.9-1.5M14.2 14.8l2.9 4.1M9.8 14.8l-2.9 4.1M8.4 10.6 3.5 9.1')],
  kort: [c(12, 12, 9), p('M5.6 5.6c3.4 3.6 3.4 9.2 0 12.8M18.4 5.6c-3.4 3.6-3.4 9.2 0 12.8')],
  dovme: [p('M12 20.5 6.5 10 12 3.5l5.5 6.5Z'), p('M12 20.5V13'), c(12, 10.5, 1.5)],
  foto: [p('M4 7.5h3l1.8-2.5h6.4L17 7.5h3a1 1 0 0 1 1 1V19a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V8.5a1 1 0 0 1 1-1Z'), c(12, 13.3, 3.6)],
  oto: [p('M14.7 6.3a4 4 0 0 0-5.4 5.1L3.6 17.1a1.8 1.8 0 0 0 2.5 2.6l5.8-5.8a4 4 0 0 0 5.1-5.4l-2.6 2.6-2.3-.5-.5-2.3Z')],
  egitim: [p('M2 9l10-5 10 5-10 5Z'), p('M6 11v5c0 1.5 2.7 3 6 3s6-1.5 6-3v-5'), p('M22 9v5')],
  ofis: [['rect', { x: 4, y: 3, width: 11, height: 18, rx: 1 }], p('M15 9h4.5a.5.5 0 0 1 .5.5V21h-5'), p('M7.5 7h1M11 7h1M7.5 11h1M11 11h1M7.5 15h1M11 15h1'), p('M8.5 21v-3h2.5v3')],
  kuafor: [p('M4.5 5.5h15a1.5 1.5 0 0 1 1.5 1.5v2.5H3V7a1.5 1.5 0 0 1 1.5-1.5Z'), p('M4.5 9.5v7M7.5 9.5v7M10.5 9.5v7M13.5 9.5v7M16.5 9.5v7M19.5 9.5v7')],
  hukuk: [p('M12 3.5v16.5M8 20h8M5 6.5h14'), p('M5.5 6.5 3 13a2.6 2.6 0 0 0 5 0Z'), p('M18.5 6.5 16 13a2.6 2.6 0 0 0 5 0Z')],
  musavir: [p('M6 3.5h12a1 1 0 0 1 1 1v15a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1v-15a1 1 0 0 1 1-1Z'), p('M8 7h8v3H8Z'), p('M8.5 13.5h.01M12 13.5h.01M15.5 13.5h.01M8.5 17h.01M12 17h.01M15.5 17h.01')]
};

/** icon('calendar') → <svg class="icon">; bilinmeyen ad boş bir ikon verir. */
export function icon(name, cls = 'icon') {
  const svg = document.createElementNS(NS, 'svg');
  for (const [k, v] of Object.entries({ viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', 'stroke-width': 1.8,
    'stroke-linecap': 'round', 'stroke-linejoin': 'round', 'aria-hidden': 'true', focusable: 'false', class: cls })) {
    svg.setAttribute(k, String(v));
  }
  for (const [tag, attrs] of ICONS[name] ?? []) {
    const el = document.createElementNS(NS, tag);
    for (const [k, v] of Object.entries(attrs)) el.setAttribute(k, String(v));
    svg.append(el);
  }
  return svg;
}

/** Sektör (tasarım anahtarı) → panelde gösterilen ad. */
export const SECTOR_LABELS = {
  modern: 'Genel', klinik: 'Klinik', dis: 'Diş kliniği', veteriner: 'Veteriner kliniği', danisman: 'Danışmanlık', diyetisyen: 'Diyetisyen', fizyoterapi: 'Fizyoterapi',
  berber: 'Berber', guzellik: 'Güzellik merkezi', spa: 'Spa ve masaj', spor: 'Spor salonu', halisaha: 'Halı saha',
  kort: 'Tenis ve padel', dovme: 'Dövme stüdyosu', foto: 'Fotoğraf stüdyosu', oto: 'Oto servis', egitim: 'Eğitim',
  ofis: 'Ofis ve toplantı', kuafor: 'Kadın kuaförü', hukuk: 'Hukuk bürosu', musavir: 'Mali müşavirlik'
};
