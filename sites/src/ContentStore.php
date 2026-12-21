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
    public const MAX_ARTICLES = 100;
    public const ARTICLE_LENGTH = ['title' => 120, 'summary' => 240, 'body' => 20000];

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
            CREATE TABLE IF NOT EXISTS articles (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                slug TEXT NOT NULL,
                url TEXT NOT NULL,
                title TEXT NOT NULL,
                summary TEXT NOT NULL,
                body TEXT NOT NULL,
                image TEXT,
                published INTEGER NOT NULL DEFAULT 0,
                published_at TEXT,
                updated_at TEXT NOT NULL,
                updated_by TEXT,
                UNIQUE (slug, url)
            );
            CREATE INDEX IF NOT EXISTS ix_articles_slug ON articles (slug, published, published_at);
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
            $errors['instagram'] = 'Yalnızca kullanıcı adını yazın (ör. kullanici.adi).';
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

    /**
     * Yazılar, yeniden eskiye. Ziyaretçiye yalnızca yayımlananlar ($all = false).
     *
     * @return list<array{id:int,url:string,title:string,summary:string,body:string,image:?string,published:bool,published_at:?string,updated_at:string}>
     */
    public function articles(string $slug, bool $all = false): array
    {
        $st = $this->db->prepare('SELECT * FROM articles WHERE slug = ?' . ($all ? '' : ' AND published = 1')
            . ' ORDER BY COALESCE(published_at, updated_at) DESC, id DESC');
        $st->execute([$slug]);
        return array_map(self::article(...), $st->fetchAll());
    }

    public function findArticle(string $slug, int $id): ?array
    {
        $st = $this->db->prepare('SELECT * FROM articles WHERE slug = ? AND id = ?');
        $st->execute([$slug, $id]);
        $row = $st->fetch();
        return $row === false ? null : self::article($row);
    }

    /** Yayımlanmış yazı, adresinden (/rehber/<adres>). */
    public function articleByUrl(string $slug, string $url): ?array
    {
        $st = $this->db->prepare('SELECT * FROM articles WHERE slug = ? AND url = ? AND published = 1');
        $st->execute([$slug, $url]);
        $row = $st->fetch();
        return $row === false ? null : self::article($row);
    }

    private static function article(array $r): array
    {
        return ['id' => (int) $r['id'], 'url' => (string) $r['url'], 'title' => (string) $r['title'], 'summary' => (string) $r['summary'],
            'body' => (string) $r['body'], 'image' => $r['image'] !== null && $r['image'] !== '' ? (string) $r['image'] : null,
            'published' => (bool) $r['published'], 'published_at' => $r['published_at'], 'updated_at' => (string) $r['updated_at']];
    }

    /**
     * Yazıyı doğrular ve kaydeder ($id null ise yeni yazı). Adres başlıktan üretilir ve ilk yayımdan sonra değişmez
     * (paylaşılmış bağlantılar kırılmasın). Görsel yalnızca bu işletmenin galerisinden seçilebilir.
     *
     * @param array<string,mixed> $input
     * @return array{errors:array<string,string>,id:?int}
     */
    public function saveArticle(string $slug, array $input, string $by, ?int $id = null): array
    {
        $v = [];
        $errors = [];
        foreach (self::ARTICLE_LENGTH as $f => $max) {
            $v[$f] = trim(str_replace("\r\n", "\n", (string) ($input[$f] ?? '')));
            if (mb_strlen($v[$f]) > $max) {
                $errors[$f] = "En fazla {$max} karakter olabilir.";
            }
        }
        if ($v['title'] === '') {
            $errors['title'] = 'Başlık gerekli.';
        }
        if ($v['body'] === '') {
            $errors['body'] = 'Yazının metni gerekli.';
        }
        $image = trim((string) ($input['image'] ?? ''));
        if ($image !== '' && $this->findImage($slug, $image) === null) {
            $errors['image'] = 'Görsel galeriden seçilmeli.';
        }
        $old = $id !== null ? $this->findArticle($slug, $id) : null;
        if ($id !== null && $old === null) {
            $errors['title'] = 'Yazı bulunamadı; silinmiş olabilir.';
        }
        if ($id === null && count($this->articles($slug, true)) >= self::MAX_ARTICLES) {
            $errors['title'] = 'En fazla ' . self::MAX_ARTICLES . ' yazı olabilir. Önce eskilerden birini silin.';
        }
        if ($errors !== []) {
            return ['errors' => $errors, 'id' => null];
        }

        $published = !empty($input['published']);
        $now = gmdate('c');
        $url = $old !== null && ($old['published'] || $old['published_at'] !== null) ? $old['url'] : $this->freeUrl($slug, View::slugify($v['title']), $id);
        $publishedAt = $old['published_at'] ?? null;
        if ($published && $publishedAt === null) {
            $publishedAt = $now;
        }
        $row = [...$v, 'image' => $image === '' ? null : $image, 'published' => $published ? 1 : 0, 'published_at' => $publishedAt,
            'url' => $url, 'now' => $now, 'by' => $by, 'slug' => $slug];
        if ($old === null) {
            $this->db->prepare('INSERT INTO articles (slug, url, title, summary, body, image, published, published_at, updated_at, updated_by)
                VALUES (:slug, :url, :title, :summary, :body, :image, :published, :published_at, :now, :by)')->execute($row);
            return ['errors' => [], 'id' => (int) $this->db->lastInsertId()];
        }
        $this->db->prepare('UPDATE articles SET url = :url, title = :title, summary = :summary, body = :body, image = :image,
            published = :published, published_at = :published_at, updated_at = :now, updated_by = :by WHERE slug = :slug AND id = :id')
            ->execute($row + ['id' => $id]);
        return ['errors' => [], 'id' => $id];
    }

    private function freeUrl(string $slug, string $base, ?int $id): string
    {
        $st = $this->db->prepare('SELECT 1 FROM articles WHERE slug = ? AND url = ? AND id IS NOT ?');
        for ($n = 1; ; $n++) {
            $url = $n === 1 ? $base : mb_substr($base, 0, 56) . '-' . $n;
            $st->execute([$slug, $url, $id]);
            if ($st->fetchColumn() === false) {
                return $url;
            }
        }
    }

    public function removeArticle(string $slug, int $id): bool
    {
        $st = $this->db->prepare('DELETE FROM articles WHERE slug = ? AND id = ?');
        $st->execute([$slug, $id]);
        return $st->rowCount() > 0;
    }

    /** Adının ilk 24 karakteri verilen galeri görseli (küçük kopyanın sahibi), bu işletmeye aitse dosya adı. */
    public function findImageByStem(string $slug, string $stem): ?string
    {
        if (!preg_match('{^[0-9a-f]{24}$}', $stem)) {
            return null;
        }
        $st = $this->db->prepare("SELECT file FROM gallery WHERE slug = ? AND file IN (?, ?, ?)");
        $st->execute([$slug, "{$stem}.webp", "{$stem}.jpg", "{$stem}.png"]);
        $file = $st->fetchColumn();
        return $file === false ? null : (string) $file;
    }

    /**
     * Görselin dosyasını değiştirir (eski yüklemelerin dönüştürülmesi): galeri kaydı ve onu kullanan yazılar birlikte,
     * tek işlemde güncellenir.
     */
    public function replaceImageFile(string $slug, string $old, string $new, string $contentType): bool
    {
        $this->db->beginTransaction();
        try {
            $st = $this->db->prepare('UPDATE gallery SET file = ?, content_type = ? WHERE slug = ? AND file = ?');
            $st->execute([$new, $contentType, $slug, $old]);
            if ($st->rowCount() !== 1) {
                $this->db->rollBack();
                return false;
            }
            $this->db->prepare('UPDATE articles SET image = ? WHERE slug = ? AND image = ?')->execute([$new, $slug, $old]);
            $this->db->commit();
            return true;
        } catch (\Throwable $e) {
            $this->db->rollBack();
            throw $e;
        }
    }

    /** İçinde galeri görseli olan işletmelerin kısa adları. @return list<string> */
    public function gallerySlugs(): array
    {
        return array_map('strval', $this->db->query('SELECT DISTINCT slug FROM gallery ORDER BY slug')->fetchAll(PDO::FETCH_COLUMN));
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
