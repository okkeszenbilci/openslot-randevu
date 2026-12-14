<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * Sektöre göre değişen kısımlar: varsayılan slogan, bölüm başlıkları, schema.org türü ve tema stili.
 * Anahtar, OpenSlot'taki işletme temasıdır (berber, guzellik, saglik...). Tanımsız sektör "genel" ayarları alır.
 */
final class Sectors
{
    private const ALL = [
        'berber' => [
            'css' => 'berber',
            'schema' => 'HairSalon',
            'tagline' => 'Usta işi kesim, sıcak havlu ve sohbet. Sıra beklemeden randevunuzu alın.',
            'services' => 'Hizmetler ve fiyatlar',
            'team' => 'Ustalarımız',
            'gallery' => 'Dükkândan kareler',
            'cta' => 'Randevu al',
        ],
    ];

    private const GENERAL = [
        'css' => 'genel',
        'schema' => 'LocalBusiness',
        'tagline' => 'Online randevunuzu birkaç adımda alın.',
        'services' => 'Hizmetler',
        'team' => 'Ekibimiz',
        'gallery' => 'Galeri',
        'cta' => 'Randevu al',
    ];

    /** @return array{css:string,schema:string,tagline:string,services:string,team:string,gallery:string,cta:string} */
    public static function for(string $theme): array
    {
        return self::ALL[$theme] ?? self::GENERAL;
    }
}
