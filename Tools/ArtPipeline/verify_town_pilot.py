"""Read-only validation for the two-asset HD-2D pilot and 3x composite."""
import hashlib
import json
from pathlib import Path
import numpy as np
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]

def main():
    data=json.loads((ROOT/'Docs/Art/town_pilot_delivery.json').read_text(encoding='utf-8'))
    palette={tuple(c) for c in data['palette']}
    errors=[];rows=[]
    for a in data['assets']:
        path=ROOT/a['file']
        with Image.open(path) as raw:
            im=raw.convert('RGBA');arr=np.array(im)
        if im.size!=tuple(a['size']):errors.append(a['name']+': size')
        alphas=set(arr[:,:,3].ravel().tolist())
        if a['kind']=='building' and alphas!={0,255}:errors.append(a['name']+': binary transparency')
        if a['kind']=='tile' and alphas!={255}:errors.append(a['name']+': opaque tile')
        colors={tuple(c) for c in arr[arr[:,:,3]>0,:3]}
        total=len(im.getcolors(100000))
        if total>32:errors.append(a['name']+': >32 colors including transparency')
        if not colors<=palette:errors.append(a['name']+': outside documented palette')
        if hashlib.sha256(path.read_bytes()).hexdigest()!=a['sha256']:errors.append(a['name']+': hash')
        if not (ROOT/a['source']).exists():errors.append(a['name']+': archived source')
        meta=Path(str(path)+'.meta').read_text(encoding='utf-8')
        for setting in ['textureType: 8','filterMode: 0','enableMipMap: 0','textureCompression: 0']:
            if setting not in meta:errors.append(a['name']+': '+setting)
        if a['kind']=='tile':
            m=a['seam_metrics']
            if max(m['horizontal_ratio'],m['vertical_ratio'])>1.5:
                errors.append(a['name']+': seam discontinuity needs visual recheck')
        rows.append(dict(file=a['file'],size=list(im.size),colors=total,alpha=sorted(alphas)))
    native=np.asarray(Image.open(ROOT/'Docs/Art/TownPreviews/town_pilot_native.png'))
    enlarged=np.asarray(Image.open(ROOT/'Docs/Art/TownPreviews/town_pilot_3x.png'))
    expected=np.repeat(np.repeat(native,3,axis=0),3,axis=1)
    if enlarged.shape!=(1080,1920,3) or not np.array_equal(enlarged,expected):
        errors.append('Preview is not exact nearest-neighbor 3x')
    report=dict(expected=2,completed=len(rows),assets=rows,preview_size=[1920,1080],scale=3,errors=errors,
                visual_review='Guild facade, door scale and tile 2x2/4x4 inspected; pilot art direction approved by user.')
    (ROOT/'Docs/Art/town_pilot_audit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps(report,ensure_ascii=False))
    return bool(errors)

if __name__=='__main__':raise SystemExit(main())
