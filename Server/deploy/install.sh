#!/usr/bin/env bash
# 바깥 리눅스 서버(Ubuntu 22.04/24.04)에 광장 서버를 올린다. 저장소의 Server/ 폴더에서:
#   sudo bash deploy/install.sh
# 다시 돌리면 새로 빌드해서 바꿔 끼우고 재시작한다 (접속자는 끊겼다가 10초 안에 다시 붙는다).
set -euo pipefail
cd "$(dirname "$0")/.."

apt-get update -y
apt-get install -y build-essential python3

# 메모리 1GB짜리 무료 VM(오라클 E2.1.Micro 등)은 C++20 빌드 중에 메모리가 모자란다: 2GB 스왑을 한 번 잡아 둔다
if [ "$(awk '/MemTotal/{print $2}' /proc/meminfo)" -lt 2000000 ] && ! swapon --show | grep -q /swapfile; then
    [ -f /swapfile ] || { fallocate -l 2G /swapfile && chmod 600 /swapfile && mkswap /swapfile >/dev/null; }
    swapon /swapfile
    grep -q '^/swapfile' /etc/fstab || echo '/swapfile none swap sw 0 0' >> /etc/fstab
fi

make clean >/dev/null
make -j"$(nproc)"

id chainknights >/dev/null 2>&1 || useradd --system --no-create-home --shell /usr/sbin/nologin chainknights
install -d -o chainknights -g chainknights /opt/chainknights
install -m 755 bin/gameserver /opt/chainknights/gameserver
install -m 644 deploy/chainknights-plaza.service /etc/systemd/system/chainknights-plaza.service

systemctl daemon-reload
systemctl enable chainknights-plaza
systemctl restart chainknights-plaza

# 방화벽: 서버 안쪽에서 8080/tcp를 연다 (데스크톱 판이 바로 붙는 포트. 클라우드 콘솔 쪽도 따로 열어야 한다)
. deploy/open_port.sh
open_port 8080

sleep 1
systemctl --no-pager status chainknights-plaza | head -5
python3 tools/smoke_client.py 127.0.0.1 8080 && echo "광장 서버가 떴습니다: <이 서버 주소>:8080"
