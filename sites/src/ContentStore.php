<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

use PDO;

/**
 * Siteye özgü içerik (PDO + SQLite): slogan, "hakkımızda" metni, sosyal medya, arama motoru açıklaması ve galeri.
 * İşletmenin adı, hizmetleri, fiyatları, ekibi ve saatleri burada TUTULMAZ; onlar OpenSlot'tan okunur.
 *
 * Tüm sorgular hazırlanmış ifadeyle (prepared statement) çalışır; her satır işletmenin kısa adına (slug) bağlıdır.
 */
final class ContentStore
{
    public const FIELDS = ['tagline', 'about', 'instagram', 'whatsapp', 'seo_description'];
    public const MAX_LENGTH = ['tagline' => 120, 'about' => 3000, 'instagram' => 100, 'whatsapp' => 25, 'seo_description' => 160];
    public const MAX_GALLERY = 24;

    private function __construct(private readonly PDO $db)
    {
    }

    public static function open(string $file): self
    {
        $dir = dirname($file);
        if (!is_dir($dir)) {
            mkdir($dir, 0700, true);
        }
        $db = new PDO('sqlite:' . $file, null, null, [
            PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
            PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
            PDO::ATTR_EMULATE_PREPARES => false,
        ]);
        // Aynı anda okuyan ve yazan istekler birbirini beklemesin.
        $db->exec('PRAGMA journal_mode = WAL');
        $db->exec('PRAGMA busy_timeout = 5000');
        $db->exec('PRAGMA foreign_keys = ON');
        self::migrate($db);
        return new self($db);
    }

    public static function fromEnvironment(): self
    {
        return self::open(getenv('OPENSLOT_SITES_DB') ?: dirname(__DIR__) . '/var/data/sites.sqlite');
    }

    private static function migrate(PDO $db): void
    {
        $db->exec(<<<'SQL'
            CREATE TABLE IF NOT EXISTS site_content (
                slug TEXT PRIMARY KEY,
                tagline TEXT,
                about TEXT,
                instagram TEXT,
                whatsapp TEXT,
                seo_description TEXT,
                updated_at TEXT NOT NULL,
                updated_by TEXT
            );
            CREATE TABLE IF NOT EXISTS gallery (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                slug TEXT NOT NULL,
                file TEXT NOT NULL UNIQUE,
                content_type TEXT NOT NULL,
                caption TEXT,
                sort INTEGER NOT NULL DEFAULT 0,
                created_at TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_gallery_slug ON gallery (slug, sort, id);
            SQL);
    }

    /** @return array<string,string> Boş alanlar boş dize. */
    public function content(string $slug): array
    {
        $st = $this->db->prepare('SELECT tagline, about, instagram, whatsapp, seo_description, updated_at FROM site_content WHERE slug = ?');
        $st->execute([$slug]);
        $row = $st->fetch() ?: [];
        $out = [];
        foreach ([...self::FIELDS, 'updated_at'] as $f) {
            $out[$f] = (string) ($row[$f] ?? '');
        }
        return $out;
    }

    /**
     * Formdan gelen içeriği doğrular ve kaydeder.
     *
     * @param array<string,mixed> $input
     * @return array<string,string> Alan → hata mesajı. Boşsa kaydedildi.
     */
    public function saveContent(string $slug, array $input, string $by): array
    {
        $values = [];
        $errors = [];
        foreach (self::FIELDS as $f) {
            $v = trim(str_replace("\r\n", "\n", (string) ($input[$f] ?? '')));
            if (mb_strlen($v) > self::MAX_LENGTH[$f]) {
                $errors[$f] = 'En fazla ' . self::MAX_LENGTH[$f] . ' karakter olabilir.';
            }
            $values[$f] = $v;
        }
        $values['instagram'] = ltrim(preg_replace('{^https?://(www\.)?instagram\.com/}i', '', $values['instagram']) ?? '', '@');
        $values['instagram'] = rtrim($values['instagram'], '/');
        if ($values['instagram'] !== '' && !preg_match('{^[A-Za-z0-9._]{1,30}$}', $values['instagram'])) {
            $errors['instagram'] = 'Yalnızca kullanıcı adını yazın (ör. ustaberber).';
        }
        $digits = preg_replace('{\D}', '', $values['whatsapp']) ?? '';
        if ($values['whatsapp'] !== '') {
            // Türkiye: 05xx… → 905xx…, 5xx… → 905xx…
            if (str_starts_with($digits, '0')) {
                $digits = '90' . substr($digits, 1);
            } elseif (strlen($digits) === 10 && $digits[0] === '5') {
                $digits = '90' . $digits;
            }
            if (strlen($digits) < 11 || strlen($digits) > 15) {
                $errors['whatsapp'] = 'Geçerli bir telefon numarası yazın (ör. 0555 123 45 67).';
            }
        }
        $values['whatsapp'] = $digits;
        if ($errors !== []) {
            return $errors;
        }

        $st = $this->db->prepare(<<<'SQL'
            INSERT INTO site_content (slug, tagline, about, instagram, whatsapp, seo_description, updated_at, updated_by)
            VALUES (:slug, :tagline, :about, :instagram, :whatsapp, :seo_description, :now, :by)
            ON CONFLICT (slug) DO UPDATE SET tagline = excluded.tagline, about = excluded.about,
                instagram = excluded.instagram, whatsapp = excluded.whatsapp, seo_description = excluded.seo_description,
                updated_at = excluded.updated_at, updated_by = excluded.updated_by
            SQL);
        $st->execute([...$values, 'slug' => $slug, 'now' => gmdate('c'), 'by' => $by]);
        return [];
    }

    /** @return list<array{id:int,file:string,content_type:string,caption:string}> */
    public function gallery(string $slug): array
    {
        $st = $this->db->prepare('SELECT id, file, content_type, caption FROM gallery WHERE slug = ? ORDER BY sort, id');
        $st->execute([$slug]);
        return array_map(static fn(array $r) => [
            'id' => (int) $r['id'], 'file' => $r['file'], 'content_type' => $r['content_type'], 'caption' => (string) ($r['caption'] ?? ''),
        ], $st->fetchAll());
    }

    public function galleryCount(string $slug): int
    {
        $st = $this->db->prepare('SELECT COUNT(*) FROM gallery WHERE slug = ?');
        $st->execute([$slug]);
        return (int) $st->fetchColumn();
    }

    public function addImage(string $slug, string $file, string $contentType, string $caption): int
    {
        $st = $this->db->prepare('INSERT INTO gallery (slug, file, content_type, caption, sort, created_at)
            VALUES (?, ?, ?, ?, (SELECT COALESCE(MAX(sort), 0) + 1 FROM gallery WHERE slug = ?), ?)');
        $st->execute([$slug, $file, $contentType, mb_substr(trim($caption), 0, 120), $slug, gmdate('c')]);
        return (int) $this->db->lastInsertId();
    }

    /** Görseli siler; dosya adını döner (diskteki dosya çağıran tarafından silinir). Başka işletmenin görseli silinemez. */
    public function removeImage(string $slug, int $id): ?string
    {
        $st = $this->db->prepare('SELECT file FROM gallery WHERE id = ? AND slug = ?');
        $st->execute([$id, $slug]);
        $file = $st->fetchColumn();
        if ($file === false) {
            return null;
        }
        $this->db->prepare('DELETE FROM gallery WHERE id = ? AND slug = ?')->execute([$id, $slug]);
        return (string) $file;
    }

    /** Ziyaretçiye sunulacak görsel: dosya bu işletmeye aitse içerik türüyle döner. */
    public function findImage(string $slug, string $file): ?string
    {
        $st = $this->db->prepare('SELECT content_type FROM gallery WHERE slug = ? AND file = ?');
        $st->execute([$slug, $file]);
        $type = $st->fetchColumn();
        return $type === false ? null : (string) $type;
    }
}
