#!/usr/bin/env bash
# Chạy backup.sh lúc 02:00 giờ Việt Nam hằng ngày (TZ=Asia/Ho_Chi_Minh).
set -uo pipefail
while true; do
  now=$(date +%s)
  next=$(date -d "$(date +%Y-%m-%d) 02:00:00" +%s)
  [ "$next" -le "$now" ] && next=$((next + 86400))
  sleep $((next - now))
  backup.sh || echo "Backup lỗi lúc $(date -Is)" >&2
done
