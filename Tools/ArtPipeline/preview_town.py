"""
마을 배치 미리보기 — Assets/Scripts/Core/Town/TownScene.cs의 TownScenes를 읽어 게임과 같은 규칙으로 그린다.
바닥은 게임(BattleScreen.TownScene.cs)과 같은 해시 노이즈로 가장자리를 깎고, 길은 폴리라인 붓으로 긋는다.
그림 조각은 Assets/Resources/Art/Town/<키>.png. 결과는 Docs/Art/TownPreviews/layout_<맵>.png (1920×1080, 3배 확대 후 축소 없음: 1280×720도트를 1.5배).

사용: python -X utf8 Tools/ArtPipeline/preview_town.py [출력 폴더] [맵 이름 ...]
"""
import io, os, re, sys
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, 'Assets', 'Resources', 'Art', 'Town')
SRC = sorted(__import__('glob').glob(os.path.join(ROOT, 'Assets', 'Scripts', 'Core', 'Town', 'TownScene*.cs')))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'Docs', 'Art', 'TownPreviews')
ONLY = [a.lower() for a in sys.argv[2:]]  # 맵 이름을 더 주면 그것만
W, H = 1280, 720


# ---------- 게임과 같은 노이즈 (BattleScreen.TownScene.cs GroundNoise와 한 줄씩 같아야 한다) ----------
def hash01(x, y, seed):
    h = (x * 374761393 + y * 668265263 + seed * 144665) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    h ^= h >> 16
    return (h & 0xFFFF) / 65535.0


def noise(x, y, seed, cell=8):
    """0~1 값 노이즈: cell 도트 격자의 꼭짓점 값을 부드럽게 섞는다."""
    gx, gy = x // cell, y // cell
    fx, fy = (x - gx * cell) / cell, (y - gy * cell) / cell
    fx = fx * fx * (3 - 2 * fx)
    fy = fy * fy * (3 - 2 * fy)
    a = hash01(gx, gy, seed); b = hash01(gx + 1, gy, seed)
    c = hash01(gx, gy + 1, seed); d = hash01(gx + 1, gy + 1, seed)
    return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy


def edge(x, y, seed, amp):
    """-amp ~ +amp: 굵은 결 + 가는 결."""
    return (noise(x, y, seed, 12) - 0.5) * 2 * amp + (noise(x, y, seed + 7, 4) - 0.5) * amp * 0.5


# ---------- TownScene.cs 읽기 ----------
def load_scenes():
    src = '\n'.join(io.open(f, encoding='utf-8').read() for f in SRC)
    consts = {k: float(v) for k, v in re.findall(r'(\w+) = (\d+)', src.split('private const float ')[1].split(';')[0])}
    scenes = {}
    for name in re.findall(r'TownScene (\w+) = new TownScene', src):
        block = src.split('TownScene %s = new TownScene' % name, 1)[1].split('\n        };', 1)[0]
        base = re.search(r'BaseTile = "(\w+)"', block).group(1)
        size = re.search(r'\bW = (\d+), H = (\d+)', block)
        sw, sh = (int(size.group(1)), int(size.group(2))) if size else (1280, 720)
        grounds = []
        for m in re.finditer(r'\b(Gs?|Road)\(([^)]*)\)', block):
            kind, args = m.group(1), [a.strip() for a in m.group(2).split(',')]
            key = args[0].strip('"')
            nums = [float(a) for a in args[1:]]
            grounds.append((kind, key, nums))
        props = []
        for key, w, h, x, y, rest in re.findall(r'P\("(\w+)", (\w+), (\w+), ([-\d.]+), ([-\d.]+)([^)]*)\)', block):
            w = consts.get(w) or float(w); h = consts.get(h) or float(h)
            zm = re.search(r'z: (-?[\d.]+)', rest)
            props.append({'key': key, 'w': w, 'h': h, 'x': float(x), 'y': float(y), 'decal': 'decal: true' in rest, 'z': float(zm.group(1)) if zm else 0.0})
        scenes[name] = {'base': base, 'grounds': grounds, 'props': props, 'w': sw, 'h': sh}
    return scenes


# ---------- 바닥 ----------
_tiles = {}


def tile(key):
    if key not in _tiles:
        p = os.path.join(ART, key + '.png')
        _tiles[key] = Image.open(p).convert('RGBA') if os.path.exists(p) else None
    return _tiles[key]


def seg_dist2(px, py, ax, ay, bx, by):
    vx, vy = bx - ax, by - ay
    l2 = vx * vx + vy * vy
    t = 0 if l2 == 0 else max(0, min(1, ((px - ax) * vx + (py - ay) * vy) / l2))
    dx, dy = px - (ax + vx * t), py - (ay + vy * t)
    return dx * dx + dy * dy


def ground_key_at(scene, x, y):
    """(x, y) 도트에 어떤 타일이 깔리는지: 뒤에 적힌 구역이 이긴다."""
    key = scene['base']
    for i, (kind, tkey, nums) in enumerate(scene['grounds']):
        seed = 1000 + i * 17
        if kind == 'G':
            gx, gy, gw, gh = nums
            if gx <= x < gx + gw and gy <= y < gy + gh:
                key = tkey
        elif kind == 'Gs':
            gx, gy, gw, gh, amp = nums
            e = edge(x, y, seed, amp)
            if gx + e <= x < gx + gw - e and gy - e <= y < gy + gh + e:
                key = tkey
        elif kind == 'Road':
            width = nums[0]
            pts = nums[1:]
            half = width / 2 + edge(x, y, seed, width * 0.18)
            for j in range(0, len(pts) - 2, 2):
                if seg_dist2(x, y, pts[j], pts[j + 1], pts[j + 2], pts[j + 3]) <= half * half:
                    key = tkey
                    break
    return key


def render_ground(scene):
    W, H = scene['w'], scene['h']
    img = Image.new('RGBA', (W, H))
    px = img.load()
    cache = {}
    for y in range(H):
        for x in range(W):
            key = ground_key_at(scene, x, y)
            t = cache.get(key)
            if t is None:
                t = cache[key] = (tile(key).load() if tile(key) else None)
            if t is None:
                px[x, H - 1 - y] = (120, 60, 120, 255)
            else:
                px[x, H - 1 - y] = t[x % 64, (H - 1 - y) % 64]
    return img


def render(scene, name):
    W, H = scene['w'], scene['h']
    img = render_ground(scene)
    items = []
    for p in scene['props']:
        items.append((0 if p['decal'] else 1, -(p['y'] + p['z']), p))  # 게임과 같이 y+z 내림차순
    for _, _, p in sorted(items, key=lambda i: (i[0], i[1])):
        sp = tile(p['key'])
        if sp is None:
            sp = Image.new('RGBA', (int(p['w']), int(p['h'])), (40, 50, 90, 200))
        elif p['w'] > sp.width:
            # 게임처럼 가로로 이어 붙인다 (성벽: 64도트 조각을 528도트로)
            strip = Image.new('RGBA', (int(p['w']), sp.height))
            for i in range(-(-int(p['w']) // sp.width)):
                strip.alpha_composite(sp, (i * sp.width, 0))
            sp = strip
        img.alpha_composite(sp, (int(p['x'] - p['w'] / 2), int(H - p['y'] - p['h'])))
    os.makedirs(OUT, exist_ok=True)
    out = os.path.join(OUT, 'layout_%s.png' % name.lower())
    img.convert('RGB').resize((W * 3 // 2, H * 3 // 2), Image.NEAREST).save(out)
    print(name, len(scene['props']), 'props ->', out)


if __name__ == '__main__':
    for name, scene in load_scenes().items():
        if not ONLY or name.lower() in ONLY:
            render(scene, name)
