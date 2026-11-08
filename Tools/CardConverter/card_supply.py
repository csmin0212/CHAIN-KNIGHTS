"""길드 보급품 카드 이름과 그림 주제 (2026-11-08, 원작 카드 이름을 걷어 내고 보급품으로).

카드 한 장 = 길드가 모험가에게 내주는 보급품 하나. 직업은 그 물건을 제대로 쓰는 사람(각성), 속성은 이름의 수식어.
직업별 물건: 전사 = 검 · 도끼, 수호자 = 철퇴 · 창 · 방패, 마법사 = 두루마리 · 마도서 · 지팡이 · 마력석, 사제 = 종 · 향로 · 물약 · 나팔.
분류별 물건: 지원 = 숫돌 · 깃발 · 나팔 · 마력석, 방어 = 방패 · 망토 · 결계석, 치유 = 물약 · 붕대 · 성수, 방해 = 연막 · 사슬 · 저주 인형 · 독.

이 표가 바뀌면:
  python Tools/CardConverter/card_supply.py   → card_names_ko.csv · strings.en.json의 card.name.* · Docs/에셋_카드_보급품.md
  python Tools/CardConverter/convert_cards.py → CardCatalog.Generated.cs · Docs/카드목록.md
"""
import csv
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

# 번호, 한국어 이름, 영어 이름, 그림 주제 (영어, 공통 스타일 뒤에 붙는다)
CARDS = [
    # ── 화 ──
    (1, "불꽃 숫돌", "Ember Whetstone", "a palm-sized whetstone with glowing orange cracks, sparks flying off a sword edge being sharpened on it"),
    (3, "열화 대검", "Blazing Greatsword", "a heavy two-handed greatsword with a blade glowing red-hot along its edge, wrapped leather grip"),
    (7, "불꽃 철퇴", "Flame Mace", "a flanged iron mace whose head is wreathed in small flames, studded leather handle"),
    (11, "불씨 장검", "Cinder Longsword", "a plain soldier's longsword with ember-like sparks drifting from the fuller"),
    (14, "출정의 나팔", "Horn of Sortie", "a brass war horn with a red tassel and the guild compass engraved on the bell, warm firelight"),
    (16, "화염 두루마리", "Fire Scroll", "a half-unrolled parchment scroll with a burning rune circle rising off the page"),
    (19, "작열 마도서", "Scorching Grimoire", "a thick red leather grimoire lying open, pages curling with flame, molten gold clasps"),
    (21, "화염 도끼", "Flame Axe", "a broad bearded battle axe with a fire-etched blade, heat haze around the edge"),
    (25, "광전사의 술", "Berserker's Draught", "a stoppered clay flask of bubbling crimson liquid with a skull-and-flame wax seal"),
    (28, "매캐한 연막탄", "Soot Bomb", "a round clay smoke bomb with a lit fuse, thick black-orange smoke curling out"),
    (31, "용암 망치", "Magma Hammer", "a massive warhammer whose head is cracked basalt with glowing magma veins"),
    (33, "업화의 인장", "Seal of Hellfire", "an iron signet seal pressing a burning sigil into red wax, embers swirling, ornate gold rim"),
    (35, "태양 군기", "Banner of the Sun", "a tall war banner with a golden sun on deep red cloth, fluttering in rising heat, radiant rays"),
    (37, "영겁의 염검", "Everflame Blade", "a legendary sword made of living flame floating upright over an obsidian pedestal, fire storm behind"),
    # ── 빙 ──
    (39, "서리 방패", "Frost Buckler", "a small round buckler rimmed with frost, pale blue enamel boss with a snowflake emblem"),
    (41, "서리 창", "Frost Spear", "a soldier's spear with an icy blue spearhead and frost creeping down the shaft"),
    (45, "빙창 두루마리", "Ice Lance Scroll", "an unrolled scroll from which a long shard of ice is shooting out, cold mist"),
    (49, "얼음 결계석", "Ice Ward Stone", "a hexagonal crystal ward stone on a small stand, projecting a faint translucent ice dome"),
    (51, "서리 종", "Frost Bell", "a silver hand bell coated in frost, its ring visible as rings of snowflakes"),
    (55, "서리 장검", "Frost Longsword", "a straight longsword with a pale steel blade breathing cold vapor, blue cloth on the hilt"),
    (58, "눈보라 지팡이", "Blizzard Wand", "a short white-wood wand topped with a swirling snow crystal"),
    (61, "빙벽 대방패", "Glacier Tower Shield", "a tall tower shield made of steel and thick glacier ice, rivets frosted over"),
    (64, "결빙 망토", "Rime Cloak", "a hooded traveling cloak stiff with glittering rime, hung on a wooden peg, faint magic runes on the hem"),
    (67, "빙결 마도서", "Frozen Grimoire", "a blue grimoire sealed in clear ice, glowing runes visible through the ice"),
    (69, "빙룡의 송곳니", "Frost Wyrm Fang", "a sword forged from a huge curved dragon fang of blue ice, raid trophy, cold aura"),
    (71, "서리 건틀릿", "Frost Gauntlets", "a pair of heavy plate gauntlets with frost-blue knuckle plates, cold mist rising"),
    (73, "빙하의 성배", "Grail of the Glacier", "a crystal chalice of glacier ice brimming with shining holy light, frost lace on a gold stand"),
    (75, "빙룡 비늘 방패", "Wyrmscale Shield", "a kite shield covered in overlapping pale blue dragon scales, raid trophy, snow swirling"),
    # ── 풍 ──
    (77, "바람 마력석", "Wind Mana Stone", "a green mana crystal with a tiny whirlwind trapped inside, floating leaves"),
    (79, "순풍 피리", "Tailwind Flute", "a wooden transverse flute with green ribbons, visible wind currents flowing from it"),
    (81, "질풍 쌍검", "Gale Twinblades", "a pair of slim curved short swords crossed, green wind slashes trailing them"),
    (84, "돌풍 두루마리", "Gust Scroll", "a scroll blown open by a strong gust, papers and leaves whirling out of it"),
    (87, "질풍 미늘창", "Gale Halberd", "a halberd with a crescent axe blade, green wind spiraling around the head"),
    (91, "폭풍 대검", "Storm Greatsword", "a broad greatsword with a jagged lightning-streaked blade, storm clouds behind"),
    (95, "회오리 지팡이", "Whirlwind Staff", "a tall gnarled staff whose top holds a small spinning tornado"),
    (99, "천공의 창", "Skypiercer Spear", "a long winged spear pointing skyward, feathers and wind rings around the tip"),
    (101, "폭풍 마력핵", "Storm Core", "a fist-sized orb of compressed storm with green lightning, held in a brass cage"),
    (103, "병 속의 실프", "Bottled Sylph", "a corked glass bottle holding a tiny glowing wind spirit made of swirling green light"),
    (106, "모래바람 주머니", "Sandstorm Pouch", "an open leather pouch spilling a stream of whirling sand and grit"),
    (109, "뇌명의 종", "Thunder Bell", "a bronze temple bell crackling with green-white lightning, sound waves visible"),
    (111, "천풍검", "Heavenwind Sword", "a legendary white-silver sword floating amid a cyclone of feathers and green wind, radiant"),
    (113, "대폭풍 마도서", "Tempest Codex", "a huge ancient codex flying open in the eye of a hurricane, pages whirling around it"),
    (216, "순풍의 기사검", "Windward Knightblade", "an elegant knight's sword with a green-enameled crossguard, a ribbon of wind wrapped around the blade"),
    (239, "요정의 손도끼", "Fae-forged Axe", "a small elegant hand axe with leaf-shaped blade and tiny fairy sparkles, green wind"),
    # ── 광 ──
    (115, "은빛 장검", "Silver Longsword", "a polished silver longsword catching a bright beam of light"),
    (118, "빛의 종", "Bell of Light", "a small golden hand bell glowing with soft white light"),
    (121, "성광 철퇴", "Radiant Mace", "a white-gold mace with a sunburst head shining brightly"),
    (125, "물약 상자", "Potion Crate", "an open wooden supply crate full of red and gold healing potions, guild compass stamped on the side"),
    (129, "재생의 붕대", "Mending Bandage", "a roll of white bandage glowing with golden runes, sprigs of herb tucked in"),
    (131, "회복 물약", "Healing Potion", "a round glass flask of glowing golden-red healing potion with a cork and a guild tag"),
    (134, "성수 병", "Holy Water", "a slender crystal vial of shimmering holy water with a silver cap shaped like a star"),
    (137, "생명의 향로", "Censer of Life", "a swinging golden censer releasing glowing green-gold smoke shaped like leaves"),
    (139, "성광 대검", "Radiant Greatsword", "a large greatsword with a blade of white light and gold fittings"),
    (141, "광휘 마도서", "Grimoire of Radiance", "an ivory-bound grimoire open with a halo of light rising from its pages"),
    (145, "여신의 눈물", "Goddess's Tear", "a single teardrop-shaped jewel of liquid light resting on a white silk cushion, radiant"),
    (147, "심판의 철퇴", "Mace of Judgment", "a towering legendary warhammer of white gold, a column of judgment light behind it"),
    (231, "요정 은검", "Fae Silver Sword", "a slender silver rapier with a flower-shaped guard, sparkling fairy dust"),
    (241, "요정의 꽃꿀", "Fairy Nectar", "a tiny honey jar of glowing golden nectar with a flower lid, butterflies of light"),
    # ── 암 ──
    (149, "그림자 종", "Shadow Bell", "a black iron bell oozing purple shadow, its tongue made of dark smoke"),
    (152, "흑철 창", "Blackiron Spear", "a heavy spear of black iron with violet runes along the head"),
    (155, "그림자 단검", "Shadow Dagger", "a curved dagger whose blade fades into purple shadow"),
    (158, "저주의 묵주", "Cursed Rosary", "a rosary of black beads with a cracked violet gem, dark wisps"),
    (161, "망령의 등불", "Wraith Lantern", "an old iron lantern holding a ghostly violet flame with faint faces in the smoke"),
    (165, "부식 사슬", "Corroding Chain", "a coil of heavy chain dripping dark violet corrosion"),
    (168, "저주 인형", "Hex Doll", "a stitched cloth doll pinned with silver needles, purple curse glow"),
    (171, "실신의 곤봉", "Stunning Cudgel", "a heavy knotted cudgel with dark iron studs, stars of impact around it"),
    (173, "악몽의 가루", "Nightmare Dust", "an open velvet sack spilling glittering purple sleep dust shaped like small moths"),
    (175, "흑요석 대검", "Obsidian Greatsword", "a greatsword of glossy black obsidian with violet edges"),
    (177, "맹독 병", "Venom Vial", "a skull-shaped glass vial of bubbling green-purple poison"),
    (179, "심연의 파쇄추", "Abyssal Maul", "a legendary maul of black stone with a glowing violet abyss in its cracks"),
    (181, "월식 마도서", "Eclipse Codex", "a legendary black codex with an eclipsed sun on the cover, corona of violet light"),
    (233, "통곡의 마도서", "Wailing Grimoire", "a grimoire bound in pale grey leather with wailing violet spirits spiraling from the pages"),
    (243, "밤나비 망토", "Mothwing Cloak", "a dark velvet cloak patterned like moth wings, faint violet glow"),
    # ── 화 (요정) ──
    (225, "도깨비불 등불", "Will-o'-Wisp Lantern", "a crooked lantern holding a dancing blue-orange wisp of fire"),
    (235, "피를 마시는 검", "Bloodsipper Blade", "a legendary crimson sword with a channel of glowing blood-red light, rose petals and embers"),
    (245, "반딧불 향로", "Firefly Censer", "a small brass censer with fireflies of warm orange light drifting out"),
    # ── 빙 (요정 · 그 밖) ──
    (185, "만년설 지팡이", "Everfrost Staff", "a legendary staff of white ice with a snowflake crown, aurora behind it"),
    (219, "얼음꽃 약초", "Frostbloom Herbs", "a bundle of pale blue frost flowers tied with string, glittering"),
    (227, "호수 요정의 창", "Lakesprite Spear", "a legendary spear of flowing water frozen mid-splash, droplets and mist, lake behind"),
    (237, "늪요정의 수정구", "Bog Crystal Ball", "a misty crystal ball on a twisted root stand, swirling teal fog inside"),
    # ── 풍 (요정) ──
    (229, "요정 춤 악보", "Fairy Dance Score", "a sheet of music floating in the air with glowing green notes and petals dancing around it"),
    # ── 공용 ──
    (221, "구골 핵 (화)", "Golem Core (Fire)", "a fist-sized round stone core with a glowing orange eye-like gem, chipped golem stone around it"),
    (222, "구골 핵 (빙)", "Golem Core (Ice)", "a fist-sized round stone core with a glowing pale blue eye-like gem, frosty chipped golem stone around it"),
    (223, "구골 핵 (풍)", "Golem Core (Wind)", "a fist-sized round stone core with a glowing green eye-like gem, mossy chipped golem stone around it"),
]

TIER = {
    1: "standard guild issue item, sturdy and plain, a small parchment supply tag tied on with string bearing a navy wax compass stamp, resting on a wooden supply crate, soft workshop light",
    2: "standard guild issue item, well-made, a small parchment supply tag with a navy wax compass stamp, resting on a wooden supply crate, soft workshop light",
    3: "fine crafted item with tasteful decoration, gentle magical glow in its element color, simple dark backdrop tinted with the element color",
    4: "heroic item with ornate gold filigree, strong element aura and floating particles, dramatic rim light, backdrop of swirling element energy",
    5: "legendary relic, radiant and awe-inspiring, floating slightly above a stone pedestal, intense element storm and light rays behind it",
}

STYLE = ("painterly fantasy game item illustration, a single object as the hero subject, no people, no hands, no characters, "
         "rich lighting and texture, slightly angled three-quarter view, subject centered a little above the middle and filling about 70% of the frame, "
         "keep the bottom fifth calm and simple (a name plate covers it), landscape 5:4, no text, no letters, no watermark, no frame")


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    catalog = {}
    for line in open(ROOT / "Docs" / "카드목록.md", encoding="utf-8"):
        m = re.match(r"\| (\d+) \|", line)
        if m:
            c = [x.strip() for x in line.strip().strip("|").split("|")]
            catalog[int(c[0])] = {"old": c[1], "job": c[2], "element": c[3], "rarity": int(c[4]), "cost": c[5], "category": c[6],
                                  "source": c[7], "normal": c[8].replace("<br>", " / "), "awakened": c[9].replace("<br>", " / ")}
    ids = [c[0] for c in CARDS]
    names = [c[1] for c in CARDS]
    assert len(ids) == len(set(ids)) == 84, "84장, 번호 겹침 없이"
    assert set(ids) == set(catalog), "카드목록과 번호가 같아야 한다: " + str(set(ids) ^ set(catalog))
    assert len(names) == len(set(names)), "한국어 이름이 겹친다 (덱 같은 카드 검사가 이름으로 한다)"
    assert len({c[2] for c in CARDS}) == 84, "영어 이름이 겹친다"
    long = [n for n in names if len(n) > 8]
    assert not long, "8글자 넘는 이름: " + ", ".join(long)

    # 1) 한국어 이름 CSV (변환기 입력)
    with open(ROOT / "Tools" / "CardConverter" / "card_names_ko.csv", "w", encoding="utf-8", newline="") as fp:
        w = csv.writer(fp)
        w.writerow(["no", "name_ko"])
        for i, ko, en, _ in sorted(CARDS):
            w.writerow([i, ko])

    # 2) 영어 이름 (문자열 표의 card.name.* 값만 바꾼다)
    path = ROOT / "Assets" / "Resources" / "Text" / "strings.en.json"
    text = open(path, encoding="utf-8").read()
    for i, ko, en, _ in CARDS:
        key = '"card.name.%d": ' % i
        assert text.count(key) == 1, key
        text = re.sub(r'("card\.name\.%d": )"(?:[^"\\]|\\.)*"' % i, lambda m: m.group(1) + json.dumps(en), text)
    json.loads(text)
    open(path, "w", encoding="utf-8").write(text)

    # 3) 그림 요청 문서
    order = ["화", "빙", "풍", "광", "암", "공용"]
    out = ["# 카드 일러스트 — 길드 보급품 84장", "",
           "> 2026-11-08. 원작 카드 이름과 인물 그림을 걷어 내고, 카드 한 장을 **길드가 모험가에게 내주는 보급품 하나**로 바꾼다.",
           "> 효과 · 수치 · 직업 · 속성 · 코스트 · 등급은 그대로다. 이름과 그림만 바뀐다. 이 문서는 `Tools/CardConverter/card_supply.py`가 만든다.", "",
           "## 1. 규칙", "",
           "- **한 장 = 물건 하나.** 사람 · 손 · 얼굴 없이 물건만 크게. 체인 나이츠의 네 영웅은 마을 · 출격 준비 · 전투에서 이미 크게 나오니, 카드는 물건으로 갈라 둔다.",
           "- **직업 = 그 물건을 제대로 쓰는 사람** (그 직업이 내면 각성): 전사 = 검 · 도끼, 수호자 = 철퇴 · 창 · 방패, 마법사 = 두루마리 · 마도서 · 지팡이 · 마력석, 사제 = 종 · 향로 · 물약 · 나팔.",
           "- **속성 = 색과 기운**: 화 = 주황 불꽃 · 불씨, 빙 = 옅은 하늘 · 서리, 풍 = 초록 바람 · 잎, 광 = 흰 금빛, 암 = 보라 그림자.",
           "- **등급 = 꾸밈의 정도**: ★1~2 길드 보급 기본품(나무 보급 상자 위, 남색 밀랍 나침반 도장이 찍힌 꼬리표) · ★3 공들인 물건, 속성 빛 · ★4 금 장식, 강한 기운 · ★5 전설의 물건, 받침대 위에 떠 있다.",
           "- **크기**: 800×632 (가로 5:4) PNG. 물건은 가운데보다 조금 위, 화면의 70%. **아래 1/5은 단순하게** (카드 이름판이 덮는다).",
           "- 파일: `Assets/Resources/Art/Cards/card_{번호}.png` 를 같은 이름으로 덮어쓴다. 원본은 `Docs/Art/Cards_raw/`에 둔다.", "",
           "## 2. 공통 스타일 (매번 맨 앞에)", "", "```", STYLE, "```", "",
           "등급 문장 (공통 스타일 뒤, 물건 문장 앞에):", ""]
    for r in range(1, 6):
        out.append("- ★%d: `%s`" % (r, TIER[r]))
    out += ["", "같은 결로 뽑는 요령: ★1~2 스타터 한 장(1번 「불꽃 숫돌」)을 먼저 뽑고, 마음에 드는 것을 참고 이미지로 붙여 나머지를 뽑는다. 등급이 오를수록 같은 상자 · 꼬리표 대신 빛과 받침대로 바뀐다.", "",
            "## 3. 84장", ""]
    by_element = {}
    for i, ko, en, subject in CARDS:
        by_element.setdefault(catalog[i]["element"], []).append((i, ko, en, subject))
    count = 0
    for el in order:
        rows = sorted(by_element.get(el, []), key=lambda r: (catalog[r[0]]["rarity"], r[0]))
        if not rows:
            continue
        out += ["### %s (%d장)" % (el, len(rows)), "",
                "| 번호 | 새 이름 | English | ★ | 직업 · 분류 | 효과 (통상 / 각성) | 예전 이름 | 그림 주제 (등급 문장 뒤에) | 상태 |",
                "|---:|---|---|:-:|---|---|---|---|---|"]
        for i, ko, en, subject in rows:
            c = catalog[i]
            out.append("| %d | **%s** | %s | %d | %s · %s | %s / %s | %s | `%s` | 필요 |" % (
                i, ko, en, c["rarity"], c["job"], c["category"], c["normal"], c["awakened"], c["old"], subject))
            count += 1
        out.append("")
    out += ["**합계 %d장.** 등급별: ★1 %d · ★2 %d · ★3 %d · ★4 %d · ★5 %d." % (
        count, *[sum(1 for c in catalog.values() if c["rarity"] == r) for r in range(1, 6)]), ""]
    open(ROOT / "Docs" / "에셋_카드_보급품.md", "w", encoding="utf-8").write("\n".join(out))
    print("ok", count)


if __name__ == "__main__":
    main()
