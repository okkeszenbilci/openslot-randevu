# Panelde destek talepleri: tasarım

## Neden

İşletmeler bugün sorularını yalnızca "Web sitem" sekmesindeki "Soru sorun" e-posta bağlantısıyla iletebiliyor; sorular
dağınık e-posta kutularında kayboluyor, kim neyi sordu kayıt altında değil. Kullanıcı panelin içinden destek
alınabilmesini istedi ve üç yoldan (panelde destek talebi / basit iletişim sayfası / hazır canlı sohbet aracı)
**panelde destek talebini** seçti.

## Hedefler

- İşletme panelden konu seçip soru yazar; yanıtı panelde görür, e-postayla da haber alır.
- Platform yöneticisi tüm talepleri konsolda tek yerde görür, yanıtlar, kapatır.
- Her talebin geçmişi (yazışma) kayıtlı kalır.

## Yapılmayacaklar

- Dosya/ekran görüntüsü ekleme, canlı (anlık) sohbet, dış sohbet aracı.
- Müşterinin (randevu alan kişinin) destek alması: bu, işletmenin kendi işi; burada yalnızca işletme ↔ OpenSlot.
- SLA, temsilci atama, etiketler.

## Kurallar ve metinler

- Ürünün yapmadığı bir şeyi vaat eden metin yok: "anında yanıt", "7/24" yazılmaz. Sayfada "Mesai saatlerinde
  genellikle aynı gün yanıt veririz" gibi bir söz de yazılmaz; yalnızca "Yanıtımızı burada ve e-postanızda görürsünüz."
- Tanıtım sayfasına dokunulmaz.

## Yaklaşımlar (kullanıcının seçimi: 1)

1. **Panelde destek talebi** — veri tabanında talep + yazışma; panelde sayfa, konsolda ekran, e-posta bildirimleri.
   En çok iş; kayıt tutulur, bilgi dışarı çıkmaz. **Seçildi.**
2. Basit iletişim sayfası — telefon/WhatsApp/e-posta ve SSS; kayıt tutulmaz.
3. Hazır canlı sohbet (Tawk.to, Crisp) — hızlı ama işletme verisi üçüncü tarafa gider, KVKK metni değişir.

## Tasarım

### Veri

- `SupportTicket`: Id, TenantId, CreatedByUserId, Category, Subject (≤150), Status, CreatedAt, UpdatedAt,
  LastMessageAt, TenantReadAt (işletmenin son okuduğu an), AdminReadAt.
- `SupportMessage`: Id, TicketId, AuthorUserId, FromPlatform (bool), Body (≤4000), CreatedAt.
- `Category`: Genel soru · Randevu sistemi · Web sitesi · Alan adı · Paket ve ödeme · Hata bildirimi.
- `Status`: **Açık** (yanıtımızı bekliyor) · **Yanıtlandı** (işletmeyi bekliyor) · **Kapandı**.
  İşletme yazınca Açık; platform yazınca Yanıtlandı; platform "Kapat" der; işletme kapalı talebe yazarsa yeniden Açık.
- İşletme silinince talepleri de silinir (mevcut işletme silme akışına eklenir).

### İşletme paneli

- Menüde "İşletme" grubunun sonuna **Destek** (rozet: okunmamış yanıt sayısı). Sahip de personel de görür; işletmenin
  tüm talepleri o işletmenin tüm kullanıcılarına açıktır.
- Destek sayfası: üstte "Yeni talep" (konu, başlık, mesaj); altta taleplerin listesi (başlık, konu, durum çipi, son
  hareket). Bir talep açılınca yazışma ve altında "Yanıt yaz" kutusu.
- Sayfanın yanında iletişim kutusu: ayarlıysa destek e-postası, telefon ve WhatsApp bağlantısı (ayar: `Support:Email`,
  `Support:Phone`, `Support:WhatsApp`; e-posta boşsa `Pricing:ContactEmail` kullanılır). Hiçbiri yoksa kutu görünmez.
- Müşteri sitelerindeki "Site yönetimi" kenar çubuğuna "Destek" bağlantısı: panelin destek sayfasını açar.

### Platform konsolu

- Menüde **Destek talepleri** (rozet: Açık talep sayısı). Liste: işletme, başlık, konu, durum, son hareket; durum
  süzgeci (Açık varsayılan / Yanıtlandı / Kapandı / Tümü).
- Talep sayfası: işletme bağlantısı ve sahibin telefonu/e-postası, yazışma, yanıt kutusu, "Kapat" / "Yeniden aç".

### E-postalar (konsoldan düzenlenebilir platform e-postaları)

- `SupportNew` → destek adresine: yeni talep ya da işletmenin yeni mesajı (işletme, konu, başlık, mesaj, konsol bağlantısı).
- `SupportReply` → talebi açan kullanıcıya: "Destek talebinize yanıt verdik" (başlık, yanıt, panel bağlantısı).
- Gönderilemezse sessizce loglanır; talep yine kaydedilir.

### Sınırlar

- İşletme başına günde en fazla 20 yeni talep; mesaj 4000 karakter; uç noktalar mevcut hız sınırlarıyla.
- Denetim kaydına "Destek talebi açıldı / yanıtlandı / kapatıldı" yazılır.

## Kurucuya bırakılanlar

Ekran yerleşimi panelin mevcut kart/tablo bileşenleriyle; boş durum metinleri; ikon seçimi.
