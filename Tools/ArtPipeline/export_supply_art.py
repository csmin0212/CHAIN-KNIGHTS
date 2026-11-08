"""Normalize generated supply art; preserve existing images and Unity GUIDs."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import uuid
import time
from PIL import Image, ImageDraw, ImageFont, ImageOps
from types import SimpleNamespace
import town_intake

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT/'Docs/Art'

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def metadata(path, pixel=False):
    target = Path(str(path)+'.meta')
    if target.exists():
        return
    target.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nTextureImporter:\n  externalObjects: {}\n  serializedVersion: 13\n  textureType: 8\n  spriteMode: 1\n  spriteMeshType: 0\n  spritePixelsToUnits: 100\n  alphaIsTransparency: 1\n  nPOTScale: 0\n  maxTextureSize: 4096\n  textureCompression: 0\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    filterMode: '+('0' if pixel else '1')+'\n    wrapU: 1\n    wrapV: 1\n    wrapW: 1\n', encoding='utf-8')

def main():
    records = []
    prior_path = ART/'supply_art_delivery.json'
    prior = {a['name']:a for a in json.loads(prior_path.read_text(encoding='utf-8'))['assets']} if prior_path.exists() else {}
    for record in sorted((ART/'SupplyGenerationRecords').glob('*.json')):
        a = json.loads(record.read_text(encoding='utf-8'))
        source = ROOT/a['source']
        target = ROOT/a['output']
        assert target.is_relative_to(ROOT/'Assets/Resources/Art'), target
        backup = ART/'Archive/before_supply_2026-11-08'/target.relative_to(ROOT/'Assets/Resources/Art')
        previous = prior.get(a['name'])
        if previous and target.exists() and previous.get('source_sha256') == digest(source) and previous.get('sha256') == digest(target):
            records.append({**previous, **a})
            continue
        if target.exists() and not backup.exists():
            backup.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(target, backup)
        if a['kind'] == 'tile':
            spec = town_intake.find_asset(a['name'])
            assert spec, a['name']
            args = SimpleNamespace(size=None,bg='none',no_palette=False,out=str(target.parent),sheets=town_intake.SHEET_DIR)
            info, notes = town_intake.process(str(source),spec,args)
            assert info is not None, notes
            a['intake'] = info
            metadata(target, pixel=True)
            a.update(source_sha256=digest(source),sha256=digest(target),export_operation='town_intake native64x64 palette normalization; original generated pixels preserved in source')
            records.append(a)
            continue
        im = Image.open(source).convert('RGBA')
        size = tuple(a['size'])
        if a.get('transparent'):
            im = ImageOps.contain(im, size, Image.Resampling.LANCZOS)
            result = Image.new('RGBA', size)
            result.alpha_composite(im, ((size[0]-im.width)//2,(size[1]-im.height)//2))
        else:
            # Opaque images use a tiny center cover crop, without distorting objects.
            result = ImageOps.fit(im.convert('RGB'), size, Image.Resampling.LANCZOS)
        target.parent.mkdir(parents=True, exist_ok=True)
        pending = target.with_name(target.stem+'.exporting.png')
        result.save(pending)
        for attempt in range(5):
            try:
                os.replace(pending, target)
                break
            except OSError:
                if attempt == 4: raise
                time.sleep(0.4)
        metadata(target)
        a.update(source_sha256=digest(source), sha256=digest(target), export_operation='resolution normalization only; opaque center-cover crop or transparent contain; existing Unity metadata preserved')
        if backup.exists(): a['previous_output'] = backup.relative_to(ROOT).as_posix()
        records.append(a)
    manifest = dict(date='2026-11-08',mode='built-in image_gen',completed=len(records),assets=records)
    (ART/'supply_art_delivery.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    previews = ART/'SupplyPreviews';previews.mkdir(exist_ok=True)
    world = next((a for a in records if a['name']=='world_map'),None)
    if world:
        # Sharing copy only: keep the native generation source and its actual dimensions.
        ImageOps.fit(Image.open(ROOT/world['source']).convert('RGB'),(2400,1160),Image.Resampling.LANCZOS).save(previews/'world_map_2400x1160.png')
    cards = sorted([a for a in records if a['kind']=='card'],key=lambda a:a['no'])
    font = ImageFont.truetype(str(ROOT/'Assets/Resources/Fonts/Pretendard-Medium.ttf'),17)
    for page,start in enumerate(range(0,len(cards),12),1):
        subset=cards[start:start+12];canvas=Image.new('RGB',(1280,((len(subset)+3)//4)*285),'#24242c');draw=ImageDraw.Draw(canvas)
        for i,a in enumerate(subset):
            x=i%4*320;y=i//4*285
            thumb=Image.open(ROOT/a['output']).convert('RGB').resize((320,253),Image.Resampling.LANCZOS)
            canvas.paste(thumb,(x,y));draw.text((x+8,y+259),str(a['no'])+' · '+a['label'],font=font,fill='#f0dfba')
        canvas.save(previews/f'cards_{page:02}.jpg',quality=94)
    print(json.dumps(dict(exported=len(records),cards=len(cards)),ensure_ascii=False))

if __name__=='__main__': main()
