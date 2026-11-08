# -*- coding: utf-8 -*-
"""
v2 일러스트 프롬프트 생성기.
Docs/카드목록.md(84장)와 Docs/아트_바이블.md의 규칙으로 Docs/Art/v2_prompts.json과 Docs/Art/v2_card_prompts.md를 만든다.

    python Tools/ArtPipeline/generate_v2_prompts.py

카드 외의 에셋(아서 4인, 접수원, 적, 배경, UI)도 같은 JSON에 들어간다.
"""
import io
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CARD_LIST = os.path.join(ROOT, "Docs", "카드목록.md")
OUT_JSON = os.path.join(ROOT, "Docs", "Art", "v2_prompts.json")
OUT_MD = os.path.join(ROOT, "Docs", "Art", "v2_card_prompts.md")

BASE_STYLE = (
    "Japanese anime cel-shaded illustration, clean bold outlines colored in the darker tone of each area, "
    "two-step cel shading plus rim light, large expressive eyes with two highlights, adult 7-head proportions, "
    "saturated one or two signature colors over neutrals, metal painted in three flat steps with one white highlight. "
    "No photoreal oil texture, no 3D gloss, no rainbow gradients, no excessive exposure, no text, no watermark."
)

JOB = {
    "전사": dict(key="warrior", color="burnt orange #E0562F accents on steel", line="rough angular linework with sharp tapering strokes, hard-edged cel shadows"),
    "수호자": dict(key="guardian", color="navy blue #3E6FB5 accents with gold trim", line="heavy thick outlines, large simple shapes, broad single-mass shadows"),
    "마법사": dict(key="mage", color="violet #8A72C4 accents on black", line="thin flowing linework with strong width variation, one soft gradient layer over the cels for magic light"),
    "사제": dict(key="priest", color="mint green #6FC08A accents on white", line="round soft linework with no hard corners, slightly blurred watercolor-like shadow edges"),
    "공용": dict(key="none", color="stone grey with one glowing rune", line="round simple outlines"),
}

ELEMENT = {
    "화": dict(key="fire", color="#D9583B", fx="flames and embers", sigil="flame rune"),
    "빙": dict(key="ice", color="#4C9BD6", fx="frost and ice crystals", sigil="hexagonal ice crystal"),
    "풍": dict(key="wind", color="#4FA36B", fx="wind streaks and leaves", sigil="spiral"),
    "광": dict(key="light", color="#E3B53B", fx="golden light rays and feathers", sigil="halo"),
    "암": dict(key="dark", color="#8A72C4", fx="violet mist and butterflies", sigil="inverted star"),
}

CATEGORY_POSE = {
    "물리": "mid-swing melee strike toward the viewer's left, weapon blurred with motion",
    "마법": "casting with one hand forward, a glowing magic circle filling the frame behind",
    "지원": "raising a banner, horn, or open palm upward, allies implied off-frame",
    "방어": "bracing behind a raised shield or guard, feet planted",
    "치유": "both hands cupped, healing light flowing toward the viewer",
    "방해": "a sly sideways glance, chains, poison vials, or a hex sigil in hand",
}

RARITY_FX = {
    1: "almost no effects, simple backdrop",
    2: "subtle element effect, simple backdrop",
    3: "clear element effect around the weapon or hands",
    4: "element effect plus an animated backdrop with motion lines",
    5: "screen-filling element effect with gold sparkles, dramatic low angle",
}

# 시리즈 접두어 → 인물·소품 규칙
SERIES = {
    "제2형": ("a Round Table knight in full plate with a heraldic crest", "weapon of their legend"),
    "지원형": ("a court knight or noblewoman in light elegant gear", "banner, lute, or an outstretched hand"),
    "특이형": ("a legendary figure from outside Arthurian myth, reimagined as a guild adventurer", "their famous historical attribute"),
    "특수형": ("a mysterious hooded knight", "a sealed grimoire"),
    "제압형": ("an armored enforcer knight", "heavy chains wrapped around the arm"),
    "제어형": ("a calm tactician knight", "a conductor's rod and floating runes"),
    "복제형": ("a knight whose reflection moves on its own", "a cracked mirror shard"),
    "복원형": ("an ancient king restored to youth", "a worn crown and reforged blade"),
    "허무형": ("a knight consumed by a black void", "a dark rift splitting the backdrop"),
    "교련형": ("a drill instructor knight", "a training lance and whistle"),
    "외적형": ("a foreign warlord in exotic armor", "a curved saber and war paint"),
    "쟁배형": ("a crusading knight seeking the grail", "a chalice of light"),
    "주악형": ("a bard fairy knight", "a harp that scatters notes"),
    "요정": ("a small 3-head-tall fairy with translucent wings, cute and mischievous", "a tiny lantern or a flower"),
    "경비용": ("a round rock creature with one big eye and oversized fists (the game's golem enemy)", "a glowing rune on its belly"),
}

# 이름별 한 줄 브리프 (전설 속 모티프). 없는 이름은 시리즈 규칙만 쓴다.
MOTIF = {
    "마로스": "young squire with a wooden training sword and a red headband",
    "가헤리스": "Gawain's younger brother, twin blades, sun-gold hair",
    "펠리노어": "the hunter king, a hunting horn and a great boar-spear",
    "바그데마구스": "an old-fashioned knight with a tabard of blue and white checks",
    "칼로그레넌트": "a storyteller knight with a scroll tucked in his belt",
    "라모락": "a bold dual-wielding assassin-knight with a green scarf, rival of the party (same person as the enemy boss)",
    "흰 손의 이졸데": "a pale noblewoman with white gloves, silver hair, wistful",
    "비스클라브레": "a knight who turns into a wolf: wolf-fur cloak and amber eyes",
    "이테르": "a stern ranger with a long bow and a hawk",
    "디트리히": "a dragon-slaying hero with a fire-scarred shield",
    "마르크": "a bitter king in a dark cloak and iron crown",
    "크래키": "a charming vagabond knight with a crooked grin",
    "클레어": "a radiant priestess with a sun-disc staff",
    "이터널 플레임": "a knight whose armor is cracked and leaking fire",
    "오디세우스": "a cunning Greek wanderer with a bronze helm pushed back and a coil of rope",
    "기플레이스": "a brash young knight with a dented helm under his arm",
    "우서": "the old king restored: white beard, dragon-crested crown",
    "아이언사이드": "a towering knight in red iron armor with a tower shield",
    "브랑웬": "Isolde's loyal handmaiden with a potion bottle",
    "나제즈다": "a cool spear-wielding woman knight with a braid, rival of the party (same person as the enemy boss)",
    "브리센": "a wise old enchantress with a lantern",
    "로디네": "a protective lady knight with a crystal-blue pavise",
    "타퀸": "a cruel castellan knight with a spiked gauntlet",
    "퍼시벌": "the innocent grail knight, bright eyes, red tunic over mail",
    "올웬": "a lady whose steps leave frost flowers",
    "토르": "a hammer-wielding giant of a knight with a stormy beard",
    "로엔그린": "the swan knight: white armor and a swan-prow boat",
    "시그룬": "a valkyrie in winged helm with a frost spear",
    "고르네만트": "an elderly mentor knight with a cane-sword",
    "갈론": "a disgraced knight seeking redemption, torn green cloak",
    "케이": "the sharp-tongued seneschal with a whistle and a wooden lance",
    "보어스": "a burly middle-aged warrior with a two-handed axe and a scar, rival of the party (same person as the enemy boss)",
    "카도르": "a stout Cornish duke with a boar crest",
    "아그라베인": "Gawain's suspicious brother, narrow eyes, hooked dagger",
    "리넷": "a sharp-witted damsel with a riding crop",
    "에니드": "a patient lady knight with a lance and a horse-head shield",
    "에렉": "a knight who proves himself to his wife: rose-crested shield",
    "가네이다": "Merlin's sister, star-charts and an astrolabe",
    "버나드": "a wily baron with a ledger and poison rings",
    "디나단": "a joking knight with a jester's bell on his sword",
    "콜그레반스": "a knight of the storm with a lightning-split blade",
    "그로머 소머 조어": "a huge swamp knight with a club and a riddle",
    "텔라문트": "a scheming count with a hooked smile and a hawk",
    "나폴레옹": "a short commander in a bicorne hat, hand in coat, sabre",
    "오르트루트": "a dark sorceress-knight with raven feathers",
    "베일란": "a gentle lady with a healing spring and water lilies",
    "에베인": "the knight of the lion, a lion cub at his side",
    "베디비어": "the loyal marshal, one-handed, holding Excalibur's scabbard",
    "시아나": "a sun fairy with daisy petals for a skirt",
    "론팔": "a stern bishop-knight with a radiant mace",
    "잔 다르크": "the maiden in white armor with a banner, short hair",
    "고트프리트": "a crusader duke with a golden cross and black cape",
    "트리스트럼": "a melancholy harpist knight with a dark cloak",
    "블랑슈플뢰르": "a pale lady knight with white flowers in her hair",
    "엑터 드 마리스": "a lanky knight of the marsh with mud-streaked boots",
    "로웨나": "a Saxon princess with a chalice and a knife behind her back",
    "라그넬": "the loathly lady, veiled, with an owl",
    "멜레아간스": "a kidnapper knight in black with a cage key",
    "아킬레우스": "the Greek hero with a bronze spear and an ankle guard",
    "언실리 코트": "a court of dark fairies, one sitting on a thorn throne",
    "어부왕": "the wounded fisher king with a fishing rod and a grail glow",
    "금발의 이졸데": "a golden-haired queen with a love-potion vial",
    "히미코": "a Japanese shaman queen with a bronze mirror and hemp robe",
    "애스톨랫의 일레인": "a lily maiden drifting on a barge",
    "페어리즈": "a trio of tiny music fairies with instruments",
    "바게스트": "a black dog fairy with glowing eyes",
    "켈피": "a water-horse fairy with kelp mane",
    "루살리": "a river fairy with wet hair and a willow wreath",
    "길리 두": "a forest guardian fairy made of leaves and moss",
    "바반 시": "a seductive dark fairy with hooves hidden under a long dress",
    "실키": "a fiery housekeeper fairy with a broom of flame",
    "페그 파울러": "a swamp hag fairy with long green fingers",
    "브라우니": "a tiny helper fairy with a wooden spoon",
    "픽시": "a glowing pixie in a bell flower",
    "페리 댄서": "a shadow-dancing fairy with silk ribbons",
    "무리안": "a tin-mine fairy with a flickering lamp",
}


def parse_cards():
    cards = []
    with io.open(CARD_LIST, encoding="utf-8") as f:
        for line in f:
            m = re.match(r"\|\s*(\d+)\s*\|\s*(.+?)\s*\|\s*(.+?)\s*\|\s*(.)\s*\|\s*(\d)\s*\|\s*(\d)\s*\|\s*(.+?)\s*\|", line)
            if not m:
                continue
            cid, name, job, element, rarity, cost, category = m.groups()
            cards.append(dict(id=int(cid), name=name, job=job, element=element, rarity=int(rarity), cost=int(cost), category=category))
    return cards


def split_series(name):
    for prefix in SERIES:
        if name.startswith(prefix):
            rest = name[len(prefix):].strip()
            return prefix, rest
    return "제2형", name


def motif_for(person):
    for key, text in MOTIF.items():
        if key in person:
            return text
    return None


def card_prompt(card):
    series, person = split_series(card["name"])
    who, prop = SERIES[series]
    motif = motif_for(person)
    job = JOB.get(card["job"], JOB["공용"])
    el = ELEMENT[card["element"]]
    pose = CATEGORY_POSE.get(card["category"], CATEGORY_POSE["물리"])
    body = "full body floating" if series in ("요정", "경비용") else "upper body, face inside the top 45% of the frame"
    desc = motif or f"{who}, carrying {prop}"
    return (
        f"Card illustration for CHAIN KNIGHTS, 5:4 landscape, 800x632. {BASE_STYLE} "
        f"Subject: {desc}. {'' if motif is None else who + '. '}"
        f"Costume accent color: {job['color']}. Linework: {job['line']}. "
        f"Pose: {pose}. Framing: {body}. "
        f"Element {el['key']}: {el['fx']} in {el['color']}, backdrop a darker {el['color']} gradient with a faint {el['sigil']} motif, subject brighter than backdrop. "
        f"Rarity {card['rarity']} stars: {RARITY_FX[card['rarity']]}."
    )


def fixed_assets():
    arthurs = [
        ("warrior", "Garen, 18, broad-shouldered, auburn short hair brushing the eyes, amber-orange eyes, light plate breastplate with leather sleeves, a torn red scarf, a greatsword over the shoulder, fanged grin", JOB["전사"]),
        ("guardian", "Isa, 24, tallest and sturdiest, dark navy short hair tucked behind the left ear, steel-blue sharp eyes, full heavy plate with a tower shield bearing a compass-and-chain crest, short red-lined cape, calm faint smile", JOB["수호자"]),
        ("mage", "Lumiere, 21, slender, long black-violet wavy hair with one braid, amethyst eyes, off-shoulder black robe with violet lining, crystal-tipped staff, belt of potion vials, knowing smirk", JOB["마법사"]),
        ("priest", "Selin, 19, slim, golden mid-length hair tied with a small leaf, light green eyes, white monk robe with a green hooded cloak, a thick scripture book and a shoulder bag, bright open smile", JOB["사제"]),
    ]
    assets = []
    for key, desc, job in arthurs:
        for pose, size, suffix in (("full body standing, relaxed heroic pose, slight 3/4 turn toward the viewer's right", "1200x2000", "full"), ("bust from the chest up, facing the viewer", "1200x1200", "bust")):
            for expr, tag in (("neutral", "normal"), ("smiling wide", "smile"), ("troubled, furrowed brow", "trouble")):
                # 기본 표정은 접미사 없음 (코드가 Characters/arthur_full_{job}를 먼저 찾는다)
                file = f"Characters/arthur_{suffix}_{key}.png" if tag == "normal" else f"Characters/arthur_{suffix}_{key}_{tag}.png"
                assets.append(dict(
                    name=file, size=size,
                    prompt=f"Character sheet render for CHAIN KNIGHTS. {BASE_STYLE} {desc}. Expression: {expr}. {pose}. "
                           f"Linework: {job['line']}. Accent color: {job['color']}. Transparent background, 6px white sticker outline around the whole figure."))
        assets.append(dict(name=f"Arthurs/arthur_portrait_{key}.png", size="512x512",
                           prompt=f"Square portrait icon for CHAIN KNIGHTS, head and shoulders, centered. {BASE_STYLE} {desc}. Linework: {job['line']}. Transparent background, no white sticker outline, no frame."))
    clerk = "Marguerite, 23, grey-brown hair in an updo with a quill tucked in, grey-green eyes behind round glasses, guild uniform of a dark navy vest over a white shirt with brass buttons, arm sleeves, holding a stack of papers and a wax-seal stamp"
    for expr, tag in (("polite professional smile", "normal"), ("beaming, pushing up her glasses", "smile"), ("troubled, hiding half her face behind the papers", "trouble")):
        full = "Characters/npc_clerk_full.png" if tag == "normal" else f"Characters/npc_clerk_full_{tag}.png"
        assets.append(dict(name=full, size="1200x2000",
                           prompt=f"Character sheet render for CHAIN KNIGHTS. {BASE_STYLE} {clerk}. Expression: {expr}. Full body standing behind a guild counter implied off-frame, facing the viewer. Transparent background, 6px white sticker outline."))
        bust = "Characters/npc_clerk_bust.png" if tag == "normal" else f"Characters/npc_clerk_bust_{tag}.png"
        assets.append(dict(name=bust, size="1200x1200",
                           prompt=f"Bust render for CHAIN KNIGHTS. {BASE_STYLE} {clerk}. Expression: {expr}. Chest up, facing the viewer. Transparent background, 6px white sticker outline."))

    enemies = [
        ("Enemies/enemy_golem.png", "400x400", "A round rock creature, 3 heads tall, one big glowing eye, short legs, oversized stone fists, a single glowing rune on its belly. Light grey stone so the game can tint it per element. Round simple outlines, cute but punchy. Transparent background."),
        ("Enemies/enemy_knight_bors.png", "600x600", "Bors: a burly middle-aged warrior adventurer with a scar across the nose, two-handed axe, burnt-orange accents, no helmet (face visible). Rough angular linework. Full body, battle stance. Transparent background."),
        ("Enemies/enemy_knight_nadezhda.png", "600x600", "Nadezhda: a cool woman knight with a long braid, spear and round shield, ice-blue accents, no helmet. Angular linework. Full body, guard stance. Transparent background."),
        ("Enemies/enemy_knight_lamorak.png", "600x600", "Lamorak: a lean dual-dagger assassin-knight with a green scarf and a crooked smile, wind-green accents. Angular linework. Full body, low crouch. Transparent background."),
        ("Enemies/boss_glacies_body.png", "800x600", "Glacies, the frost dragon: body only (no claws or wings), facing left, ice-crystal scales, white glowing eyes, a blue core in the chest. Outlines break into straight crystalline segments. Cel shading. Transparent background."),
        ("Enemies/boss_glacies_claw.png", "400x300", "Glacies' ice claw only, a forearm ending in three crystal talons, matching the body's crystalline linework. Transparent background."),
        ("Enemies/boss_glacies_wing.png", "400x300", "Glacies' frost wing only, membrane of ice sheets between crystal spars, matching the body's linework. Transparent background."),
        ("Enemies/enemy_chiari_fairy.png", "300x300", "A tiny leaf fairy, 2.5 heads tall, holding a glowing seed, round soft outlines. Transparent background."),
        ("Enemies/enemy_gold_fairy.png", "300x300", "A tiny bell-shaped gold fairy with coin-purse wings, round soft outlines. Transparent background."),
    ]
    for name, size, desc in enemies:
        assets.append(dict(name=name, size=size, prompt=f"Enemy sprite for CHAIN KNIGHTS. {BASE_STYLE} {desc}"))

    backgrounds = [
        ("Backgrounds/bg_guild_desk.png", "1920x1080", "Anime background: an adventurer guild reception counter seen from the lobby, the desk occupying the left third, quest board with pinned papers, warm lamp light, evening. No characters, no text. Painterly anime background, slightly blurred for UI overlay."),
        ("Backgrounds/bg_result.png", "1920x1080", "Anime background: the guild hall at night, long table with mugs, fireplace glow on the right, empty. No characters, no text."),
    ]
    for name, size, desc in backgrounds:
        assets.append(dict(name=name, size=size, prompt=desc))

    ui = [
        ("Cards/card_frame_silver.png", "460x644", "Card frame only, portrait, transparent interior, slim silver rounded border with a top-left circular medal socket and a top-right COST plate socket, bottom 18% a dark number plate area. Flat, clean, no text."),
        ("Cards/card_frame_gold.png", "460x644", "Same card frame in warm gold."),
        ("Cards/card_frame_prism.png", "460x644", "Same card frame in white-gold with a faint prismatic sheen along the edges."),
        ("Icons/icon_kind_physical.png", "128x128", "Round medal icon, flat: a white sword glyph on a burnt-orange disc with a thin dark rim. No text."),
        ("Icons/icon_kind_magic.png", "128x128", "Round medal icon, flat: a white four-point star glyph on a violet disc."),
        ("Icons/icon_kind_heal.png", "128x128", "Round medal icon, flat: a white cross glyph on a green disc."),
        ("Icons/icon_kind_support.png", "128x128", "Round medal icon, flat: a white upward arrow glyph on a gold disc."),
        ("Icons/icon_kind_hinder.png", "128x128", "Round medal icon, flat: a white downward arrow glyph on a magenta disc."),
        ("Icons/icon_kind_defense.png", "128x128", "Round medal icon, flat: a white shield glyph on a blue disc."),
        ("UI/ui_cost_gem.png", "64x64", "A small faceted blue crystal gem, flat cel style, transparent background."),
        ("UI/ui_cost_gem_empty.png", "64x64", "The same gem, dark grey and unlit."),
        ("UI/ui_round_button_red.png", "256x256", "A round red game button with a dark rim and a soft top highlight, empty center for text, flat cel style."),
        ("UI/ui_round_button_blue.png", "256x256", "A round blue game button, same style."),
        ("UI/ui_element_wheel.png", "160x160", "A thin dark ring with five evenly spaced small circular sockets, no glyphs (the game draws them)."),
        ("UI/ui_medal.png", "128x128", "A round gold medallion rim with an empty dark center, flat cel style."),
        ("UI/ui_speech_bubble.png", "512x160", "A white rounded speech bubble with a small tail at the bottom-left, thin dark outline, 9-slice friendly straight edges."),
    ]
    for name, size, desc in ui:
        assets.append(dict(name=name, size=size, prompt=f"UI sprite for CHAIN KNIGHTS, transparent background outside the asset. {desc}"))
    return assets


def main():
    cards = parse_cards()
    card_assets = []
    rows = []
    for c in cards:
        series, person = split_series(c["name"])
        brief = motif_for(person) or SERIES[series][0]
        name = f"Cards/card_{c['id']}.png"
        card_assets.append(dict(name=name, size="800x632", card=c["id"], prompt=card_prompt(c)))
        rows.append(f"| {c['id']} | {c['name']} | {c['job']} | {c['element']} | {'★' * c['rarity']} | {c['category']} | {brief} |")

    data = dict(
        version=2,
        style=BASE_STYLE,
        source="Tools/ArtPipeline/generate_v2_prompts.py",
        assets=fixed_assets() + card_assets,
    )
    os.makedirs(os.path.dirname(OUT_JSON), exist_ok=True)
    with io.open(OUT_JSON, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)

    with io.open(OUT_MD, "w", encoding="utf-8") as f:
        f.write("# v2 카드 일러스트 브리프 (84장)\n\n")
        f.write("> `Tools/ArtPipeline/generate_v2_prompts.py`가 만든다. 직접 고치지 말고 스크립트의 MOTIF를 고친다. 전체 프롬프트는 `v2_prompts.json`.\n")
        f.write("> 파일 이름은 `Assets/Resources/Art/Cards/card_{번호}.png` (800×632). 코드가 번호 그림을 먼저 찾는다.\n\n")
        f.write("| 번호 | 이름 | 직업 | 속성 | ★ | 분류 | 인물 브리프 |\n|---|---|---|---|---|---|---|\n")
        f.write("\n".join(rows) + "\n")
    print(f"cards: {len(cards)}, assets: {len(data['assets'])}")
    print(os.path.relpath(OUT_JSON, ROOT).encode("ascii","replace").decode())
    print(os.path.relpath(OUT_MD, ROOT).encode("ascii","replace").decode())


if __name__ == "__main__":
    sys.exit(main())
