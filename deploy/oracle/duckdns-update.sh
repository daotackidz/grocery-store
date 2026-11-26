#!/usr/bin/env bash
# Cập nhật IP cho DuckDNS (IP để trống = DuckDNS tự lấy IP nguồn của request).
# Cần biến môi trường: DUCKDNS_TOKEN, DUCKDNS_DOMAIN (chỉ phần tên, vd taphoavuive). Không ghi token vào repo.
# Cài cron: sudo bash duckdns-update.sh --install-cron  (token đọc từ /etc/duckdns.env, quyền 600)
set -euo pipefail

ENV_FILE=/etc/duckdns.env

if [ "${1:-}" = "--install-cron" ]; then
  [ "$(id -u)" -eq 0 ] || { echo "Cần root" >&2; exit 1; }
  if [ ! -f "$ENV_FILE" ]; then
    : "${DUCKDNS_TOKEN:?export DUCKDNS_TOKEN trước khi cài cron}"
    : "${DUCKDNS_DOMAIN:?export DUCKDNS_DOMAIN trước khi cài cron}"
    umask 077
    printf 'DUCKDNS_TOKEN=%s\nDUCKDNS_DOMAIN=%s\n' "$DUCKDNS_TOKEN" "$DUCKDNS_DOMAIN" > "$ENV_FILE"
  fi
  install -m 755 "$0" /usr/local/bin/duckdns-update.sh
  echo '*/5 * * * * root /usr/local/bin/duckdns-update.sh >> /var/log/duckdns.log 2>&1' > /etc/cron.d/duckdns
  chmod 644 /etc/cron.d/duckdns
  echo "Đã cài cron mỗi 5 phút (token trong $ENV_FILE)"
  exit 0
fi

if [ -z "${DUCKDNS_TOKEN:-}" ] && [ -r "$ENV_FILE" ]; then
  set -a
  # shellcheck disable=SC1090
  . "$ENV_FILE"
  set +a
fi
: "${DUCKDNS_TOKEN:?thiếu DUCKDNS_TOKEN}"
: "${DUCKDNS_DOMAIN:?thiếu DUCKDNS_DOMAIN}"

# Token đi qua stdin của curl (--config) để không lộ trên dòng lệnh/log
result=$(printf 'url = "https://www.duckdns.org/update?domains=%s&token=%s&ip="\n' "$DUCKDNS_DOMAIN" "$DUCKDNS_TOKEN" \
  | curl -fsS --max-time 20 --config -)
echo "$(date -u +%FT%TZ) ${DUCKDNS_DOMAIN}: ${result}"
[ "$result" = "OK" ]
