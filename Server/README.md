# CHAIN KNIGHTS 전용 서버

수업의 C++ 게임 서버(`MS-Harine/gameserver_tutorial`, C++20 · Linux epoll)를 바탕으로 확장한다.
구조는 그대로: `networking/`(Acceptor · Reactor · Session) → `biz/dispatcher`(패킷 큐 → ID별 핸들러) → `biz/world`(접속자 · broadcast).
패킷은 `packet/packet.json`에 적고 `packet_gen.py`가 C++ 헤더와 Unity용 C#을 함께 만든다.

## 빌드 · 실행 (WSL2 Ubuntu)
```bash
sudo apt install build-essential git python3     # 처음 한 번
cd "/mnt/c/Users/<나>/바탕 화면/MyCode/CHAIN-KNIGHTS/Server"
make                                               # packet.json이 바뀌면 헤더를 다시 만든다
./bin/gameserver 8080                              # 포트 생략 시 8080
```
로그: `[PLAZA] join/leave`, `[CHAT]`, `[DISPATCH]` 오류.

## 패킷 코드 생성
```bash
python3 packet/packet_gen.py
```
- C++: `packet/packets_generated.h` (make가 자동으로 돌린다)
- C#: `Assets/Scripts/Core/Net/Packets.Generated.cs` (namespace `ChainKnights.Core.Net.Packets`). Windows에서 돌릴 때는 `PYTHONUTF8=1`.

## 지금 있는 패킷 (광장)
| ID | 이름 | 요청(C2S) | 응답(S2C) |
|---|---|---|---|
| 1 | Connect | 이름, 직업 | userid, 이름, 직업, 남인지, x, y, 방향, 상태 (본인 + 접속자 전원) |
| 2 | Disconnect | — | userid, 이유 (남들에게) |
| 3 | SetPosition | x, y, 방향 | userid + 같음 (남들에게) |
| 4 | Move | x, y, vx, vy, 방향, 걷는 중 | userid + 같음 (남들에게) |
| 5 | Chat | 문장 | userid, 이름, 문장 (전원, 보낸 사람 포함) |
| 6 | Status | 상태(0 광장 1 파티 2 전투) | userid, 상태 (남들에게) |
| 7 | Error | — | 코드, 문장 |

월드 좌표는 광장 배경 픽셀(2560×1440, 원점 왼쪽 아래). 서버는 범위 밖 좌표를 버린다.

## 검사
```bash
python Server/tools/smoke_client.py 127.0.0.1 8080   # 소켓 세 개로 입장·이동·채팅·상태·퇴장 12항목
```
Unity 두 창: `ChainKnights.exe -autoshot <폴더> -plazatest -server 127.0.0.1:8080 -name 가렌` (둘째 창은 다른 이름).

## 다른 PC에서 붙이기 (강의 14~16장 그대로)
한 번에 하려면 `Tools/Festival/start_server.ps1` (관리자 권한을 스스로 요청; 포트 전달·방화벽·서버 기동·스모크 검사·노트북용 실행 파일까지). 아래는 손으로 할 때.

서버 PC(WSL2 NAT)에서 관리자 PowerShell:
```powershell
$lan = '192.168.0.32'      # 서버 PC의 LAN IPv4
$wsl = (wsl -d Ubuntu -- hostname -I).Trim()
netsh interface portproxy add v4tov4 listenaddress=$lan listenport=8080 connectaddress=$wsl connectport=8080 protocol=tcp
New-NetFirewallRule -Name 'ChainKnights8080' -DisplayName 'CHAIN KNIGHTS TCP 8080' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 8080 -Profile Private
```
클라이언트는 설정 → 광장 서버에 `192.168.0.32:8080`, 또는 실행 인자 `-server 192.168.0.32:8080`.

## 다음
- 파티방 패킷 (목록 · 생성 · 참가 · 준비 · 출발) → 광장 게시판 화면
- 전투 판정: `CoopRoom`(C#)을 C++로 옮기고, 같은 시드 시나리오로 C#과 지문 비교
- 저장: 로그인 토큰 + SQLite
