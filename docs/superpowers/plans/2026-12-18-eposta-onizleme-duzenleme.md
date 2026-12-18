# E-posta önizleme ve düzenleme — uygulama planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** İşletme panelinde e-posta şablonlarının tasarımlı önizlemesi ve deneme gönderimi; platform konsolunda OpenSlot'un kendi e-postalarının önizlemesi ve düzenlenmesi.

**Architecture:** HTML'i yalnızca sunucu üretir (`EmailHtml.Render`). Önizleme uçları HTML'i 10 dakikalık bellek önbelleğine koyar, panel onu `GET /email-preview/{token}` adresinden `sandbox` çerçevede gösterir (kendi CSP'siyle). Platform e-postalarının özel metinleri yeni `PlatformEmailTemplates` tablosunda; `PlatformEmails` servisi varsayılan + özel metni doldurur.

**Tech Stack:** ASP.NET Core 8 minimal API, EF Core (SQL Server, migration), vanilla JS panel, xUnit entegrasyon testleri, Playwright arayüz testleri.

**Spec:** `docs/superpowers/specs/2026-12-18-eposta-onizleme-duzenleme-design.md`

## Global Constraints

- Önizleme CSP'si: `default-src 'none'; style-src 'unsafe-inline'; img-src data:; frame-ancestors 'self'`; panelde `<iframe sandbox>` (betik yok).
- Önizleme token'ı `SignupTokens.NewToken()`, ömrü 10 dakika; bilinmeyen/süresi dolmuş token → 404.
- Platform türleri: `SignupVerify`, `PasswordReset`, `SignupApproved`, `AlreadyRegistered`, `SitePlanRequest`.
- `{baglanti}` zorunlu: `SignupVerify`, `PasswordReset`, `SignupApproved`, `AlreadyRegistered`.
- Deneme e-postası yalnızca oturumdaki kullanıcının adresine; SMTP yoksa 400 "E-posta gönderimi ayarlı değil."
- Arayüz metinleri Türkçe; commit'e Claude ortak yazar satırı eklenmez.

## Review Focus

1. Platform şablonunda `{baglanti}` silinip kaydedilirse → 400, e-posta bağlantısız gitmez (Task 2 testi).
2. Önizleme adresi başka işletmenin taslağını sızdırmamalı: token tahmin edilemez, süre sonunda 404 (Task 1 testi).
3. Özel platform metni kaydedildikten sonra gerçek kayıt e-postası o metinle gider (Task 2 testi: Mailpit/kanal yerine `RenderAsync`).
4. Bilinmeyen değişken (yazım hatası `{baglanti }`) reddedilir (Task 2 testi).
5. İşletme sahibi olmayan (personel) deneme gönderemez / platform uçlarına yönetici olmayan erişemez (Task 1 ve 2 testleri: 403).

---

### Task 1: Önizleme adresi + işletme önizleme/deneme uçları

**Files:**
- Create: `src/OpenSlot.Api/Notifications/EmailPreviews.cs`
- Modify: `src/OpenSlot.Api/Api/CustomerEndpoints.cs` (preview yanıtı + `/notification-templates/test`), `src/OpenSlot.Api/Program.cs` (servis kaydı + `GET /email-preview/{token}`), `src/OpenSlot.Api/Api/AuditEndpoints.cs` (test uç etiketi)
- Test: `tests/OpenSlot.IntegrationTests/EmailPreviewTests.cs`

**Interfaces:**
- Produces: `class EmailPreviews(IMemoryCache)` singleton — `string Store(string html)` → token; `string? Get(string token)`. `EmailPreviews.Url(string token) => $"/email-preview/{token}"`.
- Produces: preview yanıtı e-posta kanalında `{ subject, body, length, previewUrl }`.

- [ ] **Step 1: Testler** — `Isletme_eposta_onizlemesi_tasarimli_html_adresi_doner` (POST preview Email → `previewUrl` dolu; GET o adres 200, `Content-Type` text/html, CSP başlığı Global Constraints'teki değer, gövde işletme adını ve `<table` içerir); `Bilinmeyen_onizleme_adresi_404`; `Sms_onizlemesinde_adres_yok` (`previewUrl` null); `Deneme_epostasi_sahibin_adresine_gider` (POST `/notification-templates/test` → 202; test kanalında alıcı = sahibin e-postası, konu `[Deneme] ` ile başlar); `Personel_deneme_gonderemez` (403).
- [ ] **Step 2:** `DOTNET_ROLL_FORWARD=Major dotnet test tests/OpenSlot.IntegrationTests --filter EmailPreviewTests` → derleme hatası / FAIL.
- [ ] **Step 3:** Uygula. Önizleme için örnek veriler mevcut preview ucundakilerle aynı; marka `new EmailBrand(tenant.Name, tenant.PrimaryColor)`. Deneme: `SignupMailer.SendAsync(new OutgoingMessage(me.Email, "[Deneme] " + subject, body, brand))`, SMTP yoksa (`!mailer.IsAvailable`) 400.
- [ ] **Step 4:** Aynı komut → PASS.

### Task 2: Platform e-postaları (veri, servis, yönetici uçları)

**Files:**
- Create: `src/OpenSlot.Api/Signup/PlatformEmails.cs`, migration `AddPlatformEmailTemplates`
- Modify: `src/OpenSlot.Api/Domain/Entities.cs` (`PlatformEmailTemplate { string Key; string Subject; string Body; DateTime UpdatedAt }`), `Data/OpenSlotDbContext.cs`, `Api/AdminEndpoints.cs`, `Api/SignupEndpoints.cs`, `Api/PasswordResetEndpoints.cs`, `Sites/SitePlanRequests.cs`, `Signup/Signup.cs` (`SignupMessages` kaldırılır), `Api/AuditEndpoints.cs`
- Test: `tests/OpenSlot.IntegrationTests/PlatformEmailTests.cs`

**Interfaces:**
- Produces: `enum PlatformEmailKind { SignupVerify, PasswordReset, SignupApproved, AlreadyRegistered, SitePlanRequest }`; `static class PlatformEmails` — `(string Subject, string Body) Default(PlatformEmailKind)`, `IReadOnlyList<(string Key, string Description)> Placeholders(PlatformEmailKind)`, `string? Validate(PlatformEmailKind, string? subject, string? body)`, `string Fill(string template, IReadOnlyDictionary<string,string> values)`, `Task<OutgoingMessage> RenderAsync(OpenSlotDbContext db, PlatformEmailKind kind, string recipient, IReadOnlyDictionary<string,string> values, CancellationToken ct)`, `IReadOnlyDictionary<string,string> Sample(PlatformEmailKind)`.
- Uçlar (`/api/admin`, `RequireRole(PlatformAdmin)`): `GET /email-templates` → `{ items: [{ key, label, subject, body, custom, defaultSubject, defaultBody, placeholders:[{key,description}], updatedAt }] }`; `PUT /email-templates/{key}` `{subject, body}`; `DELETE /email-templates/{key}`; `POST /email-templates/preview` `{key, subject, body}` → `{ subject, body, previewUrl }`; `POST /email-templates/test` `{key, subject, body}` → 202.

- [ ] **Step 1: Testler** — `Varsayilan_dogrulama_metni_mevcut_metinle_ayni` (Fill(Default(SignupVerify)) örnek değerlerle eski `SignupMessages.Verify` çıktısının metnini içerir: "kaydınızı tamamlamak üzere"); `Baglantisiz_metin_reddedilir` (PUT SignupVerify body'de `{baglanti}` yok → 400); `Bilinmeyen_degisken_reddedilir`; `Ozel_metin_kayitta_kullanilir` (PUT özel metin → POST /api/signup → kanal/LogLinks çıktısında özel metin); `Varsayilana_donulur` (DELETE → GET custom=false); `Yonetici_olmayan_erisemez` (işletme sahibi token'ı → 403); `Platform_onizlemesi_OpenSlot_markasiyla` (previewUrl gövdesinde "OpenSlot").
- [ ] **Step 2:** `--filter PlatformEmailTests` → FAIL.
- [ ] **Step 3:** Uygula; migration: `dotnet ef migrations add AddPlatformEmailTemplates -p src/OpenSlot.Api`. Mevcut dört `SignupMessages` metni ve site paketi metni varsayılan olur (metinler aynen; `{durum}` = "Yeni kayıt olan"/"Kayıtlı"). Doğrulama `NotificationTemplates.Validate` kurallarını izler (konu ≤200, tek satır; gövde ≤4000).
- [ ] **Step 4:** Tüm entegrasyon testleri → PASS.

### Task 3: Panel arayüzü

**Files:**
- Modify: `src/OpenSlot.Api/wwwroot/panel/js/notifications.js` (düzenleyicide e-posta önizleme çerçevesi + "Bana deneme gönder"), `src/OpenSlot.Api/wwwroot/panel/js/admin.js` (ROUTES'a `['epostalar', 'E-postalar', 'mail', renderEmails]`), `src/OpenSlot.Api/wwwroot/panel/app.css` (`.email-preview-frame`)
- Test: `tests/OpenSlot.UiTests/tests/email-templates.spec.js`

- [ ] **Step 1: Testler** — `isletme şablonunda e-posta önizlemesi çerçevede görünür` (Önizle → `iframe.email-preview-frame` görünür, çerçeve içinde işletme adı); `platform konsolunda e-postalar listelenir ve önizlenir` (5 satır; Düzenle → Önizle → çerçevede "OpenSlot"); konsol hatası yok, telefonda taşma yok.
- [ ] **Step 2:** `cd tests/OpenSlot.UiTests && npx playwright test email-templates` → FAIL (API yeniden kurulduktan sonra).
- [ ] **Step 3:** Uygula. Çerçeve: `h('iframe', { class: 'email-preview-frame', sandbox: '', title: 'E-posta önizlemesi', src: r.previewUrl })`. Konsol sayfası işletme düzenleyicisiyle aynı kalıp (tablo + modal).
- [ ] **Step 4:** `docker compose build api && docker compose up -d api`, tüm arayüz testleri → PASS.
