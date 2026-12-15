<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/** Çizgi ikonları (24×24, currentColor). Panelin ikonlarından üretildi (panel/js/icons.js). */
final class Icons
{
    private const ALL = [
        'klinik' => '<path d="M9.5 3.5h5v6h6v5h-6v6h-5v-6h-6v-5h6Z"/>',
        'dis' => '<path d="M7.5 3.5C5 3.5 3.5 5.5 3.5 8c0 2.8 1.4 4.2 1.9 6.6.5 2.4 1 5.9 2.8 5.9 1.9 0 1.9-3.8 3.8-3.8s1.9 3.8 3.8 3.8c1.8 0 2.3-3.5 2.8-5.9.5-2.4 1.9-3.8 1.9-6.6 0-2.5-1.5-4.5-4-4.5-2 0-2.8 1-4.5 1s-2.5-1-4.5-1Z"/>',
        'veteriner' => '<path d="M12 12.5c-3 0-5.5 3.3-5.5 5.4 0 1.6 1.4 2.4 2.8 2 1-.3 1.8-.6 2.7-.6s1.7.3 2.7.6c1.4.4 2.8-.4 2.8-2 0-2.1-2.5-5.4-5.5-5.4Z"/><circle cx="4.8" cy="10.5" r="1.8"/><circle cx="8.6" cy="6" r="1.9"/><circle cx="15.4" cy="6" r="1.9"/><circle cx="19.2" cy="10.5" r="1.8"/>',
        'danisman' => '<path d="M20.5 11.5a8 8 0 0 1-11.6 7.2L4 20l1.2-4.4a8 8 0 1 1 15.3-4.1Z"/><path d="M8.5 11.5h7M8.5 14.5h4"/>',
        'diyetisyen' => '<path d="M12 8c-1.7-1.5-4.8-1.6-6.4.5-2 2.6-1.2 6.9.9 10 1.3 1.9 2.7 2.9 4 2.5.6-.2 1-.5 1.5-.5s.9.3 1.5.5c1.3.4 2.7-.6 4-2.5 2.1-3.1 2.9-7.4.9-10-1.6-2.1-4.7-2-6.4-.5Z"/><path d="M12 8c0-2 .7-3.6 2.6-4.5"/><path d="M13.2 5.9c1.7.3 3.2-.2 4-1.6-1.7-.5-3.2 0-4 1.6Z"/>',
        'fizyoterapi' => '<circle cx="15.5" cy="4.5" r="1.8"/><path d="M5 20.5l4-5.5 3.5 1.5v4"/><path d="M9 15l2-6 4 1.8 3.5-2.3"/><path d="M11 9 7.5 7.5 4.5 9.5"/>',
        'berber' => '<circle cx="6" cy="6.5" r="2.7"/><circle cx="6" cy="17.5" r="2.7"/><path d="M8.2 8.1 20 18M8.2 15.9 20 6"/>',
        'guzellik' => '<path d="M10 3.5l1.6 4.4 4.4 1.6-4.4 1.6L10 15.5l-1.6-4.4L4 9.5l4.4-1.6Z"/><path d="M17.5 13l.9 2.4 2.4.9-2.4.9-.9 2.4-.9-2.4-2.4-.9 2.4-.9Z"/>',
        'spa' => '<path d="M12 20.5c-4.8 0-8-3.4-8.5-8.2 4.6 0 8.5 3.3 8.5 8.2Zm0 0c4.8 0 8-3.4 8.5-8.2-4.6 0-8.5 3.3-8.5 8.2Zm0 0c-2.3-3.2-2.3-9.6 0-14 2.3 4.4 2.3 10.8 0 14Z"/>',
        'spor' => '<path d="M6.5 6.5v11M17.5 6.5v11M3.5 9.5v5M20.5 9.5v5M6.5 12h11"/>',
        'halisaha' => '<circle cx="12" cy="12" r="9"/><path d="M12 8l3.6 2.6-1.4 4.2H9.8l-1.4-4.2Z"/><path d="M12 3v5M15.6 10.6l4.9-1.5M14.2 14.8l2.9 4.1M9.8 14.8l-2.9 4.1M8.4 10.6 3.5 9.1"/>',
        'kort' => '<circle cx="12" cy="12" r="9"/><path d="M5.6 5.6c3.4 3.6 3.4 9.2 0 12.8M18.4 5.6c-3.4 3.6-3.4 9.2 0 12.8"/>',
        'dovme' => '<path d="M12 20.5 6.5 10 12 3.5l5.5 6.5Z"/><path d="M12 20.5V13"/><circle cx="12" cy="10.5" r="1.5"/>',
        'foto' => '<path d="M4 7.5h3l1.8-2.5h6.4L17 7.5h3a1 1 0 0 1 1 1V19a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V8.5a1 1 0 0 1 1-1Z"/><circle cx="12" cy="13.3" r="3.6"/>',
        'oto' => '<path d="M14.7 6.3a4 4 0 0 0-5.4 5.1L3.6 17.1a1.8 1.8 0 0 0 2.5 2.6l5.8-5.8a4 4 0 0 0 5.1-5.4l-2.6 2.6-2.3-.5-.5-2.3Z"/>',
        'egitim' => '<path d="M2 9l10-5 10 5-10 5Z"/><path d="M6 11v5c0 1.5 2.7 3 6 3s6-1.5 6-3v-5"/><path d="M22 9v5"/>',
        'ofis' => '<rect x="4" y="3" width="11" height="18" rx="1"/><path d="M15 9h4.5a.5.5 0 0 1 .5.5V21h-5"/><path d="M7.5 7h1M11 7h1M7.5 11h1M11 11h1M7.5 15h1M11 15h1"/><path d="M8.5 21v-3h2.5v3"/>',
        'modern' => '<path d="M12 3l2.1 5.4L19.5 10.5l-5.4 2.1L12 18l-2.1-5.4L4.5 10.5l5.4-2.1Z"/><path d="M19 15v4M17 17h4"/>',
        'calendar' => '<rect x="3" y="5" width="18" height="16" rx="2.5"/><path d="M3 10h18"/><path d="M8 3v4M16 3v4"/><path d="M7.5 14h2M11 14h2M14.5 14h2M7.5 17.5h2M11 17.5h2"/>',
        'check' => '<path d="M5 12.5l4.5 4.5L19 7.5"/>',
        'phone' => '<path d="M5 4h3.5l1.5 4-2 1.3a11 11 0 0 0 6.7 6.7L16 14l4 1.5V19a1.5 1.5 0 0 1-1.6 1.5C10.6 20 4 13.4 3.5 5.6A1.5 1.5 0 0 1 5 4Z"/>',
        'clock' => '<circle cx="12" cy="12" r="9"/><path d="M12 7.5V12l3 2"/>',
        'pin' => '<path d="M12 21s-6.5-5.6-6.5-11a6.5 6.5 0 0 1 13 0c0 5.4-6.5 11-6.5 11Z"/><circle cx="12" cy="10" r="2.3"/>',
        'star' => '<path d="M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.8L12 16.8l-5.2 2.8 1-5.8-4.3-4.1 5.9-.8Z"/>',
        'mail' => '<rect x="3" y="5" width="18" height="14" rx="2.5"/><path d="M3.5 7l8.5 6 8.5-6"/>',
        'arrow' => '<path d="M5 12h14M13 6l6 6-6 6"/>',
        'users' => '<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.8-3.6 3.4-5.5 6.5-5.5s5.7 1.9 6.5 5.5"/><path d="M15.5 4.7a3.5 3.5 0 0 1 0 6.6"/><path d="M18 14.8c1.8.7 3 2.4 3.5 5.2"/>',
        'eye' => '<path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12Z"/><circle cx="12" cy="12" r="3"/>',
        'heart' => '<path d="M12 20s-7.5-4.6-7.5-10.2A4.3 4.3 0 0 1 12 7.4a4.3 4.3 0 0 1 7.5 2.4C19.5 15.4 12 20 12 20Z"/>',
        'pulse' => '<path d="M3 12h4l2.5-6 4 12 2.5-6H21"/>',
        'sparkle' => '<path d="M12 3.5l1.9 5.1 5.1 1.9-5.1 1.9L12 17.5l-1.9-5.1L5 10.5l5.1-1.9Z"/><path d="M18.5 16v4M16.5 18h4"/>',
        'list' => '<path d="M9 6h11M9 12h11M9 18h11"/><circle cx="4.5" cy="6" r="1"/><circle cx="4.5" cy="12" r="1"/><circle cx="4.5" cy="18" r="1"/>',
        'tag' => '<path d="M20.6 13.4 13.4 20.6a2 2 0 0 1-2.8 0L3 13V3h10l7.6 7.6a2 2 0 0 1 0 2.8Z"/><circle cx="7.5" cy="7.5" r="1.4" fill="currentColor" stroke="none"/>',
        'globe' => '<circle cx="12" cy="12" r="9"/><path d="M3 12h18"/><path d="M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3Z"/>',
        'shield' => '<path d="M12 3 4.5 6v5.5c0 4.6 3.2 8.2 7.5 9.5 4.3-1.3 7.5-4.9 7.5-9.5V6Z"/><path d="M9 12l2.2 2.2L15.5 10"/>',
        'instagram' => '<rect x="3.5" y="3.5" width="17" height="17" rx="5"/><circle cx="12" cy="12" r="4"/><circle cx="17.2" cy="6.8" r="1" fill="currentColor" stroke="none"/>',
        'whatsapp' => '<path d="M20.5 11.6a8.5 8.5 0 0 1-12.6 7.5L3.5 20.5l1.4-4.2A8.5 8.5 0 1 1 20.5 11.6Z"/><path d="M9 8.5c0 3.6 2.9 6.5 6.5 6.5l1-1.6-2-1.2-1 .9a4.5 4.5 0 0 1-2.6-2.6l.9-1-1.2-2Z"/>',
        'image' => '<rect x="3.5" y="4.5" width="17" height="15" rx="2.5"/><circle cx="9" cy="10" r="1.8"/><path d="m4 17.5 4.8-4.6 3.4 3.1 2.6-2.4 5.2 4.4"/>',
    ];

    public static function svg(string $name, string $class = 'icon'): string
    {
        $body = self::ALL[$name] ?? self::ALL['modern'] ?? '';
        return '<svg class="' . $class . '" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' . $body . '</svg>';
    }
}
