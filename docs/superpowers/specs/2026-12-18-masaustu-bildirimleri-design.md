# Masaüstü bildirimleri (uygulama açıkken) — tasarım

Tarih: 2026-12-18 · Önceki iş: `2026-12-18-masaustu-uygulama-design.md`

## Amaç ve neden

Kurulu OpenSlot penceresi (ya da panel sekmesi) açıkken, müşteri siteden/widget'tan bir şey yaptığında
bilgisayarın bildirim alanında haber versin; resepsiyon ekrana bakmasa da yeni randevuyu kaçırmasın.

## Hedefler

- Bildirimi tetikleyen dört müşteri işlemi: **yeni randevu** (`booking.created`, onaylı), **onay bekleyen talep**
  (`booking.pending`), **müşterinin kendi iptali** (`booking.cancelled`), **müşterinin saat değişikliği**
  (`booking.rescheduled`). Panelden (sahip/personel/API anahtarı) yapılan işlemler bildirim üretmez.
- Bildirim metni: başlık türü ("Yeni randevu", "Onay bekleyen talep", "Randevu iptal edildi", "Randevu saati
  değişti"), gövde "Ad Soyad · Hizmet · 20 Ara Cmt 14:30". Ses: işletim sisteminin varsayılanı.
- Bildirime tıklanınca pencere öne gelir ve Rezervasyonlar ekranı açılır.
- Pencere öndeyken (görünür ve odaklı) işletim sistemi bildirimi yerine panelin kendi `toast`'ı; açık ekran
  Bugün/Takvim/Rezervasyonlar ise hemen yenilenir.
- Cihaz başına açma/kapama: ilk açılışta (izin henüz istenmemişse) üstte çağrı "Yeni randevularda bu bilgisayarda
  bildirim göster" + "Aç" / "Şimdi değil"; Ayarlar → Bildirimler'de "Bu bilgisayarda masaüstü bildirimi" aç/kapa.
- Alıcılar: işletme sahibi ve personel. Platform yöneticisi almaz.
- Uygulama kapalıyken olanlar: açılışta tek tek bildirim yok; varsa en fazla bir özet
  ("Siz yokken 3 yeni işlem") — yalnızca son 24 saattekiler.
- Olaylar 7 gün sonra silinir.

## Hedef dışı

- Pencere kapalıyken bildirim (Web Push), SMS/e-posta ile işletmeye haber.
- Bildirim geçmişi ekranı, okundu işareti, kişi başı ayar (sunucuda kullanıcı ayarı yok; ayar cihazda).

## Kaçınılacaklar

- Panel CSP'sini gevşetmek; dış servis kullanmak.
- Olay tablosunda kişisel veri saklamak (yalnızca BookingId + tür + zaman). Ad/hizmet/saat okunurken rezervasyondan
  gelir: KVKK silme/anonimleştirme otomatik yansır.
- Aynı olay için iki kez bildirim (birden çok sekme/pencere dahil — makul ölçüde).
- Panel işlemlerinin bildirim üretmesi.
- Ürünün yapmadığını iddia etmek (ör. "kapalıyken de bildirim gelir").

## Yaklaşımlar

1. **Panelin yoklaması (seçilen):** Panel 30 sn'de bir `GET /events?after=<id>` sorar; yeni olay varsa
   `Notification` API ile gösterir. Küçük, dış servis yok. Eksi: pencere kapalı/uyku halindeyken gelmez.
2. Web Push: kapalıyken de gelir ama VAPID anahtarları, abonelik tablosu, tarayıcı üreticilerinin push servisleri;
   daha büyük iş. Sonraya bırakıldı (aynı olay tablosunun üstüne eklenebilir).
3. SSE/WebSocket anlık bağlantı: açıkken anlık, ama çok sunuculu kurulumda dağıtım gerektirir; 30 sn gecikme
   resepsiyon için yeterli olduğundan gereksiz.

## Tasarım

### Sunucu

- Yeni varlık `PanelEvent { long Id; int TenantId; int BookingId; PanelEventKind Kind; DateTime CreatedAt (UTC) }`,
  indeks `(TenantId, Id)`. `PanelEventKind`: `BookingCreated = 1, BookingPending = 2, BookingCancelled = 3,
  BookingRescheduled = 4`. Migration.
- Olay, rezervasyonla **aynı SaveChanges/işlemde** eklenir:
  - `BookingEngine.CreateCoreAsync…`: yalnızca `consent is not null` (müşterinin girişsiz rezervasyonu; personel ve
    API anahtarı rızasız çağırır) → `pending ? BookingPending : BookingCreated`.
  - `CustomerCancelAsync` → `BookingCancelled`.
  - `RescheduleCoreAsync(byCustomer: true)` → `BookingRescheduled`.
- `GET /api/t/{slug}/events?after={id}` (Owner, Staff; PlatformAdmin değil — 403): `after` verilmezse yalnızca
  `{ lastId }` (açılışta başlangıç noktası). Verilirse `after`'dan büyük, son 24 saatteki olaylar, en fazla 50,
  artan sırada: `{ lastId, items: [{ id, kind, bookingId, createdAt, customerName, serviceName, start, status }] }`.
- Temizlik: 7 günden eski `PanelEvent` kayıtları silinir — mevcut bir arka plan işçisine (ör. `PendingExpiryWorker`
  ya da `RetentionWorker`) eklenir; oluşturucunun kararı, ama testlerde kapatılmış işçiye konmamalı ya da temizlik
  ayrıca çağrılabilir olmalı.

### Panel

- Yeni modül `js/desktop-notify.js`:
  - Ayar: `localStorage['openslot.notify'] = 'on' | 'off'` (cihaz başına). `Notification.permission` ile birlikte
    etkinlik kararı.
  - `startEventPolling(ctx)`: işletmeye girildiğinde (Owner/Staff), önce `after`'sız çağrıyla `lastId` alınır ya da
    `localStorage['openslot.notify.last.<slug>']`'tan okunur. Saklanan değer varsa ilk çağrıda kaçırılan olaylar
    için tek özet bildirim/toast. Sonra 30 sn'de bir yoklama.
  - Çoklu pencere: aynı işletme için son görülen `lastId` localStorage'da paylaşılır; bir pencere olayı gösterince
    değeri yükseltir, diğerleri aynı olayı yeniden göstermez (yarışta nadiren çift gösterim kabul edilebilir;
    `Notification` `tag` = olay id'si ile işletim sistemi tekrarları birleştirir).
  - Gösterim: pencere görünür ve odaklıysa `toast`, değilse `new Notification(title, { body, tag, icon })`;
    `onclick` → `window.focus()`, `location.hash = '#/rezervasyonlar'`.
  - Yeni olaylar geldiğinde açık ekran Bugün/Takvim/Rezervasyonlar ise yeniden çizilir.
- Çağrı şeridi (banner) panel kabuğunda içerik üstünde; `Notification.permission === 'default'` ve ayar
  `off` değilse görünür. "Aç" → `Notification.requestPermission()`; "Şimdi değil" → ayar `off`.
  İzin reddedildiyse (`denied`) şerit görünmez; Ayarlar'daki anahtar tarayıcı ayarından açılması gerektiğini söyler.
- Ayarlar → Bildirimler sekmesine "Bu bilgisayarda masaüstü bildirimi" kartı.
- `Notification` API yoksa (eski tarayıcı) şerit ve kart gizli.

## Test

- Entegrasyon: widget rezervasyonu → `BookingCreated` olayı; onay gerektiren hizmet → `BookingPending`; sahibin
  panelden rezervasyonu → olay yok; müşteri iptali/saat değişikliği → olay; panel iptali → olay yok; `after`
  sınırı ve sıralama; başka işletmenin olayları görünmez; personel 200, platform yöneticisi 403; 7 gün temizliği.
- Playwright: izin verilmiş (`context.grantPermissions(['notifications'])`) ve `Notification` sarmalanmış sayfada
  widget'tan rezervasyon → bildirim oluşturulur (başlık/gövde); pencere öndeyken toast; şerit "Şimdi değil" ile
  kaybolur ve yenilemede geri gelmez; Ayarlar anahtarı.

## Oluşturucuya kalanlar

- Şerit ve ayar kartının görünüşü (mevcut `callout` stilleri).
- Yoklama aralığının sabiti (30 sn), testte kısaltılabilir olması.
