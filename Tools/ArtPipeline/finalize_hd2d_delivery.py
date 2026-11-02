"""Freeze provenance, completion notes, and an explicit art-only commit allowlist."""
import hashlib
import json
from pathlib import Path
import re

ROOT=Path(__file__).resolve().parents[2]

def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def main():
    manifest_path=ROOT/'Docs/Art/hd2d_heroes_delivery.json'
    heroes=json.loads(manifest_path.read_text(encoding='utf-8'))
    audit=json.loads((ROOT/'Docs/Art/hd2d_heroes_audit.json').read_text(encoding='utf-8'))
    intake={a['name']:a for a in json.loads((ROOT/'Docs/Art/TownPreviews/intake_report.json').read_text(encoding='utf-8'))}
    normal=json.loads((ROOT/'Docs/Art/hd2d_hero_normalization.json').read_text(encoding='utf-8'))
    by_name={a['name']:a for a in audit['assets']}
    paths=[]
    for a in heroes['assets']:
        name=a['name'];out=by_name[name]['file']
        a['output']=out;a['sha256']=digest(ROOT/out);a['source_sha256']=digest(ROOT/a['source'])
        a['normalization']=normal[name];a['intake']=intake[name]
        if 'final_prompt' in a:a['generation_prompt']=a.pop('final_prompt')
        elif 'generation_prompt' not in a:a['generation_prompt']=a['prompt']
        paths.extend([out,a['source'],normal[name]['original']])
        # Existing hero GUID/import settings belong to another active import session.
        # Include only newly-created metadata, leaving tracked importer edits untouched.
        import subprocess
        meta=out+'.meta'
        tracked=subprocess.run(['git','ls-files','--error-unmatch',meta],cwd=ROOT,capture_output=True).returncode==0
        if not tracked and (ROOT/meta).exists():paths.append(meta)
    manifest_path.write_text(json.dumps(heroes,ensure_ascii=False,indent=2),encoding='utf-8')
    town_path=ROOT/'Docs/Art/town_remaining_delivery.json'
    town=json.loads(town_path.read_text(encoding='utf-8'))
    for a in town['assets']:
        if 'original_generation_source' in a:a['previous_generation_source']=a.pop('original_generation_source')
        paths.extend([a['source'],a['output'],a['output']+'.meta'])
        if a.get('draft_source'):paths.append(a['draft_source'])
    town_path.write_text(json.dumps(town,ensure_ascii=False,indent=2),encoding='utf-8')
    town_audit=json.loads((ROOT/'Docs/Art/town_complete_audit.json').read_text(encoding='utf-8'))
    assert len(heroes['assets'])==8 and not audit['errors']
    assert len(town['assets'])==35 and town_audit['completed']==50 and not town_audit['errors'] and town_audit['intake_warnings']==0
    doc=ROOT/'Docs/에셋_광장_HD2D.md';lines=doc.read_text(encoding='utf-8').splitlines()
    for i,line in enumerate(lines):
        match=re.match(r'\| (\d+) \|',line)
        if match and 11<=int(match[1])<=30:
            lines[i]=re.sub(r'\| 필요 \|$', '| 완료 (2026-11-02 제작·규격 검사) |',line)
    marker='<!-- HD2D_DELIVERY_2026_11_02 -->'
    note='''
<!-- HD2D_DELIVERY_2026_11_02 -->
## 7. 제작 결과 (2026-11-02)

- 마을: 기존 확정 15장 + 이번 35장 = **50/50장**. 영웅: 걷기·달리기 **8/8장**.
- 내장 ImageGen으로 한 에셋씩 제작. 큰 길드 홀 원본을 공통 참고로 사용했다. 원본·프롬프트·수정 지시·출력 해시는 `Docs/Art/town_remaining_delivery.json`, `Docs/Art/hd2d_heroes_delivery.json`에 있다.
- 최종 파일 규격·공통 팔레트(마을 32색 이하)·투명도·이음매 경고 검사 통과. 영웅은 128×192, 24색 이하, 4방향, 게임 열 순서(걸음·서기·걸음·서기) 검사 통과.
- 사람 원본의 규칙적인 격자를 자르기 전에 바깥 배경 여백만 정리했다. 원래 생성본은 `Docs/Art/Town_raw/HeroGeneration/`, 이전 게임 시트는 `Docs/Art/Archive/before_hd2d_heroes_2026-11-02/`에 보존했다.
- 정리 도구에 그림당 32색 상한을 추가했다. 공통 팔레트 안에서 가까운 색만 합치며 투명도는 유지한다.
- 확인: `Docs/Art/TownPreviews/town_exterior_complete.png`, `town_interior_complete.png`, `town_field_complete.png`, `heroes_motion.gif`, `heroes_before_after.png`, `check.png`.
- 검증: `python -X utf8 Tools/ArtPipeline/verify_town_complete.py`, `python -X utf8 Tools/ArtPipeline/verify_hd2d_heroes.py`.
- 완료는 이미지 파일 제작·정리·검사 기준이다. 지도 배치·충돌·문 좌표·가림 영역 등 런타임 연동과 플레이 검증은 별도 작업이다. NPC의 새 그림체 전환은 아직 결정하지 않았다.
'''
    text='\n'.join(lines)+'\n'
    if marker not in text:text+=note
    doc.write_text(text,encoding='utf-8')
    paths.extend(p.relative_to(ROOT).as_posix() for p in (ROOT/'Docs/Art/Archive/before_hd2d_heroes_2026-11-02').iterdir() if p.is_file())
    paths.extend(['Docs/에셋_광장_HD2D.md','Tools/ArtPipeline/town_intake.py','Tools/ArtPipeline/normalize_hero_sheet.py','Tools/ArtPipeline/verify_hd2d_heroes.py','Tools/ArtPipeline/verify_town_complete.py','Tools/ArtPipeline/finalize_hd2d_delivery.py','Tools/ArtPipeline/unify_hero_palettes.py','Docs/Art/hd2d_hero_palettes.json'])
    paths.extend('Docs/Art/'+f for f in ['hd2d_heroes_delivery.json','hd2d_heroes_audit.json','hd2d_hero_normalization.json','town_remaining_plan.json','town_remaining_corrections.json','town_remaining_delivery.json','town_complete_audit.json'])
    paths.extend('Docs/Art/TownPreviews/'+f for f in ['check.png','sheet.png','intake_report.json','heroes_before_after.png','heroes_motion.gif','town_exterior_complete.png','town_interior_complete.png','town_field_complete.png'])
    paths=sorted(set(paths));assert all((ROOT/p).is_file() for p in paths)
    temp=ROOT/'.utmp';temp.mkdir(exist_ok=True)
    (temp/'hd2d_delivery_commit_paths.txt').write_text('\n'.join(paths)+'\n',encoding='utf-8')
    (temp/'hd2d_delivery_scope.json').write_text(json.dumps(paths,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps(dict(town=50,new_town=35,heroes=8,commit_paths=len(paths))))

if __name__=='__main__':main()
