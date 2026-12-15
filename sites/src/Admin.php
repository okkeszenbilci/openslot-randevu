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

    /** @param array{slug:string,name:string} $site */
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

        if ($path !== '/yonetim') {
            $this->redirect();
        }
        $flash = $_SESSION['flash'] ?? null;
        unset($_SESSION['flash']);
        if (!$this->signedIn()) {
            $this->page('Site yönetimi · ' . $this->site['name'], View::render('admin/login', [
                'site' => $this->site, 'csrf' => $_SESSION['csrf'], 'flash' => $flash, 'email' => $_SESSION['last_email'] ?? '',
            ]));
            return;
        }
        $errors = $_SESSION['errors'] ?? [];
        $old = $_SESSION['old'] ?? null;
        $articleErrors = $_SESSION['article_errors'] ?? [];
        $articleOld = $_SESSION['article_old'] ?? null;
        unset($_SESSION['errors'], $_SESSION['old'], $_SESSION['article_errors'], $_SESSION['article_old']);
        // Yazı düzenleme: /yonetim?yazi=yeni ya da /yonetim?yazi=<no>
        $editing = null;
        $want = (string) ($_GET['yazi'] ?? '');
        if ($articleOld !== null) {
            $editing = $articleOld;
        } elseif ($want === 'yeni') {
            $editing = ['id' => null, 'title' => '', 'summary' => '', 'body' => '', 'image' => null, 'published' => true];
        } elseif (ctype_digit($want)) {
            $editing = $this->store->findArticle($this->site['slug'], (int) $want);
        }
        $this->page('Site yönetimi · ' . $this->site['name'], View::render('admin/panel', [
            'site' => $this->site, 'csrf' => $_SESSION['csrf'], 'flash' => $flash, 'user' => $_SESSION['user'],
            'content' => $old ?? $this->store->content($this->site['slug']), 'errors' => $errors,
            'gallery' => $this->store->gallery($this->site['slug']), 'max' => ContentStore::MAX_GALLERY,
            'articles' => $this->store->articles($this->site['slug'], true), 'editing' => $editing, 'articleErrors' => $articleErrors,
            'sector' => $this->sector(),
            'panelUrl' => View::publicUrl('/panel/'),
        ]));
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
        $this->redirect();
    }

    private function upload(): never
    {
        $f = $_FILES['image'] ?? null;
        if (!is_array($f) || ($f['error'] ?? UPLOAD_ERR_NO_FILE) !== UPLOAD_ERR_OK || !is_uploaded_file((string) $f['tmp_name'])) {
            $tooBig = in_array($f['error'] ?? null, [UPLOAD_ERR_INI_SIZE, UPLOAD_ERR_FORM_SIZE], true);
            $this->flash('error', $tooBig ? 'Görsel en fazla 5 MB olabilir.' : 'Bir görsel seçin.');
            $this->redirect();
        }
        if ($this->store->galleryCount($this->site['slug']) >= ContentStore::MAX_GALLERY) {
            $this->flash('error', 'Galeride en fazla ' . ContentStore::MAX_GALLERY . ' görsel olabilir. Önce birini silin.');
            $this->redirect();
        }
        try {
            $saved = $this->media->store($this->site['slug'], (string) $f['tmp_name'], (int) $f['size']);
        } catch (\InvalidArgumentException $e) {
            $this->flash('error', $e->getMessage());
            $this->redirect();
        }
        $this->store->addImage($this->site['slug'], $saved['file'], $saved['content_type'], (string) ($_POST['caption'] ?? ''));
        $this->flash('success', 'Görsel galeriye eklendi.');
        $this->redirect('#galeri');
    }

    private function removeImage(): never
    {
        $file = $this->store->removeImage($this->site['slug'], (int) ($_POST['id'] ?? 0));
        if ($file !== null) {
            $this->media->delete($this->site['slug'], $file);
            $this->flash('success', 'Görsel silindi.');
        }
        $this->redirect('#galeri');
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
            $this->redirect('#yazilar');
        }
        $this->flash('success', !empty($_POST['published']) ? 'Yazı kaydedildi ve sitede yayında.' : 'Yazı taslak olarak kaydedildi; sitede görünmez.');
        $this->redirect('#yazilar');
    }

    private function removeArticle(): never
    {
        if ($this->store->removeArticle($this->site['slug'], (int) ($_POST['id'] ?? 0))) {
            $this->flash('success', 'Yazı silindi.');
        }
        $this->redirect('#yazilar');
    }

    private function flash(string $type, string $message): void
    {
        $_SESSION['flash'] = ['type' => $type, 'message' => $message];
    }

    private function redirect(string $hash = ''): never
    {
        header('Location: /yonetim' . $hash, true, 303);
        exit;
    }

    private function page(string $title, string $body): void
    {
        View::send(200, 'layout', ['title' => $title, 'description' => '', 'robots' => 'noindex', 'theme' => 'yonetim', 'body' => $body]);
    }
}
