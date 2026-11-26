#!/usr/bin/env bash
# Sao lưu PostgreSQL: pg_dump -Fc -> thư mục cục bộ -> upload Azure container `backups` bằng SAS URL.
# Biến: PGHOST PGPORT PGUSER PGPASSWORD PGDATABASE (bắt buộc), BACKUP_DIR (mặc định /backups),
#       KEEP_LOCAL (mặc định 7), BACKUP_SAS_URL (URL container kèm SAS quyền create/write; bỏ trống = chỉ lưu cục bộ).
set -euo pipefail

: "${PGHOST:?}" "${PGUSER:?}" "${PGPASSWORD:?}" "${PGDATABASE:?}"
BACKUP_DIR="${BACKUP_DIR:-/backups}"
KEEP_LOCAL="${KEEP_LOCAL:-7}"
mkdir -p "$BACKUP_DIR"

name="${PGDATABASE}_$(date -u +%Y%m%dT%H%M%SZ).dump"
file="$BACKUP_DIR/$name"

pg_dump -Fc -f "$file.tmp"
pg_restore -l "$file.tmp" > /dev/null
mv "$file.tmp" "$file"
echo "Đã tạo $file ($(wc -c < "$file") byte)"

if [ -n "${BACKUP_SAS_URL:-}" ]; then
  base="${BACKUP_SAS_URL%%\?*}"
  sas="${BACKUP_SAS_URL#*\?}"
  code=$(curl -sS -o /dev/null -w '%{http_code}' -X PUT -H 'x-ms-blob-type: BlockBlob' \
    -H 'Content-Type: application/octet-stream' --data-binary "@$file" "$base/$name?$sas")
  [ "$code" = "201" ] || { echo "Upload Azure thất bại, HTTP $code" >&2; exit 1; }
  echo "Đã upload $name lên Azure"
else
  echo "BACKUP_SAS_URL trống: bỏ qua upload Azure" >&2
fi

ls -1t "$BACKUP_DIR"/*.dump 2>/dev/null | tail -n +"$((KEEP_LOCAL + 1))" | xargs -r rm -f
