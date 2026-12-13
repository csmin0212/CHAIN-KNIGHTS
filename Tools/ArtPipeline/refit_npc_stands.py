"""NPC 전신 입상을 기사 전신과 같은 채움으로 다시 맞춘다 (그림체 점검 2026-12-10).

기사 전신은 1200x2000 캔버스 높이의 96~97%를 채우는데, 첫 NPC 묶음(보른·할리·이네스·올가·마을 사람)은 80%만 채워
대화 화면에서 어른이 18살 가렌보다 작게 섰다. 사람마다 표정 변주 전체의 합친 테두리를 구해 같은 배율로 키우고,
발끝을 기사와 같은 높이(y=1966)에, 가로 가운데를 캔버스 가운데에 맞춘다. 목표 높이로 계산하므로 다시 돌려도 그대로다.

    python Tools/ArtPipeline/refit_npc_stands.py [--dry]
"""
import glob
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Art", "Characters")
FOOT_Y = 1966  # 기사 전신 발끝 (warrior 1966, guardian 1969)
# 키 = 캔버스 대비 머리끝~발끝. 어른 96%, 굽은 노인 93%. 핍(아이)은 80% 그대로 둔다.
TARGET = {"born": 0.96, "harley": 0.96, "ines": 0.96, "townsfolk": 0.955, "olga": 0.93}


def bbox(im):
    a = np.asarray(im)[..., 3]
    ys, xs = np.where(a > 8)
    return xs.min(), ys.min(), xs.max(), ys.max()


def main():
    dry = "--dry" in sys.argv
    for key, fill in TARGET.items():
        files = sorted(glob.glob(os.path.join(ROOT, f"npc_{key}_full*.png")))
        ims = [Image.open(f).convert("RGBA") for f in files]
        boxes = [bbox(im) for im in ims]
        x0 = min(b[0] for b in boxes); y0 = min(b[1] for b in boxes)
        x1 = max(b[2] for b in boxes); y1 = max(b[3] for b in boxes)
        W, H = ims[0].size
        s = fill * H / (y1 - y0 + 1)
        if abs(s - 1) < 0.01:
            print(f"{key}: 이미 맞음 (x{s:.3f})"); continue
        cx = (x0 + x1) / 2
        print(f"{key}: x{s:.3f}  폭 {int((x1 - x0) * s)}px  {len(files)}장")
        if dry:
            continue
        for f, im in zip(files, ims):
            big = im.resize((round(W * s), round(H * s)), Image.LANCZOS)
            # 합친 테두리의 발끝 → FOOT_Y, 가운데 → W/2
            ox = round(W / 2 - cx * s)
            oy = round(FOOT_Y - y1 * s)
            canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
            canvas.paste(big, (ox, oy))
            canvas.save(f)


if __name__ == "__main__":
    main()
