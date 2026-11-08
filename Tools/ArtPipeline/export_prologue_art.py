"""Export the refugee cutouts, bookmark and 3x4 generated walk cycle."""
import hashlib
import json
import re
from pathlib import Path
from types import SimpleNamespace
import uuid
from PIL import Image, ImageDraw, ImageFont
import town_intake

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Docs/Art'

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()

def main():
    assets=[]
    for record in sorted((ART/'PrologueGenerationRecords').glob('*.json')):
        a=json.loads(record.read_text(encoding='utf-8'));source=ROOT/a['source'];target=ROOT/a['output']
        target.parent.mkdir(exist_ok=True,parents=True)
        if a['kind']=='sheet':
            args=SimpleNamespace(bg='alpha')
            info,notes=town_intake.process_sheet(str(source),(0,'char_granny_walk',128,192,'sheet','','피난민 할머니'),args,str(target.parent))
            if info is None:raise ValueError(notes)
            a['intake']=info
            a['row_order']=['down','left','right','up'];a['column_order']=['step_a','idle','step_b','idle']
        else:
            im=Image.open(source).convert('RGBA');bbox=im.getchannel('A').getbbox()
            if not bbox:raise ValueError(a['name']+': empty')
            im=im.crop(bbox);w,h=a['size']
            margin=30 if a['kind']=='item' else 32
            factor=min((w-2*margin)/im.width,(h-2*margin)/im.height)
            im=im.resize((round(im.width*factor),round(im.height*factor)),Image.Resampling.LANCZOS)
            canvas=Image.new('RGBA',(w,h));canvas.alpha_composite(im,((w-im.width)//2,h-margin-im.height))
            canvas.save(target)
        meta=Path(str(target)+'.meta')
        if not meta.exists():
            meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nTextureImporter:\n  externalObjects: {}\n  serializedVersion: 13\n  textureType: 8\n  spriteMode: 1\n  spriteMeshType: 0\n  spritePixelsToUnits: 100\n  alphaIsTransparency: 1\n  nPOTScale: 0\n  maxTextureSize: 4096\n  textureCompression: 0\n  mipmaps:\n    enableMipMap: 0\n  textureSettings:\n    filterMode: '+('0' if a['kind']=='sheet' else '1')+'\n    wrapU: 1\n    wrapV: 1\n    wrapW: 1\n',encoding='utf-8')
        # Unity may create metadata before export finishes. Preserve its GUID and normalize import settings.
        settings=meta.read_text(encoding='utf-8')
        for key,value in [('textureType',8),('textureCompression',0),('enableMipMap',0),('nPOTScale',0),('spriteMeshType',0),('filterMode',0 if a['kind']=='sheet' else 1)]:
            settings=re.sub(r'(?im)^(\s*'+key+r':)\s*\d+',lambda m:m.group(1)+' '+str(value),settings)
        meta.write_text(settings,encoding='utf-8')
        a.update(source_sha256=sha(source),sha256=sha(target),export_operation='generated alpha preserved; cutout bounds scaled/centered within final canvas; sprite uses existing town_intake 3x4 to4x4 exporter and24color quantization')
        assets.append(a)
    data=dict(date='2026-11-09',mode='built-in image_gen',assets=assets)
    (ART/'prologue_art_delivery.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
    print('Exported',len(assets),'prologue assets')

if __name__=='__main__':main()
