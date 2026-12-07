// Testlerden sonra: testlerin açtığı işletmeler (kısa adı "ui-…", adı "UI Test …") silinir; panelde
// "İşletme değiştir" listesi kirlenmesin. Önceki, yarıda kalmış çalıştırmaların artıkları da temizlenir.
// Silme kuralı gereği önce askıya alınır, sonra kısa ad onayıyla silinir.
const TEST_SLUG = /^ui-[a-z0-9]+-[a-z0-9]{4}$/;

module.exports = async config => {
  const base = config.projects[0].use.baseURL;
  const token = process.env.OPENSLOT_ADMIN_TOKEN;
  if (!token) return; // kurulum başarısız olduysa silinecek bir şey yok
  const headers = { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' };

  const res = await fetch(`${base}/api/tenants`, { headers });
  if (!res.ok) { console.warn(`Test işletmeleri listelenemedi (${res.status}).`); return; }
  const leftovers = (await res.json()).filter(t => TEST_SLUG.test(t.slug) && t.name.startsWith('UI Test '));

  let failed = 0;
  for (const t of leftovers) {
    await fetch(`${base}/api/tenants/${t.id}/suspend`, { method: 'POST', headers, body: JSON.stringify({ reason: 'UI testi bitti' }) });
    const del = await fetch(`${base}/api/tenants/${t.id}?confirm=${encodeURIComponent(t.slug)}`, { method: 'DELETE', headers });
    if (!del.ok) failed++;
  }
  if (leftovers.length) console.log(`Test işletmeleri silindi: ${leftovers.length - failed}/${leftovers.length}`);
};
