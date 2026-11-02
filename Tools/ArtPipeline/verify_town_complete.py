"""Audit all fifty Town assets and the regeneration provenance, without Unity."""
import hashlib
import json
from pathlib import Path
import re
import importlib.util
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[2]

def main():
    spec=importlib.util.spec_from_file_location('town_intake',ROOT/'Tools/ArtPipeline/town_intake.py')
    intake=importlib.util.module_from_spec(spec);spec.loader.exec_module(intake)
    palette={tuple(c) for c in intake.PAL_RGB.tolist()}
    reports={a['name']:a for a in json.loads((ROOT/'Docs/Art/TownPreviews/intake_report.json').read_text(encoding='utf-8'))}
    delivery_path=ROOT/'Docs/Art/town_remaining_delivery.json'
    delivery=json.loads(delivery_path.read_text(encoding='utf-8'))
    own={a['name']:a for a in delivery['assets']}
    errors=[];rows=[]
    for no,name,w,h,kind,seam,ko in intake.ASSETS[:50]:
        path=ROOT/'Assets/Resources/Art/Town'/(name+'.png')
        if not path.exists():errors.append(name+': missing');continue
        im=Image.open(path).convert('RGBA');rgba=im.getcolors(100000)
        colors={c[:3] for _,c in rgba if c[3]};alpha={c[3] for _,c in rgba}
        if im.size!=(w,h):errors.append(name+': dimensions')
        if not colors<=palette:errors.append(name+': outside palette')
        if len(colors)>32:errors.append(name+': colors')
        if alpha != ({255} if kind=='tile' else {0,255}):errors.append(name+': alpha')
        if not im.getchannel('A').getbbox():errors.append(name+': empty')
        meta=Path(str(path)+'.meta')
        if not meta.exists():errors.append(name+': missing metadata')
        else:
            txt=meta.read_text(encoding='utf-8')
            for setting in ['filterMode: 0','enableMipMap: 0','textureCompression: 0','textureType: 8']:
                if setting not in txt:errors.append(name+': '+setting)
        report=reports.get(name)
        if report and report['notes']:errors.extend(name+': '+s for s in report['notes'])
        sha=hashlib.sha256(path.read_bytes()).hexdigest()
        if name in own:
            item=own[name];source=ROOT/item['source']
            if not source.exists():errors.append(name+': source missing')
            else:item['source_sha256']=hashlib.sha256(source.read_bytes()).hexdigest()
            item['sha256']=sha;item['intake']=report;item['output']=path.relative_to(ROOT).as_posix()
        rows.append(dict(name=name,size=[w,h],kind=kind,colors=len(colors),alpha=sorted(alpha),bounds=im.getchannel('A').getbbox(),sha256=sha,seam=report.get('seam',{}) if report else {}))
    if len(own)!=35:errors.append('Expected 35 regenerated Town assets')
    # Exercise the palette cap against >32 known palette colors, preserving alpha and membership.
    import numpy as np
    sample=np.zeros((2,len(intake.PAL_RGB),4),dtype=np.uint8)
    sample[0,:,:3]=intake.PAL_RGB;sample[0,:,3]=255
    limited=intake.limit_sprite_colors(sample)
    rgb={tuple(c[:3]) for c in limited[limited[:,:,3]>0]}
    if len(rgb)>32 or not rgb<=palette or not np.array_equal(sample[:,:,3],limited[:,:,3]):errors.append('Palette cap regression')
    if not np.array_equal(limited,intake.limit_sprite_colors(limited)):errors.append('Palette cap not idempotent')
    result=dict(date='2026-11-02',expected=50,completed=len(rows),new_assets=35,intake_warnings=sum(bool(a['notes']) for a in reports.values()),assets=rows,errors=errors)
    (ROOT/'Docs/Art/town_complete_audit.json').write_text(json.dumps(result,indent=2,ensure_ascii=False),encoding='utf-8')
    delivery_path.write_text(json.dumps(delivery,indent=2,ensure_ascii=False),encoding='utf-8')
    font=ImageFont.truetype(str(ROOT/'Assets/Resources/Fonts/Pretendard-Medium.ttf'),17)
    for label,lo,hi in [('exterior',11,19),('interior',20,24),('field',25,26)]:
        selected=[a for a in intake.ASSETS[:50] if lo<=a[0]<=hi]
        canvas=Image.new('RGB',(1200,((len(selected)+3)//4)*280+50),'#343842');draw=ImageDraw.Draw(canvas)
        draw.text((18,10),label+' / game exports (nearest-neighbor)',font=font,fill='#efdfb5')
        for i,(_,name,w,h,kind,_,_) in enumerate(selected):
            x=(i%4)*300;y=(i//4)*280+45
            im=Image.open(ROOT/'Assets/Resources/Art/Town'/(name+'.png')).convert('RGBA')
            if kind=='tile':
                tile=Image.new('RGBA',(w*2,h*2))
                for tx in range(2):
                    for ty in range(2):tile.alpha_composite(im,(tx*w,ty*h))
                im=tile
            scale=min(3,280//im.width,232//im.height);scale=max(1,scale)
            sprite=im.resize((im.width*scale,im.height*scale),Image.Resampling.NEAREST)
            canvas.paste(sprite,(x+(300-sprite.width)//2,y+232-sprite.height),sprite)
            draw.text((x+8,y+236),name+' '+str(w)+'x'+str(h),font=font,fill='#efdfb5')
        canvas.save(ROOT/'Docs/Art/TownPreviews'/('town_'+label+'_complete.png'))
    print(json.dumps({k:v for k,v in result.items() if k!='assets'},ensure_ascii=False))
    return bool(errors)

if __name__=='__main__':raise SystemExit(main())
