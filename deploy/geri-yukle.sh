#!/usr/bin/env bash
# OpenSlot veritabanını bir yedekten geri yükler (yedekle.sh'nin aldığı .bak dosyası).
#   ./deploy/geri-yukle.sh deploy/yedekler/openslot-20261210-031500.bak
# DİKKAT: mevcut veritabanının yerine geçer. API geri yükleme süresince durdurulur.
set -euo pipefail

FILE="${1:?Kullanım: $0 <yedek.bak>}"
[ -f "$FILE" ] || { echo "Dosya bulunamadı: $FILE" >&2; exit 1; }
cd "$(dirname "$0")/.."
COMPOSE=(docker compose -f docker-compose.prod.yml)
SQL=(/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b)

if [ "${YES:-}" != "1" ]; then
  read -r -p "Veritabanı '$FILE' ile DEĞİŞTİRİLECEK. Devam edilsin mi? (evet/hayır) " answer
  [ "$answer" = "evet" ] || { echo "Vazgeçildi."; exit 1; }
fi

"${COMPOSE[@]}" exec -T db mkdir -p /var/opt/mssql/yedek
"${COMPOSE[@]}" cp "$FILE" db:/var/opt/mssql/yedek/geri.bak
# Kopyalanan dosya sunucudaki kullanıcıya ait olur; SQL Server (mssql kullanıcısı) okuyabilsin.
"${COMPOSE[@]}" exec -T -u root db chown mssql /var/opt/mssql/yedek/geri.bak

"${COMPOSE[@]}" stop api
trap '"${COMPOSE[@]}" start api >/dev/null' EXIT
"${COMPOSE[@]}" exec -T db bash -c "${SQL[*]} -P \"\$MSSQL_SA_PASSWORD\" -Q \"
  ALTER DATABASE OpenSlot SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
  RESTORE DATABASE OpenSlot FROM DISK=N'/var/opt/mssql/yedek/geri.bak' WITH REPLACE, CHECKSUM;
  ALTER DATABASE OpenSlot SET MULTI_USER;\""
"${COMPOSE[@]}" exec -T db rm -f /var/opt/mssql/yedek/geri.bak
echo "Geri yüklendi: $FILE. API yeniden başlatılıyor (yeni sürümün migration'ları açılışta uygulanır)."
