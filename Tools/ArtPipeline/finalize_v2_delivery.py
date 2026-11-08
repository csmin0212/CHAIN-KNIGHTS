"""Gather provenance for the 34 character assets and remaining 111 deliverables."""
import hashlib
import json
from pathlib import Path

root = Path(__file__).resolve().parents[2]
prompts = json.loads((root / 'Docs/Art/v2_prompts.json').read_text(encoding='utf-8'))
characters = json.loads((root / 'Docs/Art/v2_character_delivery.json').read_text(encoding='utf-8'))
character_map = {a['name']: a for a in characters['assets']}
assets = []
for asset in prompts['assets']:
    name = asset['name']
    path = root / 'Assets/Resources/Art' / name
    if name in character_map:
        source = character_map[name]
        record = 'Docs/Art/v2_character_delivery.json'
    else:
        record = 'Docs/Art/V2GenerationRecords/' + name.replace('/', '__').replace('.png', '.json')
        source = json.loads((root / record).read_text(encoding='utf-8-sig'))
        if not source.get('exported'):
            raise RuntimeError('Not exported: ' + name)
    assets.append({'name': name, 'size': asset['size'], 'source': source['source'],
                   'record': record, 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()})
delivery = {'version': 2, 'method': 'built-in image_gen', 'count': len(assets),
            'promptSet': 'Docs/Art/v2_prompts.json', 'assets': assets}
(root / 'Docs/Art/v2_delivery.json').write_text(json.dumps(delivery, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({'count': len(assets), 'path': 'Docs/Art/v2_delivery.json'}))
