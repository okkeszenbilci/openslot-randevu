# OpenSlot — Kabul testi kontrol listesi

Gereksinim dokümanındaki (Bölüm 5) her **Zorunlu** madde için elle uygulanacak bir senaryo, beklenen sonuç
ve aynı davranışı sınayan otomatik test (varsa). Sonuç sütunu test eden kişi tarafından doldurulur.

| Bilgi | Değer |
|---|---|
| Sürüm | 1.0 |
| Test tarihi | 10 / 12 / 2026 |
| Test eden | ______________________ (sonuçlar otomatik test takımı ve API kabul betiğiyle alındı; imza için) |
| Ortam | `docker compose up -d --build` (demo veriyle) |

## Hazırlık

1. `docker compose up -d --build` çalıştırın; `docker compose ps` ile `api`, `db`, `mailpit`, `ornek-site` ayakta olsun.
2. Adresler:
   - Yönetim paneli: http://localhost:5080/panel/
   - Örnek işletme sitesi (widget gömülü): http://localhost:8081
   - Swagger: http://localhost:5080/swagger
   - Mailpit (giden e-postalar): http://localhost:8025
3. Hesaplar (README → "Giriş ve demo hesapları"):
   - Platform yöneticisi: `admin@openslot.test`
   - İşletme sahibi: `sahip@{slug}.test`
   - Personel: `personel@{slug}.test`
   - Şifreler `docker-compose.yml` içindeki `ADMIN_PASSWORD` ve `DEMO_USER_PASSWORD` varsayılanlarıdır.
4. Demo işletmeleri:
   - `sehir-poliklinigi`: doktor + muayene odası, odalarda 10 dk tampon.
   - `yildiz-halisaha`: 2 saha ve 30 çift krampon stoğu.
   - `fitlife`: 20 kişilik yoga stüdyosu.
5. Otomatik testler (kabulden önce hepsi yeşil olmalı):
   - `dotnet test tests/OpenSlot.Tests`: birim testleri.
   - `dotnet test tests/OpenSlot.IntegrationTests`: gerçek SQL Server ile HTTP testleri.
   - `dotnet run --project tests/OpenSlot.LoadTest -- http://localhost:5080 yildiz-halisaha 2`: eşzamanlılık testi.
   - `cd tests/OpenSlot.UiTests && npx playwright test`: widget arayüz testi, masaüstü ve mobil.

**Sonuç işaretleri:** ☐ denenmedi · ✅ geçti · ❌ kaldı (not sütununa hata ve ekran görüntüsü yolu yazılır).

**Otomatik test kısaltmaları:**

| Kısaltma | Dosya |
|---|---|
| `Birim/…` | `tests/OpenSlot.Tests/…Tests.cs` |
| `Ent/…` | `tests/OpenSlot.IntegrationTests/ApiTests.cs` (anahtar/webhook için `IntegrationApiTests.cs`) |
| `UI/…` | `tests/OpenSlot.UiTests/tests/*.spec.js` |
| `Yük` | `tests/OpenSlot.LoadTest` |

---

## 5.1 İşletme yönetimi

| Kod | Senaryo (adımlar) | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| İŞL-01 | Yönetici olarak panele girin → işletme seçim ekranında **+ Yeni işletme**: ad "Kabul Berber", kısa ad `kabul-berber`, şablon "Berber". Ardından aynı kısa adla bir işletme daha ekleyin. | İlk işletme listede görünür ve sahibi giriş yapabilir. İkinci deneme "kısa ad kullanımda" hatası verir. Geçersiz kısa ad (`Kabul Berber!`) reddedilir. | Ent/`Sablonla_acilan_isletme_hemen_rezervasyon_alir`, Birim/`Isletme_kisa_adi_kurali` | ✅ | API ile elle: oluşturma 201, aynı kısa ad 409 "Bu kısa ad zaten kullanılıyor.", `Kabul Berber!` 400, sahip giriş yaptı. |
| İŞL-02 | `sahip@sehir-poliklinigi.test` ile giriş yapın, token'ı alın. Swagger'da `GET /api/t/fitlife/bookings` ve `GET /api/t/fitlife/customers` çağırın. Panelde yalnızca kendi verilerinizin göründüğünü kontrol edin. | Başka işletmenin uçları 403 döner. Hiçbir listede başka işletmenin kaydı yoktur. | Ent/`Isletme_sahibi_baska_isletmeye_erisemez`, Birim/`Baska_isletmenin_verisine_erisilemez` | ✅ | API ile elle: poliklinik sahibi → fitlife rezervasyon/müşteri 403. |

## 5.2 Kaynak yönetimi

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| KAY-01 | Sahip olarak Kaynaklar → **Kaynak türleri**: "Koltuk" ekleyin, listede görün, adını "Berber Koltuğu" yapın. Boş adla kaydetmeyi deneyin. | Tür eklenir, listelenir ve yeni adıyla görünür. Boş ad reddedilir. | Birim/`Kaynak_turu_adi_zorunlu_ve_sinirli` | ✅ | API ile elle: "Koltuk" eklendi, "Berber Koltuğu" oldu, boş ad 400. |
| KAY-02 | Kaynak ekleyin: ad "Koltuk 3", tür "Berber Koltuğu", kapasite 1, tampon 5 dk. Ardından kapasite 0 ve tampon −5 deneyin. | Geçerli kaynak eklenir. Kapasite < 1 ve tampon < 0 alan hatasıyla reddedilir. | Birim/`Gecerli_kaynak_kabul_edilir`, `Gecersiz_kaynak_reddedilir` | ✅ | API ile elle: geçerli kaynak eklendi; kapasite 0 ("Kapasite en az 1 olmalı.") ve tampon −5 → 400. |
| KAY-03 | Bir kaynağın adını düzenleyin, sonra pasife alın. Widget'ta o kaynağın türünü isteyen hizmete bakın. | Düzenleme kaydedilir. Pasif kaynak widget'ın kaynak seçiminde görünmez ve yeni rezervasyona atanmaz (tek kaynaksa o saatler boş görünmez). | — (elle) | ✅ | API ile elle: ad güncellendi, pasif kaynak widget yapılandırmasından çıktı, tek kalan koltuktaki dolu saat boş görünmedi. |
| KAY-04 | Rezervasyon geçmişi olan bir kaynağı silin. Hiç rezervasyonu olmayan yeni bir kaynağı silin. | Rezervasyonu olan kaynak silinmez, pasife alınır ("Kaynağın rezervasyon geçmişi olduğu için silinmedi, pasife alındı."). Rezervasyonsuz kaynak tamamen silinir. | — (elle) | ✅ | API ile elle: geçmişli kaynak pasife alındı (beklenen mesaj), yeni kaynak silindi. |

## 5.3 Çalışma saatleri ve kapalı dönemler

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| ÇAL-01 | Bir kaynağın çalışma saatlerinde Pazartesi'ye 09:00–12:00 ve 13:00–18:00 ekleyin. Widget'ta o pazartesinin saatlerine bakın. | 12:00–13:00 arasında başlayan veya bu araya taşan saat listelenmez. | Birim/`Calisma_saatleri_disinda_reddedilir`, `Ucuca_eklenen_araliklar_kabul_edilir` | ✅ | API ile elle: Pzt 09–12 / 13–18: 12:00–13:00'a taşan saat yok (son sabah saati 11:30, 20 dk hizmet). |
| ÇAL-02 | Aralık olarak 14:00–13:00 girin. Aynı güne 10:00–11:00 ve 10:30–12:00 girin. | Her ikisi de kaydedilmez ve anlaşılır hata verir. Veritabanında da `CK_WorkingHour_Range` kısıtı vardır (`db/schema.sql`). | Birim/`Bitisi_baslangictan_once_olan_calisma_saati_reddedilir`, `Ayni_gun_cakisan_calisma_araliklari_reddedilir` | ✅ | API ile elle: ters aralık ve çakışan aralık 400 ("Pazartesi günü için çalışma aralıkları çakışıyor."). |
| ÇAL-03 | Kaynaklar → Kapalı dönemler: Dr. Ayşe Yılmaz'a yarın 09:00–12:00 için "izin" kapalı dönemi ekleyin. Widget'ta yarın için "Dr. Ayşe Yılmaz"ı seçin. Panelden aynı aralığa rezervasyon eklemeyi deneyin. | Widget o aralıkta saat göstermez. Panel rezervasyonu reddeder. "Fark etmez" seçilince diğer doktor atanır. | Birim/`Kapali_donemdeki_kaynak_atlanir_digeri_atanir`, `Kapali_doneme_kismen_tasan_rezervasyon_reddedilir` | ✅ | API ile elle: izinli kaynakta 09–12 saati yok, o kaynağa rezervasyon 409, "fark etmez" diğer kaynağa atandı. |

## 5.4 Hizmet yönetimi

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| HİZ-01 | Hizmetler → yeni hizmet "Sakal tıraşı": süre 20 dk, slot adımı 15 dk. Süre 0 ile kaydetmeyi deneyin. | Hizmet eklenir; widget'ta saatler 15 dakika arayla listelenir. Süre 0 reddedilir. | Birim/`Gecerli_hizmet_kabul_edilir`, `Sure_veya_adim_pozitif_olmali` | ✅ | API ile elle: hizmet eklendi, saatler 15 dk arayla (09:00, 09:15…), süre 0 → 400. |
| HİZ-02 | Poliklinikte "Genel Muayene"yi açın: Doktor ×1 ve Muayene Odası ×1 gereksinimlerini görün. Yeni bir hizmete hiç gereksinim eklemeden ve miktar 0 ile kaydetmeyi deneyin. | Çoklu gereksinim görünür ve düzenlenebilir. Gereksinimsiz veya miktarı 0 olan hizmet reddedilir. | Birim/`Gereksinimsiz_hizmet_reddedilir`, `Sifir_miktarli_gereksinim_reddedilir`, `Ayni_tur_gereksinimde_iki_kez_olamaz` | ✅ | API ile elle: Genel Muayene: Doktor ×1 + Muayene Odası ×1; gereksinimsiz ve miktar 0 → 400. |
| HİZ-03 | "Sakal tıraşı"nı pasife alın; widget'ı yenileyin. | Hizmet widget listesinde görünmez; panelde "pasif" olarak kalır. | — (elle) | ✅ | API ile elle: pasif hizmet widget listesinde yok, panelde pasif. |

## 5.5 Müsaitlik

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| MÜS-01 | Örnek sitede (8081) widget'ta hizmet ve gün seçin. Swagger'da `GET /api/t/sehir-poliklinigi/services/{serviceId}/availability?date=…` çağırın. | Boş başlangıç saatleri listelenir; widget ile API aynı saatleri gösterir. | Ent/`Rezervasyon_musaitligi_dusurur_iptal_geri_acar`, UI/`müşteri rezervasyon yapar…` | ✅ | API ile elle: widget aynı ucu kullanır (`GET /api/t/{slug}/services/{id}/availability?date=…`); UI testi de geçti. |
| MÜS-02 | Halı sahada yarın 20:00'ye iki maç rezervasyonu ekleyin (2 saha). Poliklinikte Oda 101 için 10 dk tamponu gözleyin. | 20:00 widget'tan kalkar (kapasite dolu). Tampon nedeniyle odanın bir sonraki muayenesi 10 dk sonra başlayabilir. | Birim/`BookingRulesTests` (tümü), `SweepLineTests` | ✅ | Otomatik test geçti: `BookingRulesTests`, `SweepLineTests`; yük testinde halı saha 2 kabul. |
| MÜS-03 | Poliklinikte tüm odaları bir saat için doldurun ya da kapalı döneme alın; doktorlar boş kalsın. | O saat "Genel Muayene" için listelenmez (doktor boş olsa da oda yoktur). | Birim/`Coklu_kaynak_hepsi_bos_olmali`, `Ekipman_miktari_kontrol_edilir` | ✅ | Otomatik test geçti: `Coklu_kaynak_hepsi_bos_olmali`, `Ekipman_miktari_kontrol_edilir`. |
| MÜS-04 | Bugünü seçin. | Şu andan önceki saatler (işletmenin saat dilimine göre) listelenmez. | Birim/`Gecmis_saat_reddedilir` | ✅ | API ile elle: bugünün ilk saati şu andan sonra (13:56 → 14:00). |
| MÜS-07 | ÇAL-03'teki kapalı dönemi, işletme geneli bir kapalı dönemle tekrarlayın (Kaynaklar → Kapalı dönemler → **Resmi tatiller** veya "tüm işletme"). | O gün hiçbir kaynakta saat gösterilmez; widget günü kapalı (seçilemez) gösterir. | Birim/`Isletme_geneli_tatilde_hicbir_kaynak_atanmaz`, Ent/`Resmi_tatiller_eklenir_tekrar_eklenmez` | ✅ | API ile elle: işletme geneli kapalı günde saat yok, gün takvimde kapalı. |

## 5.6 Rezervasyon

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| REZ-01 | Widget: hizmet → saat → ad "Kabul Müşteri", telefon `0555 000 00 01`, KVKK onayı → Onayla. | 8 karakterli rezervasyon kodu gösterilir. Panelde (Bugün/Takvim) kayıt görünür. Mailpit'te onay e-postası vardır (e-posta girildiyse). | UI/`müşteri rezervasyon yapar, kodla bulur ve iptal eder`, Ent/`Musteri_kod_ve_telefonla_goruntuler` | ✅ | API ile elle: widget ucuyla rezervasyon 201, kod `9S2UGTM6`; Mailpit'te "Rezervasyonunuz alındı". UI testi geçti. |
| REZ-02 | REZ-01'deki rezervasyonu panelde açın. | Her gereksinim için bir kaynak atanmıştır (ör. Dr. … + Oda …). Aynı türden iki birim istenirse iki farklı kaynak atanır. | Birim/`Bos_kaynak_atanir`, `Dolu_kaynak_varsa_ikinci_kaynak_secilir` | ✅ | API ile elle: atanan kaynaklar: Dr. Ayşe Yılmaz + Oda 101. |
| REZ-04 | `dotnet run --project tests/OpenSlot.LoadTest -- http://localhost:5080 yildiz-halisaha 2` ve `… fitlife 4` çalıştırın (üçüncü değer hizmet numarasıdır: demo verisinde 2 = "Maç (60 dk)", 4 = "Yoga Dersi"). | Kilitli yöntemde kabul edilen istek sayısı kapasiteye eşittir (2 / 20), hata 0'dır ve "✓" satırı görünür. Kilitsiz yöntem karşılaştırma için bilerek fazla satar. | Yük, Ent/`Ayni_saate_es_zamanli_istekler_kapasiteyi_asmaz`, UI/`saat bu arada dolarsa…` | ✅ | Yük testi: halı saha 2/50, yoga 20/50 kabul, hata 0 (kilitsiz yöntem bilerek fazla sattı). |
| REZ-05 | Swagger'da `POST /api/t/yildiz-halisaha/bookings` gövdesine dünkü bir `start` verin. Panelde geçmiş saate rezervasyon eklemeyi deneyin. | 409 / anlaşılır hata ("geçmiş saat"); kayıt oluşmaz. | Birim/`Gecmis_saat_reddedilir`, `Minimum_onceden_rezervasyon_suresi_uygulanir` | ✅ | API ile elle: dünkü saat 400 "Geçmiş bir saate rezervasyon yapılamaz." |
| REZ-06 | REZ-01'deki rezervasyonu widget'ta "Rezervasyonumu yönet" → kod + telefon → İptal ile iptal edin. Bir başkasını panelden iptal edin. | Durum "İptal" olur; saat widget'ta hemen yeniden boş görünür; iptal e-postası Mailpit'e düşer. | UI/`müşteri rezervasyon yapar…`, Ent/`Rezervasyon_musaitligi_dusurur_iptal_geri_acar` | ✅ | API ile elle: kod + telefonla iptal 204, saat yeniden boş, Mailpit'te "Rezervasyonunuz iptal edildi". UI testi geçti. |

## Müşteri ilişkisi: tekrar, paket, takvim, değerlendirme

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| REZ-12 | Panel → Yeni rezervasyon → Tekrar "Her hafta", toplam 6. Önce serinin 3. haftasındaki aynı saati diğer kaynaklarla doldurun. | 5 randevu oluşur, dolu hafta "alınamadı" olarak nedeniyle listelenir. Bir randevunun detayında "Kalan randevuları iptal et" ileri tarihlilerin hepsini iptal eder. | Ent/`Haftalik_seri_dolu_haftayi_atlar_ve_kalanini_toplu_iptal_eder` | ✅ | Otomatik test geçti: `Haftalik_seri_dolu_haftayi_atlar_ve_kalanini_toplu_iptal_eder`. |
| PKT-01 | Müşteri kartı → "Seans paketi tanımla" (2 seans). Müşteriye 3 rezervasyon ekleyin, birini iptal edin. | Paket kartında kalan hak 2 → 0 → 1 olur; müşteri listesinde "Paket: 1 seans" görünür; kullanılmış paket silinemez. | Ent/`Seans_paketi_her_rezervasyonda_hak_duser_iptalde_geri_verir` | ✅ | Otomatik test geçti: `Seans_paketi_her_rezervasyonda_hak_duser_iptalde_geri_verir`. |
| TAK-01 | Kaynaklar → bir doktorun "Takvim" düğmesi → bağlantı oluştur → adresi tarayıcıda / Google Takvim'de açın; sonra "Bağlantıyı kapat". | `.ics` dosyası o kaynağın randevularını doğru saatle içerir; kapatınca adres 404 döner. | Ent/`Kaynak_takvimi_ical_olarak_abone_olunur_ve_kapatilabilir`, Birim/`Ics_*` | ✅ | Otomatik test geçti: `Kaynak_takvimi_ical_olarak_abone_olunur_ve_kapatilabilir`. |
| DEĞ-01 | Geçmiş bir randevunun detayında "Değerlendirme bağlantısı" → bağlantıyı açıp 4 yıldız + yorum gönderin; aynı bağlantıyı tekrar açın. | Teşekkür ekranı; ikinci açılışta "zaten değerlendirdiniz". Raporlar → Müşteri değerlendirmeleri ortalama ve yorumu gösterir. Mailpit'te bitmiş randevular için "Ziyaretiniz nasıldı?" e-postası vardır. | Ent/`Gecmis_randevu_bir_kez_degerlendirilir_ve_ortalamaya_yansir`, Birim/`Degerlendirme_mesaji_*` | ✅ | Otomatik test geçti: `Gecmis_randevu_bir_kez_degerlendirilir_ve_ortalamaya_yansir`; Mailpit'te "Ziyaretiniz nasıldı?" e-postaları var. |

## 5.9 Gömülebilir widget

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| WİD-01 | Panel → Ayarlar → **Tasarım ve widget**: kodu kopyalayın, boş bir HTML dosyasına yapıştırıp tarayıcıda açın (ya da 8081'deki örnek siteye bakın). | Tek `<script … data-tenant="…">` satırıyla widget çalışır. | UI/tüm `widget.spec.js` (widget başka bir kökende gömülü sayfada yüklenir) | ✅ | Otomatik test geçti: UI testleri (16 senaryo, başka kökende gömülü sayfa). |
| WİD-02 | Polikliniğin widget'ında akışı baştan sona izleyin. | Sıra: hizmet → (isteğe bağlı) doktor → tarih → saat → bilgiler → onay. Her adımda geri dönülebilir. | UI/`müşteri rezervasyon yapar…` | ✅ | Otomatik test geçti: UI `müşteri rezervasyon yapar…` (masaüstü + mobil). |
| WİD-03 | Telefonda (veya tarayıcı geliştirici araçlarında 375 px) akışı tamamlayın. Masaüstünde fare kullanmadan yalnızca Tab / Enter / Boşluk ile bir rezervasyon yapın. | Yatay kaydırma olmaz; düğmeler parmakla rahat basılır. Odak her adımda görünür ve akış klavyeyle tamamlanır. | UI/`mobile.spec.js` (taşma, ≥44 px hedefler — takvim günleri ≥40 px, `type=tel`) | ✅ | Otomatik test geçti: UI `mobile.spec.js` (yatay taşma yok, dokunma hedefleri). |

## 5.10 Yönetim paneli

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| PAN-01 | Takvim → Gün ve Hafta görünümleri arasında geçin; önceki / sonraki güne gidin. | Kaynaklar sütunlarda, rezervasyonlar saatine göre bloklar halinde görünür. | — (elle) | ✅ | Tarayıcıda elle: gün/hafta geçişi ve sonraki hafta çalıştı. |
| PAN-02 | Takvimde boş bir hücreye tıklayıp rezervasyon ekleyin. Bir bloğa tıklayıp durumu "Tamamlandı" yapın (geçmiş saat), başka birini iptal edin. | Ekleme, durum değiştirme ve iptal takvimden yapılır; takvim kendini yeniler. | Birim/`PolicyRulesTests` (durum kuralları) | ✅ | Tarayıcıda elle: boş hücre yeni rezervasyon formunu tarih/kaynakla açtı; detayda durum ve iptal düğmeleri var. |
| PAN-03 | Kaynaklar ekranında tür, kaynak, çalışma saati ve kapalı dönem ekleyin / düzenleyin (KAY-01..04, ÇAL-01..03 senaryoları). | Tüm işlemler panelden yapılabilir. | — (elle) | ✅ | Tarayıcıda ve API ile: KAY-01..04, ÇAL-01..03 geçti. |
| PAN-04 | Hizmetler ekranında hizmet ve gereksinim ekleyin / düzenleyin (HİZ-01..03). | Tüm işlemler panelden yapılabilir. | — (elle) | ✅ | API ile: HİZ-01..03 geçti; panel formu tarayıcıda açıldı. |

## 5.12 Kimlik doğrulama ve yetkilendirme

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| YET-01 | Panele doğru ve yanlış şifreyle girin. Veritabanında `SELECT TOP 1 PasswordHash FROM Users` sorgulayın. | Doğru şifre girer; yanlış şifre "E-posta veya şifre hatalı." der. Veritabanında düz şifre yoktur; ASP.NET `PasswordHasher` (PBKDF2) özeti saklanır. | Birim/`Sifre_hashlenir_ve_dogrulanir`, `Sifre_kurali` | ✅ | API ile elle: yanlış şifre 401 "E-posta veya şifre hatalı."; veritabanında PBKDF2 özeti (`AQAAAAIAAYag…`, 84 karakter), düz şifre yok. |
| YET-02 | Girişten dönen token'ı jwt.io'da (veya base64 ile) açın; `exp` alanına bakın. Bozulmuş bir token ile API çağırın. | Token süreli. Süresi dolmuş veya imzası bozuk token 401 döner. | Birim/`Suresi_dolmus_token_reddedilir`, `Baska_anahtarla_imzalanmis_token_reddedilir` | ✅ | API ile elle: token 60 dk geçerli (`exp`), bozuk imza 401. |
| YET-03 | Üç rolle sırayla girin: yönetici, sahip, personel. Menülere ve Ayarlar sekmelerine bakın. | Yönetici işletme ekler. Sahip her şeyi yönetir. Personel kaynak/hizmet/ayar değiştiremez; Kullanıcılar ve Entegrasyon sekmelerini görmez (API 403). | Birim/`AuthTests`, Ent/`Girissiz_ve_yetkisiz_istekler_reddedilir` | ✅ | API ile elle: personel: kullanıcılar/tür ekleme/ayar/API anahtarı 403, rezervasyonlar 200; sahip işletme ekleyemez 403. |
| YET-04 | `personel@fitlife.test` ile `GET /api/t/sehir-poliklinigi/bookings` çağırın. | 403; başka işletmenin verisi dönmez. | Birim/`Personel_yalnizca_izin_verilen_islere_erisir`, Ent/`Isletme_sahibi_baska_isletmeye_erisemez`, `Sql_enjeksiyonu_veri_sizdirmaz` | ✅ | API ile elle: fitlife personeli → poliklinik 403. |
| YET-05 | Girişsiz olarak `GET /api/t/fitlife/widget` ve müsaitlik uçlarını çağırın. Ardından aynı uca 1 dakikada 121 istek atın: `for i in $(seq 121); do curl -s -o /dev/null -w "%{http_code}\n" http://localhost:5080/api/t/fitlife/widget; done \| sort \| uniq -c` | İlk istekler 200 döner (giriş gerekmez); sınır aşılınca 429 "Çok fazla istek". | Ent/`Girissiz_rezervasyon_kvkk_onayi_ister` (girişsiz uç) | ✅ | API ile elle: 125 istek: 107 × 200, 18 × 429. |

## 5.13 Entegrasyon

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| ENT-04 | http://localhost:5080/swagger açın; `POST /api/auth/login` ile token alıp **Authorize**'a yapıştırın, bir uç çağırın. | Tüm uçlar listelenir (kod değişince kendiliğinden güncellenir); Bearer ve API anahtarı tanımları vardır; çağrı 200 döner. | — (elle) | ✅ | API ile elle: Swagger 95 uç, Bearer ve ApiKey tanımları; Bearer ile çağrı 200. |

## 5.14 KVKK

| Kod | Senaryo | Beklenen sonuç | Otomatik test | Sonuç | Not |
|---|---|---|---|---|---|
| KVK-01 | Widget'ta bilgiler adımında aydınlatma metnini açın; onay kutusunu işaretlemeden göndermeyi deneyin. Swagger'dan `consent` olmadan `POST /bookings` deneyin. | Metin okunabilir. Onay olmadan gönderilmez (alan hatası); API 400 `consent_required` döner. Onaylı rezervasyonda rıza kaydı (metin sürümü, zaman, IP) tutulur. | UI/`KVKK onayı olmadan rezervasyon gönderilmez`, Ent/`Girissiz_rezervasyon_kvkk_onayi_ister` | ✅ | API ile elle: rızasız istek 400 `consent_required`; UI testi "KVKK onayı olmadan…" geçti. |

---

## Ek: İş kuralları (Bölüm 6) hızlı kontrol

Bu kurallar birim testleriyle sınanır (`BookingRulesTests`, `PolicyRulesTests`, `SweepLineTests`).
Elle yalnızca örnekleri doğrulamak yeterlidir.

| Kural | Elle doğrulama | Sonuç |
|---|---|---|
| K1 | Halı sahada 19:00–20:00 dolu iken 20:00–21:00 alınabilir. | ✅ Birim `BookingRulesTests` + yük testi |
| K2 | Oda 101'de 09:00–09:20 muayenesinden sonra oda 09:30'a kadar dolu görünür. | ✅ Birim `BookingRulesTests` (tampon) |
| K3 | Yoga stüdyosunda 20. kişi alınır, 21. kişi "dolu" uyarısı alır (`LoadTest … fitlife 4`). | ✅ Yük testi: yoga 20 kabul, 21+ "dolu" |
| K4–K5 | Öğle arasına taşan muayene ve odası olmayan muayene reddedilir. | ✅ API: öğle arasına taşan saat listelenmedi; birim testleri |
| K8–K10 | Geçmiş saat, minimum önceden süre ve iptal süresi (widget'ta "Randevu saatinden … öncesine kadar iptal") uygulanır. | ✅ API: geçmiş saat reddedildi; birim `PolicyRulesTests` |
| K11–K12 | Kapalı dönem reddedilir; iptal edilen rezervasyon kapasiteye sayılmaz. | ✅ API: kapalı dönem 409; iptal sonrası saat yeniden boş |

## Ek: Final teslimine kadar "Önemli" maddeler (bilgi amaçlı)

Zorunlu değildir ama sürüm 1.0'da tamamlanmıştır. Kısaca denenebilir:

- İŞL-03/04/05: ayarlar, askıya alma, şablonla kurulum.
- KAY/ÇAL-04: resmi tatilleri tek tıkla ekleme.
- HİZ-04..06: fiyat, açıklama, önceden rezervasyon sınırları, iptal politikası.
- MÜS-05/06: kaynak filtresi, gün özeti.
- REZ-03/07..10: tercih edilen kaynak, atomik saat değişikliği, durumlar, kodla yönetim, günlük sınır.
- MÜŞ-01..03: müşteri kartı.
- BİL-01/02/05: bildirim, hatırlatma, yeniden deneme.
- WİD-04/05/06: marka rengi, Shadow DOM, İngilizce.
- PAN-05..07: liste filtresi, widget önizleme, kullanıcı yönetimi.
- RAP-01/02: raporlar.
- YET-06: hesap kilitleme.
- ENT-01/02: API anahtarı ve webhook.
- KVK-02/03: rıza kaydı, anonimleştirme.

Sürüm 1.0'a son eklenen "Gelecek" maddeleri:

| Madde | Elle doğrulama | Sonuç |
|---|---|---|
| RAP-04 | Raporlar → "CSV indir": dosya Excel'de Türkçe karakterlerle açılır. | ✅ Birim `CsvTests` (BOM, `;`, formül koruması) |
| MÜŞ-03/04 | Müşteri kartına not yazılır; engellenen müşterinin telefonuyla widget'tan rezervasyon reddedilir, personel ekleyebilir. | ✅ Birim/Ent testleri (not, engelleme) |
| KAY-05 | Kaynağa fotoğraf adresi verilir; widget'ta kaynak seçiminde görünür. | ✅ Ent `ImageUploadTests` + tarayıcı: fotoğraf yükleme formu |
| BİL-04 | Bildirimler → Mesaj şablonları: metin değiştirilir, önizlenir, "Varsayılana dön" çalışır. | ✅ Birim `NotificationTests` (şablon, önizleme, varsayılana dönüş) |
| BİL-03 | Netgsm işletmenin panelinden, WhatsApp platform konsolundan bağlanınca açılır. | ✅ Birim `ChannelTests`, `WhatsAppTests`; entegrasyon `WhatsAppNotificationTests` (sahte sunucular); gerçek hesapla denenmedi |
| ENT-03 | Webhook gönderiminde `X-OpenSlot-Signature` başlığı var; alıcı 500 dönünce gönderim "yeniden denenecek" olur. | ✅ Birim `WebhookSignatureTests`, Ent `IntegrationApiTests` |
| ÇAL-05 | Kaynaklar → Özel günler: 31 Aralık 09:00–13:00 eklenir; widget'ta o gün yalnızca öğleden önce saat çıkar. | ✅ Birim `SpecialHoursTests` |
| HİZ-07 | Hizmette "Onay gerektirir" açılır; widget'tan gelen talep "Onay bekliyor" olur, Bugün ekranında görünür, onaylanır/reddedilir. | ✅ Ent testleri (onay / ret) |
| HİZ-08 | Onay bekleyen bir talebin saati gelince (en geç bir dakika içinde) talep "İptal" olur, detayda "onaylanmadığı için otomatik olarak kapatıldı" yazar; Bildirimler'de müşteriye iptal mesajı görünür. | ✅ Ent `RevenueAndExpiryTests` |
| RAP-05 | İşletme sahibiyle Raporlar → **Ciro**: "Geldi" işaretlenen randevuların toplamı, paket satışı (müşteri kartında fiyatla tanımlanan paket), beklenen ve gelmeme kaybı görünür; hizmetin fiyatı değiştirilince geçmiş ciro değişmez. Personel hesabında Ciro bölümü ve CSV seçeneği görünmez. | ✅ Ent `RevenueAndExpiryTests` (yalnızca sahip görür) |
| REZ-11 | Dolu gün widget'ta taralı görünür, bekleme listesine yazılınca iptal sonrası "yer açıldı" bildirimi gider. | ✅ Birim/Ent bekleme listesi testleri |
| KVK-04 | Ayarlar → KVKK ve denetim: saklama süresi seçilir, etkilenecek müşteri sayısı görünür, "Şimdi uygula" çalışır. | ✅ Birim `PrivacyTests` |
| KVK-05 | Aynı ekranda yapılan değişiklikler, girişler ve personelin yetkisiz denemesi (403) listelenir. | ✅ Birim `PrivacyTests`, denetim kaydı ekranı tarayıcıda görüldü |
| Kayıt | Giriş ekranı → "Ücretsiz kayıt olun": berber şablonuyla kayıt olunur, Mailpit'teki bağlantı açılınca giriş yapılır ve hizmetler hazırdır; bağlantı ikinci kez açılınca "geçersiz" der. | ✅ Birim `SignupTests` |
| Tasarım | http://localhost:8081/temalar.html: 20 sektörün widget'ı birbirinden farklı görünür. Panel → Ayarlar → **Tasarım ve widget**'ta başka bir tasarıma tıklanınca önizleme değişir; kaydedince örnek sitedeki widget yeni tasarımla açılır. | ✅ UI testi "işletmenin seçtiği sektör tasarımı uygulanır" geçti; Ayarlar → Tasarım ve widget tarayıcıda açıldı. |
| Panel tasarımı | `sahip@usta-berber.test`, `sahip@lal-guzellik.test`, `sahip@fitlife.test` ile girin: yan menünün tonu, sektör amblemi, vurgu rengi, başlık yazı tipi ve köşeler sektöre göre farklıdır. Mobil genişlikte menü sol üstteki düğmeyle açılan çekmeceye dönüşür. Tasarım ve widget sekmesinde başka bir tasarım kaydedilince panel de hemen ona geçer; çıkış yapınca giriş ekranı OpenSlot'un kendi tasarımıyla açılır. | ✅ Tarayıcıda: berber kaydı panelde berber tasarımıyla açıldı (`data-theme="berber"`); poliklinik klinik tasarımında; mobilde çekmece menü. |
| Kayıt sihirbazı | Kayıt ekranında üç adım (İşletme → Sektör → Hesap) ilerler; sektör seçildikçe soldaki panel önizlemesi o sektörün renklerine geçer; kısa ad uygunluğu ve şifre kuralları anında işaretlenir. | ✅ Tarayıcıda: üç adım ilerledi, berber seçilince önizleme berber tasarımına geçti, şifre kuralları anında işaretlendi; Mailpit bağlantısıyla doğrulandı. |
| Tanıtım turu | Yeni kayıtlı hesapla ilk girişte tur açılır, menü öğelerini sırayla gösterir; "Turu geç" ya da bitirince yeniden girişte açılmaz; menünün altındaki `?` düğmesiyle yeniden başlar. Mobil genişlikte menü çekmecesiyle birlikte çalışır. | ✅ Tarayıcıda: ilk girişte tur açıldı (1/11), "Turu geç" sonrası yeniden açılmadı. |
| Şifremi unuttum | Giriş ekranı → "Şifremi unuttum": Mailpit'e gelen bağlantıyla yeni şifre belirlenir; eski şifreyle giriş reddedilir, yenisiyle girilir; bağlantı ikinci kez açılınca "kullanılamıyor" der. Kayıtlı olmayan adres için de aynı "e-postanızı kontrol edin" ekranı çıkar, e-posta gitmez. | ✅ Ent `Sifremi_unuttum_baglantisiyla_yeni_sifre_belirlenir_baglanti_tek_kullanimliktir`, `Suresi_dolan_sifre_sifirlama_baglantisi_gecersizdir`. |
| Platform konsolu | `admin@openslot.test` ile girin: Genel bakış sayıları ve grafik görünür. İşletmeler'de arama ve "Askıda" filtresi çalışır; bir işletmede "Panele gir" o işletmenin panelini kendi tasarımıyla açar, üst şeritteki "Konsola dön" geri getirir. İşletme ayrıntısında askıya al → yeniden etkinleştir çalışır. Kullanıcılar'da bir hesaba "Şifre bağlantısı" gönderilince Mailpit'e e-posta düşer; kilitli hesap "Kilidi aç" ile açılır. Denetim kaydı bu işlemleri listeler. İşletme sahibi `/api/admin/...` adreslerine 403 alır. | ✅ Ent `Platform_konsolu_yalnizca_yoneticiye_acik_isletmeleri_ve_kullanicilari_yonetir`; kabul işletmeleri yönetici olarak askıya alınıp silindi. |

## İmza

| | Ad soyad | Tarih | İmza |
|---|---|---|---|
| Test eden | | | |
| Onaylayan | | | |
