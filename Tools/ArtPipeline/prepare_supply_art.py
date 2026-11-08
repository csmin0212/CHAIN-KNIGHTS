"""Extract the approved guild-supply card briefs without editing generated naming docs."""
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]

def main():
    text = (ROOT/'Docs/카드_개명.md').read_text(encoding='utf-8')
    common = re.search(r'\*\*공통 스타일.*?```\s*(.*?)\s*```', text, re.S).group(1)
    negative = re.search(r'\*\*빼기.*?```\s*(.*?)\s*```', text, re.S).group(1)
    rows = re.findall(r'^\| (\d+) \| ([^|]+) \| `([^`]+)` \|$', text, re.M)
    assert len(rows) == 84, len(rows)
    cards = []
    for no, name, brief in rows:
        prompt = common + '\n\n' + brief + '\n\nComposition: ONE complete item, centered, all tips visible with at least 7 percent breathing room, diagonal where appropriate. Exactly 100:79 landscape aspect ratio, intended final 800x632. The listed pair of twin blades, shackles, or chain counts as ONE coherent equipment set. No human body or detached hands, no character portrait. Pure illustration with no card layout or text. Guild crest is a small abstract compass-star, not words. Decorative nonlinguistic glyphs only on legendary artifacts. Dark atmospheric backdrop covers the ENTIRE image, opaque full bleed; no white margins. Preserve a clear readable silhouette when reduced to a small card thumbnail.\nAvoid: ' + negative
        cards.append(dict(name='card_'+no, no=int(no), label=name.strip(), kind='card', size=[800,632], transparent=False, prompt=prompt, source='Docs/Art/Supply_raw/card_'+no+'_source.png', output='Assets/Resources/Art/Cards/card_'+no+'.png'))
    out = ROOT/'Docs/Art/supply_art_plan.json'
    out.write_text(json.dumps(dict(date='2026-11-08', mode='built-in image_gen', expected_cards=84, assets=cards), ensure_ascii=False, indent=2), encoding='utf-8')
    print(f'Prepared {len(cards)} individual card prompts: {out}')

if __name__ == '__main__':
    main()
