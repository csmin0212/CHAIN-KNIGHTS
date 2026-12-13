# -*- coding: utf-8 -*-
import sys
OUT = sys.argv[1]
STYLE = ("Change ONLY the rendering to match the STYLE reference (Selin): Japanese anime cel shading, clean linework 3-4px outer and 1.5-2px inner at 1200px, "
"line color is the darkest tone of each area's own color (dark brown on hair, red-brown on skin, navy-grey on metal), never pure black. "
"Two-step cel shadows plus one thin rim light from the upper front, shadow areas under 15% of the figure. Hair has one soft highlight band, not several sparkles and not matte. "
"Eyes: two-tone iris, two highlight dots, one solid upper lash line, same eye construction as the style reference. "
"Metal: three flat cel tones and one white highlight line, no rust texture, no painterly grain, no 3D gloss. Saturation and brightness close to the style reference. "
"Modest clothing: no leg slits, no stockings emphasis, no high heels.")
FULL = "Full body, portrait canvas 1200x2000, figure fills 96% of the height (head top near y=40, feet at y=1966), horizontally centered."
BUST = "Chest-up bust, square canvas 1200x1200, same framing and crop as the identity reference."
TAIL = "Transparent background, thin WHITE sticker outline 6px following the silhouette. No text, no ground, no shadow on the floor, no extra people."
NEG = "pure black lines, glossy 3D render, oil paint texture, rust texture, semi-realistic wrinkles, multiple hair sparkles, leg slit, high heels, stockings, background scenery, text, watermark, extra fingers, cropped feet"

def person(fn, who, idref, ident, kind, note=""):
    frame = FULL if kind == "full" else BUST
    style_ref = "Characters/arthur_full_priest.png" if kind == "full" else "Characters/arthur_bust_priest.png"
    p = (f"Redraw the character in the IDENTITY reference for a fantasy guild RPG dialogue screen. {ident}. "
         f"Keep the exact identity: face shape, age, hair style and color, eye color, costume, props, pose and silhouette. {STYLE} {frame} {TAIL}")
    s = f"#### `{fn}`\n- 누구: {who}{(' — ' + note) if note else ''}\n- 첨부: ① 정체성 `{idref}` ② 그림체 `{style_ref}`\n- 넣는 곳: `Assets/Resources/Art/{fn}`\n```\n{p}\n```\n빼기: `{NEG}`\n"
    return s

def variant(fn, base, expr):
    e = {"smile": "eyes softly curved, open warm smile",
         "trouble": "brows knitted, a small sweat drop, uneasy half-open mouth"}[expr]
    p = (f"Same character, same pose, same costume, same canvas size and exactly the same position and framing as the reference image. "
         f"Change ONLY the facial expression: {e}. Keep the line color, cel shading and white 6px sticker outline identical. Transparent background.")
    return f"#### `{fn}`\n- 첨부: ① 방금 만든 `{base}`\n- 넣는 곳: `Assets/Resources/Art/{fn}`\n```\n{p}\n```\n"

NPCS = [
 ("born", "보른 (성문 경비대장)", "Born, a gruff veteran gate guard in his fifties, short grey hair, grey moustache, a scar over one brow, steel breastplate over a navy tunic, long spear held upright, broad and solid build", ["trouble"], "얼굴을 서양 코믹풍에서 애니 얼굴로, 녹슨 갑옷은 셀식 금속으로"),
 ("olga", "올가 (촌장)", "Olga, a kind elderly village chief around seventy, silver braided bun, warm brown eyes, plum fringed shawl with a round brooch, cream blouse, slate-blue long skirt, wooden cane, slightly stooped (full body fills 93% of the height instead of 96%)", ["smile", "trouble"], "채도 올리고, 눈을 기준 구조로, 림 라이트"),
 ("harley", "할리 (잡화 상인)", "Harley, a cheerful burly merchant in his forties, brown hair greying at the sides, trimmed beard, rolled-up cream sleeves, rust-red vest, olive apron with leather pouches, a small notebook and pen in hand", ["smile"], "눈을 기준 구조로. 선 · 채색은 이미 가까움"),
 ("ines", "이네스 (사냥꾼)", "Ines, a calm huntress in her twenties, long auburn ponytail, green eyes, forest-green hooded cloak, brown leather corset and bracers, longbow in hand, quiver on her back", ["smile"], "어두운 녹갈을 밝히고 림 라이트"),
 ("pip", "핍 (동네 아이)", "Pip, an energetic village boy about ten years old, messy orange-brown hair, big amber eyes, mustard tunic, teal vest, wooden toy sword held out toward the viewer (child height: full body fills only 80% of the height, feet still at y=1966)", ["smile"], "채도를 셀린 수준으로 낮춤. 아이 키 유지"),
 ("townsfolk", "마을 사람 (공용)", "A townswoman in her twenties, long brown braid over one shoulder, brown eyes, cream puff-sleeve blouse, slate-blue dress with a laced bodice, beige apron, a bread basket held in both hands", ["smile"], "눈을 기준 구조로, 림 라이트"),
 ("granny", "피난민 할머니 (프롤로그)", "An elderly refugee grandmother, small and stooped, grey chin-length hair, moss-green patched hood and frayed shawl, rust tunic, grey-brown skirt, a slate-blue cloth bundle in her arm, linen bandage on one hand; tired but kind. Show age only with eyelids and two or three wrinkle lines, no semi-realistic wrinkles", [], "반실사 주름 → 기준 눈 구조에 나이만"),
]
CLERK = ("clerk", "마르그리트 (접수원)", "Marguerite, a 23-year-old guild receptionist, grey-brown updo with a quill pin, grey-green eyes, round glasses, navy guild vest, white shirt with a black ribbon tie, brass buttons, arm covers, a stack of papers and a wax seal stamp; REPLACE the stockings and high heels with a knee-length navy skirt, plain dark tights and low brown loafers", ["smile", "trouble"], "스타킹 · 하이힐 · 몸에 붙는 옷 → 무릎 아래 치마 · 로퍼")
MAGE = ("Lumiere, a 21-year-old mage, long wavy black-violet hair with one braid, amethyst eyes, off-shoulder black robe with purple lining that is CLOSED down to the ankles (no leg slit), a collar that covers the chest, low-heeled black boots, crystal staff, potion belt; keep her thin flowing linework and the soft magic gradient")
WARRIOR = "Garen, an 18-year-old warrior, messy auburn-red hair over the eyes, amber-orange eyes, light steel breastplate with leather sleeves, torn red muffler, greatsword resting on his shoulder; keep his angular rough strokes, lower the metal gloss one step, red-brown and navy-grey lines instead of black"
GUARDIAN = "Isa, a 24-year-old guardian, short dark navy hair swept behind the left ear, sharp steel-blue eyes, heavy plate armor with gold trim, navy tabard, large shield with a compass-and-chain crest, short red cape lining; keep his thick heavy strokes, metal in three flat cel tones only, navy-grey lines instead of black"

def hero_set(job, ident, who, note):
    s = ""
    s += person(f"Characters/arthur_full_{job}.png", who, f"Characters/arthur_full_{job}.png", ident, "full", note)
    for e in ["smile", "trouble"]:
        s += variant(f"Characters/arthur_full_{job}_{e}.png", f"Characters/arthur_full_{job}.png", e)
    s += person(f"Characters/arthur_bust_{job}.png", who, f"Characters/arthur_bust_{job}.png", ident, "bust", note)
    for e in ["smile", "trouble"]:
        s += variant(f"Characters/arthur_bust_{job}_{e}.png", f"Characters/arthur_bust_{job}.png", e)
    cut = (f"{ident}. Anime cel-shaded extreme close-up battle cut-in portrait, shouting a battle cry with mouth open, intense eyes, hair and clothes blown back hard by wind, "
           "strong rim light from the upper front, head and shoulders down to the waist, face centered horizontally at 30% from the top, all key details within the central 56% width, "
           "vertical 1000x1600 canvas, same rendering as the style reference (own-color dark lines, two-step cel, one hair highlight band), transparent background, NO white outline, no colored aura, no text")
    s += (f"#### `Characters/arthur_cutin_{job}.png`\n- 첨부: ① 방금 만든 `Characters/arthur_bust_{job}.png` ② 그림체 `Characters/arthur_bust_priest.png`\n"
          f"- 넣는 곳: `Assets/Resources/Art/Characters/arthur_cutin_{job}.png` (1000×1600, 흰 외곽선 없음)\n```\n{cut}\n```\n")
    s += f"#### `Arthurs/arthur_portrait_{job}.png` — 만들지 않아도 됨\n반신을 받으면 제가 512×512로 잘라 넣어요.\n"
    return s

FAIRY_COMMON = ("A tiny palm-sized fairy enemy for a fantasy guild card RPG: 4.5-head proportion child-like body, pointed ears, two pairs of clear dragonfly-like wings with thin visible veins and only the tips tinted. "
 "Personality: mischievous and annoying, a little thief who teases adventurers - one eye winking with the tongue sticking out, smug grin, cute but clearly deserving a bonk; not scary, not sexy. "
 "Floating full body in a teasing pose, round soft linework, Japanese anime cel shading matching the style reference (two-tone shadows, thin rim light, two-dot eye highlights), lines in the darkest tone of each color, never pure black. "
 "Square 300x300 canvas, character centered with 8% margin, transparent background, NO white sticker outline, no ground shadow, no text.")
FAIRIES = [
 ("enemy_chiari_fairy", "치아리 요정 (재료 던전 · 요정 숲)", "Chiari fairy of the fairy woods: a short tunic woven from leaves and petals, an acorn-cup cap, one small white flower in the hair, palette fresh green #8FD16A and cream, wing tips green. She hugs a glowing green crystal seed (stolen upgrade material) to her chest while sticking out her tongue."),
 ("enemy_gold_fairy", "환금 요정 (골드 던전 · 광산)", "Gold fairy of the mines, same species as the leaf fairy: a small leather apron, miner goggles pushed up on the forehead, a short brown cape, palette gold #E3B53B and warm brown, wing tips amber. He carries a coin sack as big as himself over one shoulder and bites a gold coin with a smug wink."),
]

def dots(key, who, extra, idnote="(2번을 먼저 만든 경우. 아니면 지금 그림)"):
    p = (f"16-bit JRPG pixel art walking sprite sheet of the character in the IDENTITY reference ({who}), using EXACTLY the chibi proportions, pixel scale and grid of the PIXEL reference - do not draw the pixel reference's character. "
         f"Chibi 2.5-head proportion: in each 32x48 cell the body is about {extra} tall, head about 18px wide, chunky readable arms and legs, eyes as clear 2px marks. "
         "Grid of 3 columns x 4 rows: columns = left foot forward / standing / right foot forward; rows = facing down (front), facing left, facing right, facing up (back, no face). "
         "Same body height and head size in all 12 cells, feet aligned on one baseline. Crisp square pixels, no anti-aliasing, no dithering, max 24 flat colors. "
         "1-pixel outline in a darker shade of each area's own color, never pure black. Soft daylight from the upper left. Flat pure magenta #FF00FF background, no shadows, no text, no grid lines.")
    return (f"#### `Lobby/lobby_sprite_{key}.png`\n- 첨부: ① 정체성 = 이 사람 새 전신 `Characters/npc_{key}_full.png` {idnote} ② 도트 크기 `Lobby/lobby_sprite_priest.png`\n"
            f"- 받은 원본을 그대로 주시면 제가 4×4칸 128×192로 정리해 넣어요 (기사 도트와 같은 도구)\n```\n{p}\n```\n")

L = []
L.append("""# 요청: 그림체 통일 이미지 (2026-12-10)

만들어 주실 그림 목록과 프롬프트예요. 기준은 `아트_바이블.md` 1-1절(일러스트 = 셀린, 도트 = 기사 도트 비율), 요정은 4-1절. 왜 다시 그리는지는 `UI_목업_그림체_점검.html`.

**쓰는 법**
- `####` 한 칸 = 그림 한 장. 「첨부」 그림을 참조 이미지로 넣고, 코드 블록을 그대로 붙여 넣어요. 「빼기」는 네거티브 칸이 있을 때만.
- 표정 변주(`_smile`, `_trouble`)는 **방금 만든 기본 그림**을 참조로 넣어야 몸 · 위치가 안 튀어요.
- 받은 PNG는 「넣는 곳」 이름으로 덮어쓰면 코드 수정 없이 바뀌어요. 크기 · 여백이 조금 달라도 괜찮아요. 넘겨 주시면 제가 크기 맞춤(`refit_npc_stands.py`) · 도트 정리 · 초상 자르기를 하고 게임에서 찍어 확인해요.
- 첨부 경로는 모두 `Assets/Resources/Art/` 아래예요.

**순서와 수**
| 순서 | 묶음 | 장수 |
|---|---|---:|
| 1 | 요정 2 | 2 |
| 2 | NPC 일러스트 (보른 · 올가 · 할리 · 이네스 · 핍 · 마을 사람 · 할머니) | 28 |
| 3 | NPC 도트 (위 7명 + 마르그리트) | 8 |
| 4 | 마르그리트 옷 · 뤼미에르 옷 | 6 + 7 |
| 5 | 의뢰 그림 (요정 6 · 대련 2 · 기사 토벌 2) | 10 |
| 6 | 가렌 · 이사 선 색, 적 기사 둘 | 7 + 7 + 2 |
| 7 | 글라키에스 선 | 3 |
| 8 | 기사 넷이 나오는 그림 (꿈 CG 1 · 레이드 의뢰 3) | 4 |
| | **꼭 필요한 것 합계** (초상 3장은 반신에서 잘라 씀) | **84** |
| 9 | 선택: 보른 웃음 2 · 마을 사람 곤란 2 · 마을 사람 8명 × 3장 | 28 |

---
## 1. 요정
""")
for key, who, line in FAIRIES:
    L.append(f"#### `Enemies/{key}.png`\n- 누구: {who}\n- 첨부: ① 그림체 `Characters/arthur_bust_priest.png` (얼굴 · 눈 · 채색만)\n- 넣는 곳: `Assets/Resources/Art/Enemies/{key}.png` (300×300 투명)\n```\n{line} {FAIRY_COMMON}\n```\n빼기: `chibi mascot, bell shape, sexy, scary, horror, white outline, background, text`\n")
L.append("\n---\n## 2. NPC 일러스트\n기본 전신 → 기본 반신 → 표정 순서로.\n")
for key, who, ident, exprs, note in NPCS:
    L.append(f"\n### {who}\n")
    L.append(person(f"Characters/npc_{key}_full.png", who, f"Characters/npc_{key}_full.png", ident, "full", note))
    L.append(person(f"Characters/npc_{key}_bust.png", who, f"Characters/npc_{key}_bust.png", ident, "bust", note))
    for e in exprs:
        L.append(variant(f"Characters/npc_{key}_full_{e}.png", f"Characters/npc_{key}_full.png", e))
        L.append(variant(f"Characters/npc_{key}_bust_{e}.png", f"Characters/npc_{key}_bust.png", e))
L.append("\n---\n## 3. NPC 도트\n기사 도트(`lobby_sprite_warrior/priest`)와 같은 2.5등신으로.\n")
for key, who, extra in [("born","Born, grey-haired veteran guard with a spear","44px"),("clerk","Marguerite, guild receptionist with glasses and a navy vest","44px"),("olga","Olga, elderly village chief with a cane and plum shawl","42px (slightly stooped)"),("harley","Harley, burly bearded merchant with an apron","45px"),("ines","Ines, huntress with a green cloak and bow","44px"),("pip","Pip, a small village boy with a toy sword","38px (child)"),("townsfolk","a townswoman with a brown braid and apron","43px"),("granny","the refugee grandmother in a green hood with a bundle","42px (stooped)")]:
    L.append(dots(key, who, extra))
L.append("\n---\n## 4. 옷 고치기\n### 마르그리트 (접수원)\n")
key, who, ident, exprs, note = CLERK
L.append(person("Characters/npc_clerk_full.png", who, "Characters/npc_clerk_full.png", ident, "full", note))
L.append(person("Characters/npc_clerk_bust.png", who, "Characters/npc_clerk_bust.png", ident, "bust", note))
for e in exprs:
    L.append(variant(f"Characters/npc_clerk_full_{e}.png", "Characters/npc_clerk_full.png", e))
    L.append(variant(f"Characters/npc_clerk_bust_{e}.png", "Characters/npc_clerk_bust.png", e))
L.append("\n### 뤼미에르 (마법사)\n")
L.append(hero_set("mage", MAGE, "뤼미에르", "다리 트임 · 스틸레토 · 가슴 노출 → 닫힌 로브 · 낮은 굽. 어깨 드러냄은 유지"))
L.append("""
---
## 5. 의뢰 그림 (1920×1080, 불투명)
#### `Quests/quest_dungeon_exp_1.png` · `_2` · `_3`
- 첨부: ① 지금 그 의뢰 그림(배경 · 구도) ② 새 `Enemies/enemy_chiari_fairy.png`
```
Same scene, same background, same camera and lighting as reference 1. Replace the old fairies with the fairy character in reference 2 (exact same design), 2-4 of them at different depths, teasing and flying around, one in front holding a glowing green crystal seed. Anime cel-shaded fantasy illustration, 1920x1080, no text.
```
#### `Quests/quest_dungeon_gold_1.png` · `_2` · `_3`
- 첨부: ① 지금 그 의뢰 그림 ② 새 `Enemies/enemy_gold_fairy.png`
```
Same scene, same background, same camera and lighting as reference 1. Replace the old bell-shaped fairies with the fairy character in reference 2 (exact same design), 2-4 of them at different depths, one in front carrying a big coin sack and biting a gold coin. Anime cel-shaded fantasy illustration, 1920x1080, no text.
```
#### `Quests/quest_spar_born.png` · `quest_spar_ines.png`
- 첨부: ① 지금 그 대련 그림 ② 새 `Characters/npc_born_full.png` / `npc_ines_full.png`
```
Same scene, same pose and composition as reference 1. Redraw the person to match reference 2 exactly (same face, costume and rendering: own-color dark lines, two-step cel shading, one rim light). Background keeps its current painting. 1920x1080, no text.
```
#### `Quests/quest_start_3.png` · `quest_peak_3.png`
- 첨부: ① 지금 그 그림 ② 새 `Enemies/enemy_knight_bors.png` / `enemy_knight_lamorak.png` (6번 뒤에)
```
Same scene, same composition as reference 1. Redraw the knight to match reference 2: brighter face, shadow areas under 15%, fewer ornaments. 1920x1080, no text.
```

---
## 6. 선 색 고치기
가렌 · 이사는 얼굴 · 포즈 · 옷이 지금과 똑같아야 해요. 바뀌는 것은 선 색(검정 → 자기 색 어두운 톤)과 금속 광택 한 단계뿐이에요.

### 가렌 (전사)
""")
L.append(hero_set("warrior", WARRIOR, "가렌", "거친 선 유지"))
L.append("\n### 이사 (수호자)\n")
L.append(hero_set("guardian", GUARDIAN, "이사", "굵은 선 유지"))
for key, who, line in [("enemy_knight_bors", "보어스 (시작의 대지 보스)", "Bors, a middle-aged giant warrior with a beard and a great axe, black-and-orange heavy armor with a torn cape (fire)"),
                       ("enemy_knight_lamorak", "라모락 (산 보스)", "Lamorak, a dual-blade assassin knight with purple-black hair and a green scarf, dark segmented armor (wind)")]:
    p = (f"Redraw the enemy in reference 1 with the same identity, pose and silhouette. {line}. Make the face clearly visible and lit, shadow areas under 15% of the figure, simplify the ornament density by about a third, "
         "lines in the darkest tone of each color (never pure black), two-step cel shading with one rim light, metal in three flat cel tones. Square 600x600 canvas, transparent background, no white outline, no text.")
    L.append(f"#### `Enemies/{key}.png`\n- 누구: {who}\n- 첨부: ① 지금 `Enemies/{key}.png` ② 그림체 `Enemies/enemy_knight_nadezhda.png` (밝기 · 명암 기준)\n```\n{p}\n```\n")
L.append("\n---\n## 7. 글라키에스 (선 넣기)\n세 장의 실루엣 · 크기 · 부위가 지금과 똑같아야 코드 배치가 맞아요.\n")
for part, size in [("body", "800x600"), ("claw", "400x300"), ("wing", "400x300")]:
    p = (f"Redraw the ice dragon part in reference 1 with exactly the same silhouette, pose, size and canvas ({size}). Add clean navy outlines that break along the ice crystal facets (straight segmented edges), "
         "two-step cel shading in pale and mid blue, a white highlight line on each crystal plate, glowing white eyes and a blue core where present. Anime game style, transparent background, no white outline, no text.")
    L.append(f"#### `Enemies/boss_glacies_{part}.png`\n- 첨부: ① 지금 `Enemies/boss_glacies_{part}.png`\n```\n{p}\n```\n")

L.append("""
---
## 8. 그림에 기사 넷이 같이 나오는 것
#### `Backgrounds/cg_dream_promise.png` (꿈 · 약속 장면, 1920×1080 불투명)
- 첨부: ① 지금 `Backgrounds/cg_dream_promise.png` (구도) ② 새 `Characters/arthur_full_warrior.png` ③ 새 `arthur_full_guardian.png` ④ 새 `arthur_full_mage.png` ⑤ `arthur_full_priest.png`
- 6번 · 4번(뤼미에르)을 다 만든 뒤에
```
Same composition, camera and lighting as reference 1: the four heroes seen from behind in a snowy ice ruin, facing a giant shadowy crowned king, cold blue light. Redraw the four heroes so their hair, costume and props match references 2-5 exactly (Isa with the compass-and-chain shield on the left, Garen with the red muffler and greatsword, Lumiere in the closed purple-lined robe with the crystal staff, Selin in the white robe and green hooded cloak). Render the heroes in the same anime cel style as the references (own-color dark lines, two-step cel, rim light); the background may stay painterly. 1920x1080, no text.
```
#### `Quests/quest_raid_medium.png` · `quest_raid_hard.png` · `quest_raid_extreme.png`
- 첨부: ① 지금 그 의뢰 그림 ② 새 `Enemies/boss_glacies_body.png` (7번 뒤에)
```
Same scene, camera and lighting as reference 1. Redraw the ice dragon so its shape and rendering match reference 2: navy outlines breaking along the ice crystal facets, two-step cel shading in pale and mid blue, white highlight lines, glowing white eyes. Keep the cave background. 1920x1080, no text.
```

---
## 9. 원래 「선택」이던 사람 그림 (새 기준으로)
급하지 않아요. 만들면 바로 쓰여요.

""")
L.append(variant("Characters/npc_born_full_smile.png", "Characters/npc_born_full.png", "smile"))
L.append(variant("Characters/npc_born_bust_smile.png", "Characters/npc_born_bust.png", "smile"))
L.append(variant("Characters/npc_townsfolk_full_trouble.png", "Characters/npc_townsfolk_full.png", "trouble"))
L.append(variant("Characters/npc_townsfolk_bust_trouble.png", "Characters/npc_townsfolk_bust.png", "trouble"))
L.append("""
### 마을 사람 8명 얼굴 나누기
지금은 여덟이 모두 공용 「마을 사람」 그림에 색만 달라요. 한 사람마다 전신 · 반신 · 도트 3장. 받으면 `Town.cs`에서 그 사람 그림 키를 바꿔 연결할게요.
""")
TOWNS = [
 ("farmer","테오 (농부, 농가 길)","Teo, a weathered farmer in his fifties, sun-tanned, short greying brown hair, stubble, straw hat pushed back, rolled linen shirt, brown suspenders, mud on his boots, a hoe over one shoulder; friendly rural uncle, slightly tired"),
 ("guard","말로 (토벌대 신입, 옛 관문)","Malo, a young rookie gate-squad soldier about nineteen, neat short black hair, earnest round eyes, light leather armor with a small blue squad tabard, an oversized helmet held under his arm, short spear; polite and a little nervous"),
 ("innkeeper","베르타 (여관 주인)","Berta, a warm innkeeper woman in her late thirties, auburn hair in a loose low bun, freckles, rolled sleeves, wine-red bodice over a cream blouse, white apron, a tray with a mug; easygoing big-sister smile"),
 ("shopkeeper","니나 (보급소 점원)","Nina, a cheerful supply-depot clerk around twenty, short light-brown bob with a small hair clip, hazel eyes, teal work vest over a white shirt, a key ring with brass keys at her belt, holding a small locked supply box"),
 ("smith","그레그 (대장장이)","Greg, a stocky blacksmith in his forties, shaved head, thick dark beard, heavy brows, soot on his face, leather smithing apron over bare muscular arms with wrist wraps, a hammer in hand; curt and gruff"),
 ("hermit","로완 (산길 은둔자)","Rowan, an old mountain hermit in his seventies, long white hair and beard, thin and upright, layered grey-green wool cloak and scarf, a gnarled walking staff with a small lantern, a clay teapot at his belt; quiet and sharp-eyed"),
 ("scholar","엘리아스 (학자, 옛 성터)","Elias, an excitable young scholar in his mid twenties, messy dark-blond hair, round spectacles, ink-stained fingers, long brown coat with many pockets, a satchel of scrolls, holding an open notebook and a charcoal stick"),
 ("hunter","브람 (사냥꾼, 언덕)","Bram, a taciturn hunter in his thirties, shaggy dark hair, a scar on his cheek, fur-trimmed hooded brown jacket, a hand axe and coiled snare rope at his belt, a short bow on his back"),
]
for key, who, ident in TOWNS:
    L.append(f"\n#### {who}\n")
    for kind, size in [("full","FULL"),("bust","BUST")]:
        frame = FULL if kind == "full" else "Chest-up bust, square canvas 1200x1200, head and shoulders in the upper half, the same framing as the style reference."
        sref = "Characters/arthur_full_priest.png" if kind == "full" else "Characters/arthur_bust_priest.png"
        p = (f"Create a NEW townsperson character for a fantasy guild RPG dialogue screen: {ident}. "
             f"Front three-quarter standing pose looking at the viewer. Draw in exactly the style of the STYLE reference. {STYLE} {frame} {TAIL}")
        L.append(f"##### `Characters/npc_{key}_{kind}.png`\n- 첨부: ① 그림체 `{sref}` ② 마을 옷 분위기 `Characters/npc_townsfolk_{kind}.png` (얼굴은 따르지 않음)\n```\n{p}\n```\n")
    L.append(dots(key, who.split(' (')[0], "44px", "(바로 위에서 만든 전신)"))
L.append("\n---\n받은 뒤 할 일(제 쪽): 크기 맞춤 · 도트 시트 정리 · 초상 자르기 → 빌드 → `-town` · `-prologue` · `-counter` 자동 촬영으로 확인 → `에셋_목록.md` 상태를 「완료」로.\n")
open(OUT, "w", encoding="utf-8").write("".join(L))
