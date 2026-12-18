# Web Push: pencere kapalıyken masaüstü bildirimi — tasarım

Tarih: 2026-12-18 · Önceki iş: `2026-12-18-masaustu-bildirimleri-design.md` (yoklama + PanelEvents)

## Amaç

OpenSlot penceresi kapalıyken de (bilgisayar açık, tarayıcı arka planda) müşterinin dört işlemi için bildirim gelsin.
Kullanıcı kararı: bildirimde **müşteri adı görünür** ("Yeni randevu" / "Ayşe Kaya · Saç kesimi · 20 Aralık Cumartesi 14:30").

## Hedefler

- Mevcut "Aç" şeridi / "Bu bilgisayarda masaüstü bildirimi" ayarı açıkken cihaz push aboneliği alır ve sunucuya kaydeder;
  daha önce izin vermiş cihazlar bir sonraki açılışta kendiliğinden kaydolur.
- Arka plan görevi yeni `PanelEvents` kayıtlarını o işletmenin abonelerine Web Push (RFC 8030/8291/8292) ile gönderir.
  TTL 24 saat, `Urgency: high`.
- Service worker: odaklı ve görünür bir panel penceresi varsa bildirim göstermez, pencereye haber verir (panel kendi
  yoklamasıyla toast + yenileme yapar); yoksa `showNotification`. Tıklama: açık panel penceresini öne getirip
  Rezervasyonlar'ı açar, yoksa yeni pencere açar.
- Aynı olay iki kez gösterilmez: push ve yoklama bildirimleri aynı `tag` (`openslot-<olay id>`) ile birleşir.
- Abonelik düşer: çıkışta, ayar kapatılınca (istemci siler), şifre değişince (gönderimde parola özeti uyuşmaz → silinir),
  kullanıcı pasifse (gönderilmez), push servisi 404/410 dönerse (silinir).
- VAPID anahtarı ilk ihtiyaçta üretilip veritabanında saklanır; `.env` gerekmez.
- Dış NuGet paketi yok: şifreleme ve ES256 imza .NET 8 (`ECDiffieHellman`, `HKDF`, `AesGcm`, `ECDsa`).

## Hedef dışı

Kullanıcı başına bildirim türü seçimi; telefona özel destek ve test; push ile sessiz veri eşitleme.

## Kaçınılacaklar

- SSRF: sunucu yalnızca bilinen push servislerine gönderir (izinli ana makine listesi, yalnız https). Testte yerel
  sahte servis için ayarla açılır.
- Platform yöneticisine push; panelden yapılan işlemler için push (PanelEvents zaten yalnız müşteri işlemleri).
- Dağıtım sonrası eski olayların topluca push edilmesi (migration mevcut olayları "gönderildi" sayar).
- CSP gevşetmek.

## Yaklaşımlar

1. **Kendi RFC 8291 + VAPID uygulamamız (seçilen):** bağımlılık yok, ~200 satır, RFC Ek A örnek verisiyle doğrulanır.
2. `WebPush` NuGet paketi: hazır ama dış bağımlılık ve BouncyCastle; dosya indirme ve bakım yükü.
3. Kendi push altyapısı (WebSocket'li yerel ajan): kurulum gerektirir; reddedildi.

## Tasarım

### Sunucu

- `PlatformSecret { string Name (PK, 100); string Value }` — `"vapid"` satırı: özel anahtar (D) ve genel anahtar
  (65 bayt sıkıştırılmamış) base64url, `|` ile. Eşzamanlı üretimde benzersiz anahtar çakışırsa yeniden okunur.
- `PushSubscription { Id, UserId, TenantId, Endpoint (2000), EndpointHash (64, benzersiz), P256dh, Auth, CreatedAt,
  LastSuccessAt? }`.
- `PanelEvent.PushedAt (DateTime?)`; migration mevcut satırlarda `PushedAt = CreatedAt`.
- Uç noktalar (Owner, Staff; PlatformAdmin 403), `/api/t/{slug}/push`:
  - `GET /push/key` → `{ publicKey }` (base64url).
  - `PUT /push/subscription` `{ endpoint, keys: { p256dh, auth } }` → 204; uç nokta hash'iyle upsert (başka kullanıcıdaysa
    bu kullanıcıya taşınır). Doğrulama: https + izinli ana makine (`Push:AllowedHosts`, sonek eşleşmesi; varsayılan
    `fcm.googleapis.com`, `push.services.mozilla.com`, `notify.windows.com`, `push.apple.com`), p256dh 65 bayt, auth 16 bayt.
  - `POST /push/unsubscribe` `{ endpoint }` → 204 (kendi aboneliği).
- `PushWorker` (`Push:WorkerEnabled`, `Push:IntervalSeconds` = 5): dağıtık kilit; `PushedAt == null` ve son 24 saatteki
  olaylar (Id sırası, en fazla 100); her olay için işletmenin aboneleri (kullanıcı aktif, rol Owner/Staff, kilitli değil)
  — gönderilir, olay `PushedAt = now`. Yanıt 2xx → `LastSuccessAt`; 404/410 → abonelik silinir; diğerleri loglanır.
- Yük: `{ title, body, tag, url: "/panel/#/rezervasyonlar" }`; metin panelle aynı biçim.
- Şifre değişikliği: abonelik kayıt anındaki parola özetini (`PasswordStamp`) tutar; görev gönderirken özet uyuşmazsa
  kaydı siler. (Uygulamada karar: şifrenin değiştiği üç ayrı uç noktayı — change-password, sahip sıfırlaması, e-postalı
  sıfırlama — tek tek düzenlemek yerine; hepsini ve ileride eklenecekleri kapsar.)
- Kilitli kullanıcı (hatalı giriş kilidi) bildirim almaya devam eder: kilit geçicidir ve başkasının hatalı denemesi
  sahibin bildirimlerini kesmemeli. Yalnızca pasif kullanıcıya gönderilmez.
- `Push:AllowInsecureEndpoints` (yalnız test): http ve yerel ana makineye izin.

### Panel

- `desktop-notify.js`: `ensurePushSubscription()` (bildirim etkin + `PushManager` varsa; anahtar değiştiyse yeniden abone),
  `removePushSubscription()` (ayar kapatılınca ve çıkışta). `startEventPolling` başında `ensurePushSubscription()`.
- Service worker mesajı `openslot-event` → `pollNow()`; `openslot-open` → `location.hash`.
- `sw.js`: `push` ve `notificationclick` dinleyicileri.

## Test

- Birim: RFC 8291 Ek A örneğiyle şifreleme birebir; VAPID JWT imzası doğrulanır.
- Entegrasyon: test sürecinde sahte push servisi (HttpListener). Abonelik → widget rezervasyonu → istek gelir; VAPID
  başlığı doğrulanır, gövde test tarafında çözülür (başlık/ad). 410 → abonelik silinir. İzinsiz ana makine 400.
  Unsubscribe ve şifre değişikliği sonrası gönderim yok. Panel işlemi push üretmez. Platform yöneticisi 403.
- Playwright: CDP `ServiceWorker.deliverPushMessage` ile push → pencere yokken bildirim oluşur (getNotifications);
  `pushManager.subscribe` taklit edilerek abonelik PUT isteğinin gövdesi doğrulanır.
- Gerçek Google/Apple servisiyle uçtan uca: canlıda kullanıcı dener.
