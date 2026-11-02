"""Validate all fifteen first-priority Town assets without importing Unity."""
import hashlib
import json
from pathlib import Path
import re
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]

def main():
    delivery=json.loads((ROOT/'Docs/Art/town_phase1_delivery.json').read_text(encoding='utf-8'))
    pilot=json.loads((ROOT/'Docs/Art/town_pilot_delivery.json').read_text(encoding='utf-8'))
    reports=json.loads((ROOT/'Docs/Art/TownPreviews/intake_report.json').read_text(encoding='utf-8'))
    by_name={a['name']:a for a in reports}
    spec=(ROOT/'Docs/에셋_광장_HD2D.md').read_text(encoding='utf-8').split('## 2.')[1].split('## 3.')[0]
    palette={tuple(bytes.fromhex(h)) for h in re.findall(r'#([A-Fa-f0-9]{6})',spec)}
    assets=[dict(name=a['name'],size=a['size'],source=a['source'],sha256=a['sha256']) for a in pilot['assets']]+delivery['assets']
    errors=[];rows=[]
    if len(delivery['assets'])!=13:errors.append('Expected thirteen new assets')
    if len({a['name'] for a in assets})!=15:errors.append('Expected fifteen unique first-priority assets')
    for a in assets:
        name=a['name'];path=ROOT/'Assets/Resources/Art/Town'/(name+'.png')
        if not path.exists():errors.append(name+': missing PNG');continue
        with Image.open(path) as im:
            im=im.convert('RGBA')
            colors=im.getcolors(100000)
            rgb={tuple(c[:3]) for _,c in colors if c[3]>0}
            alpha={c[3] for _,c in colors}
            if im.size!=tuple(a['size']):errors.append(name+': size')
            if len(rgb)>32:errors.append(name+': >32 opaque colors')
            if not rgb<=palette:errors.append(name+': outside palette')
            if alpha!=({255} if name=='ground_cobble' else {0,255}):errors.append(name+': alpha')
            bounds=im.getchannel('A').getbbox()
            if not bounds:errors.append(name+': empty sprite')
        if hashlib.sha256(path.read_bytes()).hexdigest()!=a['sha256']:errors.append(name+': hash')
        if not (ROOT/a['source']).exists():errors.append(name+': missing canonical source')
        meta=Path(str(path)+'.meta')
        if not meta.exists():errors.append(name+': metadata')
        else:
            settings=meta.read_text(encoding='utf-8')
            for setting in ['filterMode: 0','enableMipMap: 0','textureCompression: 0','textureType: 8']:
                if setting not in settings:errors.append(name+': '+setting)
        if name in by_name and by_name[name]['notes']:errors.extend(name+': '+n for n in by_name[name]['notes'])
        rows.append(dict(name=name,size=a['size'],colors=len(rgb),alpha=sorted(alpha),bounds=bounds))
    for file in ['check.png','sheet.png']:
        path=ROOT/'Docs/Art/TownPreviews'/file
        if not path.exists():errors.append('Missing preview: '+file)
    result=dict(date='2026-11-02',expected=15,completed=len(rows),new_assets=13,intake_warnings=sum(bool(a['notes']) for a in reports),assets=rows,errors=errors)
    (ROOT/'Docs/Art/town_phase1_audit.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({k:v for k,v in result.items() if k!='assets'},ensure_ascii=False))
    return bool(errors)

if __name__=='__main__':raise SystemExit(main())
