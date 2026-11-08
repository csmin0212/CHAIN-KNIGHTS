"""Export generated village assets, preserving alpha and source provenance."""
import hashlib
import json
import shutil
import uuid
from pathlib import Path
from PIL import Image, ImageOps

ROOT = Path(__file__).resolve().parents[2]
MANIFEST = ROOT / 'Docs/Art/village_image_delivery.json'

def main():
    data = json.loads(MANIFEST.read_text(encoding='utf-8'))
    source_dir = ROOT / 'Docs/Art/VillageGenerationRecords'
    source_dir.mkdir(exist_ok=True)
    for asset in data['assets']:
        key = asset['key']
        if '_sheet' in key:
            continue  # Cell alignment uses export_lobby_sheets.ps1.
        if '_full' in key or '_bust' in key:
            name = 'Characters/npc_' + key + '.png'
            size = (1200, 2000) if '_full' in key else (1200, 1200)
        elif key.startswith('map_'):
            name, size = 'Backgrounds/' + key + '.png', (3840, 2160)
        else:
            name = 'Lobby/' + key + '.png'
            size = (64, 64) if key == 'chest_closed' else (48, 48)
        source = Path(asset['path'])
        archived = source_dir / (key + '.png')
        if not archived.exists():
            shutil.copy2(source, archived)
        target = ROOT / 'Assets/Resources/Art' / name
        with Image.open(source) as raw:
            raw = raw.convert('RGBA')
            if key.startswith('map_'):
                out = ImageOps.fit(raw.convert('RGB'), size, method=Image.Resampling.LANCZOS)
            else:
                bounds = raw.getchannel('A').getbbox()
                if not bounds:
                    raise ValueError('Empty generated image: ' + key)
                cropped = raw.crop(bounds)
                pad = 16 if '_full' in key or '_bust' in key else 2
                cropped.thumbnail((size[0]-2*pad, size[1]-2*pad), Image.Resampling.NEAREST if key == 'cat' else Image.Resampling.LANCZOS)
                if key == 'cat':
                    cropped.putalpha(cropped.getchannel('A').point(lambda a: 255 if a >= 160 else 0))
                out = Image.new('RGBA', size)
                out.alpha_composite(cropped, ((size[0]-cropped.width)//2, size[1]-pad-cropped.height))
            out.save(target)
        meta = Path(str(target) + '.meta')
        if not meta.exists():
            meta.write_text(f'''fileFormatVersion: 2
guid: {uuid.uuid4().hex}
TextureImporter:
  externalObjects: {{}}
  serializedVersion: 13
  textureType: 8
  spriteMode: 1
  alphaIsTransparency: 1
  npotScale: 0
  maxTextureSize: {4096 if key.startswith('map_') else 2048}
  mipmaps:
    enableMipMap: 0
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
''', encoding='utf-8')
        asset.update(name=name, size=list(size), source=str(archived.relative_to(ROOT)), sha256=hashlib.sha256(target.read_bytes()).hexdigest())
    MANIFEST.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')
    print('Exported', sum('name' in a for a in data['assets']), 'assets')

if __name__ == '__main__':
    main()
