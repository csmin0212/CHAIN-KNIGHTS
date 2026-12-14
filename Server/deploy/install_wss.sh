#!/usr/bin/env bash
# 웹 빌드(브라우저)용 보안 웹소켓(wss://)을 연다. install.sh로 광장 서버를 먼저 올린 뒤, Server/ 폴더에서:
#   sudo bash deploy/install_wss.sh [도메인]
# 도메인이 없으면 공인 IP로 sslip.io 이름을 만든다 (1.2.3.4 → 1-2-3-4.sslip.io, 따로 살 필요 없음).
# Caddy가 Let's Encrypt 인증서를 받아 443(wss)을 127.0.0.1:8080 광장 서버로 넘긴다. 80/443이 열려 있어야 한다.
# 끝나면 나오는 wss:// 주소를 Assets/Resources/Net/plaza_web.txt에 적고 웹 빌드를 다시 한다.
set -euo pipefail
cd "$(dirname "$0")/.."

DOMAIN="${1:-}"
if [ -z "$DOMAIN" ]; then
    IP="$(curl -fsS https://api.ipify.org || curl -fsS https://ifconfig.me)"
    DOMAIN="${IP//./-}.sslip.io"
fi
echo "도메인: $DOMAIN"

if ! command -v caddy >/dev/null; then
    apt-get install -y debian-keyring debian-archive-keyring apt-transport-https curl gnupg
    curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' | gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
    curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' > /etc/apt/sources.list.d/caddy-stable.list
    apt-get update -y
    apt-get install -y caddy
fi

# 인증서를 받으려면 80/443이 먼저 열려 있어야 한다
. deploy/open_port.sh
open_port 80
open_port 443

sed "s/{DOMAIN}/$DOMAIN/" deploy/Caddyfile > /etc/caddy/Caddyfile
systemctl enable caddy
systemctl restart caddy

sleep 3
curl -s -o /dev/null -w "상태 확인 %{http_code} (400이면 정상: 광장 서버가 웹소켓 아닌 요청을 거절함)\n" "https://$DOMAIN/" || true
echo "웹 빌드 광장 주소: wss://$DOMAIN"
