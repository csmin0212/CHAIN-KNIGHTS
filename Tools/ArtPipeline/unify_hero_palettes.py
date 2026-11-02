"""Use one <=24-color palette per hero across walk/run, preserving alpha and geometry."""
import importlib.util
import json
from pathlib import Path
import numpy as np
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]

def main():
    spec=importlib.util.spec_from_file_location('intake',ROOT/'Tools/ArtPipeline/town_intake.py')
    mod=importlib.util.module_from_spec(spec);spec.loader.exec_module(mod)
    reports=json.loads((ROOT/'Docs/Art/TownPreviews/intake_report.json').read_text(encoding='utf-8'))
    result=[]
    for job in ['warrior','guardian','mage','priest']:
        paths=[ROOT/'Assets/Resources/Art/Lobby'/('lobby_sprite_'+job+suffix+'.png') for suffix in ['', '_run']]
        arrays=[np.array(Image.open(path).convert('RGBA')) for path in paths]
        assert all(a.shape==(192,128,4) for a in arrays)
        combined=np.concatenate(arrays,axis=1);out=mod.limit_sprite_colors(combined,24)
        assert np.array_equal(out[:,:,3],combined[:,:,3])
        colors={tuple(x) for x in out[out[:,:,3]>0][:,:3]}
        assert len(colors)<=24
        for i,path in enumerate(paths):
            pixels=out[:,i*128:(i+1)*128];Image.fromarray(pixels).save(path)
            name='char_'+job+('_walk' if i==0 else '_run')
            entry=next(r for r in reports if r['name']==name)
            entry['colors']=len({tuple(x) for x in pixels[pixels[:,:,3]>0][:,:3]})
            entry['shared_palette']=job
        result.append(dict(job=job,opaque_colors=len(colors),palette=[list(c) for c in sorted(colors)],operation='nearest existing color merges in OKLab; alpha and geometry unchanged'))
    (ROOT/'Docs/Art/TownPreviews/intake_report.json').write_text(json.dumps(reports,ensure_ascii=False,indent=2),encoding='utf-8')
    (ROOT/'Docs/Art/hd2d_hero_palettes.json').write_text(json.dumps(result,default=int,indent=2),encoding='utf-8')
    print(json.dumps([dict(job=r['job'],colors=r['opaque_colors']) for r in result]))

if __name__=='__main__':main()
