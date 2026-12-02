#!/usr/bin/env bash
set -euo pipefail

# Sao lưu tự động SQL Server (chạy trực tiếp trong container Docker hoặc host có sqlcmd)
# Ví dụ Cron mỗi ngày lúc 02:00:
# 0 2 * * * /opt/khoxr/scripts/backup_sqlserver.sh >> /var/log/khoxr-backup.log 2>&1

CONTAINER_NAME="${SQL_CONTAINER_NAME:-khoxr-sqlserver}"
DATABASE_NAME="${SQL_DATABASE:-KhoAppDB}"
SA_PASSWORD="${SA_PASSWORD:-}"
HOST_BACKUP_DIR="${BACKUP_DIR:-./backups/sqlserver}"
CONTAINER_BACKUP_DIR="/var/opt/mssql/backup"
RETENTION_DAYS="${RETENTION_DAYS:-14}"

if [[ -z "$SA_PASSWORD" ]] && [[ -f ".env" ]]; then
  SA_PASSWORD="$(grep -E '^SA_PASSWORD=' .env | tail -n1 | cut -d'=' -f2- | tr -d '\r')"
fi

if [[ -z "$SA_PASSWORD" ]]; then
  echo "[KhoXR Backup] Thiếu biến môi trường SA_PASSWORD." >&2
  exit 1
fi

mkdir -p "$HOST_BACKUP_DIR"

TIMESTAMP="$(date -u +'%Y%m%d_%H%M%S')"
FILE_NAME="${DATABASE_NAME}_${TIMESTAMP}.bak"
CONTAINER_BAK="${CONTAINER_BACKUP_DIR}/${FILE_NAME}"
HOST_BAK="${HOST_BACKUP_DIR}/${FILE_NAME}"

SQLCMD_BIN="/opt/mssql-tools18/bin/sqlcmd"
if ! docker exec "$CONTAINER_NAME" test -x "$SQLCMD_BIN" >/dev/null 2>&1; then
  SQLCMD_BIN="/opt/mssql-tools/bin/sqlcmd"
fi

echo "[KhoXR Backup] Đang tạo thư mục sao lưu trong container '$CONTAINER_NAME'..."
docker exec "$CONTAINER_NAME" mkdir -p "$CONTAINER_BACKUP_DIR"

echo "[KhoXR Backup] Đang chạy BACKUP DATABASE [$DATABASE_NAME] -> $CONTAINER_BAK..."
docker exec -e SA_PASSWORD="$SA_PASSWORD" "$CONTAINER_NAME" \
  "$SQLCMD_BIN" -S localhost -U sa -P "$SA_PASSWORD" -C -b \
  -Q "BACKUP DATABASE [$DATABASE_NAME] TO DISK = N'$CONTAINER_BAK' WITH INIT, CHECKSUM;"

echo "[KhoXR Backup] Đang xác minh RESTORE VERIFYONLY..."
docker exec -e SA_PASSWORD="$SA_PASSWORD" "$CONTAINER_NAME" \
  "$SQLCMD_BIN" -S localhost -U sa -P "$SA_PASSWORD" -C -b \
  -Q "RESTORE VERIFYONLY FROM DISK = N'$CONTAINER_BAK' WITH CHECKSUM;"

echo "[KhoXR Backup] Đang sao chép file backup ra host: $HOST_BAK..."
docker cp "${CONTAINER_NAME}:${CONTAINER_BAK}" "$HOST_BAK"
docker exec "$CONTAINER_NAME" rm -f "$CONTAINER_BAK"

echo "[KhoXR Backup] Đang dọn các bản sao lưu cũ hơn $RETENTION_DAYS ngày..."
find "$HOST_BACKUP_DIR" -maxdepth 1 -type f -name "${DATABASE_NAME}_*.bak" -mtime +"$RETENTION_DAYS" -delete

echo "[KhoXR Backup] Hoàn tất sao lưu và xác minh thành công: $HOST_BAK"
