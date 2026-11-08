"""Audit the four prologue assets and build previews from the actual exports."""
import hashlib
import json
from pathlib import Path
import re
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageOps

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Docs/Art'

def main():
    data=json.loads((ART/'prologue_art_delivery.json').read_text(encoding='utf-8'));errors=[];rows=[]
    expected={'npc_granny_full':(1200,2000),'npc_granny_bust':(1200,1200),'lobby_sprite_granny':(128,192),'item_bookmark':(256,256)}
    if {a['name'] for a in data['assets']}!=set(expected) or len(data['assets'])!=4:errors.append('Expected four unique assets')
    for a in data['assets']:
        path=ROOT/a['output'];source=ROOT/a['source'];im=Image.open(path).convert('RGBA');alpha=im.getchannel('A')
        if im.size!=expected[a['name']]:errors.append(a['name']+': size')
        if alpha.getextrema()!=(0,255):errors.append(a['name']+': genuine alpha required')
        for key,p in [('sha256',path),('source_sha256',source)]:
            if hashlib.sha256(p.read_bytes()).hexdigest()!=a[key]:errors.append(a['name']+': '+key)
        settings=Path(str(path)+'.meta').read_text(encoding='utf-8')
        for setting in ['textureType: 8','enableMipMap: 0','textureCompression: 0']:
            if setting not in settings:errors.append(a['name']+': '+setting)
        if not re.search(r'(?im)^  npotscale: 0$',settings):errors.append(a['name']+': NPOT rescale')
        if a['kind']=='sheet':
            pixels=np.array(im);colors={tuple(c[:3]) for c in pixels.reshape(-1,4) if c[3]}
            if len(colors)>24 or set(np.unique(pixels[:,:,3]))!={0,255}:errors.append('Sheet palette/alpha')
            if 'filterMode: 0' not in settings:errors.append('Sheet point filter')
            if a['intake']['notes']:errors.extend(a['intake']['notes'])
            frames=[]
            for row in range(4):
                for col in range(4):
                    tile=im.crop((col*32,row*48,col*32+32,row*48+48));bbox=tile.getchannel('A').getbbox()
                    if bbox is None or bbox[0]<1 or bbox[2]>31 or bbox[3]!=47:errors.append('Sheet clipped frame / feet baseline: '+str((row,col,bbox)))
                    frames.append(dict(row=row,col=col,bounds=bbox))
                if not np.array_equal(pixels[row*48:(row+1)*48,32:64],pixels[row*48:(row+1)*48,96:128]):errors.append('Idle columns differ')
                if np.array_equal(pixels[row*48:(row+1)*48,:32],pixels[row*48:(row+1)*48,64:96]):errors.append('Missing alternating steps')
            rows.append(dict(name=a['name'],size=list(im.size),colors=len(colors),frames=frames))
        else:rows.append(dict(name=a['name'],size=list(im.size),bounds=alpha.getbbox()))
    town=(ROOT/'Assets/Scripts/Core/Town/Town.cs').read_text(encoding='utf-8')
    if not re.search(r'Key = "granny"[^\n]*SpriteKey = "granny"[^\n]*ArtKey = "granny"',town):errors.append('Granny sprite/art keys not connected in current Town.cs')
    preview=ART/'ProloguePreviews';preview.mkdir(exist_ok=True)
    font=ImageFont.truetype(str(ROOT/'Assets/Resources/Fonts/Pretendard-Medium.ttf'),21)
    canvas=Image.new('RGBA',(1300,800),'#30343d');draw=ImageDraw.Draw(canvas)
    for name,x,y,w,h,label in [('npc_granny_full',0,45,440,720,'피난민 할머니 · 전신'),('npc_granny_bust',460,45,540,540,'반신'),('item_bookmark',1040,75,256,256,'들국화 책갈피')]:
        a=next(a for a in data['assets'] if a['name']==name);im=Image.open(ROOT/a['output']).convert('RGBA');im=ImageOps.contain(im,(w,h),Image.Resampling.LANCZOS)
        canvas.alpha_composite(im,(x+(w-im.width)//2,y));draw.text((x+12,10),label,font=font,fill='#eedbb0')
    canvas.convert('RGB').save(preview/'characters_and_gift.png')
    sheet=Image.open(ROOT/'Assets/Resources/Art/Lobby/lobby_sprite_granny.png').convert('RGBA')
    sheet.resize((512,768),Image.Resampling.NEAREST).save(preview/'granny_sheet_4x.png')
    frames=[]
    for col in range(4):
        canvas=Image.new('RGBA',(512,250),'#30343d');draw=ImageDraw.Draw(canvas)
        for row,label in enumerate(['아래','왼쪽','오른쪽','위']):
            tile=sheet.crop((col*32,row*48,col*32+32,row*48+48)).resize((96,144),Image.Resampling.NEAREST)
            canvas.alpha_composite(tile,(16+row*128,28));draw.text((20+row*128,190),label,font=font,fill='#eedbb0')
        frames.append(canvas.convert('RGB'))
    frames[0].save(preview/'granny_walk.gif',save_all=True,append_images=frames[1:],duration=210,loop=0,disposal=2)
    report=dict(date='2026-11-09',expected=4,completed=len(rows),assets=rows,errors=errors,visual_review='All four generated sources and exported portraits, sprite direction/stride and gift reviewed; not a Unity Play Mode capture')
    (ART/'prologue_art_audit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({k:v for k,v in report.items() if k not in ['assets','visual_review']},ensure_ascii=False))
    return bool(errors)

if __name__=='__main__':raise SystemExit(main())
