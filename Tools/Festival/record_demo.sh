#!/bin/bash
# 시연 영상 녹화 (Git Bash). 게임이 스스로 매 프레임을 JPG로 저장한다 (-autoshot <폴더> -demo).
#   광장 동료(peer) → 호스트(demo, 프레임 저장) → 방이 열리면(room_open) 참가자(guest)
# 먼저 광장 서버를 띄운다: WSL에서  cd Server && ./bin/gameserver 8080   (없어도 광장 장면만 「오프라인」)
# 결과: Builds/Demo/host/frames/f_000000.jpg…, timeline.txt(장면 시작 프레임). 다음은 assemble_demo.py.
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/Builds/Demo"
rm -rf "$OUT"; mkdir -p "$OUT/host" "$OUT/guest" "$OUT/peer"
WH=$(cygpath -w "$OUT/host"); WG=$(cygpath -w "$OUT/guest"); WP=$(cygpath -w "$OUT/peer")
cd "$ROOT/Builds/Windows"
SERVER="-server ${1:-127.0.0.1:8080}"
./ChainKnights.exe -autoshot "$WP" -demo -demopeer -name 도연 $SERVER -screen-width 960 -screen-height 540 -screen-fullscreen 0 -logFile "$WP\\player.log" &
PEER=$!
sleep 4
./ChainKnights.exe -autoshot "$WH" -demo -name 가렌 $SERVER -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile "$WH\\player.log" &
HOST=$!
GUEST=""
for i in $(seq 1 900); do
  sleep 1
  kill -0 $HOST 2>/dev/null || break
  if [ -z "$GUEST" ] && [ -f "$OUT/host/room_open" ]; then
    ./ChainKnights.exe -autoshot "$WG" -coopjoin 127.0.0.1 -name 서준 -screen-width 960 -screen-height 540 -screen-fullscreen 0 -logFile "$WG\\player.log" &
    GUEST=$!
    echo "guest launched at +${i}s"
  fi
done
kill $PEER 2>/dev/null; [ -n "$GUEST" ] && kill $GUEST 2>/dev/null
sleep 1
echo "frames: $(ls "$OUT/host/frames" 2>/dev/null | wc -l)"
cat "$OUT/host/timeline.txt" 2>/dev/null
grep -i "exception\|Crash!!!" "$OUT/host/player.log" | head -5
echo RECORD_DONE
