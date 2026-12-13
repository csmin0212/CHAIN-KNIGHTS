"""그림체 통일(2026-12-10) NPC 도트: 마젠타 3열×4행 생성 원본 → 게임용 128×192 (4×4칸, 칸 32×48).

town_intake.process_sheet와 같은 방식(칸마다 같은 배율, 바닥 맞춤, 24색)이지만
- 줄 · 열을 등분 대신 빈 띠로 찾는다 (다음 줄 머리가 칸 경계를 넘는 원본이 있다)
- 사람마다 키를 다르게 둔다 (어른 45, 아이 38, 굽은 노인 42 · 칸 높이 48)
- 왼쪽 줄(2행)과 오른쪽 줄(3행)이 같은 쪽을 보는 원본은 FLIP_LEFT로 3행을 뒤집어 2행을 만든다
줄 순서는 아래 · 왼쪽 · 오른쪽 · 위, 열 순서는 걸음 A · 서기 · 걸음 B · 서기 (기사 시트와 같다).

    python Tools/ArtPipeline/export_npc_sheets.py
"""
import glob
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
import town_intake as ti  # noqa: E402

ROOT = ti.ROOT
SOURCES = sorted(glob.glob(os.path.join(ROOT, "Docs", "Art", "StyleUnify_20261210*", "Generated", "Lobby", "lobby_sprite_*.png")))
OUT = os.path.join(ROOT, "Assets", "Resources", "Art", "Lobby")
HEIGHT = {"pip": 38, "olga": 42, "granny": 42}
DEFAULT_H = 45
FLIP_LEFT = {"guard"}  # 원본 2행 · 3행이 둘 다 오른쪽을 본다


def bands(profile, count, min_len):
    runs, start = [], None
    for i, v in enumerate(np.r_[profile, False]):
        if v and start is None:
            start = i
        elif not v and start is not None:
            if i - start >= min_len:
                runs.append((start, i))
            start = None
    if len(runs) > count:  # 작은 조각은 가까운 띠에 붙인다
        while len(runs) > count:
            gaps = [runs[i + 1][0] - runs[i][1] for i in range(len(runs) - 1)]
            j = int(np.argmin(gaps))
            runs[j:j + 2] = [(runs[j][0], runs[j + 1][1])]
    return runs


def cells_of(fg):
    h, w = fg.shape
    rows = bands(fg.sum(1) > 2, 4, h // 40)
    if len(rows) != 4:
        raise ValueError("줄 4개를 못 찾음: %s" % rows)
    out = {}
    for r, (y0, y1) in enumerate(rows):
        cols = bands(fg[y0:y1].sum(0) > 1, 3, w // 60)
        if len(cols) != 3:
            raise ValueError("%d행에서 열 3개를 못 찾음: %s" % (r + 1, cols))
        for c, (x0, x1) in enumerate(cols):
            sub = fg[y0:y1, x0:x1]
            ys, xs = np.where(sub)
            out[(r, c)] = (x0 + xs.min(), y0 + ys.min(), x0 + xs.max() + 1, y0 + ys.max() + 1)
    return out


def export(path):
    key = os.path.basename(path)[len("lobby_sprite_"):-4]
    img = np.array(Image.open(path).convert("RGBA"))
    bg, how = ti.background_mask(img, "auto")
    cells = cells_of(~bg)
    tallest = max(b[3] - b[1] for b in cells.values())
    widest = max(b[2] - b[0] for b in cells.values())
    target = HEIGHT.get(key, DEFAULT_H)
    scale = min(target / tallest, (ti.FRAME_W - 2) / widest)
    sheet = np.zeros((ti.FRAME_H * 4, ti.FRAME_W * 4, 4), np.uint8)
    for r in range(4):
        src_r = 2 if (r == 1 and key in FLIP_LEFT) else r
        for col, src_c in enumerate(ti.SHEET_ORDER):
            x0, y0, x1, y1 = cells[(src_r, src_c)]
            ow, oh = max(1, round((x1 - x0) * scale)), max(1, round((y1 - y0) * scale))
            px = ti.downsample(img, bg, (x0, y0, x1, y1), ow, oh, use_palette=False)
            px, _ = ti.clean_specks(px)
            if src_r != r:
                px = px[:, ::-1]
            fx = col * ti.FRAME_W + (ti.FRAME_W - ow) // 2
            fy = r * ti.FRAME_H + ti.FRAME_H - 2 - oh  # 발끝 y=45 (기사 시트와 같다)
            sheet[fy:fy + oh, fx:fx + ow] = px
    rgba = Image.fromarray(sheet)
    alpha = rgba.getchannel("A")
    quant = rgba.convert("RGB").quantize(colors=24, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGBA")
    quant.putalpha(alpha.point(lambda a: 255 if a >= 128 else 0))
    out = np.array(quant)
    out[out[..., 3] == 0] = 0
    Image.fromarray(out).save(os.path.join(OUT, "lobby_sprite_%s.png" % key))
    print("%-11s 배경 %s  키 %d  폭 %d  원본 %.1fpx/도트%s" % (key, how, round(tallest * scale), round(widest * scale), 1 / scale,
                                                    "  (왼쪽 줄 = 오른쪽 줄 뒤집기)" if key in FLIP_LEFT else ""))


if __name__ == "__main__":
    for p in SOURCES:
        export(p)
