# 마을 에셋 납품 · 2026-11-02

사용자가 붙여준 에셋 목록 v2의 10절에서 누락된 **38개 PNG**를 제작했다. 1~9절 기존 납품은 기존 검증 도구로 재확인했다.

| 분류 | 수량 | 저장 위치 (`Assets/Resources/Art/` 기준) |
|---|---:|---|
| 브렌 마을 / 성문 밖 맵 | 2 | `Backgrounds/map_village.png`, `map_field_start.png` |
| NPC 전신 기본 + 표정 | 12 | `Characters/npc_{key}_full{expression}.png` |
| NPC 반신 기본 + 표정 | 12 | `Characters/npc_{key}_bust{expression}.png` |
| NPC 4방향 걷기 시트 | 6 | `Lobby/lobby_sprite_{key}.png` |
| 상자 / 고양이 | 2 | `Lobby/chest_closed.png`, `cat.png` |
| 의뢰 / 대화 / 잡담 표식 | 3 | `Icons/mark_quest.png`, `mark_talk.png`, `mark_chat.png` |
| 대사창 틀 | 1 | `UI/ui_dialog_box.png` |

NPC key: `harley`, `born`, `ines`, `olga`, `pip`, `townsfolk`. 보른·올가는 `_trouble`, 나머지는 `_smile` 표정을 추가했다. 공용 마을 사람은 재사용 리소스로 준비했으며, 현재 TownData의 개별 대화 NPC에는 등록되어 있지 않다.

## 제작과 원본

- 일러스트·맵·도트·소품은 내장 **image_gen** 도구로 제작했다. CLI/API 폴백은 사용하지 않았다.
- 실제 프롬프트와 원본: `village_image_delivery.json`, `village_lobby_delivery.json`, `VillageGenerationRecords/`.
- 표식과 대사창은 기존 로비 UI와 같은 선·색을 사용한 자체 벡터 도형을 4배로 그려 PNG로 내보냈다. 재생성 도구: `Tools/ArtPipeline/create_village_ui.ps1`.
- 맵 원본은 1672×941이며, 납품본은 비율을 맞춰 Lanczos로 **3840×2160**으로 내보냈다. 원본 해상도는 각 제작 기록의 `source_size`에 남겼다.
- 전신은 1200×2000, 반신은 1200×1200이며 투명 배경과 아래쪽 16px 여백으로 정렬했다. 원본의 흰 스티커 외곽선을 유지했다.
- 도트는 `export_lobby_sheets.ps1`로 셀별 정렬·최근접 축소·팔레트 정규화했다. 128×192, 32×48 × 4열 × 4방향(아래·왼쪽·오른쪽·위), 투명 포함 24색 이하, 이진 알파, 발끝 기준선 46px. 올가·핍의 잘못된 방향은 생성 도구로 수정했다.

## 게임 연결

- TownData의 두 맵을 새 리소스와 3840×2160 월드에 연결하고, 바닥 다각형·NPC·상자·이스터에그·양방향 출입구 좌표를 조정했다.
- 광장 장소 핀과 초기 위치를 새 맵에 맞췄다. 들판 배경의 동상은 별도 임시 도형과 겹치지 않도록 했다.
- NPC 표식은 새 PNG를 우선 사용한다. 대사창 틀은 16px 9-slice로 연결했으며, 길드 에셋 가져오기 메뉴로 다시 설정해도 테두리를 유지한다.
- 전신·반신·도트·상자·고양이는 기존 리소스 로딩 경로를 사용한다.

## 검증

- `python Tools/ArtPipeline/verify_village_assets.py`: **38/38, 오류 0**. 크기·알파·해시·메타데이터·도트 96셀·팔레트·발끝 정렬·9-slice 확인.
- `dotnet test Tools/CoreTests --no-restore --verbosity quiet`: **87개 통과**, 실패 0. 새 맵의 시작점·NPC·사물·출구·도착점이 이동 영역에 들어오는지 포함한다.
- Unity **6000.3.17f1** 배치 가져오기 및 C# 컴파일 성공, 종료 코드 0. 기존 경고 2개(`SetupCard.tag`, 미사용 `setupRegion`)는 남아 있다. 로그: `Logs/village_import.log`.
- 기존 v2 에셋 검증: 이미지 111 + 캐릭터 34, 로비 추가 이미지 17·사운드 20·글꼴 4, 오류 0.
- 확인용 이미지: `VillagePreviews/full.jpg`, `bust.jpg`, `sprites.png`.

저장소에 별도로 추가된 에셋 목록 **11절(의뢰 대표 일러스트 20장)**은 사용자가 붙여준 목록에 포함되지 않아 이번 납품 범위에서 제외했다.
