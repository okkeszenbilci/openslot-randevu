# E-posta önizleme ve düzenleme — tasarım

Tarih: 2026-12-18 · Durum: kullanıcı onayladı ("İkisini de yap")

## Amaç

E-postalar artık tasarımlı HTML olarak gidiyor (`EmailHtml`). Metni düzenleyen kişi sonucu göremiyor; OpenSlot'un
kendi e-postalarının metni ise kodda sabit. İki parça:

1. **İşletme paneli** (Ayarlar → Bildirimler → Mesaj şablonları): e-posta şablonunda, gönderilecek HTML'in
   işletmenin adı ve rengiyle önizlemesi + "Bana deneme gönder".
2. **Platform konsolu**: yeni "E-postalar" bölümü. OpenSlot'un kendi e-postaları (kayıt doğrulama, şifre sıfırlama,
   işletme onaylandı, zaten kayıtlı, site paketi talebi) listelenir; konu ve metin değişkenlerle düzenlenir,
   varsayılana döner, önizlenir, deneme gönderilir. Değişiklikler denetim kaydına düşer.

## Hedef dışı / yapılmayacaklar

- Tasarımın kendisi (yerleşim, yazı boyutu, tablo yapısı) düzenlenmez: e-posta programlarında bozulma riski.
- SMS / WhatsApp şablonlarında HTML önizleme yok (yalnızca e-posta).
- Panelde HTML'in ikinci bir kopyası tutulmaz: önizleme, sunucunun gönderdiği HTML'in aynısıdır (`EmailHtml.Render`).

## Kısıtlar

- Panel CSP'si `style-src 'self'`: `srcdoc`/blob çerçeve ana sayfanın CSP'sini devralır ve satır içi stiller
  çalışmaz. Önizleme ayrı bir adresten sunulur: `GET /email-preview/{token}`; kendi CSP'si
  `default-src 'none'; style-src 'unsafe-inline'; img-src data:; frame-ancestors 'self'`, panelde
  `sandbox` çerçevede (betik yok, ayrı köken). İçerik bellekte 10 dakika tutulur; token tahmin edilemez
  (`SignupTokens.NewToken`). Panel CSP'si `default-src 'self'` olduğundan aynı kökenli çerçeve izinli.
- Platform e-postalarında bağlantı zorunlu: `{baglanti}` olmayan doğrulama / şifre sıfırlama / onay / zaten kayıtlı
  metni reddedilir (bağlantısız e-posta işe yaramaz).
- Deneme e-postası yalnızca oturumdaki kullanıcının kendi adresine gider; SMTP yoksa açık hata.

## Yaklaşım (seçilen)

Sunucu tarafı tek kaynak: önizleme uçları metni doldurur, `EmailHtml.Render` ile HTML üretir, önbelleğe koyup
çerçeve adresini döner. Alternatif (panelde JS ile HTML üretmek) reddedildi: iki kopya zamanla ayrışır.

## Ayrıntılar

- Yeni tablo `PlatformEmailTemplates` (Key string PK, Subject, Body, UpdatedAt) + EF migration.
- `PlatformEmails` (Signup/): türler, varsayılan metinler, tür başına değişkenler, doğrulama, `RenderAsync`
  (veritabanındaki özel metin varsa onu kullanır). Mevcut `SignupMessages` çağrıları buna geçer.
  Değişkenler: `{ad}`, `{isletme}`, `{baglanti}`, `{sure}`, site paketinde `{kisa_ad}`, `{paket}`, `{sahip}`,
  `{eposta}`, `{durum}`.
- Uçlar: `GET/PUT/DELETE /api/admin/email-templates[/{key}]`, `POST /api/admin/email-templates/preview`,
  `POST /api/admin/email-templates/test`; işletme için `POST /notification-templates/preview` yanıtına
  `previewUrl` eklenir, `POST /notification-templates/test` yeni.
- Panel: şablon düzenleyicide önizleme çerçevesi (e-posta için); konsolda "E-postalar" sayfası, aynı düzenleyici
  kalıbı.

## Kurucuya bırakılanlar (benim kararlarım)

- Önizleme önbelleği `IMemoryCache` (tek API örneği çalışıyor).
- Deneme gönderimine dakikada birkaç istekle sınır (mevcut hız sınırı politikalarından biri).
- Örnek veriler: "Ayşe Yılmaz", örnek işletme adı, örnek bağlantı.
