"""Audit village delivery dimensions, alpha, sprite cells, metadata and hashes."""
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Assets/Resources/Art'
NPCS = dict(harley='smile', born='trouble', ines='smile', olga='trouble', pip='smile', townsfolk='smile')
expected = {}
for npc, expression in NPCS.items():
    for kind, size in [('full', (1200, 2000)), ('bust', (1200, 1200))]:
        for suffix in ['', '_' + expression]:
            expected[f'Characters/npc_{npc}_{kind}{suffix}.png'] = size
    expected[f'Lobby/lobby_sprite_{npc}.png'] = (128, 192)
expected.update({'Backgrounds/map_village.png': (3840, 2160), 'Backgrounds/map_field_start.png': (3840, 2160), 'Lobby/chest_closed.png': (64,64), 'Lobby/cat.png': (48,48), 'UI/ui_dialog_box.png': (256,128)})
for key in ['quest','talk','chat']:
    expected['Icons/mark_' + key + '.png'] = (24,24)

def main():
    manifests = ['village_image_delivery.json', 'village_lobby_delivery.json', 'village_ui_delivery.json']
    records = {}
    for name in manifests:
        for a in json.loads((ROOT/'Docs/Art'/name).read_text(encoding='utf-8-sig'))['assets']:
            if 'name' in a:
                records[a['name']] = a
    errors, rows = [], []
    for name, size in expected.items():
        issues = []
        path = ART/name
        if not path.exists():
            errors.append(name + ': missing'); continue
        with Image.open(path) as raw:
            im = raw.convert('RGBA')
            alpha = im.getchannel('A')
            if im.size != size: issues.append('dimensions')
            extrema = alpha.getextrema()
            if name.startswith('Backgrounds/'):
                if extrema != (255,255): issues.append('background opacity')
            elif extrema[0] != 0 or extrema[1] < 240:
                issues.append('transparent sprite alpha')
            if '/lobby_sprite_' in name:
                if len(im.getcolors(256) or [0]*257) > 24: issues.append('palette exceeds 24')
                if set(alpha.getdata()) != {0,255}: issues.append('antialiasing')
                for r in range(4):
                    for c in range(4):
                        box = alpha.crop((c*32,r*48,c*32+32,r*48+48)).getbbox()
                        if not box or box[3] != 46 or box[0]<1 or box[2]>31:
                            issues.append(f'cell bounds {r},{c}')
            if name.startswith('Characters/') and alpha.getbbox()[3] != size[1]-16:
                issues.append('bottom alignment')
        meta = Path(str(path)+'.meta')
        if not meta.exists(): issues.append('Unity metadata')
        elif name == 'UI/ui_dialog_box.png' and 'x: 16, y: 16, z: 16, w: 16' not in meta.read_text():
            issues.append('9-slice borders')
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        record = records.get(name,{})
        if record.get('sha256') != digest: issues.append('delivery hash')
        source = record.get('source')
        if source and not (ROOT/source).exists(): issues.append('archived source')
        errors.extend(name+': '+e for e in issues)
        rows.append(dict(name=name,size=size,sha256=digest,errors=issues))
    report = dict(date='2026-11-02',expected=len(expected),completed=len(rows),assets=rows,errors=errors)
    (ROOT/'Docs/Art/village_asset_audit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    # Contact sheets for visual review; never used as runtime assets.
    preview = ROOT/'Docs/Art/VillagePreviews'
    preview.mkdir(exist_ok=True)
    for kind in ['full','bust']:
        canvas = Image.new('RGB',(1500,450 if kind == 'full' else 270),'#202127')
        draw = ImageDraw.Draw(canvas)
        for i,(npc,expression) in enumerate(NPCS.items()):
            for j,suffix in enumerate(['','_'+expression]):
                im = Image.open(ART/f'Characters/npc_{npc}_{kind}{suffix}.png').convert('RGBA')
                im.thumbnail((120,400 if kind == 'full' else 210))
                canvas.paste(im,(i*250+j*120+4,40),im)
            draw.text((i*250+5,12),npc,fill='#E0B64A')
        canvas.save(preview/(kind+'.jpg'))
    canvas=Image.new('RGB',(6*256,430),'#44404A')
    draw=ImageDraw.Draw(canvas)
    for i,npc in enumerate(NPCS):
        im=Image.open(ART/f'Lobby/lobby_sprite_{npc}.png').convert('RGBA').resize((256,384),Image.Resampling.NEAREST)
        canvas.paste(im,(i*256,30),im);draw.text((i*256+8,8),npc,fill='white')
    canvas.save(preview/'sprites.png')
    print(json.dumps({k:v for k,v in report.items() if k!='assets'},ensure_ascii=False))
    return bool(errors)

if __name__ == '__main__':
    raise SystemExit(main())
