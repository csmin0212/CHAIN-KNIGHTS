# 광장 HD-2D · 1순위 납품

2026-11-02. 확정된 길드 홀·돌바닥 2장에 이어 **13장**을 추가했다. 1순위 **15/15장**, 전체 **15/50장**이다.

| 새 에셋 | 파일명 (`Assets/Resources/Art/Town/`) | 도트 크기 |
|---|---|---:|
| 가로등 | `prop_lamppost.png` | 16×80 |
| 둥근 나무 | `prop_tree_round.png` | 96×128 |
| 빨강·파랑·초록 노점 | `prop_stall_red.png`, `prop_stall_blue.png`, `prop_stall_green.png` | 각각 64×64 |
| 여관 | `bld_inn.png` | 224×208 |
| 보급소 | `bld_supply.png` | 192×176 |
| 나침반 바닥 무늬 | `decal_compass.png` | 192×112 |
| 우물 | `prop_well.png` | 64×64 |
| 벤치 | `prop_bench.png` | 48×32 |
| 화분 | `prop_flowerpot.png` | 16×24 |
| 통 | `prop_barrel.png` | 16×24 |
| 상자 | `prop_crate.png` | 16×16 |

## 제작

내장 **image_gen**을 사용했다. 매번 큰 원본 `Docs/Art/Town_raw/bld_guild_hall_source.png`를 스타일 참고 이미지로 첨부했다. 문서의 공통 스타일과 항목별 문장에 크기·시점·단일 물체 조건을 덧붙였다.

- 생성 원본: `Docs/Art/Town_raw/*_source.png`.
- 프롬프트·수정 프롬프트·참고 이미지·원본/납품 해시·입고 결과: `town_phase1_delivery.json`.
- 비율 경고가 난 가로등·나무·벤치·화분·우물은 생성 도구로 수정했다.
- 여관은 장식등을 불 꺼진 남색 유리로 수정했다. 여관·보급소는 문이 작아지는 문제를 줄이기 위해 `Town_raw/layout_guides/`의 비례 스케치를 추가 참조했다. 스케치는 생성용 안내이며 게임 배치 데이터가 아니다.
- 최종 13개는 모두 투명 PNG이며 문서 팔레트, 이진 알파, 32색 이하로 정리했다. 사람·밤 색감·블룸을 넣지 않았다.

## 입고와 확인

사용자가 제공한 입고 도구로 처리했다.

```powershell
python Tools/ArtPipeline/town_intake.py
python Tools/ArtPipeline/verify_town_pilot.py
python Tools/ArtPipeline/verify_town_phase1.py
```

- **입고 경고 0건**: 비율·배경·색 수 확인.
- **15/15 검증, 오류 0**: 크기·팔레트·알파·해시·원본 존재·Unity Point 필터·밉맵 해제·압축 해제 확인.
- `TownPreviews/check.png`: 3배율 광장 확인. 기존 도구 배치에 따라 길드 홀과 일부 소품·사람을 함께 놓았다.
- `TownPreviews/sheet.png`: 여관·보급소·노점 3종을 포함한 15장 전체 모음. 원본 도트 3배로 확인했다.
- 각 PNG와 `.meta`를 함께 납품했다.

광장 런타임 코드와 `town_layout.json`은 수정하지 않았다. 건물 출입구·충돌·가림·불빛 좌표는 사용자 측에서 완성 그림을 보고 기록하는 작업이다. 다음 제작 범위는 2순위 17장·실내 13장·들판 5장, 합계 35장이다.
