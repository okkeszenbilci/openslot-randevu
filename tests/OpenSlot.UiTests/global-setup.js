// Testlerden önce: sunucu ayakta mı, ve yönetici bir kez giriş yapar. Token, testlere ortam değişkeniyle geçer
// (giriş uç noktası IP başına dakikada 10 istekle sınırlı; her testte giriş yapmak bu sınıra takılırdı).
// Yerel geliştirme ortamının yönetici bilgileri (docker-compose.yml varsayılanları); ortam değişkeniyle değiştirilebilir.
const ADMIN_EMAIL = process.env.OPENSLOT_ADMIN_EMAIL || 'admin@openslot.test';
const ADMIN_PASSWORD = process.env.OPENSLOT_ADMIN_PASSWORD || 'Admin2026dev';

module.exports = async config => {
  const base = config.projects[0].use.baseURL;
  let res;
  try {
    res = await fetch(`${base}/api/t/hazir-mi/widget`);
  } catch (ex) {
    throw new Error(`OpenSlot'a ulaşılamadı (${base}): ${ex.message}\nÖnce "docker compose up -d" ile başlatın veya OPENSLOT_URL verin.`);
  }
  // Genel uçlar IP başına dakikada 120 istekle sınırlı; test arka arkaya (ör. --repeat-each) çalıştırılırsa bu sınıra takılabilir.
  if (res.status === 429) throw new Error('Hız sınırına takıldı (YET-05: IP başına dakikada 120 genel istek). Bir dakika bekleyip tekrar çalıştırın.');
  if (res.status !== 404) throw new Error(`OpenSlot beklenmeyen yanıt verdi (${base}): ${res.status}`);
  const login = await fetch(`${base}/api/auth/login`, {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email: ADMIN_EMAIL, password: ADMIN_PASSWORD })
  });
  if (login.status === 429) throw new Error('Giriş hız sınırına takıldı (IP başına dakikada 10). Bir dakika bekleyip tekrar çalıştırın.');
  if (!login.ok) throw new Error(`Yönetici girişi başarısız (${login.status}). OPENSLOT_ADMIN_EMAIL / OPENSLOT_ADMIN_PASSWORD verin.`);
  process.env.OPENSLOT_ADMIN_TOKEN = (await login.json()).token;
};
