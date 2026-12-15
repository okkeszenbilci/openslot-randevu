#!/usr/bin/env bash
# OpenSlot'u temiz bir Ubuntu 24.04 (ya da Debian 12) sunucusuna kurar. root olarak, deponun kökünde çalıştırın:
#
#   git clone https://github.com/<hesap>/<depo>.git /opt/openslot && cd /opt/openslot && sudo ./deploy/kurulum.sh
#
# Yaptıkları (her adım tekrar çalıştırılınca zarar vermez; yapılmış olanı atlar):
#   1. Sistem paketleri, otomatik güvenlik güncellemeleri ve Docker (resmi depodan)
#   2. Takas alanı (swap): bellek 8 GB'tan azsa 4 GB; SQL Server ani bellek ihtiyacında çökmesin diye
#   3. Güvenlik duvarı (ufw): yalnızca SSH, 80 ve 443
#   4. .env: yoksa birkaç soru sorar, şifreleri ve JWT anahtarını rastgele üretir (dosya yalnızca root okur)
#   5. Uygulamayı başlatır, sağlık denetimini bekler
#   6. Günlük yedek (03:30) için cron kaydı; .env'de YEDEK_UZAK verilirse yedekler sunucu dışına da kopyalanır
#   7. Gereken DNS kayıtlarını listeler ve şu anki durumlarını denetler
#
# Soru sormadan çalıştırmak için değerleri ortam değişkeni olarak verin (OPENSLOT_DOMAIN, ACME_EMAIL, ADMIN_EMAIL,
# SITES_BASE_DOMAIN, SERVER_IP). Bir adımı atlamak için: KURULUM_ATLA="docker swap ufw baslat cron" (boşlukla).
set -euo pipefail

cd "$(dirname "$0")/.."
ROOT="$PWD"
COMPOSE=(docker compose -f docker-compose.prod.yml)
ATLA=" ${KURULUM_ATLA:-} "

adim() { printf '\n\033[1m== %s\033[0m\n' "$*"; }
bilgi() { printf '   %s\n' "$*"; }
hata() { printf '\033[31mHATA:\033[0m %s\n' "$*" >&2; exit 1; }
atla() { [[ "$ATLA" == *" $1 "* ]]; }

[[ $EUID -eq 0 ]] || hata "root olarak çalıştırın: sudo ./deploy/kurulum.sh"
[[ -f docker-compose.prod.yml ]] || hata "Deponun kökünde değil: $ROOT"
. /etc/os-release 2>/dev/null || true
[[ "${ID:-}" == "ubuntu" || "${ID:-}" == "debian" ]] || hata "Yalnızca Ubuntu ve Debian desteklenir (bulunan: ${ID:-bilinmiyor})."

# Rastgele değer: yalnızca harf ve rakam (bağlantı dizesini ve .env'yi bozacak karakter yok).
rastgele() { openssl rand -base64 64 | tr -dc 'A-Za-z0-9' | head -c "$1"; }

sor() { # sor DEĞİŞKEN "Soru" [varsayılan]  — ortamda değer varsa sormaz
  local ad=$1 soru=$2 vars=${3:-} deger=${!1:-}
  if [[ -z "$deger" ]]; then
    [[ -t 0 ]] || hata "$ad verilmedi (etkileşimsiz çalışmada ortam değişkeni olarak verin)."
    read -r -p "   $soru${vars:+ [$vars]}: " deger
    deger=${deger:-$vars}
  fi
  [[ -n "$deger" ]] || hata "$ad boş olamaz."
  [[ "$deger" =~ ^[A-Za-z0-9.@_+-]+$ ]] || hata "$ad geçersiz karakter içeriyor: $deger"
  printf -v "$ad" '%s' "$deger"
}

# --- 1. Paketler ve Docker ---------------------------------------------------------------------------------------
if ! atla docker; then
  adim "Sistem paketleri ve Docker"
  export DEBIAN_FRONTEND=noninteractive
  apt-get update -q
  apt-get install -y -q ca-certificates curl gnupg openssl ufw unattended-upgrades dnsutils >/dev/null
  # Güvenlik güncellemeleri kendiliğinden kurulur (yeniden başlatma gerekirse kendiliğinden yapılmaz).
  printf 'APT::Periodic::Update-Package-Lists "1";\nAPT::Periodic::Unattended-Upgrade "1";\n' > /etc/apt/apt.conf.d/20auto-upgrades
  if command -v docker >/dev/null && docker compose version >/dev/null 2>&1; then
    bilgi "Docker zaten kurulu: $(docker --version)"
  else
    install -m 0755 -d /etc/apt/keyrings
    curl -fsSL "https://download.docker.com/linux/${ID}/gpg" -o /etc/apt/keyrings/docker.asc
    chmod a+r /etc/apt/keyrings/docker.asc
    echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/${ID} ${VERSION_CODENAME} stable" \
      > /etc/apt/sources.list.d/docker.list
    apt-get update -q
    apt-get install -y -q docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin >/dev/null
    systemctl enable --now docker
    bilgi "Docker kuruldu: $(docker --version)"
  fi
fi

# --- 2. Takas alanı ----------------------------------------------------------------------------------------------
if ! atla swap; then
  adim "Takas alanı"
  bellek_mb=$(awk '/MemTotal/ {print int($2/1024)}' /proc/meminfo)
  if [[ -n "$(swapon --noheadings --show 2>/dev/null)" ]]; then
    bilgi "Takas alanı zaten var: $(swapon --noheadings --show=SIZE | paste -sd+ -)"
  elif (( bellek_mb >= 8000 )); then
    bilgi "Bellek ${bellek_mb} MB; takas alanı gerekmiyor."
  else
    fallocate -l 4G /swapfile || dd if=/dev/zero of=/swapfile bs=1M count=4096 status=none
    chmod 600 /swapfile && mkswap /swapfile >/dev/null && swapon /swapfile
    grep -q '^/swapfile ' /etc/fstab || echo '/swapfile none swap sw 0 0' >> /etc/fstab
    echo 'vm.swappiness=10' > /etc/sysctl.d/90-openslot-swap.conf && sysctl -q -p /etc/sysctl.d/90-openslot-swap.conf
    bilgi "4 GB takas alanı açıldı (bellek ${bellek_mb} MB)."
  fi
fi

# --- 3. Güvenlik duvarı ------------------------------------------------------------------------------------------
if ! atla ufw; then
  adim "Güvenlik duvarı"
  # SSH önce açılır ki bağlantı kopmasın. Docker yalnızca 80/443'ü yayınlar; veritabanı ve API dışarı açık değildir.
  ufw allow OpenSSH >/dev/null
  ufw allow 80/tcp >/dev/null
  ufw allow 443/tcp >/dev/null
  ufw allow 443/udp >/dev/null
  ufw --force enable >/dev/null
  bilgi "Açık: SSH, 80, 443"
fi

# --- 4. .env -----------------------------------------------------------------------------------------------------
adim "Ayarlar (.env)"
YENI_ADMIN_SIFRESI=""
if [[ -f .env ]]; then
  bilgi ".env zaten var; değiştirilmedi."
else
  sor OPENSLOT_DOMAIN "Panelin ve tanıtım sayfasının alan adı (ör. openslot.com.tr)"
  sor ACME_EMAIL "Sertifika bildirimleri için e-posta"
  sor ADMIN_EMAIL "Platform yöneticisi e-postası" "$ACME_EMAIL"
  sor SITES_BASE_DOMAIN "İşletme sitelerinin kökü ({kısa-ad}.<bu>)" "$OPENSLOT_DOMAIN"
  ip_tahmin=$(ip -4 route get 1.1.1.1 2>/dev/null | awk '{for (i=1;i<NF;i++) if ($i=="src") print $(i+1)}' || true)
  sor SERVER_IP "Sunucunun genel IPv4 adresi" "$ip_tahmin"
  YENI_ADMIN_SIFRESI=$(rastgele 20)
  umask 077
  sed \
    -e "s|^OPENSLOT_DOMAIN=.*|OPENSLOT_DOMAIN=${OPENSLOT_DOMAIN}|" \
    -e "s|^ACME_EMAIL=.*|ACME_EMAIL=${ACME_EMAIL}|" \
    -e "s|^DB_PASSWORD=.*|DB_PASSWORD=$(rastgele 16)Aa1-|" \
    -e "s|^JWT_KEY=.*|JWT_KEY=$(rastgele 64)|" \
    -e "s|^ADMIN_EMAIL=.*|ADMIN_EMAIL=${ADMIN_EMAIL}|" \
    -e "s|^ADMIN_PASSWORD=.*|ADMIN_PASSWORD=${YENI_ADMIN_SIFRESI}|" \
    -e "s|^SERVER_IP=.*|SERVER_IP=${SERVER_IP}|" \
    -e "s|^SITES_BASE_DOMAIN=.*|SITES_BASE_DOMAIN=${SITES_BASE_DOMAIN}|" \
    -e "s|^SITES_CNAME_TARGET=.*|SITES_CNAME_TARGET=siteler.${SITES_BASE_DOMAIN}|" \
    .env.example > .env
  chmod 600 .env
  bilgi ".env oluşturuldu (yalnızca root okuyabilir). SMTP ve fiyatlar için dosyayı sonra düzenleyin."
fi
env_deger() { grep -E "^$1=" .env | tail -1 | cut -d= -f2-; }
OPENSLOT_DOMAIN=$(env_deger OPENSLOT_DOMAIN)
SITES_BASE_DOMAIN=$(env_deger SITES_BASE_DOMAIN)
SERVER_IP=$(env_deger SERVER_IP)

# --- 5. Başlat ---------------------------------------------------------------------------------------------------
if ! atla baslat; then
  adim "Uygulama başlatılıyor (ilk derleme birkaç dakika sürer)"
  "${COMPOSE[@]}" up -d --build
  bilgi "Sağlık denetimi bekleniyor…"
  saglikli() { [[ "$("${COMPOSE[@]}" exec -T caddy wget -qO- http://api:8080/health/ready 2>/dev/null || true)" == *healthy* ]]; }
  for _ in $(seq 1 90); do
    if saglikli; then bilgi "API hazır."; break; fi
    sleep 5
  done
  saglikli || hata "API 7,5 dakikada hazır olmadı. Loglar: docker compose -f docker-compose.prod.yml logs api"
fi

# --- 6. Yedek ----------------------------------------------------------------------------------------------------
if ! atla cron; then
  adim "Günlük yedek"
  mkdir -p deploy/yedekler
  cat > /etc/cron.d/openslot-yedek <<EOF
# OpenSlot günlük yedeği (deploy/kurulum.sh yazdı). Sunucu dışı kopya: .env'de YEDEK_UZAK.
30 3 * * * root cd ${ROOT} && ./deploy/yedekle.sh >> deploy/yedekler/yedek.log 2>&1
EOF
  chmod 644 /etc/cron.d/openslot-yedek
  if [[ -n "$(env_deger YEDEK_UZAK 2>/dev/null || true)" ]]; then
    bilgi "Her gün 03:30'da; sunucu dışı kopya: $(env_deger YEDEK_UZAK)"
  else
    bilgi "Her gün 03:30'da, yalnızca bu sunucuya. Sunucu dışı kopya için README → \"Yedekleri sunucu dışına kopyalama\"."
  fi
fi

# --- 7. DNS ------------------------------------------------------------------------------------------------------
adim "DNS kayıtları (alan adı sağlayıcınızın panelinde)"
dns_denetle() { # dns_denetle ad
  local bulunan
  bulunan=$(dig +short A "$1" 2>/dev/null | grep -E '^[0-9.]+$' | paste -sd, - || true)
  if [[ "$bulunan" == "$SERVER_IP" ]]; then printf '\033[32mtamam\033[0m'
  elif [[ -z "$bulunan" ]]; then printf '\033[33myok\033[0m'
  else printf '\033[31myanlış (%s)\033[0m' "$bulunan"; fi
}
printf '   %-34s %-7s %-16s %s\n' "Ad" "Tür" "Değer" "Şu an"
printf '   %-34s %-6s %-16s %s\n' "$OPENSLOT_DOMAIN" "A" "$SERVER_IP" "$(dns_denetle "$OPENSLOT_DOMAIN")"
printf '   %-34s %-6s %-16s %s\n' "*.${SITES_BASE_DOMAIN}" "A" "$SERVER_IP" "$(dns_denetle "onizleme.${SITES_BASE_DOMAIN}")"
bilgi "Joker (*) kayıt; işletme sitelerini, siteler.${SITES_BASE_DOMAIN} CNAME hedefini ve onizleme.${SITES_BASE_DOMAIN} adresini kapsar."
bilgi "Sertifikalar DNS doğru olunca ilk ziyarette kendiliğinden alınır."

adim "Bitti"
bilgi "Panel:      https://${OPENSLOT_DOMAIN}/panel/"
bilgi "Yönetici:   $(env_deger ADMIN_EMAIL)"
if [[ -n "$YENI_ADMIN_SIFRESI" ]]; then
  bilgi "Şifre:      ${YENI_ADMIN_SIFRESI}"
  bilgi "            (yalnızca şimdi gösterilir; ilk girişten sonra panelden değiştirin. .env'de de durur.)"
fi
bilgi "E-posta göndermek için .env'de SMTP_* ayarlarını doldurup şunu çalıştırın:"
bilgi "  docker compose -f docker-compose.prod.yml up -d"
