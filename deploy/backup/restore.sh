#!/usr/bin/env bash
# Khôi phục bản sao lưu vào một DB MỚI (không bao giờ ghi đè DB đang chạy).
# Dùng: restore.sh <file.dump> <tên_db_đích>   (PGHOST PGUSER PGPASSWORD như backup.sh)
# Sau khi khôi phục in số bản ghi products, invoices, audit_logs để đối chiếu.
set -euo pipefail

file="${1:?Thiếu file .dump}"
target="${2:?Thiếu tên DB đích}"
: "${PGHOST:?}" "${PGUSER:?}" "${PGPASSWORD:?}"

if [ "$target" = "${PGDATABASE:-}" ]; then
  echo "Từ chối: DB đích trùng PGDATABASE. Khôi phục vào DB mới, rồi đổi tên/trỏ ứng dụng sau." >&2
  exit 1
fi
if [ "$(psql -d postgres -Atc "select 1 from pg_database where datname='$target'")" = "1" ]; then
  echo "Từ chối: DB '$target' đã tồn tại." >&2
  exit 1
fi

createdb "$target"
trap 'dropdb --if-exists "$target"' ERR
pg_restore --no-owner --exit-on-error -d "$target" "$file"
psql -d "$target" -Atc "select 'products='||(select count(*) from products)||' invoices='||(select count(*) from invoices)||' audit_logs='||(select count(*) from audit_logs)"
