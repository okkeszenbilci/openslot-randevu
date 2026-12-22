# Ücretli paketler: Ücretsiz / Pro / Pro + Site

## Amaç
Randevu sistemini ücretli yapmak ve fiyatı tanıtım sayfasında açıkça yazmak. Bugün sistemde yalnızca web sitesi paketi
ücretli; randevu tarafında paket ya da sınır yok.

## Kullanıcının kararları (22 Aralık 2026)
- Fiyatlar KDV hariç; kartlarda "+ KDV" yazar.
- Pro'da personel, oda, saha ve randevu sayısı sınırsızdır.
- Yeni kayıt 14 gün kartsız Pro denemesiyle başlar, süre bitince Ücretsiz pakete geçer.
- Kayıtlı işletmeler yayına alma gününden itibaren 1 yıl sınırsız ve bugünkü fiyatla devam eder.

## Paketler
| | Ücretsiz ₺0 | Pro ₺399 + KDV / ay | Pro + Site ₺649 + KDV / ay |
|---|---|---|---|
| Personel, oda, saha | Her türden 1 | Sınırsız | Sınırsız |
| Randevu | Ayda 30 | Sınırsız | Sınırsız |
| Online form, takvim, müşteri listesi, KVKK işlemleri | Var | Var | Var |
| E-posta onayı, iptal ve saat değişikliği | Var | Var | Var |
| Hatırlatma (e-posta, SMS) ve tüm SMS'ler | Yok | Var | Var |
| Raporlar, yeni seans paketi tanımlama | Yok | Var | Var |
| Hazır web sitesi ve kendi alan adı | Yok | Yok | Var |

SMS ücreti her pakette işletmenin Netgsm hesabından ödenir. Alan adı fiyata dahil değildir.

## Kurallar (bizim önerimiz)
- **Kaynak sınırı en kalabalık türe göre sayılır:** 1 doktor + 1 oda Ücretsiz'e sığar. Pasif kaynak sayılmaz. İkinci aktif
  kaynak eklenmek ya da açılmak istenirse panel Pro'yu önerir.
- **30 randevu aşılırsa hiçbir şey durmaz:** müşteri randevu almaya devam eder. İşletmeye panelde ve bir kez e-postayla
  haber verilir, platform konsolunda işaretlenir. Takvim ayında oluşturulan, iptal edilmemiş randevular sayılır.
- **Deneme bitince hiçbir kayıt silinmez.** Mevcut randevular geçerli kalır. Birden fazla kaynağı olan işletme hangisinin
  açık kalacağını panelden seçer; seçene kadar her türün sıradaki ilk kaynağı yeni randevu alır.
  Tanımlı seans paketleri kullanılmaya devam eder.
- **Haber verme:** denemenin bitmesine 3 gün kala ve bittiği gün e-posta gider; panelde kalan gün yazar.
- **Ücretli Pro kendiliğinden kapanmaz.** Ödeme bugünkü gibi elle kaydedilir, geciken konsolda görünür, kapatmaya yönetici karar
  verir. Mevcut işletmelerin 1 yıllık süresi de kendiliğinden kapanmaz; bitmesine 30 gün kala işletmeye ve satış adresine
  e-posta gider.
- Yeni satışta Temel ve Profesyonel site paketleri yoktur; bunları kullananlar 1 yıllık süre içinde aynen devam eder.

## Dokunulacak yerler
Tenant'a paket ve bitiş tarihi (migration mevcutları 1 yıllık yapar), kaynak ekleme/açma ve müsaitlik, bildirim kuyruğu,
raporlar, seans paketi, kayıt akışı, ödeme kaydı, platform konsolu, panelde paket bilgisi, tanıtım sayfası ve SSS, mesafeli
satış metni, README ve testler.

## Kapsam dışı
Kartla online ödeme, otomatik abonelik tahsilatı, müşteriden kapora, WhatsApp bildirimi.

## Değerlendirilen yollar
1. **Seçilen:** pakete bağlı sınır ve özellikler, ödeme elle. Kısa sürede satışa açılır.
2. Yalnızca siteye fiyat yazmak, sınırı elle takip etmek: hızlı, ama sitede yazan sınır sistemde olmaz.
3. Önce iyzico aboneliği: tahsilatı otomatikleştirir, ama ilk ödeyen müşteri gelmeden büyük iş.
