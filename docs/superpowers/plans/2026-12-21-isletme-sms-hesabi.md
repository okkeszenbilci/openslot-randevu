# İşletmenin kendi Netgsm hesabıyla SMS — uygulama planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** İşletme sahibi kendi Netgsm hesabını panele bağlar; müşteri SMS'leri o hesaptan gider.

**Architecture:** Yeni `TenantSmsAccount` tablosu (şifre ASP.NET Data Protection ile şifreli; anahtarlar veritabanındaki
`DataProtectionKeys` tablosunda). Netgsm gönderimi kimlik bilgisini parametre alan `NetgsmClient`'a taşınır. Giden kutusu
(outbox) SMS'i işletmenin bağlı hesabı varsa ya da geliştirme/test "log" sağlayıcısı açıksa kuyruğa alır; gönderim görevi
SMS kaydını işletmenin hesabıyla gönderir. Panelde Ayarlar → Bildirimler'e "SMS (Netgsm)" kartı.

**Tech Stack:** ASP.NET Core 8 minimal API, EF Core (SQL Server), xUnit, vanilla JS panel, Playwright.

**Spec:** `docs/superpowers/specs/2026-12-21-isletme-sms-hesabi-design.md`

## Global Constraints

- Testler: `DOTNET_ROLL_FORWARD=Major dotnet test tests/OpenSlot.Tests` ve `... tests/OpenSlot.IntegrationTests` (Docker açık olmalı).
- Migration: `DOTNET_ROLL_FORWARD=Major dotnet tool run dotnet-ef migrations add AddTenantSmsAccounts --project src/OpenSlot.Api`.
- Şifre hiçbir API cevabında, logda, denetim kaydında, hata mesajında yer almaz.
- Yalnızca işletme sahibi (`RequireTenantRole(UserRole.Owner)`).
- Geliştirme/test "log" sağlayıcısı (`Notifications__Sms__Provider=log`) tüm işletmeler için çalışmaya devam eder; işletme hesabı varsa öncelik onda.
- Sunucu genelindeki `Notifications:Sms:Netgsm:{UserCode,Password,Header}` artık kullanılmaz; yalnızca `BaseUrl` kalır.
- Panel metinleri Türkçe; ürünün yapmadığı şeyi söylemez.
- Commit yalnızca kullanıcı isterse.

## Review Focus

1. Şifre alanı boş gönderilen PUT: kayıtlı şifre korunur (yeniden yazmak gerekmez); ilk kayıtta şifre zorunludur.
2. Başka işletmenin hesabı: A işletmesinin SMS kaydı B'nin hesabıyla gönderilmez (gönderim TenantId ile hesap arar).
3. Hesap kuyruktaki SMS gönderilmeden önce kaldırılırsa: kayıt "SMS hesabı bağlı değil." hatasıyla başarısız olur, yeniden denenmez.
4. Netgsm hata kodu (ör. 30) deneme SMS'inde 400 + Türkçe mesaj döner; şifre mesajda geçmez.
5. Uygulama yeniden başlayınca (yeni süreç) kayıtlı şifre hâlâ çözülür (anahtar veritabanında).

---

### Task 1: Şifre koruması ve hesap tablosu

**Files:**
- Modify: `src/OpenSlot.Api/Domain/Entities.cs` (yeni `TenantSmsAccount`, `DataProtectionKey`)
- Modify: `src/OpenSlot.Api/Data/OpenSlotDbContext.cs` (DbSet'ler, TenantId PK + Tenant'a cascade FK; UserCode/Header ≤ 50, Protected ≤ 2000)
- Create: `src/OpenSlot.Api/Notifications/SmsAccounts.cs` (`DbXmlRepository`, `SmsSecrets`)
- Modify: `src/OpenSlot.Api/Program.cs` (`AddDataProtection().SetApplicationName("OpenSlot")` + `XmlRepository = DbXmlRepository`)
- Migration `AddTenantSmsAccounts`

**Interfaces:**
- Produces: `TenantSmsAccount { int TenantId; string UserCode; string ProtectedPassword; string Header; bool Enabled; DateTime UpdatedAt }`;
  `SmsSecrets(IDataProtectionProvider)` → `string Protect(string)`, `string Unprotect(string)` (purpose `"OpenSlot.SmsPassword.v1"`).

- [ ] Integration test (Task 3'te endpoint üzerinden) yeterli; bu görevde derleme + migration: `dotnet build` hatasız, migration oluşur.

### Task 2: NetgsmClient ve gönderimin işletme hesabına bağlanması

**Files:**
- Modify: `src/OpenSlot.Api/Notifications/NotificationChannels.cs` — `NetgsmSmsChannel` kaldırılır; yerine
  `NetgsmClient(IHttpClientFactory, IOptions<NotificationOptions>)` → `Task SendAsync(NetgsmCredentials c, string phone, string body, CancellationToken ct)`
  (mevcut istek biçimi, `Error` eşlemesi ve "istek adresi loglanmaz" kuralı aynen). `record NetgsmCredentials(string UserCode, string Password, string Header)`.
- Modify: `NotificationOutbox.cs` — SMS kanalı: işletmenin `Enabled` hesabı varsa ya da log sağlayıcısı açıksa kuyruğa al.
- Modify: `NotificationWorker.cs` — SMS kaydı: hesap varsa `NetgsmClient` ile gönder; yoksa log sağlayıcısı açıksa onunla; ikisi de yoksa
  hata "SMS hesabı bağlı değil." ve kayıt `Failed` (yeniden denenmez).
- Modify: `CustomerEndpoints.cs` `/notifications` kanal görünümü — SMS satırı işletmenin durumunu söyler (Netgsm (BAŞLIK) / Sahte SMS / kapalı).
- Modify: `Endpoints.cs:236` bekleme listesi koşulu aynı mantığı kullanır (`SmsAvailableAsync(tenantId)`).
- Test: `tests/OpenSlot.Tests/NotificationTests.cs` — `NetgsmClient` sahte `HttpMessageHandler` ile: "00 123" kabul; "30" → istisna mesajı "Netgsm: kullanıcı adı / şifre hatalı ya da API erişimi kapalı (30)", mesajda şifre yok.

**Interfaces:**
- Produces: `SmsAccounts` (scoped) → `Task<NetgsmCredentials?> ForTenantAsync(int tenantId, CancellationToken ct)` (yalnızca `Enabled`), `Task<bool> SmsAvailableAsync(int tenantId, CancellationToken ct)`.

- [ ] Birim testleri yaz, kırmızıyı gör, uygula, yeşil; mevcut 510 birim testi yeşil kalır.

### Task 3: Panel API'si

**Files:**
- Modify: `src/OpenSlot.Api/Api/CustomerEndpoints.cs` (`MapNotifications` içinde)
  - `GET /api/t/{slug}/sms` → `{ connected, enabled, userCode, header, hasPassword, updatedAt }`
  - `PUT /sms` `{ userCode, password?, header, enabled }` — ilk kayıtta şifre zorunlu; boş şifre = kayıtlıyı koru. Hatalar: "Netgsm kullanıcı kodunu yazın.", "Netgsm şifresini yazın.", "Onaylı gönderici adını (başlık) yazın." Başlık ≤ 11 karakter ("Gönderici adı en fazla 11 karakter olabilir.").
  - `DELETE /sms` → 204
  - `POST /sms/test` `{ phone }` — telefon `Validation.ValidateOwnerPhone`; bağlı değilse 409 "Önce Netgsm hesabınızı kaydedin."; Netgsm hatası 400 `{ error }`; başarı 200 `{ ok: true }`. Hız sınırı `RateLimits.PublicWrite`.
- Modify: `Api/AuditEndpoints.cs` etiketler: "SMS hesabı kaydedildi", "SMS hesabı kaldırıldı", "Deneme SMS'i gönderildi".
- Modify: `tests/OpenSlot.IntegrationTests/ApiFixture.cs` — sahte Netgsm (`HttpListener`, 127.0.0.1 boş port): `usercode=hatali` → "30", diğerleri "00 1". Gelen istekleri saklar. `Notifications__Sms__Netgsm__BaseUrl` buna.
- Create: `tests/OpenSlot.IntegrationTests/SmsAccountTests.cs`:
  - `Sahip_netgsm_hesabini_baglar_sifre_geri_donmez` (GET'te `hasPassword=true`, yanıt gövdesinde şifre metni yok; boş şifreli PUT sonrası deneme yine başarılı)
  - `Deneme_sms_hatali_hesapta_turkce_hata` (400, "kullanıcı adı / şifre hatalı")
  - `Rezervasyon_smsi_isletmenin_hesabiyla_gider` (sahte Netgsm'e usercode ve başlık işletmeninki; başka işletmenin kaydı bu hesaptan gitmez)
  - `Hesap_kaldirilinca_bekleyen_sms_basarisiz_olur`
  - `Personel_sms_ayarini_goremez` (403)
- Not: gönderim görevi testte kapalı (`WorkerEnabled=false`); test, gönderimi tetiklemek için mevcut testlerin kullandığı yolu kullanır (yoksa `NotificationWorker`'ın tek tur metodunu çağıran yalnızca Development'ta açık bir uç eklenmez — önce mevcut testlere bakılır).

- [ ] Testleri yaz, kırmızı, uygula, yeşil; tüm entegrasyon paketi yeşil.

### Task 4: Panelde SMS kartı

**Files:**
- Modify: `src/OpenSlot.Api/wwwroot/panel/js/notifications.js` — "Kanallar" kartının teknik açıklaması yerine: "E-posta, adresini bırakan müşterilere gider. SMS için Netgsm hesabınızı aşağıdan bağlayın; SMS ücreti Netgsm hesabınızdan düşer." Yeni kart "SMS (Netgsm)": durum satırı, Kullanıcı kodu, Şifre (placeholder kayıtlıysa "Kayıtlı — değiştirmek için yazın"), Gönderici adı, "SMS gönder" onay kutusu, Kaydet, Bağlantıyı kaldır (onaylı), Deneme numarası + "Deneme SMS'i gönder" (başarıda "Netgsm mesajı kabul etti. Birkaç saniye içinde telefona ulaşır.").
- Modify: `app.css` gerekirse.

- [ ] `node --check`; yerelde tarayıcıda kaydet / hatalı deneme / kaldır.

### Task 5: Doğrulama

- [ ] Birim + entegrasyon + panel/mobil UI testleri yeşil.
- [ ] Yerelde: sahte Netgsm yokken hatalı hesap → Türkçe hata görülür; yerel demo işletmede bağlantı kaldırılır (yerel veri temiz kalır).
