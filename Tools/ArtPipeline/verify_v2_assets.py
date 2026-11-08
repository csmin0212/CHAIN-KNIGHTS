"""Read-only checks for all 111 remaining v2 deliverables and their provenance."""
import hashlib
import json
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
prompts = json.loads((ROOT / 'Docs/Art/v2_prompts.json').read_text(encoding='utf-8'))
expected = [a for a in prompts['assets'] if not a['name'].startswith(('Characters/', 'Arthurs/'))]
report = {'expected': len(expected), 'completed': 0, 'assets': [], 'errors': []}
# Later deliveries supersede outputs while the original generation records remain historical.
replacement_path = ROOT / 'Docs/Art/supply_art_delivery.json'
replacements = {a['output'].removeprefix('Assets/Resources/Art/'): a for a in json.loads(replacement_path.read_text(encoding='utf-8'))['assets']} if replacement_path.exists() else {}
for asset in expected:
    name = asset['name']
    path = ROOT / 'Assets/Resources/Art' / name
    record_path = ROOT / 'Docs/Art/V2GenerationRecords' / (name.replace('/', '__').replace('.png', '.json'))
    errors = []
    record = json.loads(record_path.read_text(encoding='utf-8-sig')) if record_path.exists() else {}
    if name in replacements:
        current = replacements[name]
        record = {**record, **current, 'exported': True, 'exported_sha256': current['sha256']}
    if not record.get('exported'):
        errors.append('missing generation/export record')
    row = {'name': name, 'generated': bool(record.get('source'))}
    if not path.exists():
        errors.append('missing PNG')
    else:
        with Image.open(path) as image:
            expected_size = tuple(map(int, asset['size'].split('x')))
            alpha = image.convert('RGBA').getchannel('A')
            extrema = alpha.getextrema()
            row.update(size=list(image.size), alpha_extrema=extrema)
            if image.size != expected_size:
                errors.append('incorrect dimensions')
            if record.get('transparent') and extrema != (0, 255):
                errors.append('transparent sprite requires transparent and solid pixels')
            if not record.get('transparent') and extrema != (255, 255):
                errors.append('illustration/background must fill the canvas')
            if name.startswith('Cards/card_frame_'):
                center = alpha.getpixel((image.width // 2, image.height * 2 // 5))
                row['illustration_opening_alpha'] = center
                if center > 16:
                    errors.append('frame illustration opening is not transparent')
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        row['sha256'] = digest
        if record.get('exported_sha256') != digest:
            errors.append('export hash does not match provenance')
        if not Path(str(path) + '.meta').exists():
            errors.append('missing Unity sprite metadata')
    row['errors'] = errors
    report['assets'].append(row)
    if errors:
        report['errors'].append({'name': name, 'errors': errors})
    else:
        report['completed'] += 1
(ROOT / 'Docs/Art/v2_asset_audit.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({'expected': report['expected'], 'completed': report['completed'], 'errors': report['errors']}, ensure_ascii=False))
raise SystemExit(bool(report['errors']))
