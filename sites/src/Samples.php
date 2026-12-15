<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * Canlı önizleme (/onizleme/<sektör>) için örnek işletmeler. Biçim, OpenSlot API'sinin GET /api/t/{slug}/site
 * cevabıyla ve sitenin içerik kaydıyla aynıdır; böylece önizleme gerçek siteyle aynı şablondan çizilir.
 * İşletmeler, kişiler ve iletişim bilgileri kurgusaldır.
 */
final class Samples
{
    /** Ad, renk, adres, slogan, hakkında; hizmetler [ad, açıklama, dk, fiyat]; ekip tür adı ve [ad, açıklama]; saatler [günler, açılış, kapanış]. */
    private const DATA = [
        'berber' => ['Usta Berber', '#B08D57', 'Moda Cad. No: 41, Kadıköy / İstanbul', 'Usta işi kesim, sıcak havlu ve demli çay.',
            "1998'den beri aynı köşede, üç kuşaktır aynı zanaat. Klasik ustura tıraşını bugünün kesimleriyle buluşturuyoruz.\n\nRandevuyla çalışıyoruz: geldiğinizde koltuğunuz hazır, sıra yok.",
            [['Saç kesimi', 'Yıkama ve şekillendirme dahil', 30, 400], ['Sakal tıraşı', 'Ustura, sıcak havlu, bakım yağı', 20, 250], ['Saç + sakal', 'İkisi bir arada', 45, 600],
             ['Çocuk tıraşı', '12 yaş altı', 20, 250], ['Cilt bakımı', 'Temizlik ve maske', 30, 350], ['Damat tıraşı', 'Saç, sakal ve cilt bakımı', 90, 1500]],
            'Usta', [['Hasan Usta', 'Klasik kesim ve ustura'], ['Emre Yıldız', 'Modern kesim, fade'], ['Kaan Demir', 'Sakal tasarımı']], [[2, 7], '10:00', '20:00'], [4.8, 126]],
        'dovme' => ['Mürekkep Atölye', '#D7263D', 'Kemankeş Cad. No: 12, Karaköy / İstanbul', 'Fikrinizi birlikte çizelim, çizgiyi özenle işleyelim.',
            "Her dövme bir ön görüşmeyle başlar: fikrinizi dinler, yerleşimi ve boyutu birlikte belirleriz.\n\nTek kullanımlık iğneler ve steril ekipmanla çalışırız; seans sonrası bakım için yazılı bilgi veririz.",
            [['Ön görüşme', 'Fikir, yerleşim ve fiyatlandırma', 30, 0], ['Küçük dövme', '5 cm\'ye kadar', 60, 1500], ['Orta boy dövme', 'Ön kol, baldır', 180, 4500],
             ['Büyük seans', 'Saatlik, çok seanslı çalışmalar', 240, 7000], ['Piercing', 'Takı dahil', 20, 800], ['Rötuş', 'Bizde yapılan dövmeler için', 30, 0]],
            'Sanatçı', [['Deniz Kara', 'Fine line, minimal'], ['Mert Aksoy', 'Blackwork, geometrik']], [[2, 7], '12:00', '21:00'], [4.9, 88]],

        'klinik' => ['Şehir Polikliniği', '#0E7C86', 'Atatürk Bulvarı No: 120, Çankaya / Ankara', 'Muayene randevunuzu online alın; size uygun gün ve saati seçin.',
            "Dahiliye, kardiyoloji ve göz hastalıkları polikliniklerimizde randevulu çalışıyoruz.\n\nRandevu saatinizden 10 dakika önce kimliğinizle kayıt biriminde olmanızı rica ederiz.",
            [['Dahiliye muayenesi', 'Genel değerlendirme ve kontrol', 20, 900], ['Kardiyoloji muayenesi', 'EKG dahil', 30, 1400], ['Göz muayenesi', 'Görme ve göz içi basıncı', 20, 1000],
             ['Kontrol muayenesi', 'Son 15 gün içindeki muayeneye', 15, 450], ['Check-up görüşmesi', 'Tahlil sonuçlarının değerlendirilmesi', 40, 1500]],
            'Doktor', [['Dr. Ayşe Yılmaz', 'İç hastalıkları uzmanı'], ['Dr. Mehmet Demir', 'Kardiyoloji uzmanı'], ['Dr. Zeynep Kaya', 'Göz hastalıkları uzmanı']], [[1, 5], '09:00', '18:00'], [4.6, 40]],
        'dis' => ['Gülüş Diş Kliniği', '#1F7AEC', 'Bağdat Cad. No: 310, Suadiye / İstanbul', 'Diş hekimi randevunuzu online alın; size uygun gün ve saati seçin.',
            "Muayeneden implant tedavisine kadar tüm süreci aynı klinikte, aynı hekimle planlıyoruz.\n\nİlk muayenede ağız içi değerlendirme yapılır ve tedavi planınız yazılı olarak verilir.",
            [['Muayene', 'Ağız içi değerlendirme', 20, 600], ['Diş taşı temizliği', 'Detertraj ve cila', 40, 1500], ['Dolgu', 'Diş başına, kompozit', 45, 2000],
             ['Kanal tedavisi', 'Seans başına', 60, 3500], ['Beyazlatma', 'Klinik tipi, tek seans', 60, 5000], ['Çocuk diş hekimliği', 'Koruyucu uygulamalar', 30, 900]],
            'Diş Hekimi', [['Dt. Elif Aksoy', 'Estetik diş hekimliği'], ['Dt. Burak Şen', 'Endodonti'], ['Dt. Selin Ateş', 'Pedodonti']], [[1, 6], '09:00', '19:00'], [4.7, 64]],
        'diyetisyen' => ['Yeşil Tabak', '#4F8A3C', 'Kordon Boyu No: 8, Alsancak / İzmir', 'Yasaklarla değil, alışkanlıklarla ilerleyen bir beslenme planı.',
            "Size özel bir plan, düzenli kontroller ve ulaşılabilir bir diyetisyen.\n\nGörüşmeleri klinikte ya da görüntülü olarak yapabilirsiniz; ilk görüşmede vücut analizi ve beslenme geçmişiniz değerlendirilir.",
            [['İlk görüşme', 'Vücut analizi ve beslenme geçmişi', 60, 1500], ['Kontrol görüşmesi', 'İki haftada bir önerilir', 30, 750], ['Online görüşme', 'Görüntülü', 30, 700],
             ['Sporcu beslenmesi', 'Antrenman dönemine göre plan', 45, 1200], ['Gebelik ve emzirme', 'Döneme özel beslenme', 45, 1100]],
            'Diyetisyen', [['Dyt. Ece Tan', 'Klinik beslenme'], ['Dyt. Can Öz', 'Sporcu beslenmesi']], [[1, 6], '09:30', '19:00'], [4.8, 52]],
        'fizyoterapi' => ['Hareket Fizyoterapi', '#2457C5', 'Nilüfer Cad. No: 44, Nilüfer / Bursa', 'Ağrısız hareketin planı, ölçülebilir adımlarla.',
            "Her tedavi bir değerlendirmeyle başlar; hedeflerinizi ve seans planınızı birlikte belirleriz.\n\nSeanslar birebir yapılır, evde uygulayacağınız egzersizler yazılı olarak verilir.",
            [['Değerlendirme', 'Postür, eklem hareket açıklığı, plan', 45, 1200], ['Fizik tedavi seansı', 'Birebir, cihaz ve egzersiz', 50, 1100], ['Manuel terapi', 'Mobilizasyon ve yumuşak doku', 40, 1300],
             ['Kinesio bant', 'Uygulama', 20, 450], ['Online egzersiz', 'Görüntülü takip seansı', 30, 600]],
            'Fizyoterapist', [['Fzt. Gizem Koç', 'Ortopedik rehabilitasyon'], ['Fzt. Onur Kılıç', 'Sporcu sağlığı']], [[1, 6], '08:30', '19:30'], [4.7, 39]],
        'danisman' => ['Denge Danışmanlık', '#7A5C8E', 'Kuğulu Park Sok. No: 5, Kavaklıdere / Ankara', 'Konuşmaya hazır olduğunuzda, size ayrılmış sakin bir saat.',
            "Bireysel, çift ve aile görüşmelerinde güvenli ve yargısız bir alan sunmayı önemsiyoruz.\n\nGörüşmeler gizlidir. İlk görüşmede ihtiyaçlarınızı konuşur, birlikte bir yol haritası belirleriz.",
            [['İlk görüşme', 'Tanışma ve ihtiyaç belirleme', 50, 1800], ['Bireysel görüşme', 'Yetişkin', 50, 1800], ['Çift görüşmesi', 'İlişki ve iletişim', 75, 2500],
             ['Aile görüşmesi', 'Ebeveyn ve çocuk', 75, 2500], ['Online görüşme', 'Görüntülü, bireysel', 50, 1600]],
            'Danışman', [['Psk. Damla Er', 'Klinik psikolog'], ['Psk. Kerem Ay', 'Çift ve aile terapisi']], [[1, 6], '10:00', '20:00'], [4.9, 31]],
        'veteriner' => ['Patiler Veteriner Kliniği', '#E07A2F', 'Lefkoşa Cad. No: 17, Konyaaltı / Antalya', 'Dostunuzun muayene, aşı ve bakım randevusunu online alın.',
            "Kedi, köpek ve küçük ev hayvanları için muayene, aşı, küçük cerrahi ve bakım hizmetleri.\n\nRandevulu çalıştığımız için bekleme salonunda dostunuz strese girmeden sırasını bekler.",
            [['Genel muayene', 'Kedi, köpek ve küçük hayvanlar', 20, 900], ['Aşı', 'Karne ile birlikte', 15, 650], ['Kısırlaştırma', 'Ön muayene dahil', 120, 6000],
             ['Diş taşı temizliği', 'Sedasyon dahil', 60, 3000], ['Tırnak ve kulak bakımı', '', 20, 400], ['Ultrason', 'Batın', 30, 1500]],
            'Veteriner Hekim', [['Vet. Hekim Ali Uçar', 'Cerrahi'], ['Vet. Hekim Naz Ekin', 'İç hastalıkları']], [[1, 6], '09:00', '20:00'], [4.8, 97]],

        'guzellik' => ['Lâl Güzellik', '#B4456E', 'Abdi İpekçi Cad. No: 25, Nişantaşı / İstanbul', 'Kendinize ayırdığınız saat, size özel bir bakım.',
            "Cilt bakımından kalıcı ojeye, her uygulamayı uzmanına ve size ayrılan zamana göre planlıyoruz.\n\nİlk ziyaretinizde cilt tipinize uygun bakım için kısa bir değerlendirme yapılır.",
            [['Klasik cilt bakımı', 'Temizlik, peeling, maske', 60, 1200], ['Kaş tasarımı', 'Şekillendirme ve boyama', 30, 450], ['Manikür', 'Klasik', 40, 400],
             ['Kalıcı oje', 'El', 50, 550], ['Lazer epilasyon', 'Bölgesel, seans', 30, 900], ['Kirpik lifting', 'Boyama dahil', 45, 800]],
            'Uzman', [['Lâl Akın', 'Cilt bakım uzmanı'], ['Seda Bal', 'Kaş ve kirpik'], ['İpek Su', 'Manikür ve pedikür']], [[2, 7], '10:00', '20:00'], [4.8, 143]],
        'spa' => ['Ada Spa & Masaj', '#6B7D5C', 'Kumbahçe Mah. No: 3, Bodrum / Muğla', 'Bir saatliğine her şeyi dışarıda bırakın.',
            "Klasik masajdan Türk hamamı ritüeline, her seans sessiz bir odada, ısıtılmış yataklarda yapılır.\n\nSeanstan 15 dakika önce gelip bitki çayınızı yudumlamanızı öneririz.",
            [['Klasik masaj', 'Tüm vücut', 60, 1800], ['Aromaterapi masajı', 'Seçtiğiniz yağla', 60, 2000], ['Hamam ritüeli', 'Kese ve köpük', 45, 1500],
             ['Sıcak taş masajı', 'Bazalt taşlarla', 75, 2400], ['Çift masajı', 'Aynı odada, iki terapist', 60, 3400], ['Refleksoloji', 'Ayak', 30, 1000]],
            'Terapist', [['Ayla', 'Klasik ve aromaterapi'], ['Nil', 'Hamam ritüelleri'], ['Defne', 'Sıcak taş ve refleksoloji']], [[1, 7], '10:00', '22:00'], [4.9, 211]],

        'spor' => ['FitLife Studio', '#C6F432', 'Bayraklı Bulvarı No: 9, Bayraklı / İzmir', 'Hedefin ne olursa olsun, yerin hazır.',
            "Kişisel antrenman, reformer pilates ve grup derslerinde kontenjan sınırlıdır; yerinizi önceden ayırın.\n\nİlk dersinizden önce eğitmenimiz kısa bir değerlendirme yapar.",
            [['Kişisel antrenman', 'Birebir, eğitmen seçebilirsiniz', 60, 900], ['Reformer pilates', 'En fazla 6 kişi', 50, 600], ['Spinning', 'Grup dersi', 45, 300],
             ['Kickboks', 'Başlangıç ve orta seviye', 60, 400], ['Yoga', 'Hatha ve vinyasa', 60, 350]],
            'Eğitmen', [['Elif Şahin', 'Reformer pilates'], ['Burak Aydın', 'Kuvvet ve kondisyon'], ['Selin Koç', 'Yoga']], [[1, 7], '07:00', '23:00'], [4.7, 180]],
        'halisaha' => ['Yıldız Halı Saha', '#1F9D55', 'Yıldız Mah. Spor Sok. No: 7, Kadıköy / İstanbul', 'Sahayı online kiralayın; boş saatleri anında görün.',
            "İki kapalı, bir açık saha. Soyunma odaları, duş ve otopark mevcuttur.\n\nMaç saatinden 15 dakika önce tesiste olmanızı öneririz; top ve yelek ücretsizdir.",
            [['Maç · 60 dakika', 'Top ve yelek dahil', 60, 1800], ['Maç · 90 dakika', 'Uzun maç', 90, 2600], ['Maç + çift krampon', '10 çift krampon kiralama', 60, 2100],
             ['Turnuva', 'Hafta sonu, 4 takım', 240, 8000], ['Okul maçı', 'Hafta içi gündüz', 60, 1200]],
            'Saha', [['Saha A', 'Kapalı, 7+7, ışıklı'], ['Saha B', 'Kapalı, 7+7'], ['Saha C', 'Açık, 6+6']], [[1, 7], '09:00', '01:00'], [4.6, 77]],
        'kort' => ['Set Tenis Kulübü', '#D4622B', 'Etiler Mah. Kort Sok. No: 2, Beşiktaş / İstanbul', 'Kortunuzu ve dersinizi online ayırın.',
            "Üç toprak tenis kortu ve iki padel kortu; raket kiralama ve top makinesi mevcuttur.\n\nÖzel ve grup derslerimiz her seviyeye uygundur.",
            [['Tenis kortu · 60 dk', 'Tekler ya da çiftler', 60, 800], ['Padel kortu · 90 dk', '4 kişilik', 90, 1600], ['Özel tenis dersi', 'Birebir, antrenörle', 60, 1500],
             ['Grup dersi', 'En fazla 4 kişi', 60, 600], ['Raket kiralama', 'Kort saatine ek', 60, 150]],
            'Kort', [['Toprak kort 1', 'Işıklı'], ['Toprak kort 2', 'Işıklı'], ['Padel kortu', 'Kapalı, cam duvarlı']], [[1, 7], '07:00', '23:00'], [4.7, 58]],

        'egitim' => ['Bilgi Etüt Merkezi', '#F2A93B', 'Cumhuriyet Cad. No: 60, Merkez / Eskişehir', 'Küçük gruplarda, düzenli takiple çalışan bir etüt merkezi.',
            "Ortaokul ve lise öğrencileri için birebir ve küçük grup dersleri, deneme sınavları ve düzenli veli bilgilendirmesi.\n\nİlk derste öğrencinin seviyesi belirlenir ve çalışma planı hazırlanır.",
            [['Birebir ders', 'Matematik, fen, Türkçe', 60, 800], ['Küçük grup dersi', 'En fazla 5 öğrenci', 90, 450], ['Etüt', 'Gözetimli ödev ve soru çözümü', 120, 300],
             ['Deneme sınavı', 'Sonuç analiziyle', 150, 250], ['Seviye belirleme', 'İlk görüşme', 45, 0]],
            'Öğretmen', [['Ahmet Bulut', 'Matematik'], ['Gamze Er', 'Fen bilimleri'], ['Oya Tan', 'Türkçe ve edebiyat']], [[1, 6], '09:00', '21:00'], [4.8, 66]],
        'foto' => ['Kare Stüdyo', '#111111', 'Moda Cad. No: 88, Kadıköy / İstanbul', 'Işığı hazır bir stüdyo, size ayrılmış bir saat.',
            "Portre, ürün ve vesikalık çekimleri için iki stüdyo. Profesyonel ışık, fon ve kabin hazırdır.\n\nStüdyoyu fotoğrafçısıyla ya da kendi ekibinizle kiralayabilirsiniz.",
            [['Vesikalık', 'Baskı dahil, 10 dakikada teslim', 15, 350], ['Portre çekimi', 'Düzenlenmiş 10 kare', 60, 2500], ['Ürün çekimi', '20 ürüne kadar, beyaz fon', 120, 4000],
             ['Stüdyo kiralama', 'Saatlik, ışık ve fon dahil', 60, 1200], ['Aile çekimi', 'Düzenlenmiş 20 kare', 90, 3500]],
            'Stüdyo', [['Stüdyo A', 'Gün ışığı, 60 m²'], ['Stüdyo B', 'Sonsuz fon, 45 m²']], [[2, 7], '10:00', '20:00'], [4.9, 74]],
        'ofis' => ['Merkez Ofis', '#4F46E5', 'Büyükdere Cad. No: 185, Levent / İstanbul', 'Toplantı odanızı online ayırın; boş saatleri anında görün.',
            "Levent'te metroya iki dakika mesafede toplantı odaları ve sessiz çalışma alanı.\n\nTüm odalarda ekran, video konferans seti ve yüksek hızlı internet bulunur; ikram servisi istenebilir.",
            [['Küçük oda · 1 saat', '4 kişiye kadar', 60, 600], ['Büyük oda · 1 saat', '12 kişiye kadar', 60, 1200], ['Yarım gün', 'Büyük oda, 4 saat', 240, 4000],
             ['Tam gün', 'Büyük oda, 8 saat', 480, 7000], ['Sessiz çalışma alanı', 'Günlük masa', 480, 450]],
            'Toplantı Odası', [['Küçük oda', '4 kişi, ekran'], ['Büyük oda', '12 kişi, video konferans'], ['Sessiz alan', '8 masa']], [[1, 5], '08:00', '20:00'], [4.6, 45]],
        'oto' => ['Hızlı Oto Yıkama', '#F5C400', 'Sanayi Mah. No: 21, Osmangazi / Bursa', 'Aracınızın yıkama ve bakım randevusunu online alın, sırada beklemeyin.',
            "İki yıkama hattı, iç temizlik ve detaylı bakım. Randevulu araçlar sıraya girmeden alınır.\n\nYıkama sırasında bekleme salonumuzda çay ve kahve ikram edilir.",
            [['Dış yıkama', 'Köpük, durulama, kurulama', 20, 250], ['İç-dış yıkama', 'Süpürge ve torpido bakımı dahil', 40, 450], ['Detaylı iç temizlik', 'Koltuk ve döşeme', 120, 1800],
             ['Pasta-cila', 'Tek kat', 180, 3000], ['Seramik kaplama', 'Ön hazırlık dahil', 360, 9000]],
            'Yıkama Hattı', [['Hat 1', 'Otomobil'], ['Hat 2', 'SUV ve hafif ticari']], [[1, 6], '08:00', '20:00'], [4.6, 120]],
    ];

    /**
     * Önizleme listesindeki kart: örnek işletmenin adı, rengi, ilçe/il ve kısa cümlesi.
     *
     * @return array{name:string,color:string,place:string,tagline:string}
     */
    public static function card(string $sector): array
    {
        [$name, $color, $address, $tagline] = self::DATA[$sector];
        $parts = explode(',', $address);
        return ['name' => $name, 'color' => $color, 'place' => trim((string) end($parts)), 'tagline' => $tagline];
    }

    public static function has(string $sector): bool
    {
        return isset(self::DATA[$sector]);
    }

    /** @return array{business:array,services:list<array>,team:array,hours:list<array>,rating:?array,suspended:bool} */
    public static function profile(string $sector): array
    {
        [$name, $color, $address, , , $services, $type, $members, [[$from, $to], $open, $close], [$avg, $count]] = self::DATA[$sector];
        $hours = [];
        for ($d = $from; $d <= $to; $d++) {
            $hours[] = ['day' => $d, 'open' => $open, 'close' => $close];
        }
        return [
            'business' => [
                'name' => $name, 'slug' => 'onizleme-' . $sector, 'theme' => $sector, 'logoUrl' => null, 'primaryColor' => $color,
                'currency' => 'TRY', 'timeZone' => 'Europe/Istanbul', 'contactPhone' => '0212 555 01 23',
                'contactEmail' => 'merhaba@ornek-isletme.com', 'address' => $address, 'privacyNotice' => null, 'reminders' => true, 'resourceChoice' => true,
            ],
            'services' => array_map(static fn(array $s, int $i) => [
                'id' => $i + 1, 'name' => $s[0], 'description' => $s[1] !== '' ? $s[1] : null, 'durationMinutes' => $s[2],
                'price' => $s[3] > 0 ? (float) $s[3] : null, 'team' => $members !== [],
            ], $services, array_keys($services)),
            'team' => ['typeName' => $type, 'members' => array_map(static fn(array $m, int $i) => [
                'id' => $i + 1, 'name' => $m[0], 'description' => $m[1], 'photoUrl' => null, 'hours' => $hours,
            ], $members, array_keys($members))],
            'hours' => $hours,
            'rating' => ['average' => $avg, 'count' => $count],
            'suspended' => false,
        ];
    }

    /** @return array<string,string> */
    public static function content(string $sector): array
    {
        [$name, , , $tagline, $about] = self::DATA[$sector];
        $handle = strtolower((string) preg_replace('{[^A-Za-z]}', '', strtr($name, ['ş' => 's', 'ı' => 'i', 'ğ' => 'g', 'ü' => 'u', 'ö' => 'o', 'ç' => 'c', 'â' => 'a', 'Ş' => 'S', 'İ' => 'I', 'Ü' => 'U', 'Ö' => 'O', 'Ç' => 'C', 'Ğ' => 'G'])));
        return ['tagline' => $tagline, 'about' => $about, 'instagram' => $handle, 'whatsapp' => '905550000000', 'seo_description' => '', 'updated_at' => ''];
    }

    /** Önizleme menüsü için: sektör anahtarı → işletme adı. @return array<string,string> */
    public static function names(): array
    {
        return array_map(static fn(array $d) => $d[0], self::DATA);
    }

    /** Randevu değiştirme yazısı: ürünün gerçekten yaptığını anlatır (kod + telefonla değiştirme ve iptal). */
    private const BOOKING_ARTICLE = ['Online randevunuzu nasıl değiştirir ya da iptal edersiniz?',
        'Randevu aldıktan sonra planınız değişirse aramanıza gerek yok; birkaç adımda kendiniz yapabilirsiniz.',
        "Online randevu aldığınızda size bir rezervasyon kodu verilir. Bu kod ve randevuda yazdığınız telefon numarasıyla saatinizi kendiniz değiştirebilir ya da iptal edebilirsiniz.\n\n## Saatinizi değiştirmek için\n\n1. Sitemizdeki randevu bölümünün altındaki \"Rezervasyon kodum var\" bağlantısını açın.\n2. Rezervasyon kodunuzu ve telefon numaranızı yazın.\n3. \"Saati değiştir\" ile yeni gün ve saati seçin; takvimde yalnızca boş saatler görünür. Kodunuz aynı kalır.\n\n## İptal etmek için\n\nAynı ekranda \"Rezervasyonu iptal et\" düğmesini kullanın. Saatiniz takvimde hemen boşa çıkar.\n\n**Not:** Randevu saatine çok az zaman kalmışsa değişiklik ya da iptal kapalı olabilir; bu durumda bizi arayın."];

    private const ARTICLES = [
        'klinik' => [
            ['Muayeneye gelmeden önce hazırlamanız gerekenler', 'Kısa bir hazırlık, muayenenizin daha verimli geçmesini sağlar.',
                "Muayene süresi sınırlıdır; hekiminizle konuşmak istediklerinizi önceden toparlamanız bu süreyi en iyi şekilde kullanmanızı sağlar.\n\n## Yanınıza alın\n\n- Kimlik belgenizi\n- Düzenli kullandığınız ilaçların adlarını ve dozlarını (kutularının fotoğrafı da olur)\n- Daha önceki tahlil sonuçlarınızı, raporlarınızı ve varsa görüntüleme sonuçlarınızı\n\n## Not edin\n\n- Şikâyetiniz ne zaman başladı, ne zaman artıyor ya da azalıyor?\n- Sormak istediğiniz soruları önem sırasına göre yazın.\n\n## Randevu günü\n\nKayıt işlemleri için randevu saatinizden on dakika kadar önce gelmeniz yeterlidir."],
            ['Check-up öncesinde nelere dikkat etmelisiniz?', 'Tahlillerin doğru sonuç vermesi için birkaç basit kural.',
                "Check-up kapsamındaki kan tahlillerinin bir kısmı aç karnına yapılır. Size söylenen açlık süresine uymanız sonuçların doğru yorumlanması için önemlidir.\n\n## Genel kurallar\n\n- Açlık süresince su içebilirsiniz; çay, kahve ve şekerli içecekler içmeyin.\n- Düzenli kullandığınız ilaçları bırakmadan önce mutlaka hekiminize sorun.\n- Tahlilden önceki gün ağır egzersiz ve alkolden kaçının.\n\nSize özel hazırlık gerekiyorsa randevunuz öncesinde sizi bilgilendiririz."],
            self::BOOKING_ARTICLE,
        ],
        'dis' => [
            ['Günlük ağız bakımında beş temel adım', 'Diş sağlığını korumanın en etkili yolu düzenli ve doğru bakım.',
                "Diş hekimi kontrolleri ne kadar önemliyse evde yaptığınız günlük bakım da o kadar önemlidir.\n\n1. Günde iki kez, en az iki dakika fırçalayın.\n2. Florürlü diş macunu kullanın.\n3. Diş aralarını diş ipi ya da arayüz fırçasıyla temizleyin.\n4. Şekerli ve asitli içecekleri sınırlayın.\n5. Altı ayda bir kontrole gelin.\n\nFırçalarken diş etleriniz kanıyorsa bunu kontrolde mutlaka hekiminize söyleyin."],
            ['Diş taşı temizliği neden yapılır?', 'Fırçalamayla çıkmayan diş taşı neden temizlenmeli, işlem nasıl geçer?',
                "Dişlerin üzerinde biriken plak zamanla sertleşerek diş taşına dönüşür. Diş taşı fırçalamayla çıkmaz ve diş eti sağlığını olumsuz etkileyebilir.\n\n## İşlem nasıl geçer?\n\nDiş taşları özel aletlerle temizlenir, ardından dişler parlatılır. İşlemin süresi ağız içinin durumuna göre değişir; hekiminiz muayenede ne kadar süreceğini söyler.\n\n## Ne sıklıkla?\n\nÇoğu kişi için kontrollerde önerilen aralık yeterlidir; sizin için uygun sıklığı hekiminiz belirler."],
            self::BOOKING_ARTICLE,
        ],
    ];

    /** Önizleme yazıları (yalnızca bazı sektörlerde); tarihleri bugünden geriye. */
    public static function articles(string $sector, ?\DateTimeImmutable $now = null): array
    {
        $now ??= new \DateTimeImmutable('now');
        $out = [];
        foreach (self::ARTICLES[$sector] ?? [] as $i => [$title, $summary, $body]) {
            $at = $now->modify('-' . (4 + $i * 9) . ' days')->setTime(9, 0)->format('c');
            $out[] = ['id' => $i + 1, 'url' => View::slugify($title), 'title' => $title, 'summary' => $summary, 'body' => $body,
                'image' => null, 'published' => true, 'published_at' => $at, 'updated_at' => $at];
        }
        return $out;
    }
}
