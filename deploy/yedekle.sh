#!/usr/bin/env bash
# OpenSlot yedeği, deploy/yedekler/ altına:
#   openslot-<zaman>.bak     SQL Server tam yedeği (BACKUP DATABASE)
#   siteler-<zaman>.tar.gz   işletme sitelerinin içerikleri (SQLite) ve galeri görselleri
# Son 14 yedek tutulur. Günlük çalıştırmak için (crontab -e):
#   30 3 * * * cd /opt/openslot && ./deploy/yedekle.sh >> deploy/yedekler/yedek.log 2>&1
#
# Geri yükleme: ./deploy/geri-yukle.sh deploy/yedekler/<dosya>.bak  (ya da siteler-<zaman>.tar.gz)
set -euo pipefail

cd "$(dirname "$0")/.."
COMPOSE=(docker compose -f docker-compose.prod.yml)
KEEP="${KEEP:-14}"
STAMP="$(date +%Y%m%d-%H%M%S)"
FILE="openslot-${STAMP}.bak"
OUT="deploy/yedekler"
mkdir -p "$OUT"

# Yedek önce veritabanı biriminde (SQL Server kullanıcısının yazabildiği klasör) alınır, sonra dışarı kopyalanır.
"${COMPOSE[@]}" exec -T db bash -c \
  "mkdir -p /var/opt/mssql/yedek && /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P \"\$MSSQL_SA_PASSWORD\" -C -b -Q \"BACKUP DATABASE OpenSlot TO DISK=N'/var/opt/mssql/yedek/${FILE}' WITH INIT, COMPRESSION, CHECKSUM\" \
   && /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P \"\$MSSQL_SA_PASSWORD\" -C -b -Q \"RESTORE VERIFYONLY FROM DISK=N'/var/opt/mssql/yedek/${FILE}' WITH CHECKSUM\""
"${COMPOSE[@]}" cp "db:/var/opt/mssql/yedek/${FILE}" "${OUT}/${FILE}"
"${COMPOSE[@]}" exec -T db rm -f "/var/opt/mssql/yedek/${FILE}"

# İşletme siteleri: SQLite dosyası çalışırken tutarlı bir kopyaya alınır (VACUUM INTO), görsellerle birlikte arşivlenir.
SITES="siteler-${STAMP}.tar.gz"
"${COMPOSE[@]}" exec -T sites sh -c \
  "rm -f /tmp/sites.sqlite && php -r '(new PDO(\"sqlite:/app/var/data/sites.sqlite\"))->exec(\"VACUUM INTO \x27/tmp/sites.sqlite\x27\");' \
   && tar czf - -C /tmp sites.sqlite -C /app/var uploads && rm -f /tmp/sites.sqlite" > "${OUT}/${SITES}"
tar tzf "${OUT}/${SITES}" sites.sqlite >/dev/null

# Eski yedekleri sil (her türden en yeni KEEP adet kalır).
ls -1t "${OUT}"/openslot-*.bak 2>/dev/null | tail -n +"$((KEEP + 1))" | xargs -r rm -f
ls -1t "${OUT}"/siteler-*.tar.gz 2>/dev/null | tail -n +"$((KEEP + 1))" | xargs -r rm -f
echo "$(date '+%F %T') yedek alındı: ${OUT}/${FILE} ($(du -h "${OUT}/${FILE}" | cut -f1)), ${OUT}/${SITES} ($(du -h "${OUT}/${SITES}" | cut -f1))"
