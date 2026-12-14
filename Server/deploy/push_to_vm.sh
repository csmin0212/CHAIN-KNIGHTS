#!/usr/bin/env bash
# 이 PC(Git Bash)에서 바깥 VM으로 광장 서버를 올린다. 저장소 맨 위에서:
#   bash Server/deploy/push_to_vm.sh <VM 공인 IP> [계정=ubuntu] [도메인]
# Server/ 소스를 올려 VM에서 빌드 → install.sh(광장, 8080) → install_wss.sh(wss, 443) 순으로 돌리고,
# 나온 wss:// 주소를 Assets/Resources/Net/plaza_web.txt에 적는다. 그다음 웹 빌드를 다시 하면 된다.
# 키는 ~/.ssh/chainknights_plaza (VM 만들 때 .pub를 올린 그 키).
set -euo pipefail
IP="${1:?VM 공인 IP를 넣어 주세요}"
USER_NAME="${2:-ubuntu}"
DOMAIN="${3:-}"
KEY="$HOME/.ssh/chainknights_plaza"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
SSH=(ssh -i "$KEY" -o StrictHostKeyChecking=accept-new -o ConnectTimeout=15 "$USER_NAME@$IP")

echo "== 소스 올리기"
tar -C "$ROOT" --exclude='Server/obj' --exclude='Server/bin' --exclude='*.pyc' -czf - Server \
  | "${SSH[@]}" "rm -rf ~/ck && mkdir -p ~/ck && tar -C ~/ck -xzf - && find ~/ck/Server -name '*.sh' -exec sed -i 's/\r$//' {} +"

echo "== 광장 서버 빌드 · 설치"
"${SSH[@]}" "cd ~/ck/Server && sudo bash deploy/install.sh"

echo "== wss 열기"
OUT="$("${SSH[@]}" "cd ~/ck/Server && sudo bash deploy/install_wss.sh $DOMAIN" | tee /dev/stderr)"
WSS="$(printf '%s\n' "$OUT" | grep -o 'wss://[^ ]*' | tail -1)"
[ -n "$WSS" ] || { echo "wss 주소를 못 받았어요"; exit 1; }

FILE="$ROOT/Assets/Resources/Net/plaza_web.txt"
grep '^#' "$FILE" > "$FILE.tmp" || true
echo "$WSS" >> "$FILE.tmp"
mv "$FILE.tmp" "$FILE"
echo "== 끝: $WSS 를 plaza_web.txt에 적었어요. 데스크톱 판 주소는 $IP:8080"
