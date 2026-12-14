<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * Sektöre göre değişen kısımlar. Anahtar, OpenSlot'taki işletme temasıdır (panelde "Tasarım ve widget").
 *
 *  css      Tasarım ailesi (public/assets/tema-<css>.css): berber, saglik, guzellik, spor, genel.
 *  schema   schema.org işletme türü (arama motorları).
 *  tagline  İşletme kendi sloganını yazmadıysa gösterilen cümle. Abartılı vaat içermez.
 *  team     Ekip bölümünün başlığı; nav menüdeki kısa adı.
 *  places   Ekip kişi değil mekân/ekipmansa (saha, kort, stüdyo): fotoğraf yerine kart olarak gösterilir.
 *  rating   Müşteri puanı gösterilsin mi. Sağlık meslekleri için kapalı: sağlık hizmetlerinin tanıtımına
 *           dair kurallar hasta yorumlarına ve puanlarına dayalı tanıtımı kısıtlar; varsayılan temkinlidir.
 *  gallery  Galeri başlığı.
 *  cta      Ana çağrı düğmesi.
 *
 * Tanımsız sektör "genel" ayarları alır. Yeni sektör: buraya bir kayıt (gerekirse yeni bir tema-*.css).
 */
final class Sectors
{
    private const ALL = [
        'berber' => ['css' => 'berber', 'schema' => 'HairSalon', 'team' => 'Ustalarımız', 'nav' => 'Ustalar', 'gallery' => 'Dükkândan kareler',
            'tagline' => 'Usta işi kesim, sıcak havlu ve sohbet. Sıra beklemeden randevunuzu alın.'],

        'klinik' => ['css' => 'saglik', 'schema' => 'MedicalClinic', 'team' => 'Doktorlarımız', 'nav' => 'Doktorlar', 'rating' => false,
            'gallery' => 'Kliniğimiz', 'cta' => 'Randevu al', 'tagline' => 'Muayene randevunuzu online alın; size uygun gün ve saati seçin.'],
        'dis' => ['css' => 'saglik', 'schema' => 'Dentist', 'team' => 'Hekimlerimiz', 'nav' => 'Hekimler', 'rating' => false,
            'gallery' => 'Kliniğimiz', 'tagline' => 'Diş hekimi randevunuzu online alın; size uygun gün ve saati seçin.'],
        'diyetisyen' => ['css' => 'saglik', 'schema' => 'MedicalBusiness', 'team' => 'Diyetisyenlerimiz', 'nav' => 'Diyetisyenler', 'rating' => false,
            'tagline' => 'Beslenme danışmanlığı görüşmenizi online planlayın.'],
        'fizyoterapi' => ['css' => 'saglik', 'schema' => 'Physiotherapy', 'team' => 'Fizyoterapistlerimiz', 'nav' => 'Ekibimiz', 'rating' => false,
            'tagline' => 'Değerlendirme ve tedavi seanslarınızı online planlayın.'],
        'danisman' => ['css' => 'saglik', 'schema' => 'MedicalBusiness', 'team' => 'Danışmanlarımız', 'nav' => 'Danışmanlar', 'rating' => false,
            'tagline' => 'Görüşmenizi birkaç adımda, size uygun saatte planlayın.'],
        'veteriner' => ['css' => 'saglik', 'schema' => 'VeterinaryCare', 'team' => 'Veteriner hekimlerimiz', 'nav' => 'Hekimler',
            'gallery' => 'Kliniğimiz', 'tagline' => 'Dostunuzun muayene, aşı ve bakım randevusunu online alın.'],

        'guzellik' => ['css' => 'guzellik', 'schema' => 'BeautySalon', 'team' => 'Uzmanlarımız', 'nav' => 'Uzmanlar', 'gallery' => 'Salonumuzdan',
            'tagline' => 'Bakım randevunuzu online alın; size ayrılan saatte, beklemeden.'],
        'spa' => ['css' => 'guzellik', 'schema' => 'DaySpa', 'team' => 'Terapistlerimiz', 'nav' => 'Terapistler', 'gallery' => 'Mekânımız',
            'tagline' => 'Masaj ve bakım seansınızı online ayırın, kendinize zaman tanıyın.'],

        'spor' => ['css' => 'spor', 'schema' => 'ExerciseGym', 'team' => 'Eğitmenlerimiz', 'nav' => 'Eğitmenler', 'gallery' => 'Salonumuz',
            'cta' => 'Yerini ayır', 'tagline' => 'Ders ve seans yerinizi online ayırın.'],
        'halisaha' => ['css' => 'spor', 'schema' => 'SportsActivityLocation', 'team' => 'Sahalarımız', 'nav' => 'Sahalar', 'places' => true,
            'gallery' => 'Tesisimiz', 'cta' => 'Saha kirala', 'tagline' => 'Sahayı online kiralayın; boş saatleri anında görün.'],
        'kort' => ['css' => 'spor', 'schema' => 'TennisComplex', 'team' => 'Kortlarımız', 'nav' => 'Kortlar', 'places' => true,
            'gallery' => 'Tesisimiz', 'cta' => 'Kort ayır', 'tagline' => 'Kortunuzu ve dersinizi online ayırın.'],

        'dovme' => ['css' => 'berber', 'schema' => 'TattooParlor', 'team' => 'Sanatçılarımız', 'nav' => 'Sanatçılar', 'gallery' => 'Çalışmalarımız',
            'tagline' => 'Ön görüşme ve seans randevunuzu online alın.'],
        'egitim' => ['schema' => 'EducationalOrganization', 'team' => 'Öğretmenlerimiz', 'nav' => 'Öğretmenler',
            'tagline' => 'Ders ve etüt randevunuzu online alın.'],
        'foto' => ['schema' => 'LocalBusiness', 'team' => 'Stüdyolarımız', 'nav' => 'Stüdyolar', 'places' => true, 'gallery' => 'Çalışmalarımız',
            'tagline' => 'Stüdyo ve çekim randevunuzu online ayırın.'],
        'ofis' => ['schema' => 'LocalBusiness', 'team' => 'Toplantı odalarımız', 'nav' => 'Odalar', 'places' => true, 'cta' => 'Oda ayır',
            'tagline' => 'Toplantı odanızı online ayırın; boş saatleri anında görün.'],
        'oto' => ['schema' => 'AutoWash', 'team' => 'Yıkama hatlarımız', 'nav' => 'Hatlar', 'places' => true,
            'tagline' => 'Aracınızın yıkama ve bakım randevusunu online alın, sırada beklemeyin.'],
    ];

    private const GENERAL = [
        'css' => 'genel',
        'schema' => 'LocalBusiness',
        'tagline' => 'Online randevunuzu birkaç adımda alın.',
        'services' => 'Hizmetler ve fiyatlar',
        'team' => 'Ekibimiz',
        'nav' => 'Ekibimiz',
        'places' => false,
        'rating' => true,
        'gallery' => 'Galeri',
        'cta' => 'Randevu al',
    ];

    /** @return array{css:string,schema:string,tagline:string,services:string,team:string,nav:string,places:bool,rating:bool,gallery:string,cta:string} */
    public static function for(string $theme): array
    {
        return (self::ALL[$theme] ?? []) + self::GENERAL;
    }

    /** @return list<string> Tanımlı sektörler (testler ve önizleme için). */
    public static function keys(): array
    {
        return array_keys(self::ALL);
    }
}
