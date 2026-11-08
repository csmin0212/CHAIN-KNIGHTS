"""Original v2 arrangements rendered with GeneralUser GS; authored layered Foley.

Install rendering dependencies in .utmp/audio-runtime and place the official
GeneralUser-GS.sf2 in .utmp/audio-sources (see v2_audio_delivery.json).
No realtime device is opened. Existing game audio is backed up before replacement.
"""
from pathlib import Path
import hashlib
import json
import shutil
import sys
import subprocess

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / '.utmp/audio-runtime'))
import mido
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt
from tinysoundfont import Synth

RATE = 44100
FONT = ROOT / '.utmp/audio-sources/GeneralUser-GS.sf2'
OUT = ROOT / 'Assets/Resources/Audio'
SCORES = ROOT / 'Docs/Art/AudioScores'
SCORES.mkdir(parents=True, exist_ok=True)
RNG = np.random.default_rng(20261030)
RECORDS = []


def backup(path):
    old = ROOT / 'Docs/Art/Archive/before_v2_audio' / path.name
    if path.exists() and not old.exists():
        old.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, old)


def synth(programs):
    s = Synth(gain=-13, samplerate=RATE)
    # Bytes avoid the native library's ANSI-path limitation on Korean workspaces.
    fid = s.sfload(FONT.read_bytes())
    for channel, program in programs.items():
        s.program_select(channel, fid, 128 if channel == 9 else 0, program, is_drums=channel == 9)
        s.control_change(channel, 10, {0: 48, 1: 85, 2: 40, 3: 70, 4: 64, 5: 74}.get(channel, 64))
    return s


def render(events, seconds, programs):
    s = synth(programs)
    end = round(seconds * RATE)
    result = np.zeros((end, 2), np.float32)
    cursor = 0
    for position, kind, channel, note, velocity in sorted(events, key=lambda e: (e[0], e[1])):
        frame = min(end, max(0, round(position * RATE)))
        if frame > cursor:
            result[cursor:frame] = np.frombuffer(s.generate_simple(frame - cursor), np.float32).reshape(-1, 2)
            cursor = frame
        if kind == 0:
            s.noteoff(channel, note)
        else:
            s.noteon(channel, note, velocity)
    if cursor < end:
        result[cursor:] = np.frombuffer(s.generate_simple(end - cursor), np.float32).reshape(-1, 2)
    return result


def note(events, at, channel, pitch, duration, velocity):
    events.append((at, 1, channel, pitch, max(1, min(127, int(velocity)))))
    events.append((at + duration, 0, channel, pitch, 0))


def save_midi(name, events, bpm, programs):
    midi = mido.MidiFile(ticks_per_beat=480)
    track = mido.MidiTrack()
    midi.tracks.append(track)
    track.append(mido.MetaMessage('set_tempo', tempo=mido.bpm2tempo(bpm)))
    for c, p in programs.items():
        track.append(mido.Message('program_change', channel=c, program=p))
    last = 0
    for at, kind, c, n, v in sorted(events, key=lambda e: (e[0], e[1])):
        tick = round(at * bpm / 60 * 480)
        track.append(mido.Message('note_on' if kind else 'note_off', channel=c, note=n, velocity=v, time=tick-last))
        last = tick
    midi.save(SCORES / (name + '.mid'))


def deliver(name, audio, extra):
    audio = np.asarray(audio, dtype=np.float64)
    peak = float(np.max(np.abs(audio)))
    if peak <= 1e-7:
        raise RuntimeError('Silent asset ' + name)
    audio *= .75 / peak
    path = OUT / name
    backup(path)
    if name.endswith('.ogg'):
        # FFmpeg avoids libsndfile's Windows Vorbis encoder crash on long buffers.
        intermediate=ROOT/'.utmp/audio-sources'/path.with_suffix('.wav').name
        sf.write(intermediate,audio,RATE,subtype='PCM_16')
        subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-y','-i',str(intermediate),
                        '-c:a','libvorbis','-q:a','6',str(path)],check=True)
        intermediate.unlink()
    else:
        fade = min(180, len(audio)//5)
        audio[:fade] *= np.linspace(0, 1, fade)
        audio[-fade:] *= np.linspace(1, 0, fade)
        sf.write(path, audio, RATE, subtype='PCM_16')
    RECORDS.append(dict(name=name, seconds=len(audio)/RATE, channels=1 if audio.ndim == 1 else 2,
                        sha256=hashlib.sha256(path.read_bytes()).hexdigest(), **extra))
    print('Created ' + name, flush=True)


def music(name, bpm, bars, mode):
    beat = 60 / bpm
    seconds = bars * 4 * beat
    boss = mode == 'boss'
    lobby = mode == 'lobby'
    programs = {0: 0 if lobby else 60, 1: 48, 2: 42, 3: 46 if lobby else 61,
                4: 52, 5: 46 if lobby else 45, 9: 0}
    # Original 8-bar functional harmony, extended into contrasting phrases.
    chords = [(50,3),(46,4),(43,3),(45,4),(50,3),(48,4),(46,4),(45,4)] if boss else [
        (50,4),(47,3),(43,4),(45,4),(52,3),(45,4),(50,4),(45,4)]
    melody_a = [[74,78,81,78],[76,74,71,74],[71,74,79,78],[76,73,69,73],
                [76,79,83,81],[79,76,73,76],[78,81,86,81],[76,73,71,73]]
    melody_b = [[81,79,78,74],[78,76,74,71],[79,81,83,79],[81,79,76,73],
                [83,81,79,76],[81,79,76,73],[86,83,81,78],[79,76,73,69]]
    if boss:
        melody_a = [[74,77,81,77],[74,70,77,74],[74,70,67,70],[73,76,81,79],
                    [77,81,86,81],[79,76,72,76],[77,74,70,74],[76,73,69,73]]
        melody_b = [[86,84,81,77],[82,81,77,74],[79,77,74,70],[81,79,76,73],
                    [86,81,77,74],[84,79,76,72],[82,77,74,70],[81,76,73,69]]
    events = []
    for bar in range(bars):
        at = bar * 4 * beat
        root, third = chords[bar % 8]
        chord = [root, root+third, root+7]
        section = bar // 8
        intensity = .85 if section % 4 == 0 else 1.0 if section % 4 == 1 else .92 if section % 4 == 2 else 1.08
        # Sustained warm string voicings, articulated bass, and answering harp figures.
        for p in chord:
            note(events, at+.025, 1, p+12, beat*3.85, (34 if lobby else 46)*intensity)
        for step in (0, 2):
            note(events, at+step*beat, 2, root-12, beat*1.75, 48 if lobby else 72)
        for step in range(8):
            pitch = chord[(step + (bar%2)) % 3]+12
            note(events, at+(step*.5+.02)*beat, 3 if lobby else 5, pitch, beat*.4,
                 (43 if lobby else 57) + (4 if step%2 == 0 else -3))
        phrase = (melody_b if section%2 else melody_a)[bar%8]
        for step, p in enumerate(phrase):
            if bar%8 == 7 and step == 3:
                continue
            pitch = p-12 if lobby else p
            duration = beat*(1.45 if step == 3 else .7)
            note(events, at+step*beat, 0, pitch, duration, (58 if lobby else 71)*intensity)
            if section%4 == 3 and step in (0,2) and not lobby:
                note(events, at+step*beat+.015, 3, pitch-12, beat*.8, 51)
        if boss:
            for p in [root,root+7,root+third+12]:
                note(events, at+.05, 4, p+12, beat*3.65, 51 if section%2 else 40)
        if not lobby:
            for step in range(8):
                pos=at+step*.5*beat
                note(events,pos,9,42,.07,36 if step%2 else 47)
            for step in (0,2,3.5):
                note(events,at+step*beat,9,36,.12,83 if boss else 72)
            for step in (1,3):
                note(events,at+step*beat,9,38,.13,75 if boss else 62)
            if bar%8==0:
                note(events,at,9,49,.7,65)
            if bar%8==7:
                for i in range(4):
                    note(events,at+(3+i*.25)*beat,9,45-i%3,.12,52+i*8)
    # Repeat twice to reach a stable loop state; select the second period.
    save_midi(name, events, bpm, programs)
    repeated = events + [(at+seconds,k,c,n,v) for at,k,c,n,v in events]
    audio = render(repeated,seconds*2+.1,programs)
    start=round(seconds*RATE);length=round(seconds*RATE)
    audio=audio[start:start+length].copy()
    dry=audio.copy()
    for delay,gain in ((.043,.12),(.097,.08),(.173,.045),(.271,.025)):
        audio += np.roll(dry[:,::-1],round(delay*RATE),axis=0)*gain
    # A 3ms tail bridge suppresses a PCM boundary click without fading the loop.
    count=132
    audio[-count:] += np.linspace(0,1,count)[:,None]*(audio[0]-audio[-1])
    deliver(name+'.ogg',audio,dict(method='Original MIDI composition / GeneralUser GS sampled instruments',
        bpm=bpm,bars=bars,loop=True,score='Docs/Art/AudioScores/'+name+'.mid',
        instruments=['piano','warm strings','cello','harp'] if lobby else ['French horn','brass','strings','toms','drum kit']+(['choir'] if boss else [])))


def noise(seconds, low, high, decay=0):
    t=np.arange(round(seconds*RATE))/RATE
    x=sosfilt(butter(3,[low,high],btype='bandpass',fs=RATE,output='sos'),RNG.normal(0,1,len(t)))
    return x*np.exp(-decay*t)


def resonance(seconds, base, decay, partials):
    t=np.arange(round(seconds*RATE))/RATE
    y=np.zeros_like(t)
    for ratio,gain in partials:
        y+=gain*np.sin(2*np.pi*base*ratio*t)*np.exp(-decay*(1+ratio*.15)*t)
    return y


def effects():
    specifications = {'button':.1,'card_play':.3,'card_flip':.25,'stamp':.4,'memo':.2,'hit':.4,
                      'magic':.5,'heal':.6,'buff':.5,'chain':.8,'critical':.5,'part_break':.8,
                      'victory':2.5,'defeat':2.5,'wave':.65,'cutin':.7,'reward':.8}
    for key,seconds in specifications.items():
        t=np.arange(round(seconds*RATE))/RATE
        y=np.zeros_like(t)
        if key in ('button','card_play','card_flip'):
            center={'button':.025,'card_play':.11,'card_flip':.12}[key]
            y=noise(seconds,1100,8500)*np.exp(-((t-center)/(.018 if key=='button' else .065))**2)*.5
            offset=round((.025 if key=='button' else .15)*RATE)
            q=resonance(seconds-offset/RATE,190 if key=='card_play' else 560,48,[(1,.7),(2.8,.23),(5.1,.08)])
            y[offset:offset+len(q)]+=q*.65
        elif key in ('stamp','hit','wave','cutin'):
            y=noise(seconds,80,6500,19)*(.6 if key=='hit' else .3)
            y+=np.sin(2*np.pi*(72*t+3.5*(1-np.exp(-t*36))))*np.exp(-t*(13 if key=='stamp' else 17))
            y+=resonance(seconds,720,21,[(1,.18),(1.73,.12),(2.47,.08)])
            if key=='cutin':
                y+=noise(seconds,600,9500)*np.sin(np.pi*t/seconds)**4*.5
        elif key=='memo':
            y=np.sin(2*np.pi*(430*t+450*t*t))*np.exp(-25*t)+noise(seconds,1600,7000,40)*.18
        elif key in ('part_break','critical','chain','reward'):
            for i in range(7 if key=='part_break' else 4):
                pos=int(i*(.035 if key=='part_break' else .055)*RATE)
                dur=seconds-pos/RATE
                q=resonance(dur,(1600 if key=='part_break' else 780)*1.22**i,10+i,
                            [(1,.4),(1.47,.18),(2.31,.12)])
                y[pos:pos+len(q)]+=q
            y+=noise(seconds,2000,12000,18)*(.8 if key=='part_break' else .25)
            if key=='part_break':y+=resonance(seconds,72,7,[(1,.8),(1.8,.2)])
        else:
            events=[]
            if key=='victory':
                notes=[(62,0,.22),(66,.22,.22),(69,.44,.25),(74,.7,1.5)]
                programs={0:61,1:48}
                for p,at,d in notes:note(events,at,0,p,d,95)
                for p in (50,62,66,69,74):note(events,.7,1,p,1.25,65)
            elif key=='defeat':
                notes=[(69,0,.45),(65,.45,.45),(62,.9,1.2)]
                programs={0:42,1:48}
                for p,at,d in notes:note(events,at,0,p,d,75)
                for p in (50,57,62,65):note(events,.9,1,p,1.1,52)
            else:
                notes=[(p,i*.07,.22) for i,p in enumerate([72,76,79,84] if key=='heal' else [67,72,79,84])]
                programs={0:10 if key in ('magic','heal') else 61}
                for p,at,d in notes:note(events,at,0,p,min(d,seconds-at-.04),78)
            y=render(events,seconds,programs).mean(axis=1)
        deliver('sfx_'+key+'.wav',y,dict(method='Original layered Foley / sampled instrument cue',optional=key in ('wave','cutin','reward')))


if __name__=='__main__':
    effects()
    music('bgm_lobby',90,32,'lobby')
    music('bgm_battle',112,40,'battle')
    music('bgm_boss',128,64,'boss')
    report=dict(method='Original arrangements and Foley; offline TinySoundFont rendering',
        sampleRate=RATE,soundFont=dict(name='GeneralUser GS 2.0.3',author='S. Christian Collins',
        source='https://www.schristiancollins.com/generaluser',
        license='Docs/Art/Licenses/GeneralUser-GS-LICENSE.txt',sha256=hashlib.sha256(FONT.read_bytes()).hexdigest()),assets=RECORDS)
    (ROOT/'Docs/Art/v2_audio_delivery.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
