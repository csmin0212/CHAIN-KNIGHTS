"""Inspect delivered hero sheets and render a before/after and motion contact sheet."""
import hashlib
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[2]
JOBS=['warrior','guardian','mage','priest']
PREVIEW=ROOT/'Docs/Art/TownPreviews'

def main():
    errors=[];rows=[];frames=[]
    font=ImageFont.truetype(str(ROOT/'Assets/Resources/Fonts/Pretendard-Medium.ttf'),18)
    compare=Image.new('RGB',(1000,720),'#e5decd');d=ImageDraw.Draw(compare)
    d.text((20,8),'HD-2D heroes / BEFORE | WALK | RUN (3x nearest)',font=font,fill='#302b2b')
    for ji,job in enumerate(JOBS):
        job_palette=set()
        y=40+ji*166;d.text((10,y+144),job,font=font,fill='#302b2b')
        for mi,motion in enumerate(['walk','run']):
            filename='lobby_sprite_'+job+('_run' if motion=='run' else '')+'.png'
            path=ROOT/'Assets/Resources/Art/Lobby'/filename
            im=Image.open(path).convert('RGBA');a=np.array(im)
            rgb={tuple(x) for x in a[a[:,:,3]>0][:,:3]};alpha=set(np.unique(a[:,:,3]).tolist())
            job_palette.update(rgb)
            if im.size!=(128,192):errors.append(filename+': size')
            if alpha!={0,255}:errors.append(filename+': alpha')
            if len(rgb)>24:errors.append(filename+': colors')
            if (0,0,0) in rgb:errors.append(filename+': black opaque pixels')
            if any(min(int(r),int(b))-int(g)>90 for r,g,b in rgb):errors.append(filename+': magenta remains')
            boxes=[]
            for r in range(4):
                if not np.array_equal(a[r*48:(r+1)*48,32:64],a[r*48:(r+1)*48,96:128]):errors.append(filename+': standing duplicate')
                for c in range(4):
                    box=im.crop((c*32,r*48,(c+1)*32,(r+1)*48)).getchannel('A').getbbox();boxes.append(box)
                    if not box:errors.append(filename+': empty cell')
                    elif not 45<=box[3]<=47:errors.append(filename+': foot baseline '+str(box))
            rows.append(dict(name='char_'+job+'_'+motion,file=path.relative_to(ROOT).as_posix(),size=list(im.size),opaque_colors=len(rgb),alpha=sorted(alpha),cell_bounds=boxes,sha256=hashlib.sha256(path.read_bytes()).hexdigest()))
            for r in range(4):
                sprite=im.crop((32,r*48,64,(r+1)*48)).resize((96,144),Image.Resampling.NEAREST)
                compare.paste(sprite,(500*mi+110+r*96,y),sprite)
            if mi==0:
                old=Image.open(ROOT/'Docs/Art/Archive/before_hd2d_heroes_2026-11-02'/filename).convert('RGBA')
                sprite=old.crop((32,0,64,48)).resize((96,144),Image.Resampling.NEAREST)
                compare.paste(sprite,(10,y),sprite)
        if len(job_palette)>24:errors.append(job+': walk/run combined >24 colors')
    compare.save(PREVIEW/'heroes_before_after.png')
    for frame in range(4):
        canvas=Image.new('RGB',(900,680),'#e5decd');draw=ImageDraw.Draw(canvas)
        draw.text((12,5),'WALK (left) / RUN (right) - down / left / right / up',font=font,fill='#302b2b')
        for ji,job in enumerate(JOBS):
            y=35+ji*160;draw.text((5,y+4),job,font=font,fill='#302b2b')
            for mi,motion in enumerate(['walk','run']):
                im=Image.open(ROOT/'Assets/Resources/Art/Lobby'/('lobby_sprite_'+job+('_run' if motion=='run' else '')+'.png')).convert('RGBA')
                for r in range(4):
                    sprite=im.crop((frame*32,r*48,(frame+1)*32,(r+1)*48)).resize((96,144),Image.Resampling.NEAREST)
                    canvas.paste(sprite,(65+mi*420+r*96,y),sprite)
        frames.append(canvas)
    frames[0].save(PREVIEW/'heroes_motion.gif',save_all=True,append_images=frames[1:],duration=150,loop=0)
    result=dict(date='2026-11-02',expected=8,completed=len(rows),assets=rows,errors=errors,visual_review='Directions inspected manually; technical audit does not establish limb anatomy or perfect walk quality.')
    (ROOT/'Docs/Art/hd2d_heroes_audit.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    print(json.dumps(dict(completed=len(rows),errors=errors)))
    return bool(errors)

if __name__=='__main__':raise SystemExit(main())
