"""Read-only audit of the Oct 30 lobby sprites, icons, fonts and audio delivery."""
from pathlib import Path
import hashlib
import json
import numpy as np
import soundfile as sf
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]
errors=[]
items=[]
def require(ok,message):
    if not ok: errors.append(message)

for manifest in ('v2_lobby_delivery.json','v2_lobby_icons_delivery.json'):
    data=json.loads((ROOT/'Docs/Art'/manifest).read_text(encoding='utf-8-sig'))
    require(len(data['assets'])==(9 if 'icons' not in manifest else 8),manifest+': count')
    for a in data['assets']:
        path=ROOT/'Assets/Resources/Art'/a['name']
        if not path.exists(): errors.append('Missing '+a['name']);continue
        im=Image.open(path).convert('RGBA')
        expected=(128,192) if a['name'].startswith('Lobby/') else (a['size'],a['size'])
        require(im.size==expected,a['name']+': dimensions')
        require(im.getchannel('A').getextrema()==(0,255),a['name']+': transparency')
        require(hashlib.sha256(path.read_bytes()).hexdigest()==a['sha256'],a['name']+': hash')
        require(path.with_suffix('.png.meta').exists(),a['name']+': metadata')
        if a['name'].startswith('Lobby/'):
            require(len(im.getcolors(256) or [None]*257)<=24,a['name']+': palette >24')
            require(set(im.getchannel('A').getdata())=={0,255},a['name']+': antialias')
            for row in range(4):
                for col in range(4):
                    cell=im.crop((col*32,row*48,(col+1)*32,(row+1)*48))
                    bounds=cell.getchannel('A').getbbox()
                    require(bounds is not None,a['name']+f': empty frame {row},{col}')
                    if bounds:
                        require(bounds[3]==46,a['name']+f': foot baseline {row},{col}')
                        require(bounds[0]>=1 and bounds[2]<=31,a['name']+f': horizontal clipping {row},{col}')
            require(a.get('source') and Path(a['source']).exists(),a['name']+': source')
        items.append(dict(name=a['name'],size=im.size))

audio=json.loads((ROOT/'Docs/Art/v2_audio_delivery.json').read_text(encoding='utf-8'))
require(len(audio['assets'])==20,'audio: expected17 required +3 optional')
for a in audio['assets']:
    path=ROOT/'Assets/Resources/Audio'/a['name']
    if not path.exists():errors.append('Missing '+a['name']);continue
    signal,rate=sf.read(path,always_2d=True)
    info=sf.info(path)
    require(rate==44100,a['name']+': sample rate')
    require(len(signal)>0 and np.isfinite(signal).all(),a['name']+': invalid samples')
    require(np.max(np.abs(signal))<.99,a['name']+': clipping')
    require(np.sqrt(np.mean(signal**2))>.003,a['name']+': silent')
    require(abs(len(signal)/rate-a['seconds'])<.003,a['name']+': duration')
    require(hashlib.sha256(path.read_bytes()).hexdigest()==a['sha256'],a['name']+': hash')
    require(path.with_suffix(path.suffix+'.meta').exists(),a['name']+': metadata')
    if a['name'].startswith('bgm_'):
        require(signal.shape[1]==2,a['name']+': expected stereo')
        seam=float(np.max(np.abs(signal[-1]-signal[0])))
        require(seam<.06,a['name']+': loop seam '+str(seam))
        require((ROOT/a['score']).exists(),a['name']+': MIDI score')
    else:
        require(signal.shape[1]==1 and info.subtype=='PCM_16',a['name']+': expected16bit mono')
    items.append(dict(name=a['name'],seconds=len(signal)/rate,peak=float(np.max(np.abs(signal)))))

for font in ('Pretendard-Black.ttf','Pretendard-ExtraBold.ttf','Pretendard-Medium.ttf','Cinzel-Bold.ttf'):
    path=ROOT/'Assets/Resources/Fonts'/font
    require(path.exists() and path.stat().st_size>10000,'Missing font '+font)

report=dict(date='2026-10-30',images=17,audio=20,fonts=4,assets=items,errors=errors)
(ROOT/'Docs/Art/v2_additions_audit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({k:v for k,v in report.items() if k!='assets'},ensure_ascii=False))
raise SystemExit(bool(errors))
