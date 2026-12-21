# Kayıt formu: iletişim telefonu ve alan adı talebi: uygulama planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Kayıtta sahibin telefonunu zorunlu almak; Profesyonel seçende alan adını canlı kontrol edip durumuyla saklamak ve konsolda/satış e-postasında göstermek.

**Architecture:** `DomainRegistry` (Sites) kayıt edilebilir adı çıkarır ve RDAP/TRABIS whois ile `DomainRegistration` döner;
`IDomainRegistry` arayüzü üzerinden DI'a girer, test/dev için `Sites:StaticRegistry` sabit yanıtları önce bakılır.
Kayıt uç noktası telefon ve alan adını doğrular, durumu sunucuda hesaplar, `SignupRequest` → `Tenant`/`User`'a taşır.
Panel formu (`app.js`) ve konsol (`admin.js`) yeni alanları gösterir.

**Tech Stack:** .NET 8 / EF Core (SQL Server), xUnit, vanilla JS, Playwright UI testleri.

**Spec:** `docs/superpowers/specs/2026-12-21-kayit-telefon-alan-adi-design.md`

## Global Constraints

- Telefon yalnızca konsol ve satış e-postasında görünür; sitede/widget'ta/randevu e-postalarında asla.
- Emin olunamayan her alan adı durumu `Unknown` ("Bu alan adını otomatik kontrol edemedik; ekibimiz kontrol edip size dönecek.").
- Dış çağrı zaman aşımı 4 sn; sonuç önbelleği 10 dk; IANA önyükleme önbelleği 24 saat. Dış servis hatası kaydı engellemez.
- Alan adı yalnızca `sitePlan = professional` ile kabul edilir.
- Telefon hata metni: "Size ulaşabilmemiz için geçerli bir telefon numarası yazın." (en az 10 rakam, mevcut `PhonePattern`).
- Testler: `dotnet test tests/OpenSlot.Tests` ve `dotnet test tests/OpenSlot.IntegrationTests` (yerel SQL Server, `docker compose up -d db`).

## Review Focus

1. `www.isletmem.com.tr`, `Isletmem.COM`, `https://isletmem.com/` girdileri → `isletmem.com.tr` / `isletmem.com` sorgulanır.
2. Platform alan adı altındaki ad (`x.siteler.test`) → reddedilir.
3. Temel/Ücretsiz paketle `domain` gönderilirse → 400.
4. Dış servis yanıt vermiyor (whois zaman aşımı, RDAP 500) → `Unknown`, kayıt başarılı.
5. Mevcut, telefonsuz kullanıcılar ve yönetici onayı yolu (`CompleteAsync(byAdmin: true)`) → bozulmaz; telefonsuz eski istekler de işletmeye dönüşür.

---

### Task 1: Alan adı sorgusu (`DomainRegistry`)

**Files:**
- Create: `src/OpenSlot.Api/Sites/DomainRegistry.cs`
- Modify: `src/OpenSlot.Api/Sites/Sites.cs` (`SiteOptions.StaticRegistry`), `src/OpenSlot.Api/Program.cs` (DI, `AddMemoryCache`, adlı `HttpClient`)
- Test: `tests/OpenSlot.Tests/DomainRegistryTests.cs`

**Interfaces:**
- Produces: `enum DomainRegistration { Registered, Available, Unknown }` (`OpenSlot.Api.Domain`, Entities.cs).
- Produces: `static class DomainRegistry` — `bool TryRegistrable(string? input, string? baseDomain, out string domain, out string error)`; `DomainRegistration ParseWhois(string text)`; `DomainRegistration FromRdapStatus(int status)`; `string? RdapBase(JsonDocument bootstrap, string domain)`.
- Produces: `interface IDomainRegistry { Task<DomainRegistration> CheckAsync(string domain, CancellationToken ct); }` ve `sealed class LiveDomainRegistry : IDomainRegistry` (önce `SiteOptions.StaticRegistry[domain]` = "registered"/"available"/"unknown", sonra önbellek, sonra `.tr` → whois, diğer → RDAP).

- [ ] **Step 1: Testleri yaz**

```csharp
[Theory]
[InlineData("isletmem.com", "isletmem.com")]
[InlineData("www.Isletmem.COM", "isletmem.com")]
[InlineData("https://isletmem.com/", "isletmem.com")]
[InlineData("www.isletmem.com.tr", "isletmem.com.tr")]
[InlineData("randevu.isletmem.com.tr", "isletmem.com.tr")]
[InlineData("isletmem.tr", "isletmem.tr")]
[InlineData("shop.isletmem.net", "isletmem.net")]
public void Kayit_edilebilir_ad(string input, string expected) { Assert.True(DomainRegistry.TryRegistrable(input, "siteler.test", out var d, out _)); Assert.Equal(expected, d); }

[Theory] [InlineData("")] [InlineData("isletmem")] [InlineData("x.siteler.test")] [InlineData("siteler.test")]
public void Gecersiz_ya_da_platform_adi_reddedilir(string input) => Assert.False(DomainRegistry.TryRegistrable(input, "siteler.test", out _, out var e) || e == "");

[Fact] public void Whois_yorumu()
{
    Assert.Equal(DomainRegistration.Available, DomainRegistry.ParseWhois("No match found for x.com.tr"));
    Assert.Equal(DomainRegistration.Registered, DomainRegistry.ParseWhois("** Domain Name: google.com.tr\nDomain Status: Active"));
    Assert.Equal(DomainRegistration.Unknown, DomainRegistry.ParseWhois("Query limit exceeded"));
}
[Fact] public void Rdap_yorumu()
{
    Assert.Equal(DomainRegistration.Registered, DomainRegistry.FromRdapStatus(200));
    Assert.Equal(DomainRegistration.Available, DomainRegistry.FromRdapStatus(404));
    Assert.Equal(DomainRegistration.Unknown, DomainRegistry.FromRdapStatus(500));
}
[Fact] public void Rdap_onyukleme_tld_bulur()
{
    using var doc = JsonDocument.Parse("""{"services":[[["com","net"],["https://rdap.verisign.com/com/v1/"]]]}""");
    Assert.Equal("https://rdap.verisign.com/com/v1/", DomainRegistry.RdapBase(doc, "isletmem.com"));
    Assert.Null(DomainRegistry.RdapBase(doc, "isletmem.xyz"));
}
```

- [ ] **Step 2:** `dotnet test tests/OpenSlot.Tests --filter DomainRegistry` → derleme hatası (tür yok).
- [ ] **Step 3:** Uygula. `TryRegistrable`: `DomainNames.TryNormalize` (şema/yol temizliği öncesinde `Uri` ile ya da elle), `www.` at, en az iki etiket; `.tr` ikinci düzey listesi spec'teki gibi (son 3 etiket), değilse son 2; `DomainNames.IsUnder(d, baseDomain)` ya da eşitse hata "Bu adres OpenSlot'un kendi alan adı; kendi alan adınızı yazın.". Biçim hatası: "Alan adını isletmem.com biçiminde yazın.". Whois: `TcpClient` → `whois.trabis.gov.tr:43`, `domain\r\n`, 4 sn. RDAP: adlı `HttpClient` ("rdap", 4 sn, yönlendirme izlenir), `Accept: application/rdap+json`.
- [ ] **Step 4:** Testler GEÇTİ.

### Task 2: Veri ve kayıt uç noktası

**Files:**
- Modify: `src/OpenSlot.Api/Domain/Entities.cs` (`User.Phone`, `SignupRequest.OwnerPhone/RequestedDomain/RequestedDomainStatus`, `Tenant.RequestedDomain/RequestedDomainStatus`), `src/OpenSlot.Api/Data/OpenSlotDbContext.cs` (uzunluklar: telefon 30, alan adı 253; enum string olarak mevcut kalıba göre)
- Create: migration `AddSignupPhoneAndDomain` (`dotnet ef migrations add` — araç `dotnet-tools.json`'da)
- Modify: `src/OpenSlot.Api/Api/SignupEndpoints.cs`, `src/OpenSlot.Api/Sites/SitePlanRequests.cs`, `src/OpenSlot.Api/Signup/PlatformEmails.cs`
- Test: `tests/OpenSlot.Tests/SignupTests.cs`, `tests/OpenSlot.IntegrationTests/ApiTests.cs` (+ fixture `Sites__StaticRegistry__*`), diğer `api/signup` çağrılarına `phone`

**Interfaces:**
- Consumes: Task 1 `DomainRegistry.TryRegistrable`, `IDomainRegistry`.
- Produces: `SignupDto(..., string? SitePlan = null, string? Phone = null, string? Domain = null)`; `GET /api/signup/domain?value=` → `{ ok: bool, domain: string?, status: "registered"|"available"|"unknown"|null, error: string? }`; `SitePlanRequests.DomainLine(string? domain, DomainRegistration? status) → string`.

- [ ] **Step 1: Birim testleri** (`SignupTests`): `Valid()` telefon `"0555 123 45 67"` ile; `{ Valid() with { Phone = null }, "telefon" }`, `{ Valid() with { Phone = "12345" }, "telefon" }`, `{ Valid() with { Domain = "isletmem.com" }, "Profesyonel" }` (sitePlan none), `Valid() with { SitePlan = "professional", Domain = "isletmem.com" }` geçerli, `Valid() with { SitePlan = "professional", Domain = "olmaz" }` hata "biçiminde". `DomainLine`: `("isletmem.com", Available)` → `"isletmem.com (henüz alınmamış, satın alınması gerekiyor)"`, `(…, Registered)` → `"isletmem.com (kayıtlı)"`, `(…, Unknown)` → `"isletmem.com (otomatik kontrol edilemedi)"`, `(null, null)` → `"belirtilmedi"`.
- [ ] **Step 2: Entegrasyon testi** `Kayit_telefon_ve_alan_adi_isletmeye_tasinir`: fixture `Sites__StaticRegistry__bos-alan.test=available`, `Sites__StaticRegistry__alinmis-alan.test=registered`. `GET /api/signup/domain?value=www.bos-alan.test` → `ok=true, domain="bos-alan.test", status="available"`; `value=x.siteler.test` → `ok=false`. Profesyonel + `domain="bos-alan.test"` + `phone` ile kayıt, doğrula → konsol `GET /api/admin/tenants/{id}` sahibin `phone`'u ve `requestedDomain="bos-alan.test"`, `requestedDomainStatus="available"`; `basic` + domain → 400; telefonsuz → 400. Var olan tüm `api/signup` POST'larına `phone = "0555 123 45 67"` eklenir.
- [ ] **Step 3:** Testleri çalıştır → KALDI.
- [ ] **Step 4:** Uygula: entity + migration; `Validate` (telefon zorunlu; domain yalnız professional); `GET /domain` (`TryRegistrable` → `IDomainRegistry`; `RateLimits.PublicRead`); POST durumu sunucuda hesaplar (`try/catch` → Unknown) ve isteğe yazar; `CompleteAsync` `Tenant.RequestedDomain*` ve `User.Phone` kopyalar; `NotifyAsync` + şablona `{telefon}`, `{alan_adi}` (varsayılan gövdeye "Telefon: {telefon}\nAlan adı: {alan_adi}" satırları, açıklama ve örnek değerler).
- [ ] **Step 5:** Testler GEÇTİ.

### Task 3: Konsol

**Files:**
- Modify: `src/OpenSlot.Api/Api/AdminEndpoints.cs` (liste: `owner = { name, email, phone }`; işletme ayrıntısı: kullanıcılarda `phone`, `requestedDomain`, `requestedDomainStatus`; kayıt istekleri: `phone`, `domain`, `domainStatus`), `src/OpenSlot.Api/wwwroot/panel/js/admin.js`
- Test: Task 2 entegrasyon testinin konsol iddiaları; tarayıcıda yerel kontrol

- [ ] **Step 1:** Uç noktalara alanları ekle (Task 2 testindeki iddialar bunları kapsar).
- [ ] **Step 2:** `admin.js`: liste sahip hücresinde telefon (küçük, `tel:`); işletme sayfasında sahip satırında telefon ve "Kayıtta istenen alan adı" satırı (durum çipi: Boşta → `chip-pending` "Satın alınmamış", Kayıtlı → "Kayıtlı", Bilinmiyor → "Kontrol edilemedi"); Kayıt istekleri tablosuna Telefon ve Alan adı sütunları.

### Task 4: Kayıt formu

**Files:**
- Modify: `src/OpenSlot.Api/wwwroot/panel/js/app.js` (`renderSignup`, `renderSignupSent`), `src/OpenSlot.Api/wwwroot/panel/app.css` (gerekirse)
- Test: `tests/OpenSlot.UiTests/tests/landing.spec.js` (kayıt akışı telefonu doldurur), tarayıcıda yerel kontrol

- [ ] **Step 1:** Hesap adımına Telefon (`type=tel`, `autocomplete=tel`, `maxlength=30`, ipucu "Size ulaşmamız için; sitenizde görünmez."); istemci doğrulaması en az 10 rakam.
- [ ] **Step 2:** Paket adımı: Profesyonel'de görünen "Alan adınız (isteğe bağlı)" alanı + `aria-live` durum satırı; kısa ad kontrolüyle aynı 300 ms kalıp; mesajlar spec'teki dört durum + boş not; geçersizse "Devam" engellenir; diğer paketlerde gizli ve gönderilmez.
- [ ] **Step 3:** `renderSignupSent`: Profesyonel ve durum available/unknown ise "Alan adınız için sizi arayacağız." cümlesi.
- [ ] **Step 4:** UI testinde telefonu doldur; yerelde `http://localhost:5080/panel/#/kayit?paket=profesyonel` ile dört durumu ve kaydı doğrula (yerel Mailpit), konsolda sonuçları gör.
