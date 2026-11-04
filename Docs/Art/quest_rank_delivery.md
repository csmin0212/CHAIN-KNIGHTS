# 의뢰 일러스트 · 평가 엠블럼 · 마을 보완 납품 (2026-11-05)

필수 제작 항목을 완료했다. 선택 사항인 작은 평가 마름모 5장과 추가 NPC 표정은 제작 범위에 포함하지 않았다.

| 묶음 | 수량 | 최종 출력 |
|---|---:|---|
| 지역 · 보스 · 레이드 · 던전 · 대련 의뢰 | 20 | `Assets/Resources/Art/Quests/quest_*.png`, 1920×1080 불투명 |
| C · B · A · S · S+ 평가 엠블럼 | 5 | `Assets/Resources/Art/UI/rank_*.png`, 512×512 투명 |
| 흙길 재제작 | 1 | `Assets/Resources/Art/Town/ground_dirt.png`, 64×64, 8색 |
| 무창 성벽 추가 | 1 | `Assets/Resources/Art/Town/prop_wall_plain.png`, 64×88, 12색 |

내장 `image_gen`으로 제작했다. 큰 원본과 실제 프롬프트·참고 파일·출력 해시는 `quest_rank_delivery.json`, `town_patch_delivery.json`에 기록했다. 새 AI 이미지 생성·수정은 생성 도구에서 수행했으며, 후처리는 크기·여백·팔레트·투명도 정리다. 원본은 `QuestRank_raw/`, `Town_raw/`에 보존했다. 색상 수정 전 산길 그림과 장식 과다 C 엠블럼도 draft 파일로 남겼다.

의뢰는 기존 적·NPC의 디자인을 참고해 새 장면으로 그렸다. 적은 오른쪽, 제목 영역은 왼쪽 아래에 두었다. 풍·암 구골 색상과 C 등급 재질을 수정해 다시 검수했다. 엠블럼은 투명 경계 기준으로 중앙 정렬하고 32px 이상 여백을 확보했다.

성벽은 광장·필드 양쪽에서 64도트 단위로 반복한다. 기존 좌우 충돌 범위와 성문 통로를 유지했다. 흙길은 밝은 가장자리를 제거했으며, 2px 테두리와 중앙의 평균 밝기 차이는 최대 17.65에서 1.63으로 줄었다. 이전 흙길 출력은 `Archive/before_town_patch_2026-11-05/`에 보존했다.

## 확인 화면

- `QuestRankPreviews/quests_1.jpg` ~ `quests_4.jpg`: 의뢰 20장 전체.
- `QuestRankPreviews/quest_preview_809x456.png`: 의뢰 미리보기 크기와 제목 영역 확인.
- `QuestRankPreviews/ranks_300px.png`: 밝고 어두운 배경에서 300×300 표시.
- `QuestRankPreviews/dirt_before_after.png`, `wall_before_after.png`: 반복 배치 전후.

## 검증

- `python -X utf8 Tools/ArtPipeline/verify_quest_rank.py`: 25장, 오류 0. 파일명·규격·투명도·해시·Sprite 설정·등급 여백·중복 검사.
- `python -X utf8 Tools/ArtPipeline/verify_town_patch.py`: 2장, 오류 0. 규격·팔레트·투명도·이음매 경고·흙길 테두리 밝기 검사.
- `python -X utf8 Tools/ArtPipeline/verify_town_complete.py`: 기본 마을 50장, 오류 0. 새 성벽은 별도 보완 검사에 포함.
- `dotnet build ChainKnights.Client.csproj --no-restore --verbosity quiet`: 오류 0, 기존 경고 2개 (`SetupCard.tag`, `setupRegion`).
- `dotnet test Tools/CoreTests/CoreTests.csproj --no-restore --filter FullyQualifiedName~TownTests`: 8개 통과. 좌우 벽 차단과 성문 통로 유지 회귀 검사 포함. 최초 제한 환경 testhost 연결 실패 후 정상 IPC 환경에서 재실행했다.
- 원본과 내보낸 확인 화면을 육안 검수했다. Unity 플레이 모드의 최종 화면 확인은 수행하지 않았다.

## 재현

의뢰·엠블럼 내보내기: `pwsh -File Tools/ArtPipeline/export_quest_rank.ps1`.

마을 보완 내보내기: `python -X utf8 Tools/ArtPipeline/town_intake.py Docs/Art/Town_raw/ground_dirt_v3_source.png Docs/Art/Town_raw/prop_wall_plain_source.png`.

이 명령은 보존된 생성 원본을 정리한다. AI 원본의 재생성은 납품 JSON의 프롬프트와 참고 파일로 별도 진행한다.
