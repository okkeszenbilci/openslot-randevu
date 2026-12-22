#!/usr/bin/env bash
# Yedeklerin sunucu dışı kopyasını Cloudflare R2 (ya da S3 uyumlu başka bir depo) için kurar ve dener.
#
#   ./deploy/yedek-uzak-kur.sh
#
# Önce Cloudflare'de (R2 → Create bucket) herkese kapalı bir bucket ve yalnızca ona yetkili
# "Object Read & Write" API anahtarı oluşturun. Betik bilgileri sorar; gizli anahtar ekranda görünmez.
#   1. rclone ayarını yazar (RCLONE_CONFIG_DIR, varsayılan /root/.config/rclone; yalnızca root okur)
#   2. Bucket'a küçük bir deneme dosyası yazıp okur ve siler; olmazsa eski ayara döner
#   3. .env'e YEDEK_UZAK yazar, bir yedek alıp gönderir
set -euo pipefail
cd "$(dirname "$0")/.."

hata() { printf '\033[31mHata:\033[0m %s\n' "$*" >&2; exit 1; }
AYAR_DIR="${RCLONE_CONFIG_DIR:-/root/.config/rclone}"
AYAR="${AYAR_DIR}/rclone.conf"
[[ -f .env ]] || hata ".env bulunamadı; betiği kurulum klasöründen (ör. /opt/openslot) çalıştırın."
command -v docker >/dev/null || hata "docker bulunamadı."

read -rp "Cloudflare Account ID (ya da S3 API adresi, https://…): " HESAP
read -rp "Bucket adı [openslot-yedek]: " BUCKET
read -rp "Access Key ID: " KIMLIK
read -rsp "Secret Access Key (ekranda görünmez): " GIZLI; echo
BUCKET="${BUCKET:-openslot-yedek}"
HESAP="${HESAP//[[:space:]]/}"; KIMLIK="${KIMLIK//[[:space:]]/}"; GIZLI="${GIZLI//[[:space:]]/}"
if [[ "$HESAP" =~ ^[0-9a-f]{32}$ ]]; then UC="https://${HESAP}.r2.cloudflarestorage.com"
elif [[ "$HESAP" =~ ^(https?://[A-Za-z0-9.:-]+)(/.*)?$ ]]; then UC="${BASH_REMATCH[1]}"
else hata "Account ID 32 haneli (0-9, a-f) olmalı ya da https:// ile başlayan S3 API adresi verilmeli."; fi
[[ "$BUCKET" =~ ^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]$ ]] || hata "Bucket adı küçük harf, rakam ve tireden oluşmalı."
[[ -n "$KIMLIK" && -n "$GIZLI" ]] || hata "Access Key ID ve Secret Access Key boş olamaz."

# Yalnızca [r2] bölümü yenilenir; dosyadaki başka hedeflere dokunulmaz.
umask 077
mkdir -p "$AYAR_DIR"
ESKI=""
if [[ -f "$AYAR" ]]; then ESKI="$(mktemp "${AYAR}.eski.XXXXXX")"; cp "$AYAR" "$ESKI"; fi
geri_al() { if [[ -n "$ESKI" ]]; then mv "$ESKI" "$AYAR"; else rm -f "$AYAR"; fi; }
trap geri_al EXIT
{
  if [[ -n "$ESKI" ]]; then awk '/^\[/ { atla = ($0 == "[r2]") } !atla' "$ESKI"; fi
  printf '[r2]\ntype = s3\nprovider = Cloudflare\nregion = auto\nacl = private\nno_check_bucket = true\n'
  printf 'endpoint = %s\naccess_key_id = %s\nsecret_access_key = %s\n' "$UC" "$KIMLIK" "$GIZLI"
} > "$AYAR"
chmod 600 "$AYAR"

RCLONE=(docker run --rm -i -v "${AYAR_DIR}:/config/rclone" rclone/rclone --retries 1 --low-level-retries 2 --contimeout 15s)
DENEME="r2:${BUCKET}/openslot-deneme-$(date +%s).txt"
echo "Bağlantı deneniyor…"
printf 'openslot' | "${RCLONE[@]}" rcat "$DENEME" || hata "Bucket'a yazılamadı. Hesap kimliğini, bucket adını ve anahtarın Object Read & Write yetkisini denetleyin. Eski ayar geri yüklendi."
[[ "$("${RCLONE[@]}" cat "$DENEME")" == "openslot" ]] || hata "Yazılan deneme dosyası okunamadı. Eski ayar geri yüklendi."
"${RCLONE[@]}" deletefile "$DENEME" || hata "Deneme dosyası silinemedi (eski yedekler de silinemez). Eski ayar geri yüklendi."
trap - EXIT
[[ -z "$ESKI" ]] || rm -f "$ESKI"

if grep -q '^YEDEK_UZAK=' .env; then sed -i.eski "s|^YEDEK_UZAK=.*|YEDEK_UZAK=r2:${BUCKET}|" .env && rm -f .env.eski
else printf '\nYEDEK_UZAK=r2:%s\n' "$BUCKET" >> .env; fi
echo "Bağlantı tamam; .env'e YEDEK_UZAK=r2:${BUCKET} yazıldı. İlk yedek alınıp gönderiliyor…"
./deploy/yedekle.sh
echo "Sunucu dışındaki dosyalar:"
"${RCLONE[@]}" lsl "r2:${BUCKET}"
printf '\033[32mTamam.\033[0m Bundan sonra her günlük yedek oraya da kopyalanır.\n'
