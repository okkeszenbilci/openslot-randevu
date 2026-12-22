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
        'kuafor' => ['Bukle Kuaför', '#9A4A34', 'Teşvikiye Cad. No: 58, Nişantaşı / İstanbul', 'Saçınıza ayrılmış bir koltuk, acele etmeyen bir ekip.',
            "Kesim, renklendirme ve bakımı saçınızın yapısına göre planlıyoruz.\n\nRenk işlemlerinden önce kısa bir görüşme yapar, süreyi ve yapılacakları baştan konuşuruz.",
            [['Kesim ve fön', 'Yıkama dahil', 60, 900], ['Fön', 'Yıkama dahil', 30, 400], ['Dip boya', 'Fön dahil', 90, 1800], ['Ombre / röfle', 'Saç uzunluğuna göre değişebilir', 180, 4500],
             ['Saç bakımı', 'Saç tipine göre', 45, 1200], ['Gelin saçı', 'Prova ayrıca planlanır', 120, 5000]],
            'Kuaför', [['Nehir Aksu', 'Kesim ve şekillendirme'], ['Berna Tunç', 'Renklendirme'], ['Ceren Uysal', 'Topuz ve gelin saçı']], [[1, 6], '09:00', '19:00'], [4.8, 112]],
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

        'hukuk' => ['Meridyen Hukuk Bürosu', '#1E3A5F', 'Mithatpaşa Cad. No: 44, Kızılay / Ankara', 'Görüşme randevunuzu online planlayın; uygun gün ve saati seçin.',
            "Büromuz iş, aile, ticaret ve taşınmaz hukuku alanlarında çalışır.\n\nGörüşmeler gizlidir. Konunuzla ilgili belgeleri görüşmeye getirmeniz, zamanın verimli kullanılmasını sağlar.",
            [['Ön görüşme', 'Konunun dinlenmesi ve izlenecek yol', 30, 0], ['Hukuki danışma', 'Yüz yüze; ilgili belgelerle birlikte', 60, 0],
             ['Dosya görüşmesi', 'Devam eden dosyası olan müvekkiller için', 30, 0], ['Online görüşme', 'Görüntülü', 45, 0]],
            'Avukat', [['Av. Defne Arslan', 'İş ve aile hukuku'], ['Av. Tolga Erdem', 'Ticaret ve taşınmaz hukuku']], [[1, 5], '10:00', '18:00'], [0, 0]],
        'musavir' => ['Denk Mali Müşavirlik', '#1F6650', 'İnönü Cad. No: 73, Nilüfer / Bursa', 'Görüşme randevunuzu online planlayın; ofiste ya da görüntülü.',
            "Şahıs işletmeleri ve şirketler için muhasebe, vergi ve bordro işlemlerini yürütüyoruz.\n\nİlk görüşmede işletmenizin durumunu dinler, hangi belgelerin gerektiğini yazılı olarak iletiriz.",
            [['Tanışma görüşmesi', 'İşletmenizin ihtiyaçları ve çalışma şekli', 30, 0], ['Şirket kuruluşu görüşmesi', 'Şirket türü, belgeler ve süreç', 60, 0],
             ['Vergi ve beyanname görüşmesi', 'Dönem kayıtları üzerinden', 45, 0], ['Online görüşme', 'Görüntülü', 30, 0]],
            'Mali Müşavir', [['Gökhan Sezer', 'Şirketler ve vergi'], ['Pelin Yurt', 'Bordro ve SGK işlemleri']], [[1, 5], '09:00', '18:00'], [0, 0]],

        'guzellik' => ['Lâl Güzellik', '#B4456E', 'Abdi İpekçi Cad. No: 25, Nişantaşı / İstanbul', 'Kendinize ayırdığınız saat, size özel bir bakım.',
            "Cilt bakımından kalıcı ojeye, her uygulamayı uzmanına ve size ayrılan zamana göre planlıyoruz.\n\nİlk ziyaretinizde cilt tipinize uygun bakım için kısa bir değerlendirme yapılır.",
            [['Klasik cilt bakımı', 'Temizlik, peeling, maske', 60, 1200], ['Kaş tasarımı', 'Şekillendirme ve boyama', 30, 450], ['Manikür', 'Klasik', 40, 400],
             ['Kalıcı oje', 'El', 50, 550], ['Lazer epilasyon', 'Bölgesel, seans', 30, 900], ['Kirpik lifting', 'Boyama dahil', 45, 800]],
            'Uzman', [['Lâl Akın', 'Cilt bakım uzmanı'], ['Seda Bal', 'Kaş ve kirpik'], ['İpek Su', 'Manikür ve pedikür']], [[2, 7], '10:00', '20:00'], [4.8, 143]],
        'spa' => ['Ada Spa & Masaj', '#637553', 'Kumbahçe Mah. No: 3, Bodrum / Muğla', 'Bir saatliğine her şeyi dışarıda bırakın.',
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
            'Saha', [['Saha A', 'Kapalı, 7+7, ışıklı'], ['Saha B', 'Kapalı, 7+7'], ['Saha C', 'Açık, 6+6']], [[1, 7], '10:00', '23:00'], [4.6, 77]],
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
        'berber' => [
            ["Sakal bakımında evde yapabileceğiniz üç şey", "Kesimler arasında sakalınızı düzenli tutmanın kolay yolları.",
                "Kesimden sonraki günlerde birkaç basit alışkanlık sakalınızın şeklini korumasını sağlar.\n\n1. Sakalınızı ılık suyla, yüz sabunu yerine sakal şampuanıyla yıkayın.\n2. Yıkadıktan sonra birkaç damla sakal yağıyla cildi ve kılı nemlendirin.\n3. Tarağı aşağı doğru kullanın; şekli bozmamak için çizgileri kendiniz almayın, bir sonraki randevuya bırakın.\n\n**İpucu:** Kesimler arasında üç dört hafta bırakmak çoğu sakal modeli için iyi bir başlangıçtır."],
            ["Kesime gelmeden önce: istediğiniz modeli nasıl anlatırsınız?", "Ustanızla aynı dili konuşmanın en kısa yolu.",
                "Kesimin istediğiniz gibi olması için ne istediğinizi net anlatmak işin yarısıdır.\n\n- Beğendiğiniz modelin bir iki fotoğrafını telefonunuzda hazır tutun.\n- Yanların ne kadar kısa olacağını numarayla söyleyin (ör. yanlar 2 numara).\n- Saçınızı günlük nasıl taradığınızı anlatın; model buna göre ayarlanır.\n\nEmin değilseniz ustanıza danışın; yüz şeklinize uygun önerilerde bulunur."],
            self::BOOKING_ARTICLE,
        ],
        'kuafor' => [
            ['Renk randevusundan önce bilmeniz gerekenler', 'Boya, ombre ve röfle öncesinde küçük bir hazırlık işlemi kolaylaştırır.',
                "Renklendirme uzun süren bir işlemdir; kuaförünüzün saçınızın geçmişini bilmesi sonucu doğrudan etkiler.\n\n- Son bir yılda yaptırdığınız boya, açma ve düzleştirme işlemlerini söyleyin.\n- Beğendiğiniz renklerin birkaç fotoğrafını yanınızda getirin.\n- Daha önce boyaya karşı alerjiniz olduysa mutlaka önceden bildirin.\n\nİşlemin süresi saçınızın uzunluğuna ve mevcut rengine göre değişebilir."],
            ['Fönün daha uzun kalması için', 'Randevudan sonraki günlerde yapabileceğiniz birkaç basit şey.',
                "Fönün ömrü saç tipine göre değişir; küçük alışkanlıklar şeklini korumasına yardımcı olur.\n\n- Saçınızı ilk gün sıkı toplamayın.\n- Uyurken gevşek bir topuz yapın ya da saten yastık kılıfı kullanın.\n- Duşta bone takarak saçınızı buhardan koruyun."],
            self::BOOKING_ARTICLE,
        ],
        'hukuk' => [
            ['Avukat görüşmesine nasıl hazırlanılır?', 'Görüşme süresini verimli kullanmak için yanınıza almanız gerekenler.',
                "Konunuzu kısa sürede ve eksiksiz anlatabilmeniz için küçük bir hazırlık yeterlidir.\n\n- Olayları tarih sırasıyla kısaca not edin.\n- Sözleşme, yazışma, tebligat gibi ilgili belgeleri getirin.\n- Size gelen bir tebligat varsa **tebliğ tarihini** mutlaka söyleyin; hukuki süreler çoğu zaman bu tarihe göre işler.\n- Sormak istediklerinizi önem sırasına göre yazın."],
            ['Online görüşme için kısa bir hazırlık listesi', 'Görüntülü görüşmenin gizli ve kesintisiz geçmesi için.',
                "Online görüşmede de gizlilik önemlidir; ortamınızı buna göre hazırlayın.\n\n1. Yalnız olabileceğiniz sessiz bir yer seçin ve kulaklık kullanın.\n2. İlgili belgeleri önünüzde hazır bulundurun.\n3. Bağlantınızı ve kameranızı birkaç dakika önce deneyin."],
            self::BOOKING_ARTICLE,
        ],
        'musavir' => [
            ['Mali müşavirle ilk görüşmeye ne getirmelisiniz?', 'İşletmenizin durumunu hızlıca anlatmanızı sağlayacak belgeler.',
                "İlk görüşmede işletmenizin yapısı ve ihtiyaçları konuşulur. Elinizde varsa şunları getirin:\n\n- Vergi levhası ve kuruluş belgeleri\n- Son döneme ait beyannameler\n- Çalışan sayınız ve bordro bilgileri\n\nYeni bir iş kuracaksanız belge gerekmez; ne yapmak istediğinizi ve yaklaşık cironuzu düşünmüş olmanız yeterlidir."],
            ['Belgelerinizi ay boyunca düzenli tutmanın kolay yolları', 'Ay sonunda telaş yaşamamak için küçük alışkanlıklar.',
                "Belgelerin düzenli ve zamanında iletilmesi kayıtların doğru tutulmasını kolaylaştırır.\n\n- Gelen ve giden faturaları ayrı klasörlerde toplayın.\n- Fiş ve faturaları aldığınız gün fotoğraflayın ya da tarayın.\n- Kişisel harcamalarınızla işletme harcamalarınızı ayrı hesaplardan yapın.\n\nBelge teslimi için son günü mali müşavirinizle birlikte belirleyin."],
            self::BOOKING_ARTICLE,
        ],
        'dovme' => [
            ["Dövme sonrası ilk iki hafta bakım", "İyileşme döneminde dikkat etmeniz gereken temel kurallar.",
                "Dövmenin iyi iyileşmesi, uygulamadan sonraki ilk haftalarda yapılan bakıma bağlıdır. Sanatçınızın size verdiği bakım talimatı her zaman önceliklidir.\n\n- Bölgeyi temiz ellerle, ılık su ve kokusuz sabunla nazikçe yıkayın.\n- Kabukları koparmayın, kaşımayın.\n- İyileşme süresince havuz, deniz ve uzun süreli güneşten kaçının.\n\nKızarıklık ya da şişlik artıyorsa sanatçınıza ve gerekirse bir hekime başvurun."],
            ["İlk dövmeniz için tasarım görüşmesi nasıl geçer?", "Fikirden çizime: görüşmeye gelmeden önce hazırlamanız gerekenler.",
                "Tasarım görüşmesinde fikriniz, yerleşim ve boyut birlikte netleşir.\n\n## Yanınıza alın\n\n- Beğendiğiniz çalışmaların örneklerini\n- Dövmenin vücuttaki yerini ve yaklaşık boyutunu\n\n## Görüşmede\n\nSanatçınız çizim için gereken süreyi ve seans sayısını görüşmede anlatır."],
            self::BOOKING_ARTICLE,
        ],
        'diyetisyen' => [
            ["İlk beslenme görüşmesine nasıl hazırlanılır?", "Görüşmenin size özel geçmesi için yanınıza almanız gerekenler.",
                "İlk görüşmede beslenme alışkanlıklarınız ve hedefleriniz konuşulur; ne kadar bilgi getirirseniz plan o kadar size özel olur.\n\n- Son bir iki haftada ne yiyip içtiğinizi kabaca not edin.\n- Varsa yakın tarihli tahlil sonuçlarınızı getirin.\n- Kullandığınız ilaç ve takviyeleri listeleyin.\n\nDiyetisyeniniz ihtiyaçlarınıza göre izleme sıklığını birlikte belirler."],
            ["Su tüketimini artırmanın pratik yolları", "Gün içinde daha fazla su içmeyi alışkanlık hâline getirin.",
                "Gün içinde yeterli su içmek çoğu kişi için en zor alışkanlıklardan biridir. Birkaç küçük değişiklik yardımcı olur.\n\n- Yanınızda doldurulabilir bir şişe taşıyın.\n- Her öğünle birlikte bir bardak su için.\n- Telefonunuza gün içinde hatırlatıcı kurun.\n\nSize uygun miktar kişiden kişiye değişir; diyetisyeninize danışın."],
            self::BOOKING_ARTICLE,
        ],
        'fizyoterapi' => [
            ["İlk değerlendirme seansında neler olur?", "Tedavi planından önce yapılan değerlendirmeye nasıl hazırlanırsınız?",
                "İlk seansta şikâyetiniz dinlenir ve hareket açıklığınız, kuvvetiniz değerlendirilir. Tedavi planı bu değerlendirmeye göre hazırlanır.\n\n- Rahat hareket edebileceğiniz kıyafetlerle gelin.\n- Varsa doktor raporunuzu ve görüntüleme sonuçlarınızı getirin.\n- Ağrının ne zaman arttığını ve azaldığını not edin."],
            ["Masa başı çalışanlar için kısa hareket molaları", "Uzun süre oturmanın etkisini azaltmak için gün içinde yapabilecekleriniz.",
                "Uzun süre aynı pozisyonda kalmak boyun ve bel bölgesinde gerginliğe yol açabilir.\n\n- Her saat birkaç dakika kalkıp yürüyün.\n- Ekranınızı göz hizasına getirin.\n- Omuzlarınızı birkaç kez yavaşça geriye doğru çevirin.\n\nAğrınız devam ediyorsa size uygun egzersizler için fizyoterapistinize danışın."],
            self::BOOKING_ARTICLE,
        ],
        'danisman' => [
            ["İlk görüşmeden ne beklemelisiniz?", "İlk görüşme bir tanışma ve birlikte yol haritası çıkarma fırsatıdır.",
                "İlk görüşmede sizi buraya getiren konuyu ve beklentilerinizi konuşursunuz. Hazırlıklı olmanız gerekmez; aklınızdakileri paylaşmanız yeterlidir.\n\n- Görüşmeler gizlilik ilkesiyle yürütülür.\n- Görüşme sıklığı ve süresi birlikte belirlenir.\n- Sorularınızı çekinmeden sorabilirsiniz."],
            ["Online görüşme için küçük bir hazırlık listesi", "Görüşmenin kesintisiz ve rahat geçmesi için.",
                "Online görüşmeler yüz yüze görüşmeler kadar verimli olabilir; ortam hazırlığı fark yaratır.\n\n1. Sizi kimsenin duymayacağı sessiz bir oda seçin.\n2. Kulaklık kullanın.\n3. İnternet bağlantınızı ve kameranızı birkaç dakika önce deneyin."],
            self::BOOKING_ARTICLE,
        ],
        'veteriner' => [
            ["Yavru kedi ve köpeklerde ilk muayene", "Yeni dostunuzu eve getirdikten sonra ilk adımlar.",
                "Yavrunuzu eve getirdikten sonraki ilk muayenede genel sağlık durumu değerlendirilir, aşı ve parazit uygulamaları planlanır.\n\n- Varsa önceki aşı karnesini getirin.\n- Yavrunuzu taşıma çantasında ya da tasmayla getirin.\n- Beslenme ve tuvalet alışkanlıklarını not edin.\n\nAşı takvimini veteriner hekiminiz dostunuza göre belirler."],
            ["Kliniğe gelirken dostunuzu nasıl rahatlatırsınız?", "Ziyaretin onun için daha az stresli geçmesi için birkaç öneri.",
                "Klinik ziyaretleri birçok hayvan için heyecan vericidir. Birkaç küçük adım stresi azaltır.\n\n- Taşıma çantasını evde açık bırakarak alışmasını sağlayın.\n- Çantanın içine onun kokusunu taşıyan bir örtü koyun.\n- Randevu saatinize yakın gelin; bekleme süresi kısalır."],
            self::BOOKING_ARTICLE,
        ],
        'guzellik' => [
            ["Cilt bakımı randevusundan önce dikkat edilecekler", "Uygulamadan en iyi sonucu almak için birkaç öneri.",
                "Cilt bakımı öncesinde birkaç basit kurala uymak hem uygulamayı kolaylaştırır hem de sonucu iyileştirir.\n\n- Randevudan önceki gün yoğun peeling yapmayın.\n- Makyajsız gelmeye çalışın.\n- Kullandığınız ürünleri ve hassasiyetlerinizi uzmanınıza söyleyin."],
            ["Manikürün daha uzun dayanması için", "Randevular arasında tırnaklarınızı korumanın kolay yolları.",
                "Manikürün ömrü günlük alışkanlıklarla doğrudan ilişkilidir.\n\n- Bulaşık ve temizlik sırasında eldiven kullanın.\n- Tırnak etlerini her gün bir damla yağla nemlendirin.\n- Tırnaklarınızı alet gibi kullanmayın."],
            self::BOOKING_ARTICLE,
        ],
        'spa' => [
            ["Masaj öncesi ve sonrası nelere dikkat etmeli?", "Seanstan en iyi şekilde yararlanmak için.",
                "Masajın rahatlatıcı etkisini artırmak için seans öncesi ve sonrasında birkaç şeye dikkat edin.\n\n- Seanstan hemen önce ağır yemek yemeyin.\n- Randevunuza birkaç dakika erken gelin.\n- Seanstan sonra bol su için ve acele etmeyin.\n\nSağlık durumunuzla ilgili özel bir durum varsa terapistinize önceden söyleyin."],
            ["Hangi masaj size uygun?", "Klasik, aromaterapi ve derin doku masajı arasındaki farklar.",
                "Masaj türleri baskı, süre ve amaç bakımından ayrılır.\n\n- **Klasik masaj:** Orta baskıyla genel rahatlama.\n- **Aromaterapi:** Bitkisel yağlarla yumuşak ve sakin bir seans.\n- **Derin doku:** Gergin kas bölgelerine yönelik daha yoğun baskı.\n\nKararsızsanız terapistiniz beklentinize göre öneride bulunur."],
            self::BOOKING_ARTICLE,
        ],
        'spor' => [
            ["İlk antrenmana gelmeden önce", "Salona ilk gelişinizde yanınızda olması gerekenler.",
                "İlk antrenman, eğitmeninizin sizi tanıması ve size uygun bir başlangıç yapmanız için önemlidir.\n\n- Rahat spor kıyafeti ve temiz salon ayakkabısı getirin.\n- Yanınıza havlu ve su şişesi alın.\n- Varsa sakatlık ya da sağlık durumunuzu eğitmeninize söyleyin."],
            ["Antrenman sonrası toparlanma için üç öneri", "Bir sonraki derse dinç gelmek için.",
                "Gelişimin önemli kısmı antrenmanlar arasındaki dinlenmede olur.\n\n1. Antrenmandan sonra birkaç dakika esneme yapın.\n2. Gün içinde yeterli su için.\n3. Uykunuzu düzenli tutun.\n\nProgramınızı eğitmeninizle birlikte gözden geçirin."],
            self::BOOKING_ARTICLE,
        ],
        'halisaha' => [
            ["Maç öncesi ısınma neden önemli?", "Sakatlık riskini azaltmak için maçtan önce birkaç dakika ayırın.",
                "Maça hemen başlamak yerine kısa bir ısınma yapmak kasları hazırlar.\n\n1. Birkaç dakika hafif tempoda koşun.\n2. Bacak ve kalça kaslarını açan hareketler yapın.\n3. Kısa paslaşmalarla topla ısının."],
            ["Takımınızla saati kolayca ayarlamanın yolu", "Online kiralamayla boş saati görüp hemen ayırın.",
                "Sahayı online kiraladığınızda takvimde yalnızca boş saatler görünür; telefonla saat sormanıza gerek kalmaz.\n\n- Boş saati seçin, adınızı ve telefonunuzu yazın.\n- Size verilen kodu takımınızla paylaşın.\n- Plan değişirse saatinizi kodunuzla kendiniz değiştirebilirsiniz."],
            self::BOOKING_ARTICLE,
        ],
        'kort' => [
            ["Teniste yeni başlayanlar için ilk ders", "İlk derse gelmeden önce bilmeniz gerekenler.",
                "İlk derste temel vuruşlar ve kortta hareket üzerine çalışılır.\n\n- Kort ayakkabısı giyin; koşu ayakkabısı zemine uygun olmayabilir.\n- Raketiniz yoksa eğitmeninize önceden sorun.\n- Yanınıza su ve havlu alın."],
            ["Padel ile tenis arasındaki farklar", "Hangi sporla başlayacağınıza karar verirken.",
                "Padel ve tenis benzer görünse de oyun alanı ve kurallar farklıdır.\n\n- **Padel** daha küçük, camla çevrili bir kortta genellikle çiftler hâlinde oynanır; duvarlar oyunun parçasıdır.\n- **Tenis** daha büyük bir kortta tekler ya da çiftler oynanır.\n\nİkisini de denemek isterseniz deneme dersiyle başlayabilirsiniz."],
            self::BOOKING_ARTICLE,
        ],
        'egitim' => [
            ["Verimli ders çalışma için haftalık plan", "Düzenli tekrarla öğrendiklerinizi kalıcı hâle getirin.",
                "Kısa ama düzenli çalışma, son güne bırakılan uzun çalışmadan daha verimlidir.\n\n1. Haftanın her günü için belirli bir ders ve süre belirleyin.\n2. Her çalışmanın sonunda kısa bir tekrar yapın.\n3. Haftada bir gün eksik konuları gözden geçirin."],
            ["Deneme sınavından en iyi şekilde yararlanmak", "Sonuçtan çok, yanlışlarınızdan öğrenin.",
                "Deneme sınavının asıl değeri, sonrasında yapılan analizdedir.\n\n- Yanlış ve boş bıraktığınız soruları konu konu ayırın.\n- Süre yetmediyse hangi bölümde zaman kaybettiğinizi not edin.\n- Eksik konuları bir sonraki haftanın planına ekleyin."],
            self::BOOKING_ARTICLE,
        ],
        'foto' => [
            ["Portre çekimine nasıl hazırlanılır?", "Çekimin rahat geçmesi ve fotoğrafların istediğiniz gibi olması için.",
                "Çekim öncesinde birkaç hazırlık hem süreyi kısaltır hem de sonucu iyileştirir.\n\n- Düz ve sade renkli kıyafetler seçin; iri desenlerden kaçının.\n- Yanınıza bir yedek kıyafet alın.\n- Beğendiğiniz birkaç örnek fotoğrafı fotoğrafçınızla paylaşın."],
            ["Vesikalık ve biyometrik fotoğraf arasındaki fark", "Hangi belge için hangi fotoğraf gerekir?",
                "Vesikalık fotoğraf genel amaçlıdır; biyometrik fotoğraf ise pasaport ve kimlik gibi belgelerde istenen ölçü ve kurallara göre çekilir.\n\nBaşvurduğunuz kurumun güncel fotoğraf kurallarını kontrol edin ve çekim sırasında fotoğrafçınıza belirtin."],
            self::BOOKING_ARTICLE,
        ],
        'ofis' => [
            ["Toplantı odası rezervasyonunda dikkat edilecekler", "Toplantınızın sorunsuz başlaması için.",
                "Doğru oda ve süre seçimi toplantının verimini doğrudan etkiler.\n\n- Katılımcı sayısına uygun odayı seçin.\n- Hazırlık için başına ve sonuna birkaç dakika ekleyin.\n- Sunum yapacaksanız ihtiyaçlarınızı önceden sorun."],
            ["Esnek çalışma alanında verimli bir gün", "Ortak alanda odaklanmanın birkaç yolu.",
                "Ortak çalışma alanlarında küçük alışkanlıklar odaklanmayı kolaylaştırır.\n\n- Görüşmeler için sessiz alanları ya da toplantı odalarını kullanın.\n- Kulaklık bulundurun.\n- Gününüzü bloklar hâlinde planlayın."],
            self::BOOKING_ARTICLE,
        ],
        'oto' => [
            ["Aracınızı yıkamaya getirmeden önce", "Yıkamanın hızlı ve sorunsuz geçmesi için.",
                "Birkaç küçük hazırlık yıkama süresini kısaltır.\n\n- Araç içindeki değerli eşyalarınızı alın.\n- Bagajda yıkanmasını istemediğiniz bir şey varsa belirtin.\n- Özel bir isteğiniz varsa teslim ederken söyleyin."],
            ["Kışın araç bakımında unutulmaması gerekenler", "Soğuk havalarda aracınızı korumak için.",
                "Kış aylarında yol tuzu ve çamur aracın alt kısmında birikebilir.\n\n- Alt yıkamayı ihmal etmeyin.\n- Silecek suyunu antifrizli olanla değiştirin.\n- Lastik basınçlarını düzenli kontrol edin."],
            self::BOOKING_ARTICLE,
        ],
    ];

    /** Önizleme yazıları; tarihleri bugünden geriye. Genel bilgilendirici içerik, işletmeye özgü iddia içermez. */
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
