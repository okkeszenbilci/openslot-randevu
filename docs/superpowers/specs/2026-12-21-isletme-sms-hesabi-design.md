# İşletmenin kendi Netgsm hesabıyla SMS — tasarım

Tarih: 2026-12-21 · Durum: onaylandı ("onaylıyorum")

## Amaç ve neden

Rezervasyon onayı, iptal, saat değişikliği, hatırlatma ve diğer müşteri mesajları SMS olarak da gidebilmeli. Bugün SMS,
sunucuya girilen tek bir Netgsm hesabına bağlı: açılırsa tüm işletmelerin SMS masrafı platforma yazılır, kota yoktur,
gönderen adı platformundur. Kullanıcı (platform sahibi) bunun yerine **her işletmenin kendi Netgsm hesabını bağlamasını**
seçti (seçenek B): masraf işletmede, SMS'te işletmenin kendi onaylı başlığı görünür.

## Yaklaşımlar (değerlendirilen)

- **A. Platform hesabı + paket başına SMS kotası** — müşteriye kurulum yok, maliyet platformda; kota/faturalama gerekir.
- **B. İşletme kendi Netgsm hesabını bağlar** — **seçilen**. Maliyet ve başlık işletmede; işletme Netgsm hesabı açmalı.
- **C. İkisi birden** — en esnek, en uzun iş. Seçilmedi.

## Hedefler

- İşletme sahibi Ayarlar → Bildirimler'de "SMS (Netgsm)" kartından kullanıcı kodu, şifre ve onaylı gönderici adını
  (başlık) kaydeder; SMS'i açıp kapatabilir; bağlantıyı kaldırabilir.
- "Deneme SMS'i gönder": sahibin yazdığı numaraya gerçek bir SMS gider (işletmenin hesabından düşer). Netgsm hatası
  Türkçe gösterilir (mevcut `NetgsmSmsChannel.Error` eşlemesi).
- Bağlı ve açık hesabı olan işletmenin müşteri mesajları SMS olarak da o hesaptan gider. Bağlı değilse SMS gitmez,
  e-posta (ve yapılandırılmışsa WhatsApp) gitmeye devam eder.
- Şifre veritabanında şifrelenmiş saklanır, API hiçbir zaman geri döndürmez (yalnızca "kayıtlı" bilgisi).
- Bildirimler sayfasındaki teknik "Notifications__…" açıklaması kalkar; işletmenin anlayacağı metin gelir.

## Hedef dışı

- Paket/kota/SMS faturalama (seçenek A) yok.
- WhatsApp değişmez (platform düzeyinde kalır).
- Netgsm dışında sağlayıcı eklenmez (yapı ileride eklemeye izin verir).
- Platform genelindeki tek Netgsm hesabı işletme mesajları için kullanılmaz; `NETGSM_*` sunucu ayarları gereksizleşir.

## Anti-hedefler

- Şifrenin panelde, logda, denetim kaydında ya da hata mesajında görünmesi.
- Bir işletmenin başka işletmenin hesabıyla SMS göndermesi.
- Sunucu güncellemesinde şifreleme anahtarının kaybolup kayıtlı şifrelerin çözülemez hâle gelmesi.
- Metinlerde ürünün yapmadığı bir şeyi yapıyormuş gibi anlatmak (ör. "Netgsm hesabınızı doğruladık" — yalnızca
  deneme SMS'i Netgsm'in kabul ettiğini söyler).

## Kısıtlar

- ASP.NET Core 8, EF Core, SQL Server; yeni migration.
- Kullanıcı sunucuya yeni ortam değişkeni girmek zorunda kalmamalı: şifreleme anahtarları veritabanında saklanır
  (ASP.NET Data Protection + veritabanına yazan anahtar deposu).
- Geliştirme ve testlerde mevcut "log" (sahte SMS) sağlayıcısı tüm işletmeler için çalışmaya devam eder; testler buna
  dayanıyor. İşletmenin kendi hesabı varsa o önceliklidir.
- Yerelde gerçek Netgsm'e bağlanılamaz: testlerde sahte Netgsm sunucusu (yerel HTTP) kullanılır; adres
  `Notifications:Sms:Netgsm:BaseUrl` ile değiştirilebilir.
- Yalnızca işletme sahibi görür ve değiştirir (personel göremez).

## Verilen kararlar (benim önerim, kullanıcı onayladı)

- Kart Ayarlar → Bildirimler'de; durum "Bağlı · başlık: XYZ" / "Bağlı değil".
- Hesabı olmayan işletmeye SMS gitmez; ortak hesaba düşmez.
- Deneme SMS'i gerçek gönderimdir ve sahibin hesabından 1 SMS düşer.

## Uygulayıcıya kalanlar

Tablo/alan adları, şifreleme amacı (purpose) dizesi, sahte Netgsm sunucusunun test içindeki biçimi, kartın ayrıntılı
yerleşimi, deneme SMS'inin metni ve hız sınırı.
