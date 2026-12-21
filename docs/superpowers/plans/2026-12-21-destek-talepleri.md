# Panelde destek talepleri: uygulama planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** İşletmeler panelden destek talebi açıp yazışır; platform yöneticisi konsolda yanıtlar ve kapatır; iki taraf e-postayla haberdar olur.

**Architecture:** `SupportTicket` + `SupportMessage` tabloları; durum geçişleri saf `SupportRules` sınıfında (birim testli).
İşletme uçları `/api/t/{slug}/support/*` (TenantFilter, tüm roller), konsol uçları `/api/admin/support/*` (PlatformAdmin),
tek dosyada `Api/SupportEndpoints.cs`. E-postalar mevcut `PlatformEmails` (düzenlenebilir) + `SignupMailer` ile.
Panelde yeni `js/support.js` görünümü, konsolda `admin.js` içine yeni ekran; müşteri sitelerinde `/yonetim` kenar çubuğuna bağlantı.

**Tech Stack:** .NET 8 / EF Core, xUnit, vanilla JS, PHP 8.3 (sites).

**Spec:** `docs/superpowers/specs/2026-12-21-destek-talepleri-design.md`

## Global Constraints

- Metinlerde "7/24", "anında", "aynı gün" gibi vaat yok; sayfa notu: "Yanıtımızı burada ve e-postanızda görürsünüz."
- Konu ≤150, mesaj ≤4000 karakter; işletme başına günde en fazla 20 yeni talep.
- Durumlar: Open ("Açık"), Answered ("Yanıtlandı"), Closed ("Kapandı").
- Destek adresi: `Support:Email`, boşsa `Pricing:ContactEmail`. `Support:Phone`, `Support:WhatsApp` isteğe bağlı.
- E-posta gönderilemezse talep yine kaydedilir (log).

## Review Focus

1. Bir işletmenin kullanıcısı başka işletmenin talebini id ile okuyamaz/yazamaz → 404.
2. Kapalı talebe işletme yazarsa → Open; platform yazarsa → Answered.
3. Günde 21. talep → 429 ve açıklama.
4. İşletme silinince talepleri ve mesajları da silinir (FK hatası yok).
5. Destek adresi hiç ayarlı değil → talep açılır, e-posta atlanır, panelde iletişim kutusu görünmez.

---

### Task 1: Veri, kurallar, uç noktalar, e-postalar

**Files:**
- Modify: `Domain/Entities.cs` (`SupportTicket`, `SupportMessage`, `SupportCategory`, `SupportStatus`), `Data/OpenSlotDbContext.cs`, migration `AddSupportTickets`
- Create: `Api/SupportEndpoints.cs` (`SupportRules` + uçlar), `Program.cs` (`app.MapSupport()`, `SupportOptions` bağlama)
- Modify: `Signup/PlatformEmails.cs` (`SupportNew`, `SupportReply`), `Api/Endpoints.cs` (işletme silme), `Api/AuditEndpoints.cs` (etiketler)
- Test: `tests/OpenSlot.Tests/SupportTests.cs`, `tests/OpenSlot.IntegrationTests/SupportTests.cs` (+ fixture `Support__Email`)

**Interfaces (Produces):**
- `SupportRules.Validate(string? category, string? subject, string? body, bool isNew) → string?`
- `SupportRules.AfterMessage(SupportStatus current, bool fromPlatform) → SupportStatus`
- İşletme: `GET /api/t/{slug}/support` → `{ contact:{email,phone,whatsapp}, tickets:[{id,category,subject,status,createdAt,lastMessageAt,unread}] }`;
  `POST /api/t/{slug}/support` `{category,subject,body}` → 201 `{id}`; `GET /api/t/{slug}/support/{id}` → talep + `messages:[{id,body,fromPlatform,author,createdAt}]` (okundu işaretler);
  `POST /api/t/{slug}/support/{id}/messages` `{body}`; `GET /api/t/{slug}/support/unread` → `{count}`.
- Konsol: `GET /api/admin/support?status=open|answered|closed|all` → liste (+ tenant adı/slug); `GET /api/admin/support/{id}` (+ sahip adı/e-posta/telefon);
  `POST /api/admin/support/{id}/messages` `{body}`; `POST /api/admin/support/{id}/close`, `/reopen`; `GET /api/admin/support/open-count` → `{count}`.

- [ ] **Step 1: Birim testleri** — `Validate`: boş konu/başlık/mesaj, bilinmeyen kategori, 151 karakter başlık, 4001 karakter mesaj → hata; geçerli → null; `isNew:false` başlık/kategori istemez.
  `AfterMessage`: (Open, false)→Open, (Answered, false)→Open, (Closed, false)→Open, (Open, true)→Answered, (Closed, true)→Answered.
- [ ] **Step 2: Entegrasyon testi** `Destek_talebi_isletme_ve_konsol_arasinda_yazisilir`: sahip talep açar → konsol listesinde Open, sayaç 1, `SupportNew` logda;
  başka işletmenin sahibi aynı id'yi okuyamaz (404); yönetici yanıtlar → Answered, işletmede `unread` 1, `SupportReply` logda; işletme talebi açınca unread 0;
  yönetici kapatır → Closed; işletme yazar → Open; 21. talep 429 (aynı testte ikinci işletmede döngüyle).
- [ ] **Step 3:** Testler KALDI. **Step 4:** Uygula. **Step 5:** Testler GEÇTİ (birim + tüm entegrasyon).

### Task 2: Panel destek sayfası

**Files:** Create `wwwroot/panel/js/support.js`; Modify `js/app.js` (ROUTES `destek`, grup İşletme, menü rozeti), `app.css`

- [ ] Sayfa: iletişim kutusu (ayarlıysa), "Yeni talep" formu (konu seçimi, başlık, mesaj), talepler listesi (durum çipi, okunmamış noktası), talep görünümü (yazışma + yanıt kutusu). Yerelde tarayıcıda: talep aç, listede gör.

### Task 3: Konsol ekranı ve site yönetimi bağlantısı

**Files:** Modify `js/admin.js` (ROUTES `destek`, Açık sayısı rozeti, liste + süzgeç, talep sayfası: yanıt, Kapat/Yeniden aç), `sites/templates/admin/frame.php` (+ `sites/tests/run.php`)

- [ ] Konsol: talebi yanıtla, kapat; panelde yanıtı ve rozeti gör. Site yönetimi kenar çubuğunda "Destek" → `{API}/panel/#/destek`; sites testleri geçer.
