# CHAIN KNIGHTS — 출품 결과물

보이지 않는 협동 · 4인 체인 카드 배틀. 공유 광장과 전용 서버를 더한 MMORPG 구조. Unity 6000.3.17f1 · C# · C++20.

## 폴더
- `Game/` — Windows 실행 파일. `ChainKnights.exe`를 그대로 실행한다 (저장은 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\CHAIN-KNIGHTS`).
  - 체험 모드(손님 10분): `ChainKnights.exe -festival`
  - 영어: `ChainKnights.exe -lang en`
  - 창 크기: `-screen-width 1600 -screen-height 900 -screen-fullscreen 0`
- `Source/` — Unity 프로젝트(`Assets`, `Packages`, `ProjectSettings`), 전용 서버(`Server`, C++20, WSL2/Linux에서 `make && ./bin/gameserver 8080`), 도구(`Tools`: Core 테스트 `dotnet test Tools/CoreTests`, 페스티벌 스크립트, 문서 생성기), 문서(`Docs`: 기획서 · 설계 · 지침 · 화면 구성 · 시연 점검 · 출품 보고서).
- `출품_보고서.pdf` — 심사용 보고서.

## 같이 하기 (같은 LAN)
1. 한 PC에서 서버: `Source/Tools/Festival/start_server.ps1` (WSL2 Ubuntu 필요) — 또는 서버 없이도 광장은 혼자 둘러볼 수 있다.
2. 각 PC에서 게임 실행 → 설정 → 광장 서버에 `서버IP:8080`.
3. 협력 전투: 접수대 「파티 모집」 → 한 사람이 방을 열고(TCP 27888), 다른 사람이 그 IP로 참가.

## 자동 확인
- `dotnet test Tools/CoreTests` — Core 규칙 테스트 94개.
- `ChainKnights.exe -autoshot <폴더> [-menus|-town|-festival|-coophost|-coopjoin 127.0.0.1]` — 화면을 스스로 찍고 끝낸다.
