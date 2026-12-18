# Masaüstü bildirimleri — uygulama planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Panel açıkken müşterinin dört işlemi (randevu, onay talebi, iptal, saat değişikliği) için masaüstü bildirimi.

**Architecture:** Sunucuda kişisel veri tutmayan `PanelEvent` tablosu, müşteri işlemleriyle aynı kayıtta yazılır;
`GET /api/t/{slug}/events?after=` ile okunur. Panelde `desktop-notify.js` 30 sn'de bir yoklar ve `Notification`
API ya da toast ile gösterir; cihaz başına açma/kapama.

**Tech Stack:** ASP.NET Core 8, EF Core (SQL Server, migration), vanilla JS, xUnit + Testcontainers, Playwright.

**Spec:** `docs/superpowers/specs/2026-12-18-masaustu-bildirimleri-design.md`

## Global Constraints

- Yalnızca müşteri işlemleri olay üretir: rızalı (`consent != null`) oluşturma, `CustomerCancelAsync`,
  `RescheduleCoreAsync(byCustomer: true)`. Panel ve API anahtarı işlemleri üretmez.
- Olay tablosunda yalnızca `Id, TenantId, BookingId, Kind, CreatedAt`; ad/hizmet/saat okunurken rezervasyondan.
- Uç nokta: Owner ve Staff; PlatformAdmin 403. Yanıt en fazla 50 olay, son 24 saat, `id` artan.
- Olay saklama: 7 gün. Yoklama: 30 sn. Panel CSP'si değişmez; dış servis yok.
- Metinler: "Yeni randevu", "Onay bekleyen talep", "Randevu iptal edildi", "Randevu saati değişti";
  şerit "Yeni randevularda bu bilgisayarda bildirim göster" + "Aç" / "Şimdi değil"; özet "Siz yokken N yeni işlem".
- Commit yalnızca kullanıcı isterse (`git -c user.name="Aras BULUT"`, Claude ortak yazar satırı yok), push yok.

## Review Focus

- Onaylı talebin işletme tarafından onaylanması/reddi olay üretmemeli → Task 1 testi (approve sonrası olay sayısı).
- Silinen/anonimleştirilen rezervasyon: olay okunurken rezervasyon yoksa öğe atlanmalı, uç nokta 500 vermemeli
  → Task 1'de rezervasyonu SQL ile silip uç noktayı çağıran test.
- Personel kullanıcısı da bildirim almalı → Task 1 (Staff 200).
- İki pencere aynı olayı iki kez göstermemeli → Task 2'de ikinci sayfada aynı olay için bildirim sayısı 0.
- `Notification` izni reddedilmişken şerit tekrar tekrar çıkmamalı → Task 2 testi (`denied` iken şerit yok).

---

### Task 1: Sunucu — `PanelEvent` ve `/events`

**Files:**
- Modify: `src/OpenSlot.Api/Domain/Entities.cs` (varlık + enum), `src/OpenSlot.Api/Data/OpenSlotDbContext.cs`
  (DbSet `PanelEvents`, indeks `(TenantId, Id)`)
- Create: migration `AddPanelEvents` (`dotnet tool run dotnet-ef migrations add AddPanelEvents -p src/OpenSlot.Api -o Data/Migrations`)
- Create: `src/OpenSlot.Api/Api/PanelEventEndpoints.cs` (`MapPanelEvents(this RouteGroupBuilder t)` + `PanelEvents.PruneAsync`)
- Modify: `src/OpenSlot.Api/Engine/BookingEngine.cs` (üç yazma noktası), `src/OpenSlot.Api/Engine/PendingExpiryWorker.cs`
  (her turda `PanelEvents.PruneAsync`), uç nokta grubunun kaydı (`MapUsers` gibi tenant grubunda)
- Test: `tests/OpenSlot.IntegrationTests/PanelEventTests.cs`

**Interfaces (Produces):**
- `enum PanelEventKind { BookingCreated = 1, BookingPending = 2, BookingCancelled = 3, BookingRescheduled = 4 }`
  (JSON'da metin: `"BookingCreated"` …)
- `static Task<int> PanelEvents.PruneAsync(OpenSlotDbContext db, DateTime utcNow, CancellationToken ct)` — 7 günden eskileri siler.
- `GET /api/t/{slug}/events` → `{ lastId: long }`; `?after=N` → `{ lastId, items: [{ id, kind, bookingId, createdAt,
  customerName, serviceName, start, status }] }` (`start` rezervasyonun yerel saati, bookings listesiyle aynı biçim;
  `lastId` = döndürülen son id ya da olay yoksa `after`).

- [ ] **Step 1: Failing testler** (`[Collection(ApiCollection.Name)]`, `fx.CreateTenantAsync("berber")`, `t.BookPublicAsync`):
  - `Widget_rezervasyonu_olay_uretir`: `lastId` al → widget rezervasyonu → `after=lastId` tek öğe,
    `kind == "BookingCreated"`, `customerName`/`serviceName`/`start` dolu.
  - `Onay_gereken_hizmet_pending_olayi_uretir_onay_olay_uretmez`: `UPDATE Services SET RequiresApproval = 1` →
    widget → `BookingPending`; sahibin `/bookings/{id}/approve` çağrısı sonrası yeni olay yok.
  - `Panelden_rezervasyon_ve_iptal_olay_uretmez`: sahibin `POST /bookings` (rızasız) ve `/cancel` → öğe yok.
  - `Musteri_iptali_ve_saat_degisikligi_olay_uretir`: widget rezervasyonu → `customer-reschedule` → `customer-cancel`
    → sırasıyla `BookingCreated, BookingRescheduled, BookingCancelled`.
  - `Baska_isletmenin_olaylari_gorunmez` (iki işletme), `Personel_200_platform_yoneticisi_403`.
  - `Silinen_rezervasyonun_olayi_atlanir` (SQL ile BookingResources+Bookings sil → 200, öğe yok).
  - `Yedi_gunluk_olaylar_silinir`: `UPDATE PanelEvents SET CreatedAt = DATEADD(DAY,-8,SYSUTCDATETIME())` →
    birkaç saniye içinde (worker 1 sn) satır sayısı 0 (`SELECT COUNT(*)` için fixture'a basit sorgu yardımcısı gerekirse ekle).
- [ ] **Step 2:** `DOTNET_ROLL_FORWARD=Major dotnet test tests/OpenSlot.IntegrationTests --filter PanelEventTests` → FAIL.
- [ ] **Step 3:** Uygula (yukarıdaki dosyalar, migration).
- [ ] **Step 4:** Tüm entegrasyon testleri → PASS.

### Task 2: Panel — yoklama, bildirim, şerit ve ayar

**Files:**
- Create: `src/OpenSlot.Api/wwwroot/panel/js/desktop-notify.js`
- Modify: `js/app.js` (işletmeye girişte başlat, kabukta şerit yeri, işletmeden çıkışta durdur),
  `js/notifications.js` (Ayarlar → Bildirimler kartı), `app.css` (şerit)
- Test: `tests/OpenSlot.UiTests/tests/desktop-notify.spec.js`

**Interfaces:**
- Consumes: Task 1 `GET /events`.
- Produces (`desktop-notify.js`): `startEventPolling(ctx, { onEvents })`, `stopEventPolling()`, `pollNow(): Promise<void>`
  (test kancası; modül tekil olduğu için testte `await import('/panel/js/desktop-notify.js')` ile çağrılır),
  `notifyBanner(): HTMLElement | null`, `notifySettingsCard(): HTMLElement`, `isNotifySupported()`.
  Depolar: `localStorage['openslot.notify']` (`'on'|'off'`), `localStorage['openslot.notify.last.<slug>']`.
  Platform yöneticisinde başlatılmaz.

- [ ] **Step 1: Failing Playwright testleri** (yalnız masaüstü projesi; `context.grantPermissions(['notifications'])`;
  `addInitScript` ile `window.Notification` gerçek API'yi saran ve oluşturulan bildirimleri `window.__shown`'a yazan
  bir sınıfla değiştirilir, `permission` ve `requestPermission` korunur). Oturum: yönetici token'ı yerine
  **işletme sahibi** gerekir (yönetici bildirim almaz) — sahip girişi API'den bir kez yapılır, `sessionStorage`'a konur.
  - `widget rezervasyonu masaüstü bildirimi gösterir`: panel açık → `page.evaluate(() => { Object.defineProperty(document,
    'hasFocus', …) })` ya da `page.evaluate(() => document.hasFocus = () => false)` ile odak yok sayılır → API'den widget
    rezervasyonu → `pollNow()` → `__shown` tek öğe, başlık "Yeni randevu", gövde müşteri adını ve hizmeti içerir.
  - `pencere öndeyken toast gösterilir`: odak varken aynı akış → `.toast` içinde "Yeni randevu", `__shown` boş.
  - `ikinci pencere aynı olayı yeniden göstermez`: aynı context'te ikinci sayfa → `pollNow()` → `__shown` boş.
  - `şerit: Şimdi değil kalıcıdır, izin reddedilmişse görünmez`: izin verilmemiş context'te şerit görünür →
    "Şimdi değil" → kaybolur → yenilemede yok; `Notification.permission = 'denied'` sarmalayıcıyla şerit hiç yok.
  - `ayarlar kartı bu bilgisayar için kapatır`: Ayarlar → Bildirimler → anahtar kapalı → widget rezervasyonu →
    `pollNow()` → `__shown` boş.
- [ ] **Step 2:** API'yi derle/başlat, `npx playwright test desktop-notify --project=masaustu` → FAIL.
- [ ] **Step 3:** Uygula.
- [ ] **Step 4:** `npx playwright test` (tümü; giriş hız sınırı için gerekirse 1 dk bekle) → PASS.

### Task 3: Belgeler ve doğrulama

- [ ] **Step 1:** README "Masaüstü uygulaması olarak kurma" bölümüne "Bildirimler" maddesi (yalnız uygulama açıkken;
  dört işlem; cihaz başına; kapalıyken gelmez — açılışta özet). API tablosuna `GET /api/t/{slug}/events`.
- [ ] **Step 2:** Entegrasyon + Playwright tümü → PASS.
- [ ] **Step 3:** Yerelde gerçek Chromium'la (Playwright, izin verilmiş) bir bildirimin işletim sistemine gittiğini
  `Notification` sarmalamadan doğrula; yapılamazsa raporda belirt.
