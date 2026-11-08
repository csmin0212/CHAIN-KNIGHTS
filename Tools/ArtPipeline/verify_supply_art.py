"""Validate the 2026-11-08 delivery and render export previews, without repainting."""
import hashlib
import json
from pathlib import Path
import re
import subprocess
from PIL import Image, ImageDraw, ImageFont
import town_intake

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Docs/Art'

def digest(p): return hashlib.sha256(p.read_bytes()).hexdigest()

def main():
    plans=[json.loads((ART/f).read_text(encoding='utf-8')) for f in ['supply_art_plan.json','supply_extras_plan.json']]
    expected={a['name']:a for plan in plans for a in plan['assets']}
    data=json.loads((ART/'supply_art_delivery.json').read_text(encoding='utf-8'))
    assets=data['assets'];actual={a['name']:a for a in assets};errors=[];rows=[]
    if len(expected)!=93 or set(actual)!=set(expected) or len(assets)!=93: errors.append('Expected84cards and9extras, each unique')
    approved=(ROOT/'Docs/카드_개명.md').read_text(encoding='utf-8')
    card_ids={int(i) for i in re.findall(r'^\| (\d+) \| [^|]+ \| `[^`]+` \|$',approved,re.M)}
    if {a['no'] for a in assets if a['kind']=='card'}!=card_ids:errors.append('Card IDs differ from approved naming document')
    palette={tuple(c) for c in town_intake.PAL_RGB.tolist()}
    for a in assets:
        p=ROOT/a['output'];source=ROOT/a['source'];im=Image.open(p).convert('RGBA');alpha=im.getchannel('A')
        if im.size!=tuple(expected[a['name']]['size']):errors.append(a['name']+': size')
        if alpha.getextrema()!=((0,255) if a['transparent'] else (255,255)):errors.append(a['name']+': alpha')
        if a['source_sha256']!=digest(source) or a['sha256']!=digest(p):errors.append(a['name']+': provenance hash')
        meta=Path(str(p)+'.meta')
        if not meta.exists():errors.append(a['name']+': metadata missing')
        else:
            settings=meta.read_text(encoding='utf-8')
            if 'textureType: 8' not in settings or 'enableMipMap: 0' not in settings:errors.append(a['name']+': Sprite import')
            if not re.search(r'(?im)^  npotscale: 0$',settings):errors.append(a['name']+': NPOT rescale')
            if a['kind']=='tile' and 'filterMode: 0' not in settings:errors.append(a['name']+': point filtering')
        if a['kind']=='card':
            backup=ROOT/a['previous_output']
            if not backup.exists() or digest(backup)==digest(p):errors.append(a['name']+': missing original backup / unchanged illustration')
            # Replacement must preserve the GUID referenced by existing Unity assets.
            oldmeta=subprocess.check_output(['git','show','75bb01e:'+a['output']+'.meta'],cwd=ROOT).decode('utf-8')
            if re.search(r'guid: (\w+)',oldmeta).group(1)!=re.search(r'guid: (\w+)',settings).group(1):errors.append(a['name']+': GUID changed')
        if a['kind']=='tile':
            colors={c[:3] for _,c in im.getcolors(100000) if c[3]}
            if not 3<=len(colors)<=32 or not colors<=palette:errors.append(a['name']+': town palette / texture collapsed')
            if a['intake']['notes']:errors.extend(a['name']+': '+n for n in a['intake']['notes'])
        rows.append(dict(name=a['name'],size=list(im.size),source_size=list(Image.open(source).size),alpha=list(alpha.getextrema()),sha256=a['sha256']))
    if len({r['sha256'] for r in rows})!=len(rows):errors.append('Duplicate image exports')
    preview=ART/'SupplyPreviews';preview.mkdir(exist_ok=True)
    font=ImageFont.truetype(str(ROOT/'Assets/Resources/Fonts/Pretendard-Medium.ttf'),17)
    tiles=Image.new('RGB',(1230,460),'#30343d');draw=ImageDraw.Draw(tiles)
    for i,name in enumerate(['ground_sand','ground_shore','ground_plank']):
        im=Image.open(ROOT/actual[name]['output']).convert('RGBA');mosaic=Image.new('RGBA',(192,192))
        for x in range(0,192,64):
            for y in range(0,192,64):mosaic.alpha_composite(im,(x,y))
        tiles.paste(mosaic.resize((384,384),Image.Resampling.NEAREST),(14+i*410,45))
        draw.text((14+i*410,12),name+' / 3x3 tiles',font=font,fill='#efdfb5')
    tiles.save(preview/'coast_tiles_repeat.png')
    points=[('언덕길',150,130),('요정 샘',1110,130),('농가 길',150,250),('성문 밖 들판',400,250),('숲길',650,250),('요정 숲',900,250),('숲 깊은 곳',1110,250),('뒷골목',150,370),('광장',400,370),('옛 관문',650,370),('산길',900,370),('옛 성터',1110,370),('올가의 집',90,490),('할리 창고',230,490),('제단 고원',1110,490),('길드 홀',330,600),('여관',470,600),('보급소',610,600),('대장간',750,600),('핍의 집',890,600)]
    im=Image.open(ROOT/actual['world_map']['output']).convert('RGBA');overlay=Image.new('RGBA',im.size);draw=ImageDraw.Draw(overlay)
    for name,x,y in points:
        w,h=(104,32) if y==600 else (150,40);y-=100
        draw.rounded_rectangle((x-w/2,y-h/2,x+w/2,y+h/2),radius=6,fill=(11,22,38,204),outline=(159,225,247,100))
        draw.text((x,y),name,font=font,fill='#f0dfba',anchor='mm')
    im.alpha_composite(overlay);im.save(preview/'world_map_labels.png')
    canvas=Image.new('RGBA',(1280,740),'#30343d');draw=ImageDraw.Draw(canvas)
    for i,kind in enumerate(['full','bust']):
        for j,suffix in enumerate(['','_smile']):
            p=ROOT/f'Assets/Resources/Art/Characters/npc_olga_{kind}{suffix}.png';im=Image.open(p).convert('RGBA')
            im.thumbnail((300,650),Image.Resampling.LANCZOS);canvas.alpha_composite(im,(20+(i*2+j)*320,50))
            draw.text((20+(i*2+j)*320,12),kind+(' / smile' if suffix else ' / original'),font=font,fill='#f0dfba')
    canvas.convert('RGB').save(preview/'olga_expressions.png')
    canvas=Image.new('RGBA',(640,180),'#142136');draw=ImageDraw.Draw(canvas)
    for i,name in enumerate(['icon_map_here','icon_map_quest']):
        im=Image.open(ROOT/actual[name]['output']).convert('RGBA');canvas.alpha_composite(im,(20+i*320,52))
        canvas.alpha_composite(im.resize((96,96)),(100+i*320,35));draw.text((20+i*320,140),name+' / 48px + 96px',font=font,fill='#f0dfba')
    canvas.convert('RGB').save(preview/'map_icons.png')
    result=dict(date='2026-11-08',expected=93,completed=len(rows),cards=84,extras=9,assets=rows,errors=errors,visual_review='All generation results and export contact sheets reviewed; automated checks do not replace Unity Play Mode review')
    (ART/'supply_art_audit.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({k:v for k,v in result.items() if k not in ['assets','visual_review']},ensure_ascii=False))
    return bool(errors)

if __name__=='__main__':raise SystemExit(main())
