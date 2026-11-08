# 피난민 할머니 · 들국화 책갈피 납품 (2026-11-09)

에셋 목록에 새로 추가된 필수 할머니 3종과 프롤로그 선물 책갈피 1종을 제작했다. 다른 선택 에셋은 이번 제작에 포함하지 않았다.

| 항목 | 최종 출력 | 규격 |
|---|---|---|
| 할머니 전신 | `Assets/Resources/Art/Characters/npc_granny_full.png` | 1200×2000, 투명 |
| 할머니 반신 | `Assets/Resources/Art/Characters/npc_granny_bust.png` | 1200×1200, 투명 |
| 할머니 걷기 시트 | `Assets/Resources/Art/Lobby/lobby_sprite_granny.png` | 128×192, 32×48칸 × 4열 × 4행, 24색 이하 |
| 들국화 책갈피 | `Assets/Resources/Art/UI/item_bookmark.png` | 256×256, 투명 |

내장 `image_gen` 사용. 원본은 `Docs/Art/Prologue_raw/`, 실제 프롬프트·참고 파일·생성 경로는 `PrologueGenerationRecords/`, 내보낸 파일·원본 해시는 `prologue_art_delivery.json`에 있다. 그림 내용 변경은 생성 도구에서, 크기·여백·팔레트·시트 정리는 파이썬에서 수행했다.

할머니는 올가의 기존 일러스트를 그림체 참고로만 사용해 새로 설계했다. 회색 단발, 피곤하고 주름 깊은 얼굴, 기운 이끼색 후드 숄, 나무 여밈, 녹슨 갈색 옷, 낡은 장화, 회청색 보따리, 붕대와 짙어진 손끝이 특징이다. 반신과 도트는 이 새 전신을 참고했다. 손끝은 비유혈 표현이며 상처를 상세히 그리지 않았다. 책갈피에는 압화 들국화와 붉은 리본을 넣었고 글자는 넣지 않았다.

## 연결

- 진행 중인 프롤로그 코드는 할머니의 `ArtKey = "granny"` 및 `UI/item_bookmark`를 이미 읽는다. 새 PNG를 넣으면 전신·반신·선물 그림이 연결된다.
- 현재 작업 폴더의 `Town.cs`에서 할머니의 `SpriteKey` 한 곳을 `townsfolk` → `granny`로 바꿔 젊은 공용 도트 대신 새 시트를 쓰게 했다.
- `Town.cs`와 `에셋_목록.md`는 프롤로그 작업의 기존 미커밋 변경을 포함한다. 이 두 파일의 한 줄 연결·완료 상태 갱신은 작업 폴더에 반영하되, 에셋 커밋에는 포함하지 않는다. 프롤로그 코드 커밋에서 함께 보존해야 한다.

## 검증 · 확인 화면

- `python -X utf8 Tools/ArtPipeline/verify_prologue_art.py`: **4/4, 오류 0**. 크기·실제 알파·해시·Sprite 설정·24색 상한·16칸 비어 있음/잘림·발 기준선·서기 칸 일치·걸음 교대·현재 NPC 키 연결 검사.
- 클라이언트 빌드 오류 0개. Unity 플레이 모드의 실제 대화·맵·선물 화면 육안 검증은 별도다.
- 도트 행: 아래 · 왼쪽 · 오른쪽 · 위. 열: 걸음 A · 서기 · 걸음 B · 서기. 생성 원본은 3열×4행이며 기존 `town_intake.process_sheet`로 게임의 4열×4행으로 정리했다.
- `ProloguePreviews/characters_and_gift.png`: 전신·반신·선물.
- `ProloguePreviews/granny_sheet_4x.png`: 실제 도트 시트 4배 확대.
- `ProloguePreviews/granny_walk.gif`: 실제 게임 시트의 4방향 걷기, 3배 표시.

재내보내기: `python -X utf8 Tools/ArtPipeline/export_prologue_art.py` 후 검증 스크립트를 실행한다. 새 에셋만 내보내며 기존 올가·공용 마을 사람 그림과 GUID는 바꾸지 않는다.
