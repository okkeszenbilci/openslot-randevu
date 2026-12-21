<?php
declare(strict_types=1);

namespace OpenSlot\Sites;

/**
 * Site yönetimi (/yonetim): işletme sahibi kendi sitesinin metinlerini ve galerisini düzenler.
 *
 * Giriş OpenSlot hesabıyla yapılır (ayrı şifre yok): e-posta ve şifre OpenSlot API'sine gönderilir, hesabın bu
 * işletmenin sahibi (ya da platform yöneticisi) olduğu doğrulanır. Şifre ve OpenSlot oturum anahtarı sitede saklanmaz;
 * yalnızca PHP oturumunda kim olduğu tutulur. Oturum çerezi yalnızca /yonetim yolunda geçerlidir: ziyaretçi sayfaları
 * çerezsiz kalır. Her form CSRF anahtarıyla korunur.
 */
final class Admin
{
    private const IDLE_SECONDS = 7200;

    /** @param array{slug:string,name:string,canonicalHost?:string,suspended?:bool} $site */
    public function __construct(
        private readonly array $site,
        private readonly ContentStore $store,
        private readonly Media $media,
        private readonly OpenSlotClient $api,
    ) {
    }

    public function handle(string $method, string $path): void
    {
        $this->startSession();
        header('Cache-Control: no-store');
        header('X-Robots-Tag: noindex');

        if ($method === 'POST') {
            if (!hash_equals($_SESSION['csrf'] ?? '', (string) ($_POST['csrf'] ?? ''))) {
                $this->flash('error', 'Oturum süresi doldu. Lütfen tekrar deneyin.');
                $this->redirect();
            }
            if ($path === '/yonetim/giris') {
                $this->login();
            }
            if (!$this->signedIn()) {
                $this->redirect();
            }
            match ($path) {
                '/yonetim/cikis' => $this->logout(),
                '/yonetim/icerik' => $this->saveContent(),
                '/yonetim/galeri' => $this->upload(),
                '/yonetim/galeri/sil' => $this->removeImage(),
                '/yonetim/yazi' => $this->saveArticle(),
                '/yonetim/yazi/sil' => $this->removeArticle(),
                default => $this->redirect(),
            };
        }

        if (!$this->signedIn()) {
            if ($path !== '/yonetim') {
                $this->redirect();
            }
            $flash = $this->takeFlash();
            $this->send('Giriş', null, View::render('admin/login', [
                'site' => $this->site, 'csrf' => $_SESSION['csrf'], 'email' => $_SESSION['last_email'] ?? '',
            ]), $flash);
            return;
        }
        $route = self::route($path, $_GET);
        if (isset($route['redirect'])) {
            $this->redirect($route['redirect']);
        }
        $flash = $this->takeFlash();
        $slug = $this->site['slug'];
        $gallery = $this->store->gallery($slug);
        $articles = $this->store->articles($slug, true);
        $sector = $this->sector();
        $vars = ['site' => $this->site, 'csrf' => $_SESSION['csrf'], 'sector' => $sector];
        switch ($route['view']) {
            case 'metinler':
                $old = $_SESSION['old'] ?? null;
                $vars += ['content' => $old ?? $this->store->content($slug), 'errors' => $_SESSION['errors'] ?? []];
                unset($_SESSION['old'], $_SESSION['errors']);
                $title = 'Metinler';
                break;
            case 'galeri':
                $vars += ['gallery' => $gallery, 'max' => ContentStore::MAX_GALLERY];
                $title = 'Galeri';
                break;
            case 'yazilar':
                $vars += ['articles' => $articles];
                $title = $sector['articles_title'];
                break;
            case 'yazi':
                $old = $_SESSION['article_old'] ?? null;
                $articleErrors = $_SESSION['article_errors'] ?? [];
                unset($_SESSION['article_old'], $_SESSION['article_errors']);
                $a = $route['article'];
                if ($old !== null && ($old['id'] ?? 'yeni') === $a) {
                    $editing = $old;
                } elseif ($a === 'yeni') {
                    $editing = ['id' => null, 'title' => '', 'summary' => '', 'body' => '', 'image' => null, 'published' => true];
                    $articleErrors = [];
                } else {
                    $editing = $this->store->findArticle($slug, $a);
                    $articleErrors = [];
                    if ($editing === null) {
                        $this->redirect('/yonetim/yazilar');
                    }
                }
                $vars += ['editing' => $editing, 'articleErrors' => $articleErrors, 'gallery' => $gallery];
                $title = $editing['id'] === null ? 'Yeni yazı' : 'Yazıyı düzenle';
                break;
            default:
                $vars += ['rows' => self::overview($this->store->content($slug), count($gallery), $articles),
                    'url' => Request::origin($_SERVER, (string) ($this->site['canonicalHost'] ?? Request::host($_SERVER))) . '/',
                    'suspended' => !empty($this->site['suspended']), 'updatedAt' => $this->store->content($slug)['updated_at'], 'panelUrl' => View::publicUrl('/panel/')];
                $title = 'Genel bakış';
        }
        $this->send($title, $route['view'], View::render('admin/' . $route['view'], $vars), $flash, [
            'gallery' => count($gallery), 'max' => ContentStore::MAX_GALLERY, 'articles' => count($articles),
        ], $sector);
    }

    /**
     * GET adresini yönetim sayfasına çevirir.
     *
     * @param array<string,mixed> $query
     * @return array{view:string,article:null|string|int}|array{redirect:string}
     */
    public static function route(string $path, array $query): array
    {
        $path = rtrim($path, '/') ?: '/yonetim';
        if ($path === '/yonetim') {
            $old = (string) ($query['yazi'] ?? '');
            if ($old === 'yeni' || ctype_digit($old)) {
                return ['redirect' => '/yonetim/yazilar/' . $old];
            }
            return ['view' => 'genel', 'article' => null];
        }
        $pages = ['/yonetim/metinler' => 'metinler', '/yonetim/galeri' => 'galeri', '/yonetim/yazilar' => 'yazilar'];
        if (isset($pages[$path])) {
            return ['view' => $pages[$path], 'article' => null];
        }
        if (str_starts_with($path, '/yonetim/yazilar/')) {
            $rest = substr($path, strlen('/yonetim/yazilar/'));
            if ($rest === 'yeni') {
                return ['view' => 'yazi', 'article' => 'yeni'];
            }
            if (ctype_digit($rest) && (int) $rest > 0) {
                return ['view' => 'yazi', 'article' => (int) $rest];
            }
            return ['redirect' => '/yonetim/yazilar'];
        }
        return ['redirect' => '/yonetim'];
    }

    /**
     * Genel bakış: sitede neyin dolu olduğu ve boş alanın sitede gerçekte ne yaptığı (home.php, public/index.php).
     *
     * @param array<string,string> $content
     * @param list<array> $articles
     * @return list<array{key:string,label:string,ok:bool,text:string,href:string}>
     */
    public static function overview(array $content, int $galleryCount, array $articles): array
    {
        $short = static fn(string $v): string => mb_strimwidth(preg_replace('{\s+}u', ' ', $v) ?? $v, 0, 60, '…');
        $text = static fn(string $key, string $label, string $empty, string $shown = '') => [
            'key' => $key, 'label' => $label, 'ok' => ($content[$key] ?? '') !== '',
            'text' => ($content[$key] ?? '') !== '' ? ($shown !== '' ? $shown : $short($content[$key])) : $empty,
            'href' => '/yonetim/metinler#' . $key,
        ];
        $published = count(array_filter($articles, static fn(array $a) => !empty($a['published'])));
        $drafts = count($articles) - $published;
        return [
            $text('tagline', 'Slogan', 'Boş: sektöre uygun hazır bir cümle kullanılıyor.'),
            $text('about', 'Hakkımızda', 'Boş: tanıtım yazısı yok; bölümde yalnızca fotoğraflar ve sayılar görünüyor.'),
            $text('seo_description', 'Arama motoru açıklaması', 'Boş: slogan ya da otomatik bir cümle kullanılıyor.'),
            $text('instagram', 'Instagram', 'Boş: sitede görünmüyor.', '@' . ($content['instagram'] ?? '')),
            $text('whatsapp', 'WhatsApp', 'Boş: sitede görünmüyor.', self::phone($content['whatsapp'] ?? '')),
            ['key' => 'gallery', 'label' => 'Galeri', 'ok' => $galleryCount > 0,
                'text' => $galleryCount > 0 ? $galleryCount . ' görsel' : 'Boş: sitede hazır fotoğraflar kullanılıyor.', 'href' => '/yonetim/galeri'],
            ['key' => 'articles', 'label' => 'Yazılar', 'ok' => $published > 0,
                'text' => $articles === [] ? 'Henüz yazı yok.' : $published . ' yayında · ' . $drafts . ' taslak', 'href' => '/yonetim/yazilar'],
        ];
    }

    /** Kayıtlı WhatsApp numarasını (905551234567) okunur biçime çevirir (0555 123 45 67); başka biçimler olduğu gibi. */
    public static function phone(string $digits): string
    {
        if (preg_match('{^90(\d{3})(\d{3})(\d{2})(\d{2})$}', $digits, $m)) {
            return "0{$m[1]} {$m[2]} {$m[3]} {$m[4]}";
        }
        return $digits;
    }

    private function startSession(): void
    {
        $secure = ($_SERVER['HTTPS'] ?? '') === 'on';
        session_name($secure ? '__Secure-osite' : 'osite');
        session_set_cookie_params(['lifetime' => 0, 'path' => '/yonetim', 'secure' => $secure, 'httponly' => true, 'samesite' => 'Lax']);
        ini_set('session.use_strict_mode', '1');
        ini_set('session.gc_maxlifetime', (string) self::IDLE_SECONDS);
        session_start();
        // Oturum hangi sitede açıldıysa yalnızca orada geçerli (aynı tarayıcıda iki farklı işletme sitesi).
        if (isset($_SESSION['slug']) && $_SESSION['slug'] !== $this->site['slug']) {
            $_SESSION = [];
        }
        if (isset($_SESSION['seen']) && time() - $_SESSION['seen'] > self::IDLE_SECONDS) {
            $_SESSION = [];
        }
        $_SESSION['seen'] = time();
        $_SESSION['csrf'] ??= bin2hex(random_bytes(32));
    }

    private function signedIn(): bool
    {
        return isset($_SESSION['user']) && ($_SESSION['slug'] ?? null) === $this->site['slug'];
    }

    private function login(): never
    {
        $email = trim((string) ($_POST['email'] ?? ''));
        $password = (string) ($_POST['password'] ?? '');
        $_SESSION['last_email'] = $email;
        if ($email === '' || $password === '') {
            $this->flash('error', 'E-posta ve şifre gerekli.');
            $this->redirect();
        }
        try {
            $me = $this->api->login($email, $password);
        } catch (LoginFailed $e) {
            $this->flash('error', $e->getMessage());
            $this->redirect();
        } catch (ApiUnavailable $e) {
            error_log($e->getMessage());
            $this->flash('error', 'Giriş şu anda yapılamıyor. Birkaç dakika sonra tekrar deneyin.');
            $this->redirect();
        }

        $role = (string) ($me['user']['role'] ?? '');
        $owner = $role === 'Owner' && ($me['tenant']['slug'] ?? null) === $this->site['slug'];
        if (!$owner && $role !== 'PlatformAdmin') {
            $this->flash('error', 'Bu sitenin yönetimine yalnızca işletme sahibi girebilir.');
            $this->redirect();
        }

        session_regenerate_id(true);
        unset($_SESSION['last_email']);
        $_SESSION['slug'] = $this->site['slug'];
        $_SESSION['user'] = ['name' => (string) $me['user']['name'], 'email' => (string) $me['user']['email'], 'role' => $role];
        $_SESSION['csrf'] = bin2hex(random_bytes(32));
        $this->redirect();
    }

    private function logout(): never
    {
        $_SESSION = [];
        session_regenerate_id(true);
        $this->flash('success', 'Çıkış yapıldı.');
        $this->redirect();
    }

    private function saveContent(): never
    {
        $errors = $this->store->saveContent($this->site['slug'], $_POST, $_SESSION['user']['email']);
        if ($errors !== []) {
            $_SESSION['errors'] = $errors;
            $_SESSION['old'] = array_intersect_key($_POST, array_flip(ContentStore::FIELDS));
            $this->flash('error', 'Bazı alanlar hatalı; düzeltip yeniden kaydedin.');
        } else {
            $this->flash('success', 'Kaydedildi. Değişiklikler sitede hemen görünür.');
        }
        $this->redirect('/yonetim/metinler');
    }

    private function upload(): never
    {
        $f = $_FILES['image'] ?? null;
        if (!is_array($f) || ($f['error'] ?? UPLOAD_ERR_NO_FILE) !== UPLOAD_ERR_OK || !is_uploaded_file((string) $f['tmp_name'])) {
            $tooBig = in_array($f['error'] ?? null, [UPLOAD_ERR_INI_SIZE, UPLOAD_ERR_FORM_SIZE], true);
            $this->flash('error', $tooBig ? 'Görsel en fazla 5 MB olabilir.' : 'Bir görsel seçin.');
            $this->redirect('/yonetim/galeri');
        }
        if ($this->store->galleryCount($this->site['slug']) >= ContentStore::MAX_GALLERY) {
            $this->flash('error', 'Galeride en fazla ' . ContentStore::MAX_GALLERY . ' görsel olabilir. Önce birini silin.');
            $this->redirect('/yonetim/galeri');
        }
        try {
            $saved = $this->media->store($this->site['slug'], (string) $f['tmp_name'], (int) $f['size']);
        } catch (\InvalidArgumentException $e) {
            $this->flash('error', $e->getMessage());
            $this->redirect('/yonetim/galeri');
        }
        $this->store->addImage($this->site['slug'], $saved['file'], $saved['content_type'], (string) ($_POST['caption'] ?? ''));
        $this->flash('success', 'Görsel galeriye eklendi.');
        $this->redirect('/yonetim/galeri');
    }

    private function removeImage(): never
    {
        $file = $this->store->removeImage($this->site['slug'], (int) ($_POST['id'] ?? 0));
        if ($file !== null) {
            $this->media->delete($this->site['slug'], $file);
            $this->flash('success', 'Görsel silindi.');
        }
        $this->redirect('/yonetim/galeri');
    }

    /** Sektör (yazı bölümünün adı ve adresi için); API'ye ulaşılamazsa genel ayarlar. */
    private function sector(): array
    {
        try {
            return Sectors::for((string) ($this->api->profile($this->site['slug'])['business']['theme'] ?? ''));
        } catch (\Throwable) {
            return Sectors::for('');
        }
    }

    private function saveArticle(): never
    {
        $id = ctype_digit((string) ($_POST['id'] ?? '')) ? (int) $_POST['id'] : null;
        $r = $this->store->saveArticle($this->site['slug'], $_POST, $_SESSION['user']['email'], $id);
        if ($r['errors'] !== []) {
            $_SESSION['article_errors'] = $r['errors'];
            $_SESSION['article_old'] = ['id' => $id, 'title' => (string) ($_POST['title'] ?? ''), 'summary' => (string) ($_POST['summary'] ?? ''),
                'body' => (string) ($_POST['body'] ?? ''), 'image' => (string) ($_POST['image'] ?? '') ?: null, 'published' => !empty($_POST['published'])];
            $this->flash('error', 'Yazı kaydedilemedi; hatalı alanları düzeltin.');
            $this->redirect('/yonetim/yazilar/' . ($id ?? 'yeni'));
        }
        $this->flash('success', !empty($_POST['published']) ? 'Yazı kaydedildi ve sitede yayında.' : 'Yazı taslak olarak kaydedildi; sitede görünmez.');
        $this->redirect('/yonetim/yazilar');
    }

    private function removeArticle(): never
    {
        if ($this->store->removeArticle($this->site['slug'], (int) ($_POST['id'] ?? 0))) {
            $this->flash('success', 'Yazı silindi.');
        }
        $this->redirect('/yonetim/yazilar');
    }

    /** Bildirim yönlendirme zincirinin sonunda, sayfa gerçekten çizilirken okunur. */
    private function takeFlash(): ?array
    {
        $flash = $_SESSION['flash'] ?? null;
        unset($_SESSION['flash']);
        return $flash;
    }

    private function flash(string $type, string $message): void
    {
        $_SESSION['flash'] = ['type' => $type, 'message' => $message];
    }

    private function redirect(string $to = '/yonetim'): never
    {
        header('Location: ' . $to, true, 303);
        exit;
    }

    /**
     * Sayfayı ortak çerçeveyle gönderir. $active null ise giriş ekranı (menüsüz).
     *
     * @param array{gallery:int,max:int,articles:int}|array{} $counts
     */
    private function send(string $title, ?string $active, string $body, ?array $flash, array $counts = [], ?array $sector = null): void
    {
        View::send(200, 'admin/frame', [
            'title' => $title . ' · ' . $this->site['name'], 'site' => $this->site, 'user' => $active === null ? null : $_SESSION['user'],
            'csrf' => $_SESSION['csrf'], 'flash' => $flash, 'active' => $active, 'counts' => $counts, 'sector' => $sector,
            'panelUrl' => View::publicUrl('/panel/'), 'body' => $body,
        ]);
    }
}
