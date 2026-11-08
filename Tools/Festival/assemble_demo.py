# -*- coding: utf-8 -*-
"""record_demo.sh가 남긴 frames + timeline.txt → 자막(SRT) → mp4 (BGM 깔기, 자막 굽기).
사용:  python Tools/Festival/assemble_demo.py [출력.mp4]   (기본 Builds/CHAIN_KNIGHTS_시연.mp4)
ffmpeg는 winget Gyan.FFmpeg, PATH, imageio_ffmpeg 순으로 찾는다. 자막 글꼴은 맑은 고딕."""
import os, sys, glob, shutil, subprocess

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DEMO = os.path.join(ROOT, "Builds", "Demo", "host")
FPS = 30
NOSUB = "--nosub" in sys.argv
args = [a for a in sys.argv[1:] if not a.startswith("--")]
OUT = args[0] if args else os.path.join(ROOT, "Builds", "CHAIN_KNIGHTS_시연.mp4")

def find_ffmpeg():
    hits = glob.glob(os.path.join(os.environ.get("LOCALAPPDATA", ""), "Microsoft", "WinGet", "Packages", "Gyan.FFmpeg*", "*", "bin", "ffmpeg.exe"))
    if hits:
        return hits[0]
    if shutil.which("ffmpeg"):
        return shutil.which("ffmpeg")
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except Exception:
        raise SystemExit("ffmpeg가 없다: winget install Gyan.FFmpeg")

FF = find_ffmpeg()

# 장면 이름(timeline.txt) → 자막 줄. 심사용 영상이라 설명문이 들어간다 (게임 안 글이 아니다).
SUBS = {
    "title": ["CHAIN KNIGHTS — 4인 협동 카드 배틀", "서비스가 끝난 게임의 전투 규칙을 복원하고, 마을과 전용 서버를 더했습니다"],
    "name": ["길드에 모험가로 등록합니다"],
    "setup": ["네 영웅 중 하나를 맡습니다 · 나머지 셋은 AI 동료 또는 다른 플레이어"],
    "battle": ["첫 전투 — 접수원 마르그리트의 안내가 붙습니다"],
    "battle_turns": ["네 명이 같은 턴에 카드를 숨겨 냅니다 · 아군의 패는 공개 때 압니다",
                     "채팅 대신 신호 6종 — 「화 체인 가자」",
                     "같은 속성을 맞추면 CHAIN · 2명 ×1.2 · 3명 ×1.4 · 4명 ×1.6",
                     "내 직업 카드는 「각성」 — 전체 공격 · 전원 회복은 각성에만 있습니다"],
    "result": ["정산 — 체인 · 생존 · 턴으로 C~S+ · MVP와 전리품"],
    "town": ["브렌 마을 — 20맵, 사람들과 대화 · 의뢰 · 상자", "다른 플레이어가 같은 광장에 보입니다 (C++ 전용 서버)"],
    "talk": ["상호작용 목록과 비주얼 노벨식 대화 · 영웅마다 말투가 다릅니다"],
    "map": ["M — 세계 지도와 의뢰 일지"],
    "inn": ["여관에서 쉬면 시간이 흐릅니다"],
    "night": ["밤의 광장"],
    "desk": ["접수대 — 출격 · 파티 · 덱 · 보급 · 도감"],
    "deck": ["덱 편성 — 직업마다 10장, 코스트 곡선과 속성, 「체인 편성」 추천"],
    "gacha": ["길드 보급 — 카드는 길드가 내주는 보급품입니다", "10장 보급 · ★4 이상 1장 보장"],
    "collection": ["카드 도감 — 강화 미리보기와 각성 스킬"],
    "party": ["파티 모집 — 방을 열면 친구가 주소로 들어옵니다"],
    "room": ["자리마다 직업 · 덱 · 준비 · 빈자리는 AI"],
    "coop_battle": ["협력 전투 — 호스트 판정 + 결정론적 락스텝", "서로의 카드는 공개 전까지 보이지 않습니다"],
    "end": ["11/19 현장 데모 — 10분 체험 모드로 만나요"],
}

def ts(sec):
    h = int(sec // 3600); m = int(sec % 3600 // 60); s = sec % 60
    return f"{h:02d}:{m:02d}:{s:06.3f}".replace(".", ",")

marks = []
for line in open(os.path.join(DEMO, "timeline.txt"), encoding="utf-8"):
    f, name = line.strip().split("\t")
    marks.append((int(f), name))
total_frames = len([f for f in os.listdir(os.path.join(DEMO, "frames")) if f.endswith(".jpg")])
end_frame = marks[-1][0] if marks[-1][1] == "quit" else total_frames

cues = []
for i, (f, name) in enumerate(marks):
    if name == "quit":
        break
    nxt = marks[i + 1][0] if i + 1 < len(marks) else end_frame
    start, dur = f / FPS, (nxt - f) / FPS
    lines = SUBS.get(name, [])
    if not lines or dur < 1.0:
        continue
    n = max(1, min(len(lines), int(dur // 2.8)))
    each = dur / n
    for k in range(n):
        cues.append((start + k * each + 0.15, start + (k + 1) * each - 0.15, lines[k]))

with open(os.path.join(DEMO, "demo.srt"), "w", encoding="utf-8") as w:
    for idx, (a, b, text) in enumerate(cues, 1):
        w.write(f"{idx}\n{ts(a)} --> {ts(b)}\n{text}\n\n")
print("cues", len(cues), "duration", round(end_frame / FPS, 1), "s")

bgm = os.path.join(ROOT, "Assets", "Resources", "Audio", "bgm_lobby.ogg")
style = ("FontName=Malgun Gothic,FontSize=11,Bold=1,PrimaryColour=&H00FFFFFF,OutlineColour=&H00101418,"
         "BackColour=&H66000000,BorderStyle=4,Outline=0.6,Shadow=0,MarginV=26,Alignment=2")
vf = "[1:a]volume=0.32[a]" if NOSUB else None
cmd = [FF, "-y", "-hide_banner", "-loglevel", "error",
       "-framerate", str(FPS), "-i", os.path.join("frames", "f_%06d.jpg"),
       "-stream_loop", "-1", "-i", bgm,
       "-filter_complex", vf or f"[0:v]subtitles=demo.srt:original_size=1920x1080:force_style='{style}'[v];[1:a]volume=0.32[a]",
       "-map", "0:v" if NOSUB else "[v]", "-map", "[a]", "-frames:v", str(end_frame), "-shortest",
       "-c:v", "libx264", "-crf", "20", "-preset", "medium", "-pix_fmt", "yuv420p", "-r", str(FPS),
       "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart", OUT]
r = subprocess.run(cmd, cwd=DEMO, capture_output=True, text=True, encoding="utf-8", errors="replace")
print("ffmpeg rc", r.returncode, r.stderr[-800:])
if r.returncode == 0:
    probe = subprocess.run([FF.replace("ffmpeg.exe", "ffprobe.exe").replace("ffmpeg", "ffprobe") if "ffprobe" not in FF else FF,
                            "-v", "error", "-show_entries", "format=duration,size", "-of", "default=nw=1", OUT],
                           capture_output=True, text=True)
    print(probe.stdout)
