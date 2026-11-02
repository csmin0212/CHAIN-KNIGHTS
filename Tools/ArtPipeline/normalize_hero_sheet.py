"""Trim only outer background so regularly spaced 3x4 sprites fit equal cells.

Original generated pixels are archived. No character is resized, moved, mirrored,
painted, or recolored; an uneven/missing grid is rejected for regeneration.
"""
import argparse
import importlib.util
import json
import shutil
from pathlib import Path
import numpy as np
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]

def bands(profile):
    starts=[];active=False
    for i,v in enumerate(np.r_[profile,False]):
        if v and not active:start=i;active=True
        if active and not v:
            if i-start>=3:starts.append((start,i))
            active=False
    return starts

def axis_crop(mask,axis,count):
    n=mask.shape[1-axis]
    profile=mask.sum(axis=axis)>max(3,int(n*.008))
    spans=bands(profile)
    if len(spans)!=count:raise ValueError(f'Expected {count} separated bands, found {spans}')
    centers=np.array([(a+b)/2 for a,b in spans])
    steps=np.diff(centers);pitch=float(np.median(steps))
    if np.max(abs(steps-pitch))/pitch>.12:raise ValueError('Uneven grid pitch: regenerate sheet')
    start=int(round(centers[0]-pitch/2));end=int(round(start+count*pitch))
    if start>spans[0][0] or end<spans[-1][1]:raise ValueError('Crop would cut character pixels')
    return start,end,spans

def main():
    ap=argparse.ArgumentParser();ap.add_argument('name');ap.add_argument('--source')
    args=ap.parse_args()
    raw=ROOT/'Docs/Art/Town_raw';target=raw/(args.name+'.png')
    archive=raw/'HeroGeneration'/(args.name+'_generated.png');archive.parent.mkdir(exist_ok=True)
    source=Path(args.source) if args.source else target
    if args.source or not archive.exists():shutil.copy2(source,archive)
    spec=importlib.util.spec_from_file_location('intake',ROOT/'Tools/ArtPipeline/town_intake.py')
    mod=importlib.util.module_from_spec(spec);spec.loader.exec_module(mod)
    im=Image.open(archive).convert('RGBA');arr=np.array(im)
    bg,_=mod.background_mask(arr,'auto');mask=~bg
    # Column occupancy sums vertically; row occupancy sums horizontally.
    x0,x1,cols=axis_crop(mask,0,3);y0,y1,rows=axis_crop(mask,1,4)
    ys,xs=np.where(mask)
    if xs.min()<x0 or xs.max()>=x1 or ys.min()<y0 or ys.max()>=y1:
        raise ValueError('Outer crop would remove non-background pixels: regenerate sheet')
    # A negative boundary means adding magenta outer padding, never scaling art.
    pad=(max(0,-x0),max(0,-y0),max(0,x1-im.width),max(0,y1-im.height))
    canvas=Image.new('RGBA',(x1-x0,y1-y0),(255,0,255,255))
    canvas.paste(im.crop((max(0,x0),max(0,y0),min(im.width,x1),min(im.height,y1))), (max(0,-x0),max(0,-y0)))
    canvas.save(target)
    report_path=ROOT/'Docs/Art/hd2d_hero_normalization.json'
    report=json.loads(report_path.read_text(encoding='utf-8')) if report_path.exists() else {}
    report[args.name]=dict(original=archive.relative_to(ROOT).as_posix(),source_size=list(im.size),crop=[x0,y0,x1,y1],padding=list(pad),output_size=list(canvas.size),row_bands=rows,column_bands=cols,operation='outer background crop/pad only; all character pixels unchanged')
    report_path.write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(args.name,im.size,'->',canvas.size,'outer crop',[x0,y0,x1,y1])

if __name__=='__main__':main()
