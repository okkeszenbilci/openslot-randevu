# Masaüstü uygulaması (PWA + günde bir giriş) — uygulama planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** İşletme paneli Edge/Chrome ile "uygulama olarak yüklenebilsin" ve kurulu pencerede günde bir girişle çalışsın.

**Architecture:** Sunucuda token'a `auth_time`/`pwd`/`rm` claim'leri ve yeni `POST /api/auth/refresh` uç noktası. Panelde
oturum deposu "beni hatırla"ya göre `localStorage`/`sessionStorage`, arka planda token yenileme. Panele web manifest,
simgeler, yalnızca çevrimdışı sayfasını önbelleğe alan küçük bir service worker ve "Bilgisayara yükle" düğmesi.

**Tech Stack:** ASP.NET Core 8 minimal API, Microsoft.IdentityModel.JsonWebTokens, vanilla JS modülleri, xUnit +
Testcontainers, Playwright.

**Spec:** `docs/superpowers/specs/2026-12-18-masaustu-uygulama-design.md`

## Global Constraints

- Panel CSP'si değişmez: `default-src 'self'; script-src 'self'; style-src 'self'; ...` — satır içi betik/stil yok.
- Her token 60 dakika geçerli kalır (`Jwt:ExpiryMinutes`, YET-02). Şifreyle girişten en fazla **16 saat** yenilenir.
- Service worker yalnızca gezinme isteklerinde ağ hatasında `offline.html` döner; JS/CSS/API isteklerine dokunmaz,
  API yanıtı önbelleğe yazılmaz.
- "Bu bilgisayarda beni hatırla" varsayılan işaretsiz. Metinler Türkçe; ürünün yapmadığını iddia eden metin yok
  (ör. "çevrimdışı çalışır", "bildirim gönderir" yazılmaz).
- Tarayıcı sekmesinde (kurulmadan) panel aynen çalışmaya devam eder.
- Commit yalnızca kullanıcı isterse, `git -c user.name="Aras BULUT" commit`; Claude Co-Authored-By satırı yok; push yok.
- Testler: `DOTNET_ROLL_FORWARD=Major dotnet test tests/OpenSlot.IntegrationTests`; arayüz:
  `docker compose build api && docker compose up -d api`, sonra `cd tests/OpenSlot.UiTests && npx playwright test`.

## Review Focus

- Platform yöneticisi (TenantId yok) ve personel (Staff) için yenileme de çalışmalı → Task 1'de Staff ve admin testi.
- API anahtarıyla gelen / bozuk / başka anahtarla imzalanmış token yenilenmemeli → Task 1'de iki 401 testi.
- Aynı kullanıcı iki pencerede: biri çıkış yapınca diğeri bir sonraki istekte giriş ekranına düşmeli; "beni hatırla"
  ile `localStorage` silinmeli → Task 2'de çıkışta iki deponun da temizlendiği test.
- Kurulmamış tarayıcıda çevrimdışı ekranın yanlışlıkla API/JS isteklerini yakalamaması → Task 3'te çevrimiçi iken
  `/api/...` yanıtının SW'den gelmediği kontrolü (`response.fromServiceWorker()` false).
- Panel güncellenince eski dosyalar: SW kurulu iken `app.css` yine ağdan gelmeli → Task 3'teki aynı kontrol `app.css` için.

---

### Task 1: Sunucu — token claim'leri ve `POST /api/auth/refresh`

**Files:**
- Modify: `src/OpenSlot.Api/Auth/AuthCore.cs` (JwtOptions, Claims, TokenService)
- Modify: `src/OpenSlot.Api/Auth/AuthEndpoints.cs` (login, yeni refresh, RateLimits)
- Modify: `src/OpenSlot.Api/Api/Dtos.cs:182` (LoginDto, yeni RefreshDto)
- Modify: `src/OpenSlot.Api/Program.cs:111` (oran sınırı politikası)
- Test: `tests/OpenSlot.IntegrationTests/RefreshTests.cs` (yeni)

**Interfaces:**
- Produces:
  - `JwtOptions.MaxSessionHours` (int, varsayılan 16)
  - `Claims.AuthTime = "auth_time"` (Unix saniye, string), `Claims.PasswordStamp = "pwd"`, `Claims.RememberMe = "rm"` (değer `"1"`)
  - `TokenService.Create(User user, bool rememberMe = false, DateTime? authTime = null) -> (string Token, DateTime ExpiresAt)`;
    `authTime` null ise şimdi.
  - `static string TokenService.PasswordStamp(User user)` = `Convert.ToHexString(SHA256(UTF8(user.PasswordHash)))[..16]`
  - `record LoginDto(string Email, string Password, bool RememberMe = false)`
  - `record RefreshDto(string Token)`
  - `POST /api/auth/refresh` gövde `{ token }`, kimlik doğrulaması YOK (süresi dolmuş token'ı da almalı),
    `RequireRateLimiting(RateLimits.Refresh)`; 200 → `{ token, expiresAt }`, aksi 401 `{ error }`
    ("Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.")
  - `RateLimits.Refresh = "refresh"`, IP başına dakikada `RateLimit:RefreshPerMinute` (varsayılan 60)

Refresh doğrulama sırası: `JsonWebTokenHandler.ValidateTokenAsync` ile `ValidationParameters()` kopyası,
`ValidateLifetime = false` → geçersizse 401. `sub` yoksa ya da `api_key_id` varsa 401. Süresi dolmuşsa (`exp` < şimdi)
ve `rm != "1"` ise 401. `auth_time` yoksa ya da şimdi − auth_time > MaxSessionHours ise 401. Kullanıcı yok /
`!IsActive` / `LoginPolicy.IsLockedOut` / `pwd` uyuşmuyor → 401. Geçerse `Create(user, rm, authTime)`
(`auth_time` ve `rm` taşınır; rol ve tenant DB'deki güncel kullanıcıdan).

- [ ] **Step 1: Failing testleri yaz** (`RefreshTests`, `[Collection]` mevcut testlerle aynı fixture'ı kullanır).
  Süresi dolmuş/eski token'ları test kendisi üretir: `JsonWebTokenHandler` + fixture'daki `Jwt__Key`
  (`ApiFixture`'a `public const string JwtKey` olarak çıkar), issuer/audience `"OpenSlot"`.
  - `Login_token_tasir_auth_time_ve_pwd`: login yanıt token'ı çözülür; `auth_time` ve `pwd` var, `rm` yok.
  - `Login_beni_hatirla_rm_ekler`: `rememberMe: true` → `rm == "1"`.
  - `Refresh_yeni_token_verir_auth_time_korunur`: geçerli token → 200, yeni token'la `GET /api/auth/me` 200,
    `auth_time` eşit.
  - `Refresh_suresi_dolmus_rm_yoksa_401`, `Refresh_suresi_dolmus_rm_varsa_200` (exp = şimdi−2 saat, auth_time = şimdi−3 saat).
  - `Refresh_16_saati_asinca_401` (auth_time = şimdi−16 saat−1 dk, token henüz geçerli).
  - `Refresh_sifre_degisince_401` (mevcut change-password akışıyla şifre değiştir, eski token'ı yenile).
  - `Refresh_pasif_kullanici_401` (`UPDATE Users SET IsActive = 0`).
  - `Refresh_personel_ve_yonetici_icin_calisir` (Staff ve `AdminAsync`).
  - `Refresh_baska_anahtarla_imzali_401`, `Refresh_bozuk_token_401`.
- [ ] **Step 2: Çalıştır, düştüğünü gör:** `DOTNET_ROLL_FORWARD=Major dotnet test tests/OpenSlot.IntegrationTests --filter RefreshTests` → FAIL (404 / claim yok).
- [ ] **Step 3: Uygula** — yukarıdaki arayüzler. Login, `dto.RememberMe` ile `Create` çağırır. `RateLimit__RefreshPerMinute`
  fixture'da da yükseltilir (`ApiFixture` env, LoginPerMinute gibi).
- [ ] **Step 4: Tüm entegrasyon testleri:** `DOTNET_ROLL_FORWARD=Major dotnet test tests/OpenSlot.IntegrationTests` → PASS.

### Task 2: Panel — beni hatırla ve arka planda yenileme

**Files:**
- Modify: `src/OpenSlot.Api/wwwroot/panel/js/api.js` (depo seçimi, yenileme)
- Modify: `src/OpenSlot.Api/wwwroot/panel/js/app.js` (login formu ~satır 110-150, açılış, çıkış)
- Modify: `src/OpenSlot.Api/wwwroot/panel/app.css` (onay kutusu satırı, gerekirse)
- Test: `tests/OpenSlot.UiTests/tests/desktop-session.spec.js` (yeni)

**Interfaces:**
- Consumes: Task 1'in `POST /api/auth/refresh` ve login `rememberMe` alanı.
- Produces (api.js):
  - Oturum nesnesine `remember: boolean` alanı. `setSession(s)`: `s.remember` ise `localStorage`'a yazar ve
    `sessionStorage`'dan siler; değilse tersi. `setSession(null)` ikisini de siler. Açılışta önce `sessionStorage`,
    yoksa `localStorage` okunur. (Mevcut çağıranlar `s`'yi değiştirip geri yazdığı için alan korunur.)
  - `export async function refreshSession(): Promise<boolean>` — `/api/auth/refresh`'e `{ token }` gönderir; başarıda
    `token`/`expiresAt`'i günceller ve true; 401'de false (oturumu silmez, karar çağıranın).
  - `export function startSessionKeepAlive()` — dakikada bir ve `visibilitychange` (görünür olunca) kontrol:
    `expiresAt − şimdi < 15 dk` ise `refreshSession()`; false dönerse `onUnauthorized()`. Eşzamanlı ikinci çağrıyı
    tek isteğe indirger.
- app.js: login formuna `h('label', ...)` içinde `input[type=checkbox]#login-remember` + metin
  "Bu bilgisayarda beni hatırla" (varsayılan işaretsiz); login gövdesine `rememberMe`, `setSession`'a `remember`.
  Açılışta (`start()` öncesi) oturum varsa ve `expiresAt` geçmişse: `remember` ise `refreshSession()`, başarısızsa
  ya da `remember` değilse `setSession(null)` → giriş ekranı. Oturum kurulunca `startSessionKeepAlive()`.

- [ ] **Step 1: Failing Playwright testleri** (`createTenant` yardımcısıyla işletme aç, sahibiyle giriş yap):
  - `beni hatirla isaretliyken yeni pencerede oturum surer`: kutu işaretli giriş → aynı context'te `context.newPage()`
    → `/panel/` giriş ekranı değil (ör. `Bugün` başlığı görünür); `localStorage['openslot.session']` dolu.
  - `beni hatirla isaretsizken yeni pencere giris ister`: yeni sayfada "Tekrar hoş geldiniz" görünür.
  - `cikis iki depoyu da temizler`: işaretli giriş → çıkış → `localStorage` ve `sessionStorage` anahtarı null.
  - `bitmesine az kalan token yenilenir`: giriş sonrası `page.evaluate` ile depodaki `expiresAt`'i şimdi+5 dk yap,
    `page.reload()`, `/api/auth/refresh` yanıtını `page.waitForResponse` ile bekle (200), depodaki token değişti.
- [ ] **Step 2:** API'yi yeniden derle/başlat, `npx playwright test desktop-session` → FAIL.
- [ ] **Step 3:** Uygula.
- [ ] **Step 4:** `npx playwright test desktop-session panel` → PASS (mevcut panel testleri bozulmamalı).

### Task 3: Panel — yüklenebilir uygulama (manifest, simgeler, service worker, yükle düğmesi)

**Files:**
- Create: `src/OpenSlot.Api/wwwroot/panel/manifest.webmanifest`
- Create: `src/OpenSlot.Api/wwwroot/panel/icons/icon-192.png`, `icon-512.png`, `icon-maskable-512.png`
  (`/favicon.svg`'den bir kez üretilir; maskable sürümde simge güvenli alan için ~%80 ölçekli, zemin `#6d28d9`)
- Create: `src/OpenSlot.Api/wwwroot/panel/sw.js`, `offline.html`, `js/offline.js`
- Create: `src/OpenSlot.Api/wwwroot/panel/js/install.js`
- Modify: `src/OpenSlot.Api/wwwroot/panel/index.html` (manifest, theme-color)
- Modify: `src/OpenSlot.Api/wwwroot/panel/js/app.js` (SW kaydı, yükle düğmesinin yeri)
- Modify (gerekirse): `src/OpenSlot.Api/Program.cs` `.webmanifest` → `application/manifest+json`
- Test: `tests/OpenSlot.UiTests/tests/desktop-install.spec.js` (yeni)

**Interfaces:**
- manifest: `name` "OpenSlot Yönetim Paneli", `short_name` "OpenSlot", `id`/`start_url` "/panel/", `scope` "/panel/",
  `display` "standalone", `lang` "tr", `theme_color` "#6d28d9", `background_color` panel zemin rengi, `icons` üç PNG
  (`purpose` "any" / "maskable") + `/favicon.svg`.
- `sw.js`: `install` → `caches.open('openslot-offline-v1')` içine `offline.html`, `app.css`, `js/offline.js`,
  `icons/icon-192.png`; `activate` → eski `openslot-offline-*` önbelleklerini sil, `clients.claim()`;
  `fetch` → yalnızca `request.mode === 'navigate'`: `fetch(request)`, hata olursa önbellekteki `offline.html`.
  Diğer isteklerde `respondWith` çağrılmaz.
- `offline.html`: "Bağlantı yok" başlığı, "İnternet bağlantınız gelince panel kendiliğinden açılacak." ve
  "Yeniden dene" düğmesi; `offline.js` `online` olayında ve 5 sn'de bir `/panel/` HEAD isteği başarılıysa
  `location.reload()`.
- `install.js`: `export function setupInstallButton(button: HTMLElement)` — `beforeinstallprompt` olayını saklar,
  gelince düğmeyi gösterir; tıklanınca `prompt()`; `appinstalled` ya da `matchMedia('(display-mode: standalone)')`
  eşleşirse gizler. Düğme metni "Bilgisayara yükle", kenar çubuğunun altında (yeri ve görünümü oluşturucunun kararı),
  varsayılan `hidden`.
- app.js açılışı: `if ('serviceWorker' in navigator) navigator.serviceWorker.register('/panel/sw.js')`.

- [ ] **Step 1: Failing Playwright testleri** (yalnız `masaustu` projesinde; `test.skip` ile mobil hariç):
  - `manifest gecerli`: `request.get('/panel/manifest.webmanifest')` 200, içerik türü `manifest+json` içerir,
    `display == 'standalone'`, `start_url == '/panel/'`, 192 ve 512 simgeleri 200 döner ve PNG.
  - `index manifest baglar`: `/panel/` HTML'inde `link[rel=manifest]`.
  - `service worker kaydolur`: `/panel/` aç, `navigator.serviceWorker.ready` çözülür, `scope` `/panel/` ile biter.
  - `cevrimdisi acilista baglanti yok ekrani`: SW hazır → `context.setOffline(true)` → `page.reload()` →
    "Bağlantı yok" görünür; `setOffline(false)` → birkaç sn içinde giriş ekranı geri gelir.
  - `sw api ve css isteklerine dokunmaz`: SW hazırken sayfayı yenile; `app.css` ve bir `/api/` yanıtı için
    `response.fromServiceWorker()` false.
  - `yukle dugmesi varsayilan gizli`: giriş sonrası "Bilgisayara yükle" görünmez (Playwright'ta olay gelmez);
    `page.evaluate` ile sahte `beforeinstallprompt` olayı (`prompt` metotlu `Event`) gönderilince görünür olur.
- [ ] **Step 2:** API'yi yeniden derle/başlat, `npx playwright test desktop-install` → FAIL.
- [ ] **Step 3:** Simgeleri üret, dosyaları yaz, kaydı ekle.
- [ ] **Step 4:** `npx playwright test` (tümü) → PASS.

### Task 4: Belgeler ve uçtan uca doğrulama

**Files:**
- Modify: `README.md` (yeni bölüm "Masaüstü uygulaması olarak kurma")

- [ ] **Step 1:** README bölümü: Windows (Edge/Chrome → panel açık → adres çubuğundaki yükle simgesi ya da paneldeki
  "Bilgisayara yükle"), Mac (Chrome/Edge aynı; Safari 17+: Dosya → Dock'a Ekle), giriş davranışı (beni hatırla,
  16 saat), çevrimdışı ekranı. Bildirim/çevrimdışı çalışma iddiası yok.
- [ ] **Step 2:** Tüm testler: entegrasyon + Playwright → PASS.
- [ ] **Step 3:** Elle: `http://localhost:5080/panel/` Chrome'da (tarayıcı panesi ya da yerel Chrome) aç; manifest ve
  SW'nin yüklendiğini (DevTools Application ya da `navigator.serviceWorker.controller`) doğrula; mümkünse "Yükle" ile
  kurup ayrı pencerede açıldığını gözle. Kurulumu yapamadıysan bunu raporda açıkça yaz.
