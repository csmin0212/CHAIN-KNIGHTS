"""그림체 통일(2026-12-10) 납품 그림을 게임 규격에 맞춰 Assets/Resources/Art 에 다시 쓴다.

생성 원본(Docs/Art/StyleUnify_20261210*/Generated/...)에서 매번 새로 만드므로 몇 번 돌려도 결과가 같다.
- 전신(…_full*.png): 1200×2000. 사람마다 표정 변주 전체의 합친 테두리를 한 배율로 키워
  키가 캔버스의 FILL(기본 96%)이 되게, 발끝은 y=1966(기사와 같다), 가로 가운데는 캔버스 가운데.
- 그 밖(반신 · 컷인 · 요정 · 원탁의 기사 · 글라키에스 부위 · 의뢰 그림 · CG): 바꾸기 전 그림(Before/, 저장소에는 없고
  없으면 지금 들어 있는 그림)과 같은 크기로
  비율을 지켜 줄이고/키운다 (남는 쪽은 투명, 넘치는 쪽은 가운데 기준으로 잘라 낸다). 새 파일은 같은 종류의 규격.
- 영웅 초상(Arthurs/arthur_portrait_{job}.png 512×512)은 새 반신에서 머리끝 · 얼굴 기준 정사각 틀로 잘라 낸다.

    python Tools/ArtPipeline/fit_style_unify.py [--dry]
"""
import glob
import json
import os
import re
import sys

import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "Assets", "Resources", "Art")
DIRS = sorted(glob.glob(os.path.join(ROOT, "Docs", "Art", "StyleUnify_20261210*")))
FULL = (1200, 2000)
FOOT_Y = 1966
FILL = {"pip": 0.80, "olga": 0.93, "granny": 0.93, "hermit": 0.95}
DEFAULT_FILL = 0.96
NEW_SIZE = {"bust": (1200, 1200)}


def jobs():
    out = []
    for d in DIRS:
        for j in json.load(open(os.path.join(d, "jobs.json"), encoding="utf-8")):
            if not str(j.get("output", "")).startswith("Assets/Resources/Art/") or j["asset"].startswith("Lobby/"):
                continue
            before = os.path.join(d, "Before", j["asset"])
            out.append(dict(asset=j["asset"], raw=os.path.join(ROOT, j["raw"]), out=os.path.join(ROOT, j["output"]),
                            before=before if os.path.exists(before) else None))
    return out


def bbox(im):
    a = np.asarray(im)[..., 3]
    ys, xs = np.where(a > 8)
    return xs.min(), ys.min(), xs.max(), ys.max()


def person(asset):
    name = os.path.basename(asset)
    m = re.match(r"(?:npc_([a-z]+)_full|arthur_full_([a-z]+))", name)
    return m.group(1) or m.group(2)


def fit_fulls(items, dry):
    groups = {}
    for it in items:
        groups.setdefault(person(it["asset"]), []).append(it)
    for key, its in sorted(groups.items()):
        ims = [Image.open(it["raw"]).convert("RGBA") for it in its]
        boxes = [bbox(im) for im in ims]
        x0 = min(b[0] for b in boxes); y0 = min(b[1] for b in boxes)
        x1 = max(b[2] for b in boxes); y1 = max(b[3] for b in boxes)
        W, H = FULL
        s = FILL.get(key, DEFAULT_FILL) * H / (y1 - y0 + 1)
        s = min(s, 0.98 * W / (x1 - x0 + 1))  # 넓은 무기도 캔버스 안에
        cx = (x0 + x1) / 2
        print("전신 %-10s x%.3f  키 %d%%  폭 %dpx  %d장" % (key, s, round((y1 - y0 + 1) * s * 100 / H), round((x1 - x0 + 1) * s), len(its)))
        if dry:
            continue
        for it, im in zip(its, ims):
            big = im.resize((round(im.width * s), round(im.height * s)), Image.LANCZOS)
            canvas = Image.new("RGBA", FULL, (0, 0, 0, 0))
            canvas.paste(big, (round(W / 2 - cx * s), round(FOOT_Y - y1 * s)), big)
            canvas.save(it["out"])


def cover(im, size):
    """비율을 지켜 size를 덮게 키운 뒤 가운데를 잘라 낸다 (가로세로 비율 차이가 1% 안팎이라 잘리는 건 몇 픽셀)."""
    W, H = size
    s = max(W / im.width, H / im.height)
    big = im.resize((max(W, round(im.width * s)), max(H, round(im.height * s))), Image.LANCZOS)
    l, t = (big.width - W) // 2, (big.height - H) // 2
    return big.crop((l, t, l + W, t + H))


def fit_other(it, dry):
    im = Image.open(it["raw"])
    if it["before"]:
        size = Image.open(it["before"]).size
    elif os.path.exists(it["out"]) and "_bust" not in it["asset"]:
        size = Image.open(it["out"]).size  # Before/는 저장소에 없다: 이미 맞춘 그림의 크기를 그대로 쓴다
    else:
        kind = "bust" if "_bust" in it["asset"] else None
        size = NEW_SIZE[kind]
    keep_rgb = im.mode == "RGB"
    im = im.convert("RGB" if keep_rgb else "RGBA")
    print("%-45s %s → %s" % (it["asset"], "x".join(map(str, Image.open(it["raw"]).size)), "x".join(map(str, size))))
    if not dry:
        cover(im, size).save(it["out"])


def portrait_box(im):
    """머리끝이 틀 위 4%에 오고, 얼굴(위쪽 300px의 무게 중심)이 가로 가운데 오는 정사각 틀. 한 변은 반신 폭의 86% (셀린 초상과 같은 얼굴 크기)."""
    a = np.asarray(im)[..., 3] > 8
    W = im.width
    side = round(W * 0.86)
    band = a[:, W // 4: W * 3 // 4]
    top = int(np.argmax(band.any(1)))
    ys, xs = np.where(a[top:top + 300, W // 4: W * 3 // 4])
    cx = W // 4 + xs.mean()
    x = int(min(max(0, cx - side / 2), W - side))
    y = int(min(max(0, top - side * 0.04), im.height - side))
    return x, y, side


def portraits(dry):
    for job in ["warrior", "guardian", "mage", "priest"]:
        if not any(it["asset"] == "Characters/arthur_bust_%s.png" % job for it in jobs()):
            continue
        bust = os.path.join(ART, "Characters", "arthur_bust_%s.png" % job)
        target = os.path.join(ART, "Arthurs", "arthur_portrait_%s.png" % job)
        im = Image.open(bust).convert("RGBA")
        x, y, side = portrait_box(im)
        print("초상 %-8s ← 반신 (%d,%d) %d" % (job, x, y, side))
        if not dry:
            im.crop((x, y, x + side, y + side)).resize((512, 512), Image.LANCZOS).save(target)


def main():
    dry = "--dry" in sys.argv
    items = jobs()
    fulls = [it for it in items if re.search(r"(npc_[a-z]+_full|arthur_full_)", it["asset"])]
    fit_fulls(fulls, dry)
    for it in items:
        if it not in fulls:
            fit_other(it, dry)
    portraits(dry)


if __name__ == "__main__":
    main()
