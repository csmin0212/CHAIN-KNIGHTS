"""
공유 로비용 치비 도트 스프라이트 자리표시자를 만든다 (실제 도트가 오기 전까지 쓴다).

시트 규격 (실제 에셋도 같은 규격으로 받는다):
  프레임 32×48, 가로 4프레임(걷기 0·1·2·3, 1번이 서 있는 자세), 세로 4줄(아래·왼쪽·오른쪽·위).
  시트 크기 128×192, 투명 배경, 가장자리 1px 어두운 외곽선. 발끝이 프레임 아래 2px 위.
사용: python Tools/ArtPipeline/make_lobby_placeholders.py
"""
import os
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
OUT = os.path.join(ROOT, "Assets", "Resources", "Art", "Lobby")
W, H = 32, 48

# (이름, 머리색, 피부, 윗옷, 바지/치마, 포인트)
CHARACTERS = {
    "warrior":  ("가렌",     "#B5452B", "#F1C9A5", "#C9CFD6", "#3A2E2A", "#C8352B"),
    "guardian": ("이사",     "#1F3A6B", "#F1C9A5", "#D8DEE6", "#3B6FB6", "#E0B64A"),
    "mage":     ("뤼미에르", "#3A2A5C", "#F3D6C0", "#2B1F4A", "#2B1F4A", "#8A72C4"),
    "priest":   ("셀린",     "#E8D27A", "#F3D6C0", "#F2F0E8", "#F2F0E8", "#4FA36B"),
    "clerk":    ("마르그리트", "#8C7A66", "#F1C9A5", "#F2F0E8", "#2B3550", "#E0B64A"),
}
OUTLINE = (34, 28, 30, 255)


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


def darker(rgb, k=0.72):
    return tuple(int(c * k) for c in rgb[:3]) + (255,)


def draw_frame(img, ox, oy, facing, step, hair, skin, top, bottom, accent):
    d = ImageDraw.Draw(img)
    hair, skin, top, bottom, accent = map(hex_rgb, (hair, skin, top, bottom, accent))
    # 걷기 프레임마다 몸이 1px 들썩인다 (0·2는 발을 벌리고, 1·3은 모은다)
    bob = 0 if step in (1, 3) else 1
    cx = ox + 16
    head_top = oy + 6 + bob
    # 머리 (14×14)
    d.rectangle([cx - 7, head_top, cx + 6, head_top + 13], fill=skin, outline=OUTLINE)
    # 머리카락: 위를 덮고, 뒤를 보면 얼굴을 다 덮는다
    hair_h = 13 if facing == "up" else 6
    d.rectangle([cx - 7, head_top, cx + 6, head_top + hair_h], fill=hair, outline=OUTLINE)
    if facing in ("left", "right"):
        # 옆얼굴: 뒤통수 쪽 머리카락이 더 길다
        side = -1 if facing == "left" else 1
        d.rectangle([cx + (4 if side < 0 else -7), head_top + 6, cx + (6 if side < 0 else -5), head_top + 11], fill=hair)
    # 눈
    if facing == "down":
        d.point([(cx - 4, head_top + 9), (cx + 3, head_top + 9)], fill=OUTLINE)
        d.point([(cx - 4, head_top + 10), (cx + 3, head_top + 10)], fill=darker(hair, 0.5))
    elif facing == "left":
        d.point([(cx - 4, head_top + 9), (cx - 4, head_top + 10)], fill=OUTLINE)
    elif facing == "right":
        d.point([(cx + 3, head_top + 9), (cx + 3, head_top + 10)], fill=OUTLINE)
    # 몸통 (12×12)
    body_top = head_top + 14
    d.rectangle([cx - 6, body_top, cx + 5, body_top + 11], fill=top, outline=OUTLINE)
    # 포인트 (스카프·벨트·리본)
    d.rectangle([cx - 6, body_top + 1, cx + 5, body_top + 3], fill=accent)
    # 팔: 걸을 때 앞뒤로
    arm_dy = (0, 2, 0, -2)[step]
    d.rectangle([cx - 8, body_top + 2 + arm_dy, cx - 7, body_top + 9 + arm_dy], fill=skin, outline=OUTLINE)
    d.rectangle([cx + 6, body_top + 2 - arm_dy, cx + 7, body_top + 9 - arm_dy], fill=skin, outline=OUTLINE)
    # 다리 (바지/치마) 걸을 때 벌어진다
    leg_top = body_top + 12
    spread = (2, 0, 2, 0)[step]
    if facing in ("left", "right"):
        lead = (3, 0, -3, 0)[step]
        d.rectangle([cx - 4 + lead, leg_top, cx - 1 + lead, leg_top + 7], fill=bottom, outline=OUTLINE)
        d.rectangle([cx + 0 - lead, leg_top, cx + 3 - lead, leg_top + 7], fill=darker(bottom), outline=OUTLINE)
    else:
        d.rectangle([cx - 5 - spread, leg_top, cx - 1 - spread, leg_top + 7], fill=bottom, outline=OUTLINE)
        d.rectangle([cx + 0 + spread, leg_top, cx + 4 + spread, leg_top + 7], fill=darker(bottom), outline=OUTLINE)
    # 신발
    shoe_y = leg_top + 7
    d.rectangle([cx - 6 - spread, shoe_y, cx - 1 - spread, shoe_y + 1], fill=OUTLINE)
    d.rectangle([cx + 0 + spread, shoe_y, cx + 5 + spread, shoe_y + 1], fill=OUTLINE)


def make_sheet(key, spec):
    _, hair, skin, top, bottom, accent = spec
    sheet = Image.new("RGBA", (W * 4, H * 4), (0, 0, 0, 0))
    for row, facing in enumerate(("down", "left", "right", "up")):
        for step in range(4):
            draw_frame(sheet, step * W, row * H, facing, step, hair, skin, top, bottom, accent)
    path = os.path.join(OUT, f"lobby_sprite_{key}.png")
    sheet.save(path)
    return path


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for key, spec in CHARACTERS.items():
        print(os.path.basename(make_sheet(key, spec)))
