"""타격 효과음 (무기 · 속성별). 자체 합성, 외부 샘플 없음. 기존 create_guild_audio.py는 건드리지 않는다 (음악까지 다시 만들기 때문)."""
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt
from scipy.io.wavfile import write

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Resources/Audio"
RATE = 44100
RNG = np.random.default_rng(1130)

def T(d): return np.arange(int(RATE * d)) / RATE

def band(y, low, high):
    return sosfilt(butter(3, [low, high], btype="bandpass", fs=RATE, output="sos"), y)

def noise(d, low=200, high=7000):
    return band(RNG.normal(0, 1, int(RATE * d)), low, high)

def sweep_noise(d, f0, f1, q=0.35):
    """대역이 f0 → f1로 미끄러지는 바람 소리 (휙)."""
    n = RNG.normal(0, 1, int(RATE * d))
    out = np.zeros_like(n)
    seg = 512
    for i in range(0, len(n), seg):
        k = i / max(1, len(n) - 1)
        f = f0 * (f1 / f0) ** k
        lo, hi = max(40, f * (1 - q)), min(RATE / 2 - 100, f * (1 + q))
        out[i:i + seg] = band(n[max(0, i - 2048):i + seg], lo, hi)[-len(n[i:i + seg]):]
    return out

def thud(d=.3, f=70, drop=40, decay=16):
    t = T(d)
    return np.sin(2 * np.pi * (f * t + drop / 25 * (1 - np.exp(-t * 25)))) * np.exp(-t * decay)

def env(t, attack, decay):
    return np.minimum(t / attack, 1) * np.exp(-t * decay)

def save(name, y):
    fade = min(441, len(y) // 5)
    y[:fade] *= np.linspace(0, 1, fade)
    y[-fade:] *= np.linspace(1, 0, fade)
    y = y / max(float(np.max(np.abs(y))), 1e-6) * .63
    write(OUT / (name + ".wav"), RATE, (y * 32767).astype(np.int16))
    print(name, round(len(y) / RATE, 2))

def mix(*parts):
    n = max(len(p[1]) + int(p[0] * RATE) for p in parts)
    y = np.zeros(n)
    for at, p, g in parts:
        s = int(at * RATE); y[s:s + len(p)] += p * g
    return y

def whoosh(d, f0, f1, decay=None):
    t = T(d)
    shape = np.sin(np.pi * np.minimum(t / d, 1)) ** 1.5
    return sweep_noise(d, f0, f1) * shape

def main():
    # 베기: 짧게 휙 + 금속 긁힘
    t = T(.08); ring = np.sin(2 * np.pi * 3200 * t) * np.exp(-t * 60) * .25
    save("sfx_slash", mix((0, whoosh(.16, 900, 4200), 1), (.12, noise(.12, 2500, 9000) * np.exp(-T(.12) * 40), .7), (.12, ring, 1)))
    # 대검: 낮고 긴 휙 + 무거운 쿵
    save("sfx_slash_heavy", mix((0, whoosh(.26, 400, 2400), 1), (.22, thud(.4, 60, 30, 10), 1.1), (.22, noise(.25, 300, 5000) * np.exp(-T(.25) * 18), .8)))
    # 찌르기: 날카로운 쉭 + 짧은 퍽
    save("sfx_thrust", mix((0, whoosh(.1, 2500, 6000), .9), (.09, thud(.18, 140, 60, 30), .8), (.09, noise(.08, 1500, 8000) * np.exp(-T(.08) * 60), .6)))
    # 강타: 쿵 + 흙 부서짐
    save("sfx_smash", mix((0, whoosh(.14, 300, 900), .5), (.12, thud(.5, 52, 35, 8), 1.3), (.12, noise(.5, 80, 2500) * np.exp(-T(.5) * 9), .9)))
    # 할퀴기: 긁힘 세 번
    claw = lambda: noise(.07, 3000, 10000) * np.exp(-T(.07) * 45)
    save("sfx_claw", mix((0, claw(), 1), (.07, claw(), .9), (.14, claw(), 1), (.14, thud(.15, 120, 40, 30), .5)))
    # 불: 펑 + 타닥
    t = T(.7)
    crackle = np.zeros(len(t))
    for _ in range(26):
        s = RNG.integers(0, len(t) - 400); crackle[s:s + 300] += RNG.normal(0, 1, 300) * np.exp(-np.arange(300) / 40)
    save("sfx_fire", mix((0, thud(.35, 80, 50, 12), .9), (0, noise(.7, 150, 3000) * env(t, .01, 5), 1), (.05, band(crackle, 1500, 9000) * np.exp(-t * 4), .5)))
    # 얼음: 쨍 + 부서지는 결정
    t = T(.6); bell = sum(np.sin(2 * np.pi * f * t) * np.exp(-t * d) for f, d in [(2350, 9), (3510, 12), (4980, 16), (6230, 20)]) * .3
    shards = np.zeros(len(t))
    for _ in range(18):
        s = RNG.integers(int(.03 * RATE), len(t) - 300); shards[s:s + 200] += RNG.normal(0, 1, 200) * np.exp(-np.arange(200) / 25)
    save("sfx_ice", mix((0, noise(.08, 3000, 12000) * np.exp(-T(.08) * 50), .8), (0, bell, 1), (0, band(shards, 4000, 12000) * np.exp(-t * 6), .6)))
    # 바람: 휘몰아치는 휘이잉 (오르내리는 대역)
    d = .9; t = T(d)
    y = sweep_noise(d, 500, 2600, .25) * np.sin(np.pi * t / d) ** 1.2
    y += sweep_noise(d, 1800, 700, .3) * np.sin(np.pi * t / d) ** 2 * .6
    save("sfx_wind", y * (1 + .35 * np.sin(2 * np.pi * 7 * t)))
    # 번개: 지지직 + 우르릉
    t = T(.9)
    zap = np.sign(np.sin(2 * np.pi * (90 + 400 * RNG.random(len(t))) * t)) * np.exp(-t * 14) * .4
    save("sfx_thunder", mix((0, band(zap, 800, 9000), 1), (0, noise(.12, 2000, 12000) * np.exp(-T(.12) * 30), .9), (.08, noise(.82, 40, 400) * env(T(.82), .05, 3.5), 1.3)))
    # 빛: 맑은 화음 + 반짝
    t = T(.9)
    chord = sum(np.sin(2 * np.pi * f * t) * np.exp(-t * 3.5) for f in (880, 1108.7, 1318.5, 1760)) * .25
    sparkle = sum(np.sin(2 * np.pi * f * T(.25)) * np.exp(-T(.25) * 25) for f in (2637, 3520)) * .3
    save("sfx_light", mix((0, chord * np.minimum(t / .01, 1), 1), (.05, sparkle, .8), (.14, sparkle, .6)))
    # 어둠: 낮게 웅 + 스러지는 속삭임
    t = T(.85)
    hum = (np.sin(2 * np.pi * 55 * t) + .5 * np.sin(2 * np.pi * 58.5 * t)) * env(t, .03, 4)
    save("sfx_dark", mix((0, hum, 1), (0, sweep_noise(.85, 1800, 300, .3) * env(t, .05, 3), .8), (0, thud(.3, 45, 20, 10), .7)))

if __name__ == "__main__":
    main()
