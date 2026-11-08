"""광장 · 마을 도트 에셋 받기 도구 (Docs/에셋_광장_HD2D.md 5절).

무료 AI로 뽑은 원본을 Docs/Art/Town_raw/ 에 아무 이름으로 넣고 실행하면,
문서 표의 도트 크기 · 2절 팔레트에 맞춰 Assets/Resources/Art/Town/ 으로 내보내고 확인 화면을 만든다.

    python Tools/ArtPipeline/town_intake.py                    # Town_raw 에서 새로 들어온 원본만
    python Tools/ArtPipeline/town_intake.py 원본.png --as 4     # 표 번호나 에셋 이름으로 지정
    python Tools/ArtPipeline/town_intake.py --check            # 확인 화면 · 모음만 다시

(같은 폴더의 pixelize_town.py 는 첫 묶음(길드 홀 · 돌바닥)을 town_pilot_delivery.json 목록대로 내보내는 도구다.
그 목록에 적힌 원본은 여기서 건드리지 않는다.)

하는 일: 투명 배경은 그대로 · 마젠타 단색 배경만 지운다 (흰색은 안 지운다) · 그림이 차지한 영역을 표의 크기로
줄인다 (칸마다 가장 많이 나온 색) · 팔레트로 색을 맞춘다 · 반투명 · 티끌 픽셀을 없앤다 · 바닥 타일의 이음매를 잰다.
못 하는 일: 시점 · 문 크기 · 들쭉날쭉한 원본 도트는 고치지 못한다. 확인 화면을 보고 다시 뽑는다.
"""
import argparse
import json
import os
import re
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SPEC = os.path.join(ROOT, "Docs", "에셋_광장_HD2D.md")
RAW_DIR = os.path.join(ROOT, "Docs", "Art", "Town_raw")
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Town")
PREVIEW_DIR = os.path.join(ROOT, "Docs", "Art", "TownPreviews")
PILOT = os.path.join(ROOT, "Docs", "Art", "town_pilot_delivery.json")
LOBBY_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Lobby")
FONT = os.path.join(ROOT, "Assets", "Resources", "Fonts", "Pretendard-Medium.ttf")

SCALE = 3  # 게임 화면에서 도트 1칸 = 3px
VIEW = (640, 360)  # 한 화면에 보이는 도트 칸 수

# 4절 표. kind: sprite(영역을 잘라 바닥 중앙에 맞춤) · tile(통째로, 상하좌우 이음매) · strip(통째로, 좌우 이음매)
# ko: 원본 파일 이름에 한글을 쓸 때 찾을 말
ASSETS = [
    (1, "bld_guild_hall", 320, 256, "sprite", "", "길드"),
    (2, "ground_cobble", 64, 64, "tile", "xy", "돌바닥"),
    (3, "decal_compass", 192, 112, "sprite", "", "나침반"),
    (4, "prop_lamppost", 16, 80, "sprite", "", "가로등"),
    (5, "bld_inn", 224, 208, "sprite", "", "여관"),
    (6, "bld_supply", 192, 176, "sprite", "", "보급소"),
    (7, "prop_stall_red", 64, 64, "sprite", "", "노점빨강"),
    (7, "prop_stall_blue", 64, 64, "sprite", "", "노점파랑"),
    (7, "prop_stall_green", 64, 64, "sprite", "", "노점초록"),
    (8, "prop_tree_round", 96, 128, "sprite", "", "둥근나무"),
    (9, "prop_bench", 48, 32, "sprite", "", "벤치"),
    (9, "prop_flowerpot", 16, 24, "sprite", "", "화분"),
    (9, "prop_barrel", 16, 24, "sprite", "", "통"),
    (9, "prop_crate", 16, 16, "sprite", "", "상자"),
    (10, "prop_well", 64, 64, "sprite", "", "우물"),
    (11, "bld_house_a", 160, 160, "sprite", "", "집a"),
    (11, "bld_house_b", 160, 160, "sprite", "", "집b"),
    (11, "bld_house_c", 160, 160, "sprite", "", "집c"),
    (12, "bld_smithy", 192, 176, "sprite", "", "대장간"),
    (13, "bld_gate", 256, 192, "sprite", "", "성문"),
    (14, "ground_dirt", 64, 64, "tile", "xy", "흙길"),
    (14, "ground_grass", 64, 64, "tile", "xy", "풀밭"),
    (14, "ground_grass_flowers", 64, 64, "tile", "xy", "꽃밭"),
    (15, "prop_stairs", 64, 32, "sprite", "", "돌계단"),
    (15, "prop_wall_low", 64, 24, "strip", "x", "돌담"),
    (16, "prop_bush", 32, 32, "sprite", "", "덤불"),
    (16, "prop_tree_small", 64, 96, "sprite", "", "작은나무"),
    (17, "prop_fence", 48, 24, "strip", "x", "울타리"),
    (17, "prop_signpost", 24, 40, "sprite", "", "표지판"),
    (17, "prop_banner_pole", 16, 80, "sprite", "", "깃발"),
    (18, "prop_quest_board", 64, 64, "sprite", "", "게시판"),
    (19, "prop_fountain", 96, 80, "sprite", "", "분수"),
    (20, "in_floor_wood", 64, 64, "tile", "xy", "마루"),
    (20, "in_floor_stone", 64, 64, "tile", "xy", "실내돌"),
    (20, "in_carpet", 96, 64, "sprite", "", "카펫"),
    (21, "in_wall_back", 256, 96, "strip", "x", "뒷벽"),
    (22, "in_desk", 128, 64, "sprite", "", "접수대"),
    (23, "in_board", 96, 64, "sprite", "", "벽게시판"),
    (23, "in_bookshelf", 64, 80, "sprite", "", "책장"),
    (23, "in_fireplace", 80, 80, "sprite", "", "벽난로"),
    (24, "in_table", 64, 48, "sprite", "", "탁자"),
    (24, "in_chair", 16, 24, "sprite", "", "의자"),
    (24, "in_stairs", 64, 80, "sprite", "", "실내계단"),
    (24, "in_plant", 16, 32, "sprite", "", "실내화분"),
    (24, "in_chandelier", 64, 48, "sprite", "", "샹들리에"),
    (25, "ground_meadow", 64, 64, "tile", "xy", "들판"),
    (25, "field_rock", 64, 48, "sprite", "", "바위"),
    (25, "field_golem_statue", 64, 96, "sprite", "", "동상"),
    (26, "field_tree_tall", 128, 160, "sprite", "", "큰나무"),
    (26, "field_bridge", 96, 48, "sprite", "", "다리"),
    # 4-5절 사람 걷기 · 달리기 시트: 원본은 3열(왼발 · 서기 · 오른발) × 4행(아래 · 왼쪽 · 오른쪽 · 위) 격자
    (27, "char_warrior_walk", 128, 192, "sheet", "", "전사걷기"),
    (27, "char_warrior_run", 128, 192, "sheet", "", "전사달리기"),
    (28, "char_guardian_walk", 128, 192, "sheet", "", "수호자걷기"),
    (28, "char_guardian_run", 128, 192, "sheet", "", "수호자달리기"),
    (29, "char_mage_walk", 128, 192, "sheet", "", "마법사걷기"),
    (29, "char_mage_run", 128, 192, "sheet", "", "마법사달리기"),
    (30, "char_priest_walk", 128, 192, "sheet", "", "사제걷기"),
    (30, "char_priest_run", 128, 192, "sheet", "", "사제달리기"),
    (31, "prop_wall_plain", 64, 88, "strip", "x", "무창성벽"),
    (32, "ground_sand", 64, 64, "tile", "xy", "해안모래"),
    (32, "ground_shore", 64, 64, "tile", "xy", "해안물가"),
    (32, "ground_plank", 64, 64, "tile", "xy", "해안판자"),
]
SHEET_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Lobby")


def sheet_target(name):
    """char_warrior_walk → lobby_sprite_warrior.png, char_warrior_run → lobby_sprite_warrior_run.png"""
    _, job, kind = name.split("_")
    return "lobby_sprite_%s%s.png" % (job, "_run" if kind == "run" else "")
BY_NAME = {a[1]: a for a in ASSETS}


# ---------- 색 ----------

def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def load_palette():
    """문서 2절 표에서 팔레트를 읽는다 (색을 바꾸면 문서만 고치면 된다)."""
    with open(SPEC, encoding="utf-8") as fp:
        text = fp.read()
    section = text.split("## 2.")[1].split("## 3.")[0]
    return list(dict.fromkeys(re.findall(r"#([0-9A-Fa-f]{6})", section)))


def to_oklab(rgb):
    """rgb: (..., 3) 0~255 → OKLab. 사람 눈에 가까운 색 거리를 재려고 쓴다."""
    c = rgb.astype(np.float64) / 255.0
    c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    l = 0.4122214708 * c[..., 0] + 0.5363325363 * c[..., 1] + 0.0514459929 * c[..., 2]
    m = 0.2119034982 * c[..., 0] + 0.6806995451 * c[..., 1] + 0.1073969566 * c[..., 2]
    s = 0.0883024619 * c[..., 0] + 0.2817188376 * c[..., 1] + 0.6299787005 * c[..., 2]
    l, m, s = np.cbrt(l), np.cbrt(m), np.cbrt(s)
    return np.stack([
        0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
        1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
        0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s,
    ], axis=-1)


PAL_RGB = np.array([hex_rgb(h) for h in load_palette()], dtype=np.uint8)
PAL_LAB = to_oklab(PAL_RGB)


def nearest_palette(rgb):
    """(N, 3) → 팔레트 번호 (N,)"""
    lab = to_oklab(rgb)
    out = np.empty(len(rgb), dtype=np.int32)
    step = 262144
    for i in range(0, len(rgb), step):
        d = ((lab[i:i + step, None, :] - PAL_LAB[None, :, :]) ** 2).sum(-1)
        out[i:i + step] = d.argmin(1)
    return out


# ---------- 배경 ----------

def background_mask(img, mode):
    """True = 배경 (투명으로 만들 픽셀). 쓴 방식을 함께 돌려준다."""
    a = img[..., 3]
    rgb = img[..., :3].astype(np.int32)
    if mode in ("auto", "alpha") and (a < 250).mean() > 0.01:
        return a < 128, "투명"
    # 마젠타: 빨강과 파랑이 둘 다 높고 초록이 낮은 색. 가장자리에 섞인 분홍 번짐도 같이 지운다.
    # (팔레트의 분홍 꽃 #F2B6C6 · #C86A9A 는 이 값이 16 · 48 이라 남는다)
    magenta = (np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1]) > 90
    if mode in ("auto", "magenta") and magenta.mean() > 0.02:
        return magenta | (a < 128), "마젠타"
    if mode == "corner":
        return flood_from_border(rgb) | (a < 128), "가장자리 채우기"
    return a < 128, "없음"


def flood_from_border(rgb, tol=24):
    """가장자리에서 이어진, 모서리 색과 비슷한 영역만 배경으로 본다 (떨어진 안쪽 흰 벽은 남는다)."""
    h, w = rgb.shape[:2]
    ref = np.median(np.array([rgb[0, 0], rgb[0, -1], rgb[-1, 0], rgb[-1, -1]]), axis=0)
    close = np.abs(rgb - ref).max(-1) <= tol
    seen = np.zeros((h, w), bool)
    stack = [(y, x) for x in range(w) for y in (0, h - 1)] + [(y, x) for y in range(h) for x in (0, w - 1)]
    while stack:
        y, x = stack.pop()
        if seen[y, x] or not close[y, x]:
            continue
        seen[y, x] = True
        if y > 0: stack.append((y - 1, x))
        if y < h - 1: stack.append((y + 1, x))
        if x > 0: stack.append((y, x - 1))
        if x < w - 1: stack.append((y, x + 1))
    return seen


def content_box(opaque):
    """그림이 차지한 영역. 바깥쪽 몇 픽셀짜리 티끌 줄은 잘라 낸다."""
    h, w = opaque.shape
    rows, cols = opaque.sum(1), opaque.sum(0)
    ys = np.where(rows >= max(2, int(w * 0.004)))[0]
    xs = np.where(cols >= max(2, int(h * 0.004)))[0]
    if len(ys) == 0 or len(xs) == 0:
        return None
    return xs[0], ys[0], xs[-1] + 1, ys[-1] + 1


# ---------- 줄이기 ----------

def downsample(img, bg, box, ow, oh, use_palette):
    """box 영역을 ow×oh 칸으로. 칸마다 가장 많이 나온 색을 고른다 (투명이 절반 넘으면 투명)."""
    x0, y0, x1, y1 = box
    sub = img[y0:y1, x0:x1]
    sbg = bg[y0:y1, x0:x1]
    h, w = sbg.shape
    cy = np.minimum((np.arange(h) * oh) // h, oh - 1)
    cx = np.minimum((np.arange(w) * ow) // w, ow - 1)
    cell = (cy[:, None] * ow + cx[None, :]).ravel()
    flat = sub[..., :3].reshape(-1, 3)
    if use_palette:
        idx = nearest_palette(flat)
        colors = PAL_RGB
    else:
        # 팔레트 없이: 5비트로 묶어 세고, 이긴 묶음의 평균색을 쓴다
        q = (flat >> 3).astype(np.int32)
        uniq, idx = np.unique(q[:, 0] * 1024 + q[:, 1] * 32 + q[:, 2], return_inverse=True)
        sums = np.zeros((len(uniq), 3))
        np.add.at(sums, idx, flat)
        colors = (sums / np.bincount(idx, minlength=len(uniq))[:, None]).round().astype(np.uint8)
    k = len(colors) + 1
    cat = np.where(sbg.ravel(), 0, idx + 1)
    counts = np.bincount(cell * k + cat, minlength=ow * oh * k).reshape(ow * oh, k)
    clear = counts[:, 0] * 2 >= counts.sum(1)
    out = np.zeros((ow * oh, 4), np.uint8)
    out[:, :3] = colors[counts[:, 1:].argmax(1)]
    out[:, 3] = np.where(clear, 0, 255)
    return out.reshape(oh, ow, 4)


def clean_specks(px, passes=2):
    """티끌 정리. 둘레 8칸 중 같은 색이 1칸 이하인 점을, 둘레 5칸 이상이 같은 색이면 그 색으로 메운다.
    한 칸짜리 선은 위아래(또는 좌우)에 같은 색이 2칸 있어서 지워지지 않는다."""
    out = px.copy()
    fixed = 0
    offsets = [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)]
    for _ in range(passes):
        key = ((out[..., 0].astype(np.int64) << 24) | (out[..., 1].astype(np.int64) << 16)
               | (out[..., 2].astype(np.int64) << 8) | out[..., 3])
        key = np.where(out[..., 3] == 0, 0, key)  # 투명은 색과 상관없이 한 가지
        pad = np.pad(key, 1, constant_values=-1)
        h, w = key.shape
        n = np.stack([pad[1 + dy:1 + dy + h, 1 + dx:1 + dx + w] for dy, dx in offsets])
        ys, xs = np.where((n == key[None]).sum(0) <= 1)
        changed = 0
        for y, x in zip(ys, xs):
            vals, counts = np.unique(n[:, y, x], return_counts=True)
            i = counts.argmax()
            v = int(vals[i])
            if counts[i] >= 5 and v >= 0:
                out[y, x] = [(v >> 24) & 255, (v >> 16) & 255, (v >> 8) & 255, v & 255] if v else [0, 0, 0, 0]
                changed += 1
        fixed += changed
        if not changed:
            break
    return out, fixed


def seam_ratio(px, axis):
    """이어 붙인 경계의 색 차이 ÷ 안쪽 이웃 줄끼리의 평균 색 차이. 1 근처면 이음매가 안 보인다."""
    lab = to_oklab(px[..., :3])
    if axis == "y":
        lab = lab.transpose(1, 0, 2)
    inner = np.sqrt(((lab[:, 1:] - lab[:, :-1]) ** 2).sum(-1)).mean()
    edge = np.sqrt(((lab[:, 0] - lab[:, -1]) ** 2).sum(-1)).mean()
    return edge / max(inner, 1e-6)


# ---------- 걷기 시트 ----------

FRAME_W, FRAME_H = 32, 48
# 게임 시트의 열 순서: 걸음 A · 서기 · 걸음 B · 서기 (BattleScreen.Lobby가 0→1→2→3으로 돌고, 멈추면 1)
SHEET_ORDER = [0, 1, 2, 1]


def process_sheet(path, asset, args, out_dir):
    """3×4 격자 원본을 칸마다 잘라, 모든 칸에 같은 배율을 써서 32×48 칸 바닥 중앙에 놓는다 (걸을 때 키가 들쭉날쭉하지 않게)."""
    no, name, tw, th, kind, seam, _ = asset
    img = np.array(Image.open(path).convert("RGBA"))
    bg, bg_how = background_mask(img, args.bg)
    notes = []
    if bg_how == "없음":
        notes.append("배경을 못 찾음 (투명 · 마젠타 아님). 다시 뽑거나 --bg corner")
    h, w = bg.shape
    cells = {}
    for r in range(4):
        for c in range(3):
            y0, y1 = r * h // 4, (r + 1) * h // 4
            x0, x1 = c * w // 3, (c + 1) * w // 3
            box = content_box(~bg[y0:y1, x0:x1])
            if box is None:
                return None, ["%d행 %d열 칸이 비어 있음 (3열 × 4행 격자인지 확인)" % (r + 1, c + 1)]
            cells[(r, c)] = (x0 + box[0], y0 + box[1], x0 + box[2], y0 + box[3])
    tallest = max(b[3] - b[1] for b in cells.values())
    widest = max(b[2] - b[0] for b in cells.values())
    # 가장 큰 칸이 46칸 높이(발밑 1칸 여백) · 30칸 너비 안에 들어가게, 모든 칸 같은 배율
    scale = min((FRAME_H - 2) / tallest, (FRAME_W - 2) / widest)
    heights = sorted(b[3] - b[1] for b in cells.values())
    if heights[0] < heights[-1] * 0.8:
        notes.append("칸마다 키가 많이 다름 (가장 작은 칸이 큰 칸의 %d%%). 격자가 고르지 않으면 다시 뽑기" % (heights[0] * 100 // heights[-1]))

    sheet = np.zeros((FRAME_H * 4, FRAME_W * 4, 4), np.uint8)
    for r in range(4):
        for col, src_c in enumerate(SHEET_ORDER):
            x0, y0, x1, y1 = cells[(r, src_c)]
            ow, oh = max(1, round((x1 - x0) * scale)), max(1, round((y1 - y0) * scale))
            px = downsample(img, bg, (x0, y0, x1, y1), ow, oh, use_palette=False)
            px, _ = clean_specks(px)
            fx = col * FRAME_W + (FRAME_W - ow) // 2
            fy = r * FRAME_H + FRAME_H - 1 - oh
            sheet[fy:fy + oh, fx:fx + ow] = px

    # 한 사람 24색 이내로 (마을 팔레트에는 피부색이 없어서 사람은 자기 색을 쓴다)
    rgba = Image.fromarray(sheet)
    alpha = rgba.getchannel("A")
    quant = rgba.convert("RGB").quantize(colors=24, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGBA")
    quant.putalpha(alpha.point(lambda a: 255 if a >= 128 else 0))
    out = np.array(quant)
    out[out[..., 3] == 0] = 0
    used = len({tuple(c) for c in out[out[..., 3] > 0][:, :3]})

    os.makedirs(out_dir, exist_ok=True)
    target = os.path.join(out_dir, sheet_target(name))
    Image.fromarray(out).save(target)
    st = os.stat(path)
    info = {
        "no": no, "name": name, "raw": rel(path), "raw_stamp": [int(st.st_mtime), st.st_size],
        "size": [FRAME_W * 4, FRAME_H * 4], "content": [round(widest * scale), round(tallest * scale)], "background": bg_how,
        "src_px_per_dot": round(1 / scale, 2), "colors": used, "cleaned": 0, "seam": {}, "notes": notes,
        "file": rel(target),
    }
    return info, notes


# ---------- 한 장 처리 ----------

def limit_sprite_colors(px, limit=32):
    """Keep the shared palette while merging least-cost colors; preserve alpha."""
    out = px.copy()
    visible = out[..., 3] > 0
    colors, inverse, counts = np.unique(out[..., :3][visible], axis=0, return_inverse=True, return_counts=True)
    if len(colors) <= limit:
        return out
    labels = np.arange(len(colors))
    lab = to_oklab(colors)
    while np.count_nonzero(counts) > limit:
        active = np.flatnonzero(counts)
        distance = ((lab[active, None] - lab[active][None]) ** 2).sum(-1)
        cost = distance * counts[active, None]
        np.fill_diagonal(cost, np.inf)
        i, j = np.unravel_index(cost.argmin(), cost.shape)
        src, dst = active[i], active[j]
        labels[labels == src] = dst
        counts[dst] += counts[src]
        counts[src] = 0
    out[..., :3][visible] = colors[labels[inverse]]
    return out


def process(path, asset, args):
    no, name, tw, th, kind, seam, _ = asset
    if kind == "sheet":
        return process_sheet(path, asset, args, args.sheets)
    if args.size:
        tw, th = (int(v) for v in args.size.lower().split("x"))
    img = np.array(Image.open(path).convert("RGBA"))
    bg, bg_how = background_mask(img, args.bg)
    notes = []
    if kind == "sprite" and bg_how == "없음":
        notes.append("배경을 못 찾음 (투명 · 마젠타 아님). 다시 뽑거나 --bg corner")

    if kind == "sprite":
        box = content_box(~bg)
        if box is None:
            return None, ["그림이 비어 있음"]
        bw, bh = box[2] - box[0], box[3] - box[1]
        s = min(tw / bw, th / bh)
        ow, oh = max(1, round(bw * s)), max(1, round(bh * s))
        if min(ow / tw, oh / th) < 0.85:
            notes.append("비율이 표와 다름 (가로 %d%% · 세로 %d%% 채움). 다시 뽑거나 --size 로 크기 지정"
                         % (ow / tw * 100, oh / th * 100))
        src_dot = bh / oh
    else:
        box = (0, 0, img.shape[1], img.shape[0])
        if kind == "tile":
            bg = np.zeros(bg.shape, bool)
            if abs(img.shape[1] / img.shape[0] - 1) > 0.05:
                notes.append("바닥 타일이 정사각형이 아님 (%d×%d)" % (img.shape[1], img.shape[0]))
        ow, oh = tw, th
        src_dot = img.shape[0] / th

    px = downsample(img, bg, box, ow, oh, not args.no_palette)
    px, fixed = clean_specks(px)
    px = limit_sprite_colors(px)

    canvas = np.zeros((th, tw, 4), np.uint8)
    ox = (tw - ow) // 2
    canvas[th - oh:, ox:ox + ow] = px  # 바닥 중앙에 맞춘다

    used = len({tuple(c) for c in canvas[canvas[..., 3] > 0][:, :3]})
    if used > 32:
        notes.append("색이 %d개 (32개 넘음)" % used)
    seams = {}
    for ax in seam:
        r = seam_ratio(canvas, ax)
        seams[ax] = round(float(r), 2)
        if r > 1.8:
            notes.append("%s 이음매가 보임 (안쪽보다 %.1f배 진함)" % ("좌우" if ax == "x" else "위아래", r))

    os.makedirs(args.out, exist_ok=True)
    Image.fromarray(canvas).save(os.path.join(args.out, name + ".png"))
    st = os.stat(path)
    info = {
        "no": no, "name": name, "raw": rel(path), "raw_stamp": [int(st.st_mtime), st.st_size],
        "size": [tw, th], "content": [ow, oh], "background": bg_how,
        "src_px_per_dot": round(float(src_dot), 2), "colors": used, "cleaned": fixed, "seam": seams,
        "notes": notes,
    }
    return info, notes


def rel(path):
    return os.path.relpath(os.path.abspath(path), ROOT).replace("\\", "/")


def find_asset(token):
    if token.isdigit():
        hits = [a for a in ASSETS if a[0] == int(token)]
        if len(hits) == 1:
            return hits[0]
        sys.exit("%s번은 그림이 %d장이라 이름으로 지정해 주세요: %s" % (token, len(hits), ", ".join(a[1] for a in hits)))
    if token in BY_NAME:
        return BY_NAME[token]
    sys.exit("모르는 에셋: " + token)


def guess_asset(path):
    """파일 이름으로 에셋 찾기: 에셋 이름으로 시작하거나(bld_inn_v2.png) 한글 이름을 담고 있으면(여관_2.png)."""
    stem = os.path.splitext(os.path.basename(path))[0].lower().replace(" ", "")
    hits = [a for a in ASSETS if stem.startswith(a[1])]
    if hits:
        return max(hits, key=lambda a: len(a[1]))
    hits = [a for a in ASSETS if a[6] in stem]
    if hits:
        return max(hits, key=lambda a: len(a[6]))
    return None


def pilot_raws():
    """pixelize_town.py 목록(town_pilot_delivery.json)이 쓰는 원본. 여기서는 건드리지 않는다."""
    if not os.path.exists(PILOT):
        return set()
    with open(PILOT, encoding="utf-8") as fp:
        text = fp.read()
    return {p for p in re.findall(r'"(Docs/Art/Town_raw/[^"]+)"', text)}


# ---------- 미리 보기 ----------

def font(size):
    try:
        return ImageFont.truetype(FONT, size)
    except OSError:
        return ImageFont.load_default()


def up(im, k=SCALE):
    return im.resize((im.width * k, im.height * k), Image.NEAREST)


def load(out_dir, name):
    p = os.path.join(out_dir, name + ".png")
    return Image.open(p).convert("RGBA") if os.path.exists(p) else None


def lobby_frame(key="warrior", facing=0, frame=1):
    """광장 걷기 시트에서 한 칸 (32×48, 줄 = 방향, 0 = 아래)."""
    p = os.path.join(LOBBY_DIR, "lobby_sprite_%s.png" % key)
    if not os.path.exists(p):
        return None
    sheet = Image.open(p).convert("RGBA")
    return sheet.crop((frame * 32, facing * 48, frame * 32 + 32, facing * 48 + 48))


def paste_bottom(canvas, im, cx, by):
    """바닥 중앙(cx, by)에 맞춰 붙인다. 앞뒤 순서는 부르는 쪽이 by 순서로 정한다."""
    canvas.alpha_composite(im, (int(cx - im.width // 2), int(by - im.height)))


def check_screen(out_dir, preview_dir):
    """사람 · 길드 홀 · 바닥 · 소품을 게임 배율로 같이 놓은 한 장 (check.png). 없는 그림은 건너뛴다."""
    vw, vh = VIEW
    ground = Image.new("RGBA", (vw, vh), hex_rgb("C9A877") + (255,))
    tile = load(out_dir, "ground_cobble")
    if tile:
        for y in range(0, vh, tile.height):
            for x in range(0, vw, tile.width):
                ground.alpha_composite(tile, (x, y))
    else:
        d = ImageDraw.Draw(ground)
        for x in range(0, vw, 16):
            d.line([(x, 0), (x, vh)], fill=hex_rgb("B9A585") + (255,))
        for y in range(0, vh, 16):
            d.line([(0, y), (vw, y)], fill=hex_rgb("B9A585") + (255,))

    hall_base = 262  # 길드 홀(256칸)이 화면 위에 잘리지 않게
    decal = load(out_dir, "decal_compass")
    if decal:  # 바닥 무늬는 바닥 바로 위, 누구보다 먼저
        paste_bottom(ground, decal, 320, 352)
    layout = [
        ("bld_guild_hall", 320, hall_base),
        ("prop_lamppost", 136, hall_base + 20), ("prop_lamppost", 504, hall_base + 20),
        ("prop_tree_round", 64, 230), ("prop_tree_round", 584, 230),
        ("prop_flowerpot", 196, hall_base + 6), ("prop_flowerpot", 444, hall_base + 6),
        ("prop_bench", 560, 320), ("prop_barrel", 96, 310), ("prop_crate", 112, 316),
        ("prop_stall_red", 40, 344), ("prop_well", 600, 356),
    ]
    items = []
    for name, x, y in layout:
        im = load(out_dir, name)
        if im:
            items.append((y, im, x))
    # 사람: 문 앞과 옆에
    for key, x, y, facing in (("warrior", 320, hall_base + 34, 0), ("mage", 352, hall_base + 40, 1), ("priest", 250, 344, 2)):
        fr = lobby_frame(key, facing)
        if fr:
            items.append((y, fr, x))
    for y, im, x in sorted(items, key=lambda t: t[0]):
        paste_bottom(ground, im, x, y)

    big = up(ground)
    d = ImageDraw.Draw(big)

    # 크기 자: 사람 48 · 문 56–64칸 (문 높이를 사람과 비교하려고 문 왼쪽에 세운다)
    small = font(16)
    rx, base = 284 * SCALE, hall_base * SCALE
    d.rectangle([rx - 1, base - 64 * SCALE, rx + 1, base], fill=hex_rgb("9FE1F7") + (255,))
    for hgt, col, label in ((48, "9BE38F", "사람 48"), (56, "9FE1F7", "56"), (64, "9FE1F7", "64")):
        y = base - hgt * SCALE
        d.rectangle([rx - 14, y - 1, rx + 1, y + 1], fill=hex_rgb(col) + (255,))
        w = d.textlength(label, font=small)
        d.text((rx - 20 - w + 1, y - 10 + 1), label, font=small, fill=(0, 0, 0, 220))
        d.text((rx - 20 - w, y - 10), label, font=small, fill=hex_rgb(col) + (255,))

    f = font(22)
    missing = [n for n in ("bld_guild_hall", "ground_cobble") if not load(out_dir, n)]
    lines = ["확인 화면 · 도트 1칸 = 3px · 화면 640×360칸",
             "문 왼쪽 자: 초록 = 사람 48칸, 하늘색 = 문 56–64칸 (문 꼭대기가 하늘색 두 눈금 사이면 맞다)"]
    if missing:
        lines.append("아직 없음: " + ", ".join(missing))
    for i, t in enumerate(lines):
        d.text((24 + 2, 20 + i * 32 + 2), t, font=f, fill=(0, 0, 0, 200))
        d.text((24, 20 + i * 32), t, font=f, fill=(255, 255, 255, 255))
    os.makedirs(preview_dir, exist_ok=True)
    path = os.path.join(preview_dir, "check.png")
    big.convert("RGB").save(path)
    return path


def contact_sheet(out_dir, preview_dir, reports):
    """내보낸 그림 전부를 3배로 모은 한 장 (sheet.png). 바닥 타일은 2×2, 좌우로 잇는 그림은 두 번 붙인다."""
    tiles = []
    for a in ASSETS:
        if a[4] == "sheet":
            continue
        im = load(out_dir, a[1])
        if im is None:
            continue
        if a[4] in ("tile", "strip"):
            rows = 2 if a[4] == "tile" else 1
            t = Image.new("RGBA", (im.width * 2, im.height * rows))
            for oy in range(rows):
                for ox in range(2):
                    t.alpha_composite(im, (ox * im.width, oy * im.height))
            im = t
        tiles.append((a, up(im)))
    if not tiles:
        return None
    f = font(18)
    pad, label_h, width = 24, 52, 1920
    placed, x, y, row_h = [], pad, pad, 0
    for a, im in tiles:
        if x + im.width > width - pad and x > pad:
            x, y = pad, y + row_h + label_h + pad
            row_h = 0
        placed.append((x, y, a, im))
        x += max(im.width, 220) + pad
        row_h = max(row_h, im.height)
    sheet = Image.new("RGBA", (width, y + row_h + label_h + pad), hex_rgb("2A2E38") + (255,))
    d = ImageDraw.Draw(sheet)
    by_name = {r["name"]: r for r in reports}
    for x, y, a, im in placed:
        # 투명한 곳이 보이게 바둑판
        for cy in range(y, y + im.height, 8):
            for cx in range(x, x + im.width, 8):
                shade = 58 if ((cx - x) // 8 + (cy - y) // 8) % 2 else 48
                d.rectangle([cx, cy, min(cx + 7, x + im.width - 1), min(cy + 7, y + im.height - 1)], fill=(shade, shade + 4, shade + 14, 255))
        sheet.alpha_composite(im, (x, y))
        d.text((x, y + im.height + 6), "%d. %s  %d×%d" % (a[0], a[1], a[2], a[3]), font=f, fill=hex_rgb("E9C97F") + (255,))
        r = by_name.get(a[1])
        if r and r["notes"]:
            d.text((x, y + im.height + 28), "! " + r["notes"][0][:40], font=f, fill=(245, 140, 120, 255))
    path = os.path.join(preview_dir, "sheet.png")
    sheet.convert("RGB").save(path)
    return path


# ---------- 시작 ----------

def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description="광장 도트 에셋 받기 (Docs/에셋_광장_HD2D.md 5절)")
    ap.add_argument("files", nargs="*", help="원본 그림 (없으면 Docs/Art/Town_raw/ 에서 새로 들어온 것)")
    ap.add_argument("--as", dest="asset", help="표 번호(4) 또는 에셋 이름(prop_lamppost). 파일 하나일 때")
    ap.add_argument("--size", help="표 크기 대신 쓸 도트 크기, 예: 16x64")
    ap.add_argument("--bg", default="auto", choices=["auto", "alpha", "magenta", "corner", "none"],
                    help="배경 지우는 방식 (corner: 가장자리에서 이어진 같은 색만 지움)")
    ap.add_argument("--no-palette", action="store_true", help="팔레트로 맞추지 않는다")
    ap.add_argument("--all", action="store_true", help="이미 처리한 원본도 다시")
    ap.add_argument("--check", action="store_true", help="정리 없이 확인 화면 · 모음만 다시 만든다")
    ap.add_argument("--out", default=OUT_DIR, help="내보낼 폴더 (기본: Assets/Resources/Art/Town)")
    ap.add_argument("--preview", default=PREVIEW_DIR, help="확인 화면 폴더 (기본: Docs/Art/TownPreviews)")
    ap.add_argument("--sheets", default=SHEET_DIR, help="걷기 시트를 내보낼 폴더 (기본: Assets/Resources/Art/Lobby)")
    args = ap.parse_args()
    global LOBBY_DIR
    LOBBY_DIR = args.sheets  # 확인 화면의 사람도 새 시트로

    report_path = os.path.join(args.preview, "intake_report.json")
    reports = []
    if os.path.exists(report_path):
        with open(report_path, encoding="utf-8") as fp:
            reports = json.load(fp)

    if not args.check:
        files = args.files
        auto = not files
        if auto:
            os.makedirs(RAW_DIR, exist_ok=True)
            skip = pilot_raws()
            done = {(r["raw"], tuple(r.get("raw_stamp", ()))) for r in reports}
            files = []
            for f in sorted(os.listdir(RAW_DIR)):
                p = os.path.join(RAW_DIR, f)
                if not f.lower().endswith((".png", ".jpg", ".jpeg", ".webp")) or rel(p) in skip:
                    continue
                st = os.stat(p)
                if not args.all and (rel(p), (int(st.st_mtime), st.st_size)) in done:
                    continue
                files.append(p)
            if not files:
                print("Docs/Art/Town_raw/ 에 새 원본이 없어요. (다시 하려면 --all)")
        if args.asset and len(files) != 1:
            sys.exit("--as 는 파일 하나일 때만 씁니다.")

        # 같은 에셋 원본이 여러 장이면 가장 최근 것을 쓴다
        chosen = {}
        for path in files:
            asset = find_asset(args.asset) if args.asset else guess_asset(path)
            if asset is None:
                print("  ?  %s → 어떤 에셋인지 모름. 파일 이름을 에셋 이름(bld_inn.png)이나 한글(여관.png)로 바꾸거나 --as 번호" % os.path.basename(path))
                continue
            prev = chosen.get(asset[1])
            if prev is None or os.path.getmtime(path) > os.path.getmtime(prev[0]):
                chosen[asset[1]] = (path, asset)

        for name, (path, asset) in sorted(chosen.items(), key=lambda t: t[1][1][0]):
            info, notes = process(path, asset, args)
            if info is None:
                print("  ×  %s: %s" % (name, notes[0]))
                continue
            reports = [r for r in reports if r["name"] != name] + [info]
            print("  %s  %2d. %-20s %s → %d×%d (그림 %d×%d, 배경 %s, 원본 %.1fpx = 1칸, %d색)" % (
                "!" if notes else "✓", asset[0], name, os.path.basename(path), info["size"][0], info["size"][1],
                info["content"][0], info["content"][1], info["background"], info["src_px_per_dot"], info["colors"]))
            for n in notes:
                print("        - " + n)

        os.makedirs(args.preview, exist_ok=True)
        with open(report_path, "w", encoding="utf-8") as fp:
            json.dump(sorted(reports, key=lambda r: (r["no"], r["name"])), fp, ensure_ascii=False, indent=1)

    print("확인 화면: " + rel(check_screen(args.out, args.preview)))
    sheet = contact_sheet(args.out, args.preview, reports)
    if sheet:
        print("모음: " + rel(sheet))
    town = [a for a in ASSETS if a[4] != "sheet"]
    done = sum(1 for a in town if os.path.exists(os.path.join(args.out, a[1] + ".png")))
    print("진행: 마을 %d / %d장" % (done, len(town)))


if __name__ == "__main__":
    main()
