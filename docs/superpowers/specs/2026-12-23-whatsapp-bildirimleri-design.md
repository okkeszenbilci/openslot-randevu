# WhatsApp randevu bildirimleri (tek OpenSlot numarası) — tasarım

Tarih: 2026-12-23 · Durum: onaylandı

## Amaç ve neden

Müşteri randevu onayını, hatırlatmasını, saat değişikliğini ve iptalini WhatsApp'tan alsın; unutulan randevu azalsın.
Platform sahibi Netgsm kullanmak istemiyor. İşletmenin hiçbir kurulum yapmaması isteniyor.

## Yaklaşımlar

- **A. Tek OpenSlot numarası, doğrudan Meta Cloud API** — **seçilen**. İşletmeye kurulum yok, aracı ücreti yok.
  Bedeli: gönderen OpenSlot görünür, numaranın itibarı ortaktır, mesaj ücreti platformdadır.
- **B. İşletmenin kendi numarası, Sent üzerinden** — gönderen işletmedir; her işletme Meta kurulumu yapar, kişi başı aylık ücret vardır.
- **C. İşletmenin kendi Netgsm hesabı** — kullanıcı istemedi.

## Bugünkü durum

`CloudWhatsAppChannel` Meta'ya gönderebiliyor; giden kutusu, yeniden deneme ve bildirim kaydı ortak. Kanal kapalı. Eksikler:
ayarlar `.env`'de, bütün metin tek değişkenli tek şablona konuyor (Meta bunu reddedebilir), müşteri izni yok, işletme
bazında açma/kapama yok, Meta'dan gelen teslim durumu ve yanıtlar okunmuyor.

## Müşterinin göreceği

Dört sabit şablon (Meta kategorisi: utility, dil: tr). Hizmet adı yazılmaz: kliniklerde sağlık bilgisi sayılabilir.

1. **Onay:** Merhaba {{1}}, {{2}} randevunuz onaylandı: {{3}}, saat {{4}}. Sorularınız için {{5}} numarasını arayabilirsiniz.
2. **Hatırlatma:** Merhaba {{1}}, {{2}} randevunuzu hatırlatırız: {{3}}, saat {{4}}. Değişiklik için {{5}} numarasını arayabilirsiniz.
3. **Saat değişikliği:** Merhaba {{1}}, {{2}} randevunuzun yeni zamanı: {{3}}, saat {{4}}. Sorularınız için {{5}} numarasını arayabilirsiniz.
4. **İptal:** Merhaba {{1}}, {{2}} için {{3}}, saat {{4}} randevunuz iptal edildi. Sorularınız için {{5}} numarasını arayabilirsiniz.

{{1}} müşteri, {{2}} işletme, {{3}} tarih, {{4}} saat, {{5}} işletme telefonu. Metinler ortak numarayı korumak için işletme
tarafından değiştirilemez. Kampanya, değerlendirme isteği ve bekleme listesi mesajı WhatsApp'tan gitmez.

**İzin:** Randevu formunda ayrı, isteğe bağlı ve boş gelen kutu: "Randevu bilgilerim OpenSlot numarasından WhatsApp ile
gönderilsin." Yalnızca işletmede WhatsApp açıkken görünür. Panelden eklenen randevuda personel "Müşteri WhatsApp mesajına
izin verdi" kutusunu işaretler. İzin ve zamanı rezervasyonda saklanır; izin yoksa WhatsApp gitmez.

**Yanıt:** Müşteri yazarsa günde en çok bir kez "Bu numara yanıtları okumaz; işletmeyi arayın" gider, son randevunun işletme
telefonu eklenir. "DUR" yazan numaraya bir daha WhatsApp gönderilmez. Gelen mesajın metni saklanmaz.

## İşletmenin göreceği

Ayarlar → Bildirimler'de "WhatsApp" kartı: tek açma/kapama düğmesi (varsayılan kapalı), mesaj örnekleri, bu ay giden sayı.
Pro özelliğidir (deneme ve eski koşullar dâhil). İşletme telefonu boşsa önce telefon istenir. Ayda işletme başına 1.000 mesaj
sınırı vardır (bu dokümandaki kararım); sınırda kart uyarır, e-posta sürer.

## Platform yöneticisinin göreceği

Konsolda **WhatsApp** sayfası, Telegram sayfasındaki gibi adım adım; `.env` ayarları kalkar:

1. **Bağla:** telefon numarası kimliği, WhatsApp hesap kimliği, erişim anahtarı, uygulama gizli anahtarı. Anahtarlar şifreli
   saklanır, bir daha gösterilmez. Kaydederken numara Meta'dan doğrulanır.
2. **Bildirim adresi:** Meta'ya yapıştırılacak adres ve doğrulama kodu gösterilir.
3. **Şablonlar:** "Meta onayına gönder" dört şablonu oluşturur; durumları (bekliyor, onaylı, reddedildi + neden) listelenir.
   Onaylanmayan şablonun mesajı gitmez.
4. **Deneme mesajı** ve genel aç/kapat. İşletme başına bu ayki mesaj sayısı.

## Gönderim kuralları

- WhatsApp ancak genel düğme, işletme düğmesi, Pro, müşteri izni, onaylı şablon ve aylık sınır birlikte uygunsa kuyruğa girer.
- E-posta her zamanki gibi gider. Aynı mesaj hem SMS hem WhatsApp olarak gitmez: WhatsApp uygunsa SMS gönderilmez; WhatsApp
  kesin başarısız olursa ve işletmenin SMS hesabı varsa SMS gider.
- Randevu saati geçtiyse bekleyen hatırlatma gönderilmez.
- Meta'nın bildirimi imzayla doğrulanır; "iletilemedi" bildirimi kayda ve gerekiyorsa SMS'e yansır.
- Meta arızası randevu almayı etkilemez.

## Gizlilik

Aydınlatma metni ve gizlilik sayfası Meta'ya aktarımı (telefon, ad, işletme, randevu zamanı) açıklar. Yurt dışına aktarımın
dayanağı ve metinler **canlıda açılmadan önce hukukçuya sorulmalıdır**. Kod bu karar beklenirken kapalı olarak yayınlanabilir.

## Kullanıcının Meta'da yapacakları

Meta işletme hesabı ve şirket doğrulaması (yeni hesap günde 250 kişi, doğrulanınca 2.000), WhatsApp'ta kullanılmayan ayrı bir
numara, kalıcı erişim anahtarı, ödeme kartı. Anahtarlar sohbete yazılmaz.

## Test

Sahte Meta sunucusuyla: şablon gövdesi, izin yokken gitmeme, Pro ve sınır, imzasız bildirimin reddi, "DUR", SMS'e dönüş,
konsol ve işletme ekranları (bilgisayar ve telefon). Testlerden gerçek Meta'ya istek gitmez.

## Hedef dışı

İşletmenin kendi numarası, iki yönlü sohbet, kampanya, mesajdaki düğmeyle iptal, yeni SMS sağlayıcısı.
