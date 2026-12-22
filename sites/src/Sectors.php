<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * Her sektörün kendi tasarımı. Anahtar, OpenSlot'taki işletme temasıdır (panelde "Tasarım ve widget").
 * Renk ve yazı tipi stil dosyasında (public/assets/sektorler.css, .d-<anahtar>); burada sayfanın kuruluşu ve metinler:
 *
 *  label     Sektörün adı (açılıştaki küçük başlık, ör. "Erkek kuaförü").
 *  hero      Açılış düzeni: stage (sahne: tam ekran fotoğraf, çok iri ad, fotoğraf içinde canlı kart). Tek düzen; alan ileride yeni düzenler için.
 *  services  Hizmet listesi: menu (noktalı fiyat listesi), cards (kartlar), rows (geniş satırlar).
 *  team      Ekip: portraits (yuvarlak/dikdörtgen portre) ya da places (saha, kort, stüdyo, oda: mekân kartı).
 *  schema    schema.org işletme türü (arama motorları).
 *  tagline   İşletme kendi sloganını yazmadıysa gösterilen cümle. Abartılı vaat ve doğrulanamayan iddia içermez.
 *  dark      Koyu zeminli tasarım (stilde .koyu).
 *  rating    Müşteri puanı gösterilsin mi. Sağlık meslekleri için kapalı: sağlık hizmetlerinin tanıtımına
 *            dair kurallar hasta yorumlarına ve puanlarına dayalı tanıtımı kısıtlar; varsayılan temkinlidir.
 *  team/nav/gallery/cta/services_title  Bölüm başlıkları ve düğme metni.
 *
 * Tanımsız sektör "genel" ayarları alır.
 */
final class Sectors
{
    private const ALL = [
        'berber' => ['dark' => true, 'label' => 'Erkek kuaförü', 'hero' => 'stage', 'services' => 'menu', 'schema' => 'HairSalon',
            'team' => 'Ustalarımız', 'nav' => 'Ustalar', 'gallery' => 'Dükkândan', 'services_title' => 'Fiyat listesi',
            'tagline' => 'Usta işi kesim, sıcak havlu ve sohbet. Sıra beklemeden randevunuzu alın.'],
        'kuafor' => ['label' => 'Kadın kuaförü', 'hero' => 'stage', 'services' => 'menu', 'schema' => 'HairSalon',
            'team' => 'Kuaförlerimiz', 'nav' => 'Kuaförler', 'gallery' => 'Salonumuzdan', 'services_title' => 'Saç menüsü',
            'tagline' => 'Kesim, renk ve bakım randevunuzu online alın; koltuğunuz size ayrılsın.'],
        'dovme' => ['dark' => true, 'label' => 'Dövme ve piercing', 'hero' => 'stage', 'services' => 'rows', 'schema' => 'TattooParlor',
            'team' => 'Sanatçılar', 'nav' => 'Sanatçılar', 'gallery' => 'Çalışmalar',
            'tagline' => 'Ön görüşme ve seans randevunuzu online alın; fikrinizi birlikte çizelim.'],

        'klinik' => ['person_path' => 'hekim', 'label' => 'Poliklinik', 'hero' => 'stage', 'services' => 'cards', 'schema' => 'MedicalClinic', 'rating' => false,
            'team' => 'Hekimlerimiz', 'nav' => 'Hekimler', 'gallery' => 'Kliniğimiz', 'services_title' => 'Muayene ve hizmetler',
            'tagline' => 'Muayene randevunuzu online alın; size uygun gün ve saati seçin.'],
        'dis' => ['person_path' => 'hekim', 'label' => 'Diş kliniği', 'hero' => 'stage', 'services' => 'cards', 'schema' => 'Dentist', 'rating' => false,
            'team' => 'Diş hekimlerimiz', 'nav' => 'Hekimler', 'gallery' => 'Kliniğimiz', 'services_title' => 'Tedaviler',
            'tagline' => 'Diş hekimi randevunuzu online alın; size uygun gün ve saati seçin.'],
        'diyetisyen' => ['label' => 'Beslenme ve diyet', 'hero' => 'stage', 'services' => 'cards', 'schema' => 'MedicalBusiness', 'rating' => false,
            'team' => 'Diyetisyenlerimiz', 'nav' => 'Diyetisyenler', 'services_title' => 'Görüşmeler',
            'tagline' => 'Beslenme danışmanlığı görüşmenizi yüz yüze ya da online planlayın.'],
        'fizyoterapi' => ['label' => 'Fizik tedavi', 'hero' => 'stage', 'services' => 'rows', 'schema' => 'Physiotherapy', 'rating' => false,
            'team' => 'Fizyoterapistlerimiz', 'nav' => 'Ekibimiz', 'services_title' => 'Seanslar',
            'tagline' => 'Değerlendirme ve tedavi seanslarınızı online planlayın.'],
        'danisman' => ['label' => 'Psikolojik danışmanlık', 'hero' => 'stage', 'services' => 'cards', 'schema' => 'MedicalBusiness', 'rating' => false,
            'team' => 'Danışmanlarımız', 'nav' => 'Danışmanlar', 'services_title' => 'Görüşmeler',
            'tagline' => 'Görüşmenizi birkaç adımda, size uygun saatte planlayın.'],
        'veteriner' => ['person_path' => 'hekim', 'label' => 'Veteriner kliniği', 'hero' => 'stage', 'services' => 'cards', 'schema' => 'VeterinaryCare',
            'team' => 'Veteriner hekimlerimiz', 'nav' => 'Hekimler', 'gallery' => 'Kliniğimiz', 'services_title' => 'Muayene ve bakım',
            'tagline' => 'Dostunuzun muayene, aşı ve bakım randevusunu online alın.'],

        // Avukatlık ve mali müşavirlikte tanıtım meslek kurallarıyla sınırlıdır: puan gösterilmez, metinler vaat ve övgü içermez.
        'hukuk' => ['person_path' => 'avukat', 'label' => 'Hukuk bürosu', 'hero' => 'stage', 'services' => 'rows', 'schema' => 'LegalService', 'rating' => false,
            'team' => 'Avukatlar', 'nav' => 'Avukatlar', 'gallery' => 'Büromuz', 'services_title' => 'Görüşmeler',
            'tagline' => 'Görüşme randevunuzu online planlayın; uygun gün ve saati seçin.'],
        'musavir' => ['label' => 'Mali müşavirlik', 'hero' => 'stage', 'services' => 'cards', 'schema' => 'AccountingService', 'rating' => false,
            'team' => 'Mali müşavirler', 'nav' => 'Ekibimiz', 'gallery' => 'Ofisimiz', 'services_title' => 'Görüşmeler',
            'tagline' => 'Görüşme randevunuzu online planlayın; ofiste ya da görüntülü.'],

        'guzellik' => ['label' => 'Güzellik merkezi', 'hero' => 'stage', 'services' => 'menu', 'schema' => 'BeautySalon',
            'team' => 'Uzmanlarımız', 'nav' => 'Uzmanlar', 'gallery' => 'Salonumuzdan', 'services_title' => 'Bakım menüsü',
            'tagline' => 'Bakım randevunuzu online alın; size ayrılan saatte, beklemeden.'],
        'spa' => ['dark' => true, 'label' => 'Spa ve masaj', 'hero' => 'stage', 'services' => 'menu', 'schema' => 'DaySpa',
            'team' => 'Terapistlerimiz', 'nav' => 'Terapistler', 'gallery' => 'Mekânımız', 'services_title' => 'Ritüeller',
            'tagline' => 'Masaj ve bakım seansınızı online ayırın, kendinize zaman tanıyın.'],

        'spor' => ['dark' => true, 'label' => 'Spor salonu', 'hero' => 'stage', 'services' => 'rows', 'schema' => 'ExerciseGym',
            'team' => 'Eğitmenler', 'nav' => 'Eğitmenler', 'gallery' => 'Salonumuz', 'services_title' => 'Dersler ve seanslar',
            'cta' => 'Yerini ayır', 'tagline' => 'Ders ve seans yerinizi online ayırın.'],
        'halisaha' => ['dark' => true, 'label' => 'Halı saha', 'hero' => 'stage', 'services' => 'rows', 'team_kind' => 'places', 'schema' => 'SportsActivityLocation',
            'team' => 'Sahalar', 'nav' => 'Sahalar', 'gallery' => 'Tesisimiz', 'services_title' => 'Kiralama',
            'cta' => 'Saha kirala', 'tagline' => 'Sahayı online kiralayın; boş saatleri anında görün.'],
        'kort' => ['label' => 'Tenis ve padel', 'hero' => 'stage', 'services' => 'rows', 'team_kind' => 'places', 'schema' => 'TennisComplex',
            'team' => 'Kortlar', 'nav' => 'Kortlar', 'gallery' => 'Tesisimiz', 'services_title' => 'Kort ve dersler',
            'cta' => 'Kort ayır', 'tagline' => 'Kortunuzu ve dersinizi online ayırın.'],

        'egitim' => ['label' => 'Eğitim ve etüt', 'hero' => 'stage', 'services' => 'cards', 'schema' => 'EducationalOrganization',
            'team' => 'Öğretmenlerimiz', 'nav' => 'Öğretmenler', 'services_title' => 'Dersler',
            'tagline' => 'Ders ve etüt randevunuzu online alın.'],
        'foto' => ['label' => 'Fotoğraf stüdyosu', 'hero' => 'stage', 'services' => 'rows', 'team_kind' => 'places', 'schema' => 'LocalBusiness',
            'team' => 'Stüdyolar', 'nav' => 'Stüdyolar', 'gallery' => 'Çalışmalar', 'services_title' => 'Çekimler',
            'tagline' => 'Stüdyo ve çekim randevunuzu online ayırın.'],
        'ofis' => ['label' => 'Toplantı ve çalışma alanı', 'hero' => 'stage', 'services' => 'rows', 'team_kind' => 'places', 'schema' => 'LocalBusiness',
            'team' => 'Toplantı odaları', 'nav' => 'Odalar', 'services_title' => 'Rezervasyon seçenekleri',
            'cta' => 'Oda ayır', 'tagline' => 'Toplantı odanızı online ayırın; boş saatleri anında görün.'],
        'oto' => ['dark' => true, 'label' => 'Oto yıkama ve bakım', 'hero' => 'stage', 'services' => 'rows', 'team_kind' => 'places', 'schema' => 'AutoWash',
            'team' => 'Yıkama hatları', 'nav' => 'Hatlar', 'services_title' => 'Paketler',
            'tagline' => 'Aracınızın yıkama ve bakım randevusunu online alın, sırada beklemeyin.'],
    ];

    private const GUIDES = [
        'klinik' => ['Hasta rehberi', 'Bu yazı genel bilgilendirme amaçlıdır; tanı ve tedavi için hekiminize danışın.'],
        'dis' => ['Hasta rehberi', 'Bu yazı genel bilgilendirme amaçlıdır; tanı ve tedavi için diş hekiminize danışın.'],
        'diyetisyen' => ['Beslenme rehberi', 'Bu yazı genel bilgilendirme amaçlıdır; size özel beslenme planı için diyetisyeninize danışın.'],
        'fizyoterapi' => ['Egzersiz rehberi', 'Bu yazı genel bilgilendirme amaçlıdır; size uygun tedavi ve egzersiz için fizyoterapistinize danışın.'],
        'danisman' => ['Rehber', 'Bu yazı genel bilgilendirme amaçlıdır; kişisel destek için bir uzmana danışın.'],
        'veteriner' => ['Bakım rehberi', 'Bu yazı genel bilgilendirme amaçlıdır; dostunuzun tanı ve tedavisi için veteriner hekiminize danışın.'],
        'hukuk' => ['Bilgi notları', 'Bu yazı genel bilgilendirme amaçlıdır, hukuki görüş yerine geçmez; somut durumunuz için bir avukata danışın.'],
        'musavir' => ['Bilgi notları', 'Bu yazı genel bilgilendirme amaçlıdır; mevzuat değişebilir, işletmenize özel durum için mali müşavirinize danışın.'],
    ];

    private const GENERAL = [
        'label' => 'Online randevu',
        'hero' => 'stage',
        'services' => 'cards',
        'team_kind' => 'people',
        'schema' => 'LocalBusiness',
        'tagline' => 'Online randevunuzu birkaç adımda alın.',
        'services_title' => 'Hizmetler ve fiyatlar',
        'team' => 'Ekibimiz',
        'nav' => 'Ekibimiz',
        'rating' => true,
        'dark' => false,
        'gallery' => 'Galeri',
        'cta' => 'Randevu al',
    ];

    /**
     * @return array{key:string,label:string,hero:string,services:string,team_kind:string,schema:string,tagline:string,
     *   services_title:string,team:string,nav:string,rating:bool,dark:bool,gallery:string,cta:string,places:bool}
     */
    public static function for(string $theme): array
    {
        $known = isset(self::ALL[$theme]);
        $s = (self::ALL[$theme] ?? []) + self::GENERAL;
        $s['key'] = $known ? $theme : 'genel';
        $s['places'] = $s['team_kind'] === 'places';
        // Ekip sayfalarının adres öneki: /hekim/dr-ayse-yilmaz, /ekip/usta-kemal, /alan/saha-1.
        $s['person_path'] ??= $s['places'] ? 'alan' : 'ekip';
        // Yazılar: sağlıkta "rehber" (her yazının altında bilgilendirme notuyla), diğerlerinde "blog".
        [$s['articles_title'], $s['articles_note']] = self::GUIDES[$s['key']] ?? ['Blog', null];
        $s['articles_path'] = isset(self::GUIDES[$s['key']]) ? 'rehber' : 'blog';
        return $s;
    }

    /** @return list<string> Tanımlı sektörler. */
    public static function keys(): array
    {
        return array_keys(self::ALL);
    }

    /**
     * Sektörün atmosfer görselleri (açılış ve "Hakkımızda"): public/assets/stok/<sektör>/{kapak,ic}.jpg varsa.
     * İşletmenin kendi galerisi yoksa kullanılır; galeri bölümünde asla gösterilmez.
     *
     * @return array{cover:?string,inside:?string,extra:list<string>}
     */
    public static function photos(string $key, string $assetBase): array
    {
        $url = static fn(string $f) => ($u = self::stock($key, $f)) !== null ? $assetBase . $u : null;
        // extra: foto-1 … foto-4 (açılış mozaiği, kolaj, fotoğraf bandı, mekân ve yazı kartları için ek kareler).
        $extra = array_values(array_filter(array_map($url, ['foto-1.jpg', 'foto-2.jpg', 'foto-3.jpg', 'foto-4.jpg'])));
        return ['cover' => $url('kapak.jpg'), 'inside' => $url('ic.jpg'), 'extra' => $extra];
    }

    /** Önizleme listesi için kapak fotoğrafının küçük kopyası (stok/<sektör>/kucuk.jpg), yoksa kapağın kendisi. */
    public static function thumb(string $key): ?string
    {
        return self::stock($key, 'kucuk.jpg') ?? self::stock($key, 'kapak.jpg');
    }

    /**
     * Stok fotoğrafın sayfada kullanılacak adresi: yanında WebP kopyası varsa o (aynı görüntü, yaklaşık yarı boyut),
     * sürüm ekiyle (?v=…, dosya değişince değişir; tarayıcı uzun süre önbellekte tutabilir). Dosya yoksa null.
     */
    private static function stock(string $key, string $file): ?string
    {
        $path = "/assets/stok/{$key}/{$file}";
        if (!is_file(dirname(__DIR__) . '/public' . $path)) {
            return null;
        }
        $webp = substr($path, 0, -4) . '.webp';
        return View::asset(is_file(dirname(__DIR__) . '/public' . $webp) ? $webp : $path);
    }

    /**
     * Paylaşım önizlemesi (og:image) için JPEG adresi: bazı sosyal ağlar WebP göstermez. Stok WebP adresi JPEG'e çevrilir;
     * başka adresler olduğu gibi döner.
     */
    public static function shareImage(?string $url): ?string
    {
        if ($url === null || !preg_match('~^(.*/assets/stok/[a-z]+/[a-z0-9-]+)\.webp(?:\?.*)?$~', $url, $m)) {
            return $url;
        }
        return $m[1] . '.jpg';
    }
}
