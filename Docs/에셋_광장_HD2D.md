# 광장 · 마을 도트 에셋 (HD-2D) — 제작 목록과 프롬프트

> 2026-11-02 결정: 광장 · 마을 · 실내를 **도트로 통일**한다 (목업 `Docs/UI_목업_광장_HD2D.html`).
> 바닥 · 건물 · 소품 · 사람을 모두 같은 도트 해상도로 맞추고, 저녁 빛 · 번짐 · 흐림 · 움직임은 게임 코드가 얹는다.
> 그림은 무료 이미지 AI로 직접 만들고, 받은 원본은 `Tools/ArtPipeline`의 정리 도구로 도트 격자에 맞춘다 (아래 5절).
> **첫 묶음은 길드 홀(1) · 돌바닥(2) 두 장만** 만든다. 기존 캐릭터 한 명과 같이 놓은 화면으로 배율 · 시점 · 팔레트를 확정한 뒤 나머지 48장으로 넓힌다.

---

## 1. 먼저 정해 둔 규칙 (모든 그림 공통)

**도트 크기**
- 게임 화면 1920×1080에서 **도트 1칸 = 화면 3px**. 한 화면에 도트 640×360칸이 보인다.
  - 지금 광장 코드는 사람을 4배(128×192px)로 띄운다. 새 바닥 · 건물을 넣을 때 사람 크기와 월드 좌표를 3배로 **함께** 바꾼다 (코드 작업, 5절 4번).
  - 그림은 도트 칸 수로만 만들기 때문에, 화면 배율을 나중에 바꿔도 그림을 다시 뽑을 필요는 없다.
- **사람**: 32×48칸 (지금 광장 걷기 시트와 같다, 2.5등신).
- **배치 격자**: 16칸. 바닥 타일과 건물은 16의 배수. 작은 소품 그림은 **8의 배수**까지 허용한다 (16×24 화분, 24×40 표지판 등). 놓을 때는 16칸 격자에 바닥 중앙을 맞춘다.
- **비율 기준**: 문 높이 56–64칸 (사람의 1.2–1.3배), 1층 높이 64칸, 2층 건물 전체 높이 160–208칸.

**시점**
- **3/4 위에서 내려다본 시점** (16비트 JRPG 마을처럼): 건물은 정면 벽이 보이고 지붕 윗면이 보인다. 원근 없음 (먼 쪽도 같은 크기).
- 모든 그림이 **같은 각도**여야 한다. 건물 정면은 화면 아래를 본다.

**빛과 그림자**
- 그림에는 **낮의 고른 빛**만 칠한다. 빛은 왼쪽 위에서. 저녁 색감 · 불빛 · 번짐은 게임이 얹으므로 그림에 넣지 않는다.
- 그림자는 **바닥에 닿는 부분의 짧은 접지 그림자만** (2–4칸). 길게 늘어진 그림자는 넣지 않는다 (게임이 그린다).
- 창문은 **불 꺼진 상태** (어두운 남색 유리). 밤 불빛은 게임이 창문 자리에 따로 켠다.

**선과 색**
- 바깥 윤곽만 한 단계 어두운 같은 계열 색으로 (사람처럼 새까만 외곽선은 아니다). 안쪽은 선 없이 색 면으로.
- 안티앨리어싱 없음, 흐림 · 그라데이션 없음, 디더링은 아주 조금만.
- 한 그림에 **32색 이내**. 전체 팔레트는 아래 2절 (정리 도구가 이 팔레트로 맞춘다).

**배경**
- 건물 · 소품 · 나무: **투명 PNG**가 첫째. AI가 투명을 못 하면 **완전한 마젠타 #FF00FF 단색 배경**으로만 받는다 (정리 도구가 마젠타만 지운다).
- **흰 배경은 쓰지 않는다.** 회벽 · 흰 꽃 · 창틀까지 같이 지워진다. 프롬프트의 `transparent background`가 안 먹으면 `on a solid pure magenta #FF00FF background`로 바꿔 넣는다.
- 바닥: 가장자리가 이어지는 **타일 가능한 정사각형** (seamless, tileable).

---

## 2. 팔레트 (브렌 마을)

따뜻한 목조 · 석조 마을. 길드 상징색은 남색 깃발 + 금색 나침반 (지금 그림 지도와 같은 방향).

| 쓰임 | 색 |
|---|---|
| 돌바닥 · 석벽 | `#E3C79A` `#C9A877` `#A88458` `#7E5F3E` `#56402B` |
| 목재 · 들보 | `#B07A48` `#8A5A33` `#663F23` `#432817` |
| 회벽 | `#F2E6CC` `#DCCBA8` `#B9A585` |
| 빨간 지붕 | `#D2654A` `#B04A36` `#8A3528` `#5E2219` |
| 남색 지붕 · 깃발 | `#5E7BB8` `#3F5A94` `#2C3F6E` `#1C2A4C` |
| 금 장식 | `#F4D67B` `#D9A845` `#A8742F` |
| 풀 · 잎 | `#B9D46A` `#86B04A` `#5A8A3A` `#3A6230` `#264421` |
| 꽃 | `#F3EFE6` `#F2B6C6` `#F0D35A` `#C86A9A` |
| 물 | `#9FE1F7` `#5FB2D6` `#3A7FB0` `#24507A` |
| 어둠 · 외곽 | `#221C1E` `#3A2F33` |

---

## 3. 프롬프트 쓰는 법

모든 프롬프트는 **[공통 스타일] + [그림 하나의 내용]** 으로 붙여 쓴다. 영어로 넣는 편이 결과가 고르다.

**공통 스타일 (매번 맨 앞에 붙인다)**
```
16-bit JRPG pixel art, top-down 3/4 view (front wall and roof top visible, no perspective),
crisp pixels, no anti-aliasing, no blur, no gradients, limited 32-color palette,
warm medieval European village, timber and stone, soft even daylight from the upper left,
only a short contact shadow at the base, no long cast shadows, windows unlit (dark navy glass),
clean silhouette with a slightly darker same-hue outline, game asset, centered, no text, no watermark
```

**빼 달라고 할 것 (지원하면 negative에, 아니면 문장 끝에 "without ...")**
```
perspective, isometric diamond grid, photo, 3d render, painting, soft shading, glow, bloom,
night lighting, people, characters, text, signature, frame, border, cropped, blurry
```

**같은 결로 뽑는 요령**
1. **길드 홀(1) · 돌바닥(2)을 가장 먼저** 만든다. 정리 도구가 둘을 사람과 같이 놓은 확인 화면을 만들고, 거기서 크기 · 시점 · 색이 맞으면 그 길드 홀을 **참고 이미지(스타일 레퍼런스)** 로 붙여서 나머지를 만든다. 확정본(2026-11-02): 큰 원본 `Docs/Art/Town_raw/bld_guild_hall_source.png`를 붙인다 (320×256칸으로 줄인 게임용 그림보다 AI가 결을 더 잘 따른다).
2. 한 번에 한 물체만. 여러 물체를 한 장에 그리게 하면 크기와 각도가 제각각이 된다.
3. 크기는 신경 쓰지 않아도 된다 (AI는 숫자를 잘 못 지킨다). 정리 도구가 표의 크기로 맞춘다. 대신 **비율**(가로가 넓은지, 키가 큰지)은 문장으로 말해 준다.
4. 바닥 타일은 "seamless tileable texture, top-down, square" 를 꼭 넣는다.

---

## 4. 만들 것 (우선순위 순서)

파일은 `Assets/Resources/Art/Town/` 아래에 넣는다. 크기는 **도트 칸 수** (정리 도구가 맞춘다).
상태: 필요 → 제작 중 → 완료.

### 4-1. 광장 핵심 — 이것만 있어도 광장이 선다 (1순위)

| # | 에셋 | 도트 크기 | 파일 이름 | 프롬프트 (공통 스타일 뒤에 붙인다) | 상태 |
|---:|---|---|---|---|---|
| 1 | 모험가 길드 홀 | 320×256 | `Town/bld_guild_hall.png` | `a large two-story adventurers' guild hall, timber frame over stone base, steep red tile roof with a central gable holding a big golden compass emblem, wide double wooden arched doors at the center bottom, stone steps in front, two tall navy blue banners with a gold compass on each side of the door, flower boxes under the windows, wider than tall, transparent background` | 완료 (2026-11-02 확정) |
| 2 | 돌바닥 (광장) | 64×64 타일 | `Town/ground_cobble.png` | `seamless tileable texture, top-down, square, warm sandstone cobblestone plaza paving, rounded stones of mixed size, thin dark grout lines, a few mossy gaps` | 완료 (2026-11-02 확정) |
| 3 | 나침반 바닥 무늬 | 192×112 | `Town/decal_compass.png` | `a circular compass rose mosaic set into stone paving, seen from a 3/4 top-down angle so the circle looks slightly flattened, gold and dark stone inlay, eight-pointed star, transparent background around the circle` | 완료 |
| 4 | 가로등 | 16×80 | `Town/prop_lamppost.png` | `a single tall black iron street lamp post with a small glass lantern on top, thin and tall, unlit, transparent background` | 완료 |
| 5 | 여관 | 224×208 | `Town/bld_inn.png` | `a cozy two-story village inn, timber frame and white plaster walls, dark blue slate roof with two chimneys, a hanging wooden sign with a bed icon (no letters), an orange striped awning over a small outdoor terrace with two round tables, door at the bottom center, transparent background` | 완료 |
| 6 | 보급소 (길드 상점) | 192×176 | `Town/bld_supply.png` | `a small guild supply shop, stone ground floor and timber upper floor, red roof, a wide shop window, wooden crates and a treasure-chest sign above the door (no letters), transparent background` | 완료 |
| 7 | 시장 노점 3종 | 64×64 ×3 | `Town/prop_stall_{red,blue,green}.png` | `a small wooden market stall with a striped cloth canopy in {red and cream / blue and white / green and yellow}, baskets of fruit and pots on the counter, transparent background` | 완료 |
| 8 | 나무 | 96×128 | `Town/prop_tree_round.png` | `a round leafy deciduous tree with a short trunk, dense green canopy with lighter highlights on the upper left, transparent background` | 완료 |
| 9 | 벤치 · 화분 · 통 · 상자 | 48×32 · 16×24 · 16×24 · 16×16 | `Town/prop_bench.png`, `prop_flowerpot.png`, `prop_barrel.png`, `prop_crate.png` | (하나씩) `a wooden park bench with iron legs` / `a terracotta flower pot with white and pink flowers` / `a wooden barrel with iron bands` / `a small wooden crate` + `, transparent background` | 완료 |
| 10 | 우물 | 64×64 | `Town/prop_well.png` | `a round stone village well with a small blue slate roof on two wooden posts and a hanging bucket, transparent background` | 완료 |

### 4-2. 마을 나머지 (2순위)

| # | 에셋 | 도트 크기 | 파일 이름 | 프롬프트 | 상태 |
|---:|---|---|---|---|---|
| 11 | 집 3종 | 160×160 ×3 | `Town/bld_house_{a,b,c}.png` | `a small two-story village house, {timber frame with white plaster and red roof / stone walls with blue slate roof and a chimney / narrow tall house with a dark wood front and red roof and flower boxes}, door at the bottom, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 12 | 대장간 | 192×176 | `Town/bld_smithy.png` | `a village blacksmith workshop, stone walls, open front with an anvil and a glowing-free cold forge, dark roof with a wide chimney, tools hanging on the wall, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 13 | 성문 | 256×192 | `Town/bld_gate.png` | `a town gate in a stone wall, rounded arch opening wide enough for a cart, two small towers with blue conical roofs, navy banners with a gold compass, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 14 | 길 · 풀 · 꽃밭 바닥 | 64×64 타일 ×3 | `Town/ground_{dirt,grass,grass_flowers}.png` | `seamless tileable texture, top-down, square, {packed dirt road with small pebbles / short green grass with subtle tufts / green grass with scattered tiny white and yellow flowers}` | 완료 (2026-11-02 제작·규격 검사) |
| 15 | 돌계단 · 낮은 돌담 | 64×32 · 64×24 | `Town/prop_stairs.png`, `prop_wall_low.png` | `short wide stone stairs, three steps, seen from the front` / `a low stone garden wall segment that can repeat left to right` + `, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 16 | 덤불 · 작은 나무 | 32×32 · 64×96 | `Town/prop_bush.png`, `prop_tree_small.png` | `a round green bush` / `a slim young tree` + `, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 17 | 울타리 · 표지판 · 깃발 기둥 | 48×24 · 24×40 · 16×80 | `Town/prop_fence.png`, `prop_signpost.png`, `prop_banner_pole.png` | `a short wooden picket fence segment` / `a wooden direction signpost with two blank arrows (no letters)` / `a tall pole with a navy banner and gold compass` + `, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 18 | 의뢰 게시판 | 64×64 | `Town/prop_quest_board.png` | `a wooden notice board on two legs with a small roof, several pinned paper notes (no readable text), transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 19 | 분수 (선택) | 96×80 | `Town/prop_fountain.png` | `a small round stone fountain with a basin, water shown as light blue pixel ripples, transparent background` | 완료 (2026-11-02 제작·규격 검사) |

**바닥끼리 만나는 가장자리**는 타일 한 장으로는 안 된다 (방향 4개 · 바깥 모서리 4개 · 안쪽 모서리 4개가 필요하고, AI는 이음매를 맞추지 못한다).
그래서 그림으로 받지 않고 게임이 그린다: 두 바닥 사이 경계를 불규칙한 도트 선으로 깎고, 그 위에 덤불(16) · 꽃을 띄엄띄엄 놓는다.

### 4-3. 길드 홀 실내 (3순위)

실내는 바닥 위에 벽 · 가구를 따로 놓는다. 시점과 빛은 바깥과 같다. 실내 벽은 **뒷벽만** (앞쪽 벽은 그리지 않는다, 무대처럼).

| # | 에셋 | 도트 크기 | 파일 이름 | 프롬프트 | 상태 |
|---:|---|---|---|---|---|
| 20 | 나무 마루 · 돌 바닥 · 카펫 | 64×64 타일 ×2, 96×64 | `Town/in_floor_wood.png`, `in_floor_stone.png`, `in_carpet.png` | `seamless tileable texture, top-down, square, {warm wooden plank floor / grey-beige stone tile floor}` / `a rectangular navy rug with a gold compass border pattern, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 21 | 뒷벽 | 256×96 (가로로 이어짐) | `Town/in_wall_back.png` | `an interior back wall of a medieval guild hall, timber beams over cream plaster, one arched window with dark glass, a hanging navy banner with a gold compass, wall can repeat left to right, seen from the front` | 완료 (2026-11-02 제작·규격 검사) |
| 22 | 접수대 | 128×64 | `Town/in_desk.png` | `a long wooden reception counter with ledgers, a quill and a small brass bell on top, front panel with a carved compass, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 23 | 게시판(벽걸이) · 책장 · 벽난로 | 96×64 · 64×80 · 80×80 | `Town/in_board.png`, `in_bookshelf.png`, `in_fireplace.png` | `a large wall-mounted quest board covered in pinned paper notes (no readable text)` / `a tall wooden bookshelf full of books and scrolls` / `a stone fireplace with a cold hearth (no fire)` + `, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 24 | 탁자 · 의자 · 계단 · 화분 · 샹들리에 | 64×48 · 16×24 · 64×80 · 16×32 · 64×48 | `Town/in_table.png`, `in_chair.png`, `in_stairs.png`, `in_plant.png`, `in_chandelier.png` | (하나씩) `a round wooden tavern table` / `a wooden chair` / `a wooden staircase going up to the left` / `a tall potted plant` / `an iron ring chandelier with candles (unlit)` + `, transparent background` | 완료 (2026-11-02 제작·규격 검사) |

### 4-4. 성문 밖 들판 (4순위)

| # | 에셋 | 도트 크기 | 파일 이름 | 프롬프트 | 상태 |
|---:|---|---|---|---|---|
| 25 | 들판 바닥 · 큰 바위 · 구골 동상 | 64×64 타일, 64×48, 64×96 | `Town/ground_meadow.png`, `field_rock.png`, `field_golem_statue.png` | `seamless tileable texture, top-down, square, wild meadow grass with darker patches` / `a large mossy boulder` / `a weathered stone statue of a round rock creature with one big eye, on a small pedestal` + `, transparent background` | 완료 (2026-11-02 제작·규격 검사) |
| 26 | 숲 가장자리 나무 · 나무 다리 | 128×160 · 96×48 | `Town/field_tree_tall.png`, `field_bridge.png` | `a tall dark green pine tree` / `a short wooden plank bridge seen from above` + `, transparent background` | 완료 (2026-11-02 제작·규격 검사) |

### 4-5. 사람 걷기 · 달리기 시트 (다시 뽑기, 2026-11-02)

지금 시트는 큰 그림을 줄인 것이라 점이 자글자글하고(검은 티끌 · 흩어진 픽셀) 외곽선이 없어 마을 그림보다 탁해 보인다. 네 영웅을 마을과 같은 결로 다시 뽑는다.

**규격**
- 한 칸 32×48칸, 2.5등신 (머리가 키의 40% 정도로 크게). 발끝은 칸 바닥에서 1칸 위.
- 외곽선: 마을과 같이 **같은 계열의 어두운 색 1칸** (새까만 선 아님). 안쪽은 색 면으로, 디더링 없이.
- 한 사람 24색 이내 (피부 2~3단 · 머리 3단 · 옷 3~4단). 빛은 왼쪽 위.
- 시점은 마을과 같은 3/4 위에서.

**한 장에 격자로 뽑는다**: 3열 × 4행 = 12칸, **같은 크기 칸에 같은 키**로.
- 열: 왼발 앞 · 서 있기 · 오른발 앞
- 행: 아래(정면) · 왼쪽 · 오른쪽 · 위(뒷모습)
- 달리기는 같은 격자로 따로 한 장 (몸을 앞으로 숙이고 보폭을 크게, 망토 · 머리가 뒤로 날린다).
- 배경은 마젠타 단색 (`#FF00FF`). 참고 이미지로 그 영웅의 전신 일러스트(`Assets/Resources/Art/Characters/arthur_full_*.png`)와 확정 길드 홀 원본을 같이 붙인다.

**공통 스타일 (사람용, 매번 맨 앞에)**
```
16-bit JRPG pixel art character sprite sheet, chibi 2.5-head proportion, walk cycle,
grid of 3 columns x 4 rows with equal cell size and equal character height in every cell,
columns: left foot forward, standing, right foot forward,
rows: facing down (front), facing left, facing right, facing up (back),
top-down 3/4 view, crisp pixels, no anti-aliasing, no dithering, flat color shading,
1-pixel outline in a darker shade of each area's own color (not black), soft daylight from the upper left,
solid pure magenta #FF00FF background, no text, no grid lines, no shadows on the ground
```
달리기 시트는 `walk cycle` 대신 `run cycle, body leaning forward, long stride, hair and cape flowing back` 을 넣는다.

| # | 영웅 | 파일 이름 (`Docs/Art/Town_raw/`) | 그 사람만의 문장 (공통 스타일 뒤에) | 상태 |
|---:|---|---|---|---|
| 27 | 가렌 · 전사 | `char_warrior_walk.png`, `char_warrior_run.png` | `a young swordsman with spiky red-orange hair and amber eyes, long red scarf, silver plate armor over dark brown clothes, a large sword on his back` | 완료 (2026-11-02 제작·규격 검사) |
| 28 | 이샤 · 수호자 | `char_guardian_walk.png`, `char_guardian_run.png` | `a calm young knight with short dark navy hair, heavy blue-and-silver armor with gold trim, red-lined blue cape, a big round shield with a gold compass` | 완료 (2026-11-02 제작·규격 검사) |
| 29 | 뤼미에르 · 마법사 | `char_mage_walk.png`, `char_mage_run.png` | `a young woman with long wavy black-purple hair and violet eyes, black-and-purple witch dress with a high collar, a staff topped with a violet crystal` | 완료 (2026-11-02 제작·규격 검사) |
| 30 | 셀린 · 사제 | `char_priest_walk.png`, `char_priest_run.png` | `a gentle girl with long blonde hair, green hood and cape, white-and-green priest robe with gold trim, holding a small brown book` | 완료 (2026-11-02 제작·규격 검사) |

**넣는 법**: 위 파일 이름 그대로 `Docs/Art/Town_raw/` 에 넣고 `python Tools/ArtPipeline/town_intake.py`.
도구가 12칸을 잘라 **모든 칸에 같은 배율**로 32×48에 맞추고(걸을 때 키가 들쭉날쭉하지 않게), 발끝을 맞추고, 24색으로 줄여
`Assets/Resources/Art/Lobby/lobby_sprite_{warrior,guardian,mage,priest}(_run).png` (128×192, 게임 순서: 걸음 · 서기 · 걸음 · 서기)로 바꿔 넣는다.
확인 화면(`check.png`)의 사람도 새 시트로 바뀐다.

**받을 때 확인**
- [ ] 12칸의 키 · 크기가 같은가 (도구가 다르면 경고한다)
- [ ] 왼쪽 행과 오른쪽 행이 진짜 반대 방향인가 (AI가 같은 쪽을 두 번 그리는 일이 잦다. 그러면 한쪽만 좌우 뒤집어 써도 된다)
- [ ] 외곽선이 검정이 아니라 같은 계열 어두운 색인가
- [ ] 마을 사람(보른 · 하리 · 이네스 · 올가 · 핍 · 접수원)도 같은 결로 맞출지는 영웅 넷을 넣어 본 뒤 정한다

**합계**: 1순위 10항목 (그림 15장) · 2순위 9항목 (17장) · 실내 5항목 (13장) · 들판 2항목 (5장) = **마을 50장** + 사람 시트 8장 (영웅 넷 × 걷기 · 달리기).

---

## 5. 받은 그림 넣는 법

1. 원본을 `Docs/Art/Town_raw/` 에 넣는다 (커밋하지 않아도 된다). 파일 이름은 **에셋 이름으로 시작**(`bld_inn_v2.png`)하거나 **한글 이름을 담으면**(`여관_2.png`) 도구가 알아본다. 같은 에셋 원본이 여러 장이면 가장 최근 것을 쓴다.
2. 받기 도구를 돌린다: `python Tools/ArtPipeline/town_intake.py`
   - 새로 들어온 원본만 처리한다 (`--all` 이면 전부 다시). 이름을 못 알아보면 `--as 번호` 로 지정한다 (예: `python Tools/ArtPipeline/town_intake.py 그림.png --as 4`).
   - **하는 일**: 투명 배경은 그대로, 마젠타 단색 배경만 지운다 (흰색은 안 지운다) · 그림이 차지한 영역을 **표의 도트 크기로** 줄인다 (칸마다 가장 많이 나온 색) · 2절 팔레트로 색 맞춤 · 반투명 · 티끌 픽셀 제거 · 바닥 타일 이음매 검사 · `Assets/Resources/Art/Town/<에셋 이름>.png` 으로 내보내기.
   - **경고**: 배경을 못 찾음 · 비율이 표와 다름 · 32색 넘음 · 이음매가 보임. 경고가 뜬 그림은 다시 뽑거나, 표와 다른 크기로 쓰려면 `--size 16x64`.
   - 흰 배경으로 나와 버린 그림만 `--bg corner` (가장자리에서 이어진 같은 색만 지운다).
3. 결과를 본다 (`Docs/Art/TownPreviews/`):
   - `check.png`: 길드 홀 · 돌바닥 · 소품을 캐릭터와 같이 게임 배율(3배)로 놓은 화면. 문 왼쪽 자로 사람 48칸 · 문 56–64칸을 비교한다.
   - `sheet.png`: 지금까지 만든 그림 전부. 바닥 타일은 2×2로 붙여 이음매를 보인다.
   - `intake_report.json`: 그림마다 원본 · 크기 · 색 수 · 경고.
   - **못 하는 일**: 시점이 틀린 그림, 문이 너무 크거나 작은 그림, 원본 도트가 들쭉날쭉한 그림은 고치지 못한다. 그런 그림은 다시 뽑는다.
   - 첫 묶음(길드 홀 · 돌바닥)은 `pixelize_town.py` 가 `Docs/Art/town_pilot_delivery.json` 목록대로 만들었다. 그 목록의 원본은 받기 도구가 건드리지 않는다. 길드 홀 · 돌바닥을 새로 뽑아 넣으면 받기 도구가 덮어쓴다.
4. **배치 미리보기**: `python -X utf8 Tools/ArtPipeline/preview_town.py` → `Docs/Art/TownPreviews/layout_plaza.png`·`layout_field.png`. `TownScenes`의 숫자를 고치고 이걸 다시 돌려 어색하지 않을 때까지 본 뒤 빌드한다. 게임과 같은 노이즈·붓 규칙이라 게임 화면과 같다 (사람·빛은 빼고).
5. **성벽 토막 `Town/prop_wall_plain.png`(64×88, 2026-11-05 완료)**: 창 없는 벽을 새로 제작했다. 가로 반복으로 사용하며, 기존 성문 파생 조각 `prop_wall_town`은 보존만 한다. 광장·필드 좌우 528칸 구간에 64칸 단위로 반복하고, 기존 충돌 범위와 성문 통로는 유지한다.
6. **게임 쪽 (2026-11-05 들어감)**: `Core/Town/TownScene.cs`의 `TownScenes.Plaza`·`Field`가 바닥 구역·소품 기준점·막힌 띠·빛 자리를 도트 좌표로 적고, `BattleScreen.TownScene.cs`가 `Art/Town/<이름>.png`를 찾아 깐다 (없으면 어두운 상자에 이름). 그림을 바꿔 넣기만 하면 되고, 자리를 옮기려면 `TownScenes`의 숫자를 고친다. `town_layout.json`은 쓰지 않는다 (같은 정보가 `TownScenes`에 있다).

**받을 때 확인**
- [ ] 시점이 길드 홀과 같은가 (정면 벽 + 지붕 윗면, 원근 없음)
- [ ] 문 높이가 사람의 1.2–1.3배인가 (정리 후 56–64칸)
- [ ] 긴 그림자 · 불 켜진 창 · 밤 색감이 없는가
- [ ] 글자가 없는가 (간판은 그림 기호만)
- [ ] 바닥 타일을 2×2로 붙였을 때 이음매가 안 보이는가

**배치 정보 (그림을 받은 뒤 기록)**

그림을 정리한 뒤, 건물 · 큰 소품마다 아래 값을 도트 좌표(그림 왼쪽 위가 0,0)로 `Assets/Resources/Art/Town/town_layout.json`에 적는다. 그림을 뽑는 쪽이 신경 쓸 필요는 없다. 완성된 그림을 보고 잰다.

| 값 | 뜻 | 예 (길드 홀) |
|---|---|---|
| `anchor` | 바닥에 닿는 기준점. 앞뒤 순서(Y 정렬)도 이 점으로 정한다 | 바닥 중앙 |
| `door` | 출입문 사각형. 여기 닿으면 실내로 들어간다 | 가운데 아래 문짝 |
| `collision` | 사람이 못 지나가는 바닥 영역 (보통 건물 아래쪽 띠) | 앞 벽 아래 32칸 높이 |
| `occlude` | 사람이 뒤로 가면 가려지는 영역. 이 안에 들어가면 지붕을 반투명하게 한다 | 지붕 전체 |
| `lights` | 저녁에 불을 켤 창문 · 등의 위치 목록 | 창문마다 한 점 |

---

## 6. 참고 (사서 쓰는 경우)

직접 만들지 않고 살 수도 있다. 2026-11-02에 라이선스를 읽어 보았다.

| 묶음 | 링크 | 메모 |
|---|---|---|
| Time Elements · Hometown | https://finalbossblues.itch.io/elements-hometown-tileset | 16px, 마을 바깥 + 실내 + 애니메이션. 작가 댓글로 상업 · 다른 엔진 가능. 라이선스 본문은 압축 안에서 확인 필요 |
| Pixel Art Top Down · Basic | https://cainos.itch.io/pixel-art-top-down-basic | 32px 무료, 상업 가능. 건물 · 실내 없음 |
| Mana Seed (라이선스) | https://selieltheshaper.weebly.com/user-license.html | **AI 그림과 같은 프로젝트에서 쓰면 안 된다** → 이 프로젝트에는 못 씀 |

사서 쓰는 묶음과 AI로 만든 그림을 섞으면 결이 달라 보인다. 한쪽으로 정한다.

<!-- HD2D_DELIVERY_2026_11_02 -->
## 7. 제작 결과 (2026-11-02)

- 마을: 기존 확정 15장 + 이번 35장 = **50/50장**. 영웅: 걷기·달리기 **8/8장**.
- 내장 ImageGen으로 한 에셋씩 제작. 큰 길드 홀 원본을 공통 참고로 사용했다. 원본·프롬프트·수정 지시·출력 해시는 `Docs/Art/town_remaining_delivery.json`, `Docs/Art/hd2d_heroes_delivery.json`에 있다.
- 최종 파일 규격·공통 팔레트(마을 32색 이하)·투명도·이음매 경고 검사 통과. 영웅은 128×192, 24색 이하, 4방향, 게임 열 순서(걸음·서기·걸음·서기) 검사 통과.
- 사람 원본의 규칙적인 격자를 자르기 전에 바깥 배경 여백만 정리했다. 원래 생성본은 `Docs/Art/Town_raw/HeroGeneration/`, 이전 게임 시트는 `Docs/Art/Archive/before_hd2d_heroes_2026-11-02/`에 보존했다.
- 같은 영웅의 걷기·달리기는 공통 24색 팔레트로 통일했다. 영웅 원본을 다시 넣은 뒤에는 `python -X utf8 Tools/ArtPipeline/unify_hero_palettes.py`를 실행하고 `town_intake.py --check`로 확인 화면을 갱신한다. 팔레트는 `Docs/Art/hd2d_hero_palettes.json`에 있다.
- 정리 도구에 그림당 32색 상한을 추가했다. 공통 팔레트 안에서 가까운 색만 합치며 투명도는 유지한다.
- 확인: `Docs/Art/TownPreviews/town_exterior_complete.png`, `town_interior_complete.png`, `town_field_complete.png`, `heroes_motion.gif`, `heroes_before_after.png`, `check.png`.
- 검증: `python -X utf8 Tools/ArtPipeline/verify_town_complete.py`, `python -X utf8 Tools/ArtPipeline/verify_hd2d_heroes.py`.
- 완료는 이미지 파일 제작·정리·검사 기준이다. 지도 배치·충돌·문 좌표·가림 영역 등 런타임 연동과 플레이 검증은 별도 작업이다. NPC의 새 그림체 전환은 아직 결정하지 않았다.


## 8. 흙길 교체 · 무창 성벽 추가 (2026-11-05)

- 기본 마을 50종에 `prop_wall_plain` 1종 추가: 총 **51종**. 흙길은 장수 추가 없이 기존 출력 교체.
- 흙길 원본 `Town_raw/ground_dirt_v3_source.png` → 64×64, 8색. 기존 밝은 테두리를 제거했고, 네 변과 중앙의 밝기 차이는 최대 1.63 (이전 17.65)이다.
- 무창 성벽 원본 `Town_raw/prop_wall_plain_source.png` → 64×88, 12색, 투명. 받기 도구 항목 31번에 추가했다.
- 기록: `Docs/Art/town_patch_delivery.json`, `town_patch_audit.json`. 이전 흙길 원본·출력과 납품 기록도 보존했다.
- 확인: `Docs/Art/QuestRankPreviews/dirt_before_after.png`, `wall_before_after.png`. 검증: `python -X utf8 Tools/ArtPipeline/verify_town_patch.py`.
- 클라이언트 빌드 오류 0개, 마을 테스트 8개 통과. Unity 플레이 모드에서의 최종 육안 확인은 별도다.


## 9. 해안 타일 추가 (2026-11-08)

- 받기 도구 32번: `ground_sand` 모래 · `ground_shore` 얕은 물가 · `ground_plank` 판자 바닥, 각 64×64 네이티브 도트. 3배 표시 시 192×192px이다.
- 마을 기본 50종 + 무창 성벽 1종 + 해안 타일 3종 = 총 54종. 새 해안 지도·출구·충돌 배치는 별도 작업이다.
- 원본: `Docs/Art/Supply_raw/ground_*_source.png`. 실제 생성 프롬프트·팔레트 정리·이음매 검사: `Docs/Art/supply_art_delivery.json`, `supply_art_audit.json`.
- 모래는 이음매 경고와 단색 변환 문제를 재생성으로 해결했다. 최종 도트는 공통 팔레트의 3~32색을 유지하고 이음매 경고가 없다.
- 3×3 반복 확인 화면: `Docs/Art/SupplyPreviews/coast_tiles_repeat.png`. 내보내기: `python -X utf8 Tools/ArtPipeline/export_supply_art.py`.
