"""Audit quest/rank exports and build previews at their actual display proportions."""
import hashlib
import json
from pathlib import Path
import re
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[2]
PREVIEW=ROOT/'Docs/Art/QuestRankPreviews'

def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def main():
    manifest=ROOT/'Docs/Art/quest_rank_delivery.json'
    data=json.loads(manifest.read_text(encoding='utf-8-sig'))
    assets=data['assets'];errors=[];rows=[]
    expected_quests={'quest_'+region+'_'+str(i) for region in ['start','coast','peak'] for i in [1,2,3]}
    expected_quests|={'quest_dungeon_'+kind+'_'+str(i) for kind in ['exp','gold'] for i in [1,2,3]}
    expected_quests|={'quest_raid_'+key for key in ['medium','hard','extreme']}
    expected_quests|={'quest_spar_born','quest_spar_ines'}
    expected_ranks={'rank_'+key for key in ['c','b','a','s','splus']}
    names={a['name'] for a in assets}
    if names!=expected_quests|expected_ranks:errors.append('Missing/extra requested assets: '+str(sorted(names^(expected_quests|expected_ranks))))
    if len(assets)!=25:errors.append('Expected25unique assets')
    doc=(ROOT/'Docs/에셋_목록.md').read_text(encoding='utf-8')
    archived=ROOT/'Docs/Art/Archive/에셋_목록_v2_완료상세.md'
    if archived.exists():doc+='\n'+archived.read_text(encoding='utf-8')
    for a in assets:
        path=ROOT/a['output'];source=ROOT/a['source']
        if not path.exists():errors.append(a['name']+': output missing');continue
        im=Image.open(path).convert('RGBA');alpha=im.getchannel('A');bbox=alpha.getbbox()
        expected=(1920,1080) if a['kind']=='quest' else (512,512)
        if im.size!=expected:errors.append(a['name']+': dimensions')
        if a['kind']=='quest':
            if alpha.getextrema()!=(255,255):errors.append(a['name']+': quest must be opaque')
            if a['name']!='quest_'+a['id'].replace('-','_'):errors.append(a['name']+': id mapping')
        else:
            if alpha.getextrema()!=(0,255):errors.append(a['name']+': real transparency missing')
            if not bbox or min(bbox[0],bbox[1],512-bbox[2],512-bbox[3])<28:errors.append(a['name']+': safe transparent margin')
        if (a['name']+'.png') not in doc:errors.append(a['name']+': not in asset document')
        if not source.exists():errors.append(a['name']+': source missing')
        elif digest(source)!=a.get('source_sha256'):errors.append(a['name']+': source hash')
        if digest(path)!=a.get('sha256'):errors.append(a['name']+': output hash')
        meta=Path(str(path)+'.meta')
        if not meta.exists():errors.append(a['name']+': metadata missing')
        else:
            settings=meta.read_text(encoding='utf-8')
            for setting in ['textureType: 8','enableMipMap: 0']:
                if setting not in settings:errors.append(a['name']+': '+setting)
            if not re.search(r'(?m)^  [nN]POTScale: 0$',settings):errors.append(a['name']+': NPOT scale')
        rows.append(dict(name=a['name'],size=list(im.size),alpha_range=list(alpha.getextrema()),bounds=bbox,sha256=digest(path)))
    if len({r['sha256'] for r in rows})!=len(rows):errors.append('Duplicate export imagery')
    PREVIEW.mkdir(exist_ok=True)
    font=ImageFont.truetype(str(ROOT/'Assets/Resources/Fonts/Pretendard-Medium.ttf'),19)
    title_font=ImageFont.truetype(str(ROOT/'Assets/Resources/Fonts/Pretendard-ExtraBold.ttf'),24)
    quests=sorted([a for a in assets if a['kind']=='quest'],key=lambda a:a['order'])
    for page,start in enumerate(range(0,len(quests),6),1):
        part=quests[start:start+6];canvas=Image.new('RGB',(1280,((len(part)+1)//2)*392),'#202127');draw=ImageDraw.Draw(canvas)
        for i,a in enumerate(part):
            x=i%2*640;y=i//2*392
            im=Image.open(ROOT/a['output']).convert('RGB').resize((640,360),Image.Resampling.LANCZOS)
            canvas.paste(im,(x,y));draw.text((x+12,y+363),a['id'],font=font,fill='#f2efe8')
        canvas.save(PREVIEW/('quests_'+str(page)+'.jpg'),quality=94)
    ranks=[next(a for a in assets if a['name']=='rank_'+key) for key in ['c','b','a','s','splus'] if 'rank_'+key in names]
    canvas=Image.new('RGBA',(1600,720),'#202127');draw=ImageDraw.Draw(canvas)
    draw.rectangle((0,360,1600,720),fill='#f2efe8')
    for i,a in enumerate(ranks):
        im=Image.open(ROOT/a['output']).convert('RGBA').resize((300,300),Image.Resampling.LANCZOS)
        for y in [45,405]:canvas.alpha_composite(im,(i*320+10,y))
        draw.text((i*320+20,10),a['letter']+' / 300x300',font=font,fill='#f2efe8')
    canvas.convert('RGB').save(PREVIEW/'ranks_300px.png')
    if quests:
        a=quests[0];im=Image.open(ROOT/a['output']).convert('RGB').resize((809,456),Image.Resampling.LANCZOS)
        overlay=Image.new('RGBA',im.size);od=ImageDraw.Draw(overlay)
        od.rectangle((0,345,440,456),fill=(21,22,27,210))
        od.text((24,366),'시작의 대지 · 기사 보어스',font=title_font,fill='#f2efe8')
        od.text((24,410),'의뢰 이름 띠 배치 확인',font=font,fill='#e0b64a')
        check=im.convert('RGBA');check.alpha_composite(overlay);check.save(PREVIEW/'quest_preview_809x456.png')
    result=dict(date='2026-11-05',expected_quests=20,expected_ranks=5,completed=len(rows),assets=rows,errors=errors,visual_review='Subject identity, element colors, scene composition and rank letter correctness reviewed manually; file checks do not replace in-game play verification.')
    (ROOT/'Docs/Art/quest_rank_audit.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({k:v for k,v in result.items() if k not in ['assets','visual_review']},ensure_ascii=False))
    return bool(errors)

if __name__=='__main__':raise SystemExit(main())
