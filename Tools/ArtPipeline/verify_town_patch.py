"""Audit the dirt revision/plain wall and render repeated tiles, without repainting art."""
import hashlib
import importlib.util
import json
from pathlib import Path
import uuid
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[2]

def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()

def edge_delta(image):
    a=np.array(image.convert('RGB'),dtype=float)
    lum=a@np.array([.2126,.7152,.0722]);inside=lum[8:-8,8:-8].mean()
    return [round(float(b.mean()-inside),2) for b in [lum[:2],lum[-2:],lum[:,:2],lum[:,-2:]]]

def main():
    sp=importlib.util.spec_from_file_location('intake',ROOT/'Tools/ArtPipeline/town_intake.py')
    intake=importlib.util.module_from_spec(sp);sp.loader.exec_module(intake)
    path=ROOT/'Docs/Art/town_patch_delivery.json';data=json.loads(path.read_text(encoding='utf-8'))
    reports={a['name']:a for a in json.loads((ROOT/'Docs/Art/TownPreviews/intake_report.json').read_text(encoding='utf-8'))}
    palette={tuple(c) for c in intake.PAL_RGB.tolist()};errors=[];rows=[]
    for a in data['assets']:
        target=ROOT/a['output'];im=Image.open(target).convert('RGBA')
        colors={c[:3] for _,c in im.getcolors(100000) if c[3]>0}
        if im.size!=tuple(a['size']):errors.append(a['name']+': size')
        if len(colors)>32 or not colors<=palette:errors.append(a['name']+': palette')
        alpha={c[3] for _,c in im.getcolors(100000)}
        if alpha!=({255} if a['kind']=='tile' else {0,255}):errors.append(a['name']+': alpha')
        if reports[a['name']]['notes']:errors.extend(reports[a['name']]['notes'])
        meta=Path(str(target)+'.meta')
        if not meta.exists():
            meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nTextureImporter:\n  externalObjects: {}\n  serializedVersion: 13\n  textureType: 8\n  spriteMode: 1\n  spriteMeshType: 0\n  spritePixelsToUnits: 100\n  alphaIsTransparency: 1\n  nPOTScale: 0\n  maxTextureSize: 2048\n  textureCompression: 0\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    filterMode: 0\n    wrapU: 0\n    wrapV: 1\n    wrapW: 1\n',encoding='utf-8')
        settings=meta.read_text(encoding='utf-8')
        for setting in ['textureType: 8','filterMode: 0','enableMipMap: 0','textureCompression: 0']:
            if setting not in settings:errors.append(a['name']+': '+setting)
        a['sha256']=digest(target);a['source_sha256']=digest(ROOT/a['source']);a['intake']=reports[a['name']]
        rows.append(dict(name=a['name'],size=list(im.size),colors=len(colors),sha256=a['sha256'],seam=reports[a['name']]['seam']))
    before=Image.open(ROOT/'Docs/Art/Archive/before_town_patch_2026-11-05/ground_dirt.png').convert('RGBA')
    after=Image.open(ROOT/'Assets/Resources/Art/Town/ground_dirt.png').convert('RGBA')
    deltas=dict(before=edge_delta(before),after=edge_delta(after))
    if max(abs(v) for v in deltas['after'])>8:errors.append('Dirt edge band differs in brightness from interior')
    font=ImageFont.truetype(str(ROOT/'Assets/Resources/Fonts/Pretendard-Medium.ttf'),21)
    canvas=Image.new('RGB',(1120,600),'#30343d');draw=ImageDraw.Draw(canvas)
    for i,im in enumerate([before,after]):
        mosaic=Image.new('RGBA',(128,128))
        for x in [0,64]:
            for y in [0,64]:mosaic.alpha_composite(im,(x,y))
        canvas.paste(mosaic.resize((512,512),Image.Resampling.NEAREST),(20+i*560,55))
        draw.text((20+i*560,15),['BEFORE / bright border','AFTER / repeated 2x2'][i],font=font,fill='#f2efe8')
    preview=ROOT/'Docs/Art/QuestRankPreviews';canvas.save(preview/'dirt_before_after.png')
    canvas=Image.new('RGBA',(1100,520),'#30343d');draw=ImageDraw.Draw(canvas)
    for row,name in enumerate(['prop_wall_town','prop_wall_plain']):
        tile=Image.open(ROOT/'Assets/Resources/Art/Town'/(name+'.png')).convert('RGBA')
        strip=Image.new('RGBA',(528,88))
        for x in range(0,528,tile.width):strip.alpha_composite(tile,(x,0))
        canvas.alpha_composite(strip.resize((1056,176),Image.Resampling.NEAREST),(20,55+row*250))
        draw.text((20,15+row*250),['BEFORE / arrow slits repeated','AFTER / plain wall at native tile scale'][row],font=font,fill='#f2efe8')
    canvas.convert('RGB').save(preview/'wall_before_after.png')
    (ROOT/'Docs/Art/town_patch_audit.json').write_text(json.dumps(dict(date='2026-11-05',completed=len(rows),assets=rows,edge_brightness_delta=deltas,errors=errors),ensure_ascii=False,indent=2),encoding='utf-8')
    path.write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps(dict(completed=len(rows),edge_brightness_delta=deltas,errors=errors)))
    return bool(errors)

if __name__=='__main__':raise SystemExit(main())
