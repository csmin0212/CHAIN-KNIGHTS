"""Export Town pixel assets and a native-resolution 3x review scene.

Only background-key removal, nearest-neighbor resampling and palette mapping.
No perspective, geometry or painted-light correction is attempted.
"""
import argparse
import hashlib
import json
import re
import shutil
import uuid
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Assets/Resources/Art/Town'
PREVIEW = ROOT / 'Docs/Art/TownPreviews'

def map_palette(im, palette, opaque_limit=31):
    rgba=np.asarray(im.convert('RGBA')).copy()
    mask=rgba[:,:,3]>=160
    # Only pure magenta is keyed out; never remove white.
    mask &= ~np.all(rgba[:,:,:3]==[255,0,255],axis=2)
    rgb=rgba[:,:,:3].astype(np.int32)
    pal=np.array(palette,dtype=np.int32)
    dist=((rgb[:,:,None,:]-pal[None,None,:,:])**2).sum(axis=3)
    ids=dist.argmin(axis=2)
    used,counts=np.unique(ids[mask],return_counts=True)
    if len(used)>opaque_limit:
        keep=used[np.argsort(-counts)[:opaque_limit]]
        pal=pal[keep]
        ids=((rgb[:,:,None,:]-pal[None,None,:,:])**2).sum(axis=3).argmin(axis=2)
    rgba[:,:,:3]=pal[ids]
    rgba[:,:,3]=np.where(mask,255,0)
    rgba[~mask]=0
    return Image.fromarray(rgba)

def tile_metrics(im):
    a=np.asarray(im.convert('RGB')).astype(float)
    x=float(np.abs(a[:,0]-a[:,-1]).mean())
    y=float(np.abs(a[0]-a[-1]).mean())
    ix=float(np.abs(a[:,1:]-a[:,:-1]).mean())
    iy=float(np.abs(a[1:]-a[:-1]).mean())
    return dict(horizontal_seam_mae=round(x,3),vertical_seam_mae=round(y,3),
                horizontal_interior_mae=round(ix,3),vertical_interior_mae=round(iy,3),
                horizontal_ratio=round(x/max(ix,1),3),vertical_ratio=round(y/max(iy,1),3),
                note='Ratios are diagnostics, not proof of matching stone contours; inspect 2x2/4x4 preview.')

def metadata(path,tile):
    meta=Path(str(path)+'.meta')
    if meta.exists():return
    meta.write_text(f'''fileFormatVersion: 2
guid: {uuid.uuid4().hex}
TextureImporter:
  externalObjects: {{}}
  serializedVersion: 13
  textureType: 8
  spriteMode: 1
  spriteMeshType: 0
  alphaIsTransparency: 1
  npotScale: 0
  textureCompression: 0
  maxTextureSize: 2048
  mipmaps:
    enableMipMap: 0
  textureSettings:
    filterMode: 0
    wrapU: {0 if tile else 1}
    wrapV: {0 if tile else 1}
    wrapW: 1
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
''',encoding='utf-8')

def previews():
    tile=Image.open(ART/'ground_cobble.png').convert('RGBA')
    building=Image.open(ART/'bld_guild_hall.png').convert('RGBA')
    # Existing Garen down-facing idle, second cell of first row.
    actor=Image.open(ROOT/'Assets/Resources/Art/Lobby/lobby_sprite_warrior.png').convert('RGBA').crop((32,0,64,48))
    scene=Image.new('RGBA',(640,360))
    for y in range(0,360,64):
        for x in range(0,640,64):scene.alpha_composite(tile,(x,y))
    scene.alpha_composite(building,(160,16))
    scene.alpha_composite(actor,(304,265))
    scene.convert('RGB').resize((1920,1080),Image.Resampling.NEAREST).save(PREVIEW/'town_pilot_3x.png')
    scene.convert('RGB').save(PREVIEW/'town_pilot_native.png')
    mosaic=Image.new('RGBA',(128,128))
    for y in (0,64):
        for x in (0,64):mosaic.alpha_composite(tile,(x,y))
    mosaic.convert('RGB').resize((768,768),Image.Resampling.NEAREST).save(PREVIEW/'cobble_2x2_6x.png')
    mosaic=Image.new('RGBA',(256,256))
    for y in range(0,256,64):
        for x in range(0,256,64):mosaic.alpha_composite(tile,(x,y))
    mosaic.convert('RGB').resize((768,768),Image.Resampling.NEAREST).save(PREVIEW/'cobble_4x4_3x.png')
    bg=Image.new('RGBA',building.size,'#414049');bg.alpha_composite(building)
    bg.convert('RGB').resize((960,768),Image.Resampling.NEAREST).save(PREVIEW/'guild_hall_3x.png')
    # Scale check with native coordinates; measurement overlay kept out of runtime image.
    detail=scene.crop((264,168,384,324)).convert('RGB').resize((600,780),Image.Resampling.NEAREST)
    detail.save(PREVIEW/'door_character_5x.png')

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--manifest',default='Docs/Art/town_pilot_delivery.json')
    args=parser.parse_args()
    manifest=ROOT/args.manifest
    data=json.loads(manifest.read_text(encoding='utf-8'))
    spec=(ROOT/data['palette_document']).read_text(encoding='utf-8')
    palette_section=spec.split('## 2.')[1].split('## 3.')[0]
    palette=[tuple(bytes.fromhex(h)) for h in dict.fromkeys(re.findall(r'#([0-9A-Fa-f]{6})',palette_section))]
    ART.mkdir(parents=True,exist_ok=True);PREVIEW.mkdir(parents=True,exist_ok=True)
    rawdir=ROOT/'Docs/Art/Town_raw';rawdir.mkdir(parents=True,exist_ok=True)
    for a in data['assets']:
        source=Path(a['source'])
        if not source.is_absolute():source=ROOT/source
        archived=rawdir/(a['name']+'_source.png')
        if source.resolve()!=archived.resolve():shutil.copy2(source,archived)
        initial=a.get('initial_source')
        if initial:
            initial=Path(initial)
            if not initial.is_absolute():initial=ROOT/initial
            dest=rawdir/(a['name']+'_initial.png')
            if initial.resolve()!=dest.resolve():shutil.copy2(initial,dest)
            a['initial_source']=dest.relative_to(ROOT).as_posix()
        with Image.open(archived) as raw:
            im=raw.convert('RGBA');source_size=im.size
            if a['kind']=='building':
                alpha=np.asarray(im.getchannel('A'))>=160
                ys,xs=np.where(alpha)
                box=(int(xs.min()),int(ys.min()),int(xs.max()+1),int(ys.max()+1))
                # Normalize to requested native box, with two logical pixels of padding.
                im=im.crop(box).resize((a['size'][0]-4,a['size'][1]-4),Image.Resampling.NEAREST)
                out=Image.new('RGBA',tuple(a['size']));out.alpha_composite(im,(2,2))
            else:
                if a.get('source_grid') and a.get('crop'):
                    # Explicit reviewed source region; this does not synthesize or paint seams.
                    out=im.resize(tuple(a['source_grid']),Image.Resampling.NEAREST).crop(tuple(a['crop']))
                    if out.size!=tuple(a['size']):raise ValueError('Crop does not match native size')
                else:
                    out=im.resize(tuple(a['size']),Image.Resampling.NEAREST)
            asset_palette=[tuple(bytes.fromhex(h)) for h in a['palette_hex']] if a.get('palette_hex') else palette
            out=map_palette(out,asset_palette,31 if a['kind']=='building' else 32)
        target=ART/(a['name']+'.png');out.save(target)
        metadata(target,a['kind']=='tile')
        colors=out.getcolors(100000)
        a.update(source=archived.relative_to(ROOT).as_posix(),source_size=list(source_size),
                 file=target.relative_to(ROOT).as_posix(),sha256=hashlib.sha256(target.read_bytes()).hexdigest(),
                 color_count=len(colors),opaque_color_count=sum(c[1][3]>0 for c in colors),alpha_values=sorted(set(out.getchannel('A').getdata())))
        if a['kind']=='tile':a['seam_metrics']=tile_metrics(out)
        print(a['name'],a['size'],'colors',a['color_count'],a.get('seam_metrics',''))
    data['palette']=palette
    data['render_scale']=3
    manifest.write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
    previews()

if __name__=='__main__':main()
