#!/usr/bin/env bash
# Dựng VM Oracle Ubuntu 22.04/24.04 (ARM hoặc x86). Chạy bằng: sudo bash setup-vm.sh
# Idempotent: chạy lại nhiều lần an toàn. Biến tùy chọn: SWAP_GB (mặc định 4), DEPLOY_USER (mặc định deploy).
set -euo pipefail

SWAP_GB="${SWAP_GB:-4}"
DEPLOY_USER="${DEPLOY_USER:-deploy}"
APP_DIR=/opt/grocery

if [ "$(id -u)" -ne 0 ]; then
  echo "Cần chạy bằng root: sudo bash $0" >&2
  exit 1
fi

export DEBIAN_FRONTEND=noninteractive
# shellcheck disable=SC1091
. /etc/os-release
echo "== Hệ điều hành: ${PRETTY_NAME} ($(uname -m))"

echo "== 1. Gói cơ bản"
apt-get update -y
apt-get install -y ca-certificates curl gnupg iptables-persistent unattended-upgrades rsync cron

echo "== 2. Docker + compose plugin"
if ! command -v docker >/dev/null 2>&1 || ! docker compose version >/dev/null 2>&1; then
  install -m 0755 -d /etc/apt/keyrings
  curl -fsSL "https://download.docker.com/linux/${ID}/gpg" -o /etc/apt/keyrings/docker.asc
  chmod a+r /etc/apt/keyrings/docker.asc
  echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/${ID} ${VERSION_CODENAME} stable" \
    > /etc/apt/sources.list.d/docker.list
  apt-get update -y
  apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
fi
systemctl enable --now docker

echo "== 3. Swap ${SWAP_GB}G"
if ! swapon --show=NAME --noheadings | grep -q .; then
  if [ ! -f /swapfile ]; then
    fallocate -l "${SWAP_GB}G" /swapfile
    chmod 600 /swapfile
    mkswap /swapfile
  fi
  swapon /swapfile
fi
grep -q '^/swapfile ' /etc/fstab || echo '/swapfile none swap sw 0 0' >> /etc/fstab

echo "== 4. Firewall iptables: mở 80/443 (image Oracle chặn mặc định bằng REJECT)"
for port in 80 443; do
  if ! iptables -C INPUT -p tcp --dport "$port" -m conntrack --ctstate NEW -j ACCEPT 2>/dev/null; then
    # Chèn trước luật REJECT cuối chuỗi INPUT (đặt vị trí 5 như hướng dẫn Oracle nếu có đủ luật, không thì đầu chuỗi)
    pos=$(iptables -L INPUT --line-numbers -n | awk '/REJECT/ {print $1; exit}')
    iptables -I INPUT "${pos:-1}" -p tcp --dport "$port" -m conntrack --ctstate NEW -j ACCEPT
  fi
done
netfilter-persistent save

echo "== 5. Thư mục ${APP_DIR} và user ${DEPLOY_USER}"
if ! id "$DEPLOY_USER" >/dev/null 2>&1; then
  adduser --disabled-password --gecos "" "$DEPLOY_USER"
fi
usermod -aG docker "$DEPLOY_USER"
install -d -o "$DEPLOY_USER" -g "$DEPLOY_USER" -m 755 "$APP_DIR" "$APP_DIR/deploy"
# Dùng chung khóa SSH của user mặc định (ubuntu) để vào được user deploy
src_keys=/home/ubuntu/.ssh/authorized_keys
if [ -f "$src_keys" ]; then
  install -d -o "$DEPLOY_USER" -g "$DEPLOY_USER" -m 700 "/home/$DEPLOY_USER/.ssh"
  touch "/home/$DEPLOY_USER/.ssh/authorized_keys"
  while IFS= read -r line; do
    [ -n "$line" ] && ! grep -qxF "$line" "/home/$DEPLOY_USER/.ssh/authorized_keys" && echo "$line" >> "/home/$DEPLOY_USER/.ssh/authorized_keys"
  done < "$src_keys"
  chown "$DEPLOY_USER:$DEPLOY_USER" "/home/$DEPLOY_USER/.ssh/authorized_keys"
  chmod 600 "/home/$DEPLOY_USER/.ssh/authorized_keys"
fi

echo "== 6. Tự cập nhật bản vá bảo mật"
systemctl enable --now unattended-upgrades

echo "== Xong. Kiểm tra:"
docker --version
docker compose version
free -h | sed -n '1,3p'
iptables -S INPUT | grep -E 'dport (80|443)' || true
