# 길드 보급품 카드 · 지도 · 해안 · 올가 납품 (2026-11-08)

11월 8일 요청 묶음 1~6을 완료했다: 카드 84장 교체 + 신규 9장, 최종 출력 총 **93종**. 선택 항목은 포함하지 않았다.

| 묶음 | 수량 | 최종 파일 |
|---|---:|---|
| 길드 보급품 카드 | 84 | `Assets/Resources/Art/Cards/card_{No}.png`, 800×632 불투명 |
| 세계 지도 | 1 | `Assets/Resources/Art/UI/world_map.png`, 1200×580 불투명 |
| 지도 표식 | 2 | `Assets/Resources/Art/Icons/icon_map_{here,quest}.png`, 48×48 투명 |
| 해안 바닥 | 3 | `Assets/Resources/Art/Town/ground_{sand,shore,plank}.png`, 64×64 도트 |
| 해안 전투 배경 | 1 | `Assets/Resources/Art/Backgrounds/bg_field_coast.png`, 1920×1080 불투명 |
| 올가 웃는 표정 | 2 | `Assets/Resources/Art/Characters/npc_olga_{full,bust}_smile.png`, 1200×2000 / 1200×1200 투명 |

## 제작과 보존

내장 `image_gen`으로 에셋마다 따로 제작했다. 카드의 개별 물건·속성·등급은 `Docs/카드_개명.md`의 승인 프롬프트가 기준이다. 바이블의 기존 인물 카드 규칙보다 새 보급품 카드의 painterly item 규칙을 우선했다. 개명 문서 자체와 카드 효과·번호·수치·이름 데이터는 수정하지 않았다.

- 실제 프롬프트·참고 파일·내장 생성 경로·원본 및 출력 SHA256: `Docs/Art/supply_art_delivery.json`.
- 요청 전체 프롬프트: `supply_art_plan.json`, `supply_extras_plan.json`. 개별 생성 기록: `SupplyGenerationRecords/`.
- 큰 생성 원본: `Supply_raw/`. 긴 군기 2장은 끝이 잘리지 않도록 생성 도구로 여백을 수정했다. 모래도 이음매·팔레트 문제로 다시 생성했다. 수정 전 원본은 draft로 보존했다.
- 기존 카드 84장: `Archive/before_supply_2026-11-08/Cards/`. 기존 Unity GUID는 모두 유지했다. 카드 뒷면·테두리·이름·수치 UI도 유지했다.
- 지도 생성 원본은 실제 **1804×872**다. 공유용 2400×1160 정리본을 `SupplyPreviews/world_map_2400x1160.png`에 따로 저장했다 (리샘플 사본이며 추가 세부 묘사를 생성한 것은 아니다). 게임 출력은 1200×580이다.

## 적용

- 카드·지도·해안 배경·올가 표정은 기존 파일 키로 읽힌다.
- 지도 표식은 파일 읽기 분기가 없어 `BattleScreen.WorldMap.cs`에 연결했다. 이미지가 없을 때는 기존 글자 표식을 사용한다.
- 해안 타일은 `town_intake.py` 목록 32번에 추가했다. **64×64 네이티브 도트**이며 게임 3배 표시 시 192×192px이다. 64px를 21도트로 해석하지 않는다.
- 해안 타일 제작은 완료했다. 지역 2의 새 마을 지도·출구·충돌·배치는 별도 작업이다.
- 원본 그림 내용 수정은 ImageGen에서 했다. 파이썬 처리는 해상도·팔레트 정리, 반복/모음/배치 검수 화면 생성이다.

## 검사

- `python -X utf8 Tools/ArtPipeline/verify_supply_art.py`: **93/93, 오류 0**. 요청 ID 일치, 크기·투명도·해시·중복·Sprite 설정·카드 백업·GUID·타일 3~32색·이음매 경고 검사.
- `python -X utf8 Tools/ArtPipeline/verify_v2_assets.py`: 기존 v2 필수 111종 검사 통과. 새 카드 납품을 현재 출력으로 인식하도록 검증 도구를 보완했다. 이전 생성 기록은 역사 자료로 유지한다.
- `dotnet build ChainKnights.Client.csproj --no-restore --verbosity quiet`: 오류 0, 기존 경고 2개 (`SetupCard.tag`, `setupRegion`).
- 모든 생성 결과와 카드 모음 7장, 지도 이름표 배치, 타일 반복 화면, 올가 전후 화면을 육안 확인했다. Unity 플레이 모드 최종 화면은 확인하지 않았다.

## 확인 화면과 재현

- `SupplyPreviews/cards_01.jpg` ~ `cards_07.jpg`: 84장 전체.
- `SupplyPreviews/world_map_labels.png`: 코드 좌표와 같은 20곳 이름표 배치 검수 (실제 게임 캡처는 아님).
- `SupplyPreviews/coast_tiles_repeat.png`: 타일마다 3×3 반복.
- `SupplyPreviews/olga_expressions.png`: 기존 표정과 웃는 표정 비교.
- `SupplyPreviews/map_icons.png`: 48px와 96px 표식.

원본에서 다시 내보내기: `python -X utf8 Tools/ArtPipeline/export_supply_art.py` 후 `verify_supply_art.py`. AI 생성 자체를 재현하려면 납품 JSON의 실제 프롬프트·참고 파일을 사용한다.
