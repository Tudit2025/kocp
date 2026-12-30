"""Verify production assets; optionally require fresh previews and generate a review index."""
from pathlib import Path
import argparse
import hashlib
import html
import json
import re

ROOT = Path(__file__).resolve().parents[2]


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--asset-root', type=Path, default=ROOT / 'Assets/Art/Weapons')
    parser.add_argument('--source', type=Path, default=Path('C:/Users/11447/Desktop/wkp/texs_normalized'))
    parser.add_argument('--baseline', type=Path, default=ROOT / 'Temp/WeaponMaterialBaseline.json')
    parser.add_argument('--with-previews', action='store_true', help='Require fresh captures and generate the HTML review')
    parser.add_argument('--report', type=Path, help='Optional JSON audit output; production checks are read-only by default')
    args = parser.parse_args()
    assets = args.asset_root
    catalog = json.loads((ROOT / 'Tools/Weapons/catalog.json').read_text(encoding='utf-8'))
    report = json.loads((assets / 'BuildReport.json').read_text(encoding='utf-8'))
    ids = {item['id'] for item in catalog['items']}
    assert len(ids) == 12 and report['count'] == 12
    assert ids == {e['id'] for e in report['entries']}
    supplemental_path = assets / 'Slot23BuildReport.json'
    supplemental = json.loads(supplemental_path.read_text(encoding='utf-8')) if supplemental_path.exists() else {'entries': [], 'count': 0}
    extra_ids = {entry['id'] for entry in supplemental['entries']}
    assert len(extra_ids) == supplemental['count'] and not ids.intersection(extra_ids)
    all_ids = ids | extra_ids
    assert {p.stem.removeprefix('W_') for p in (assets / 'Prefabs').glob('*.prefab')} == all_ids
    assert catalog['textureMode'] == 'SharedPixelMaterials'
    for folder in ('Materials', 'Textures', 'Shaders'):
        assert not (assets / folder).exists(), f'Private weapon surface folder: {folder}'
    assert not list(assets.rglob('*.mat')), 'New materials are forbidden'
    assert not list(assets.rglob('*.shader')), 'New shaders are forbidden'
    assert not list(assets.rglob('*.shadergraph')), 'New shaders are forbidden'
    assert all(assets / 'Preview' in p.parents for p in assets.rglob('*.png')), 'Only review screenshots are allowed'
    assert {p.stem.removeprefix('WP_') for p in (assets / 'Profiles').glob('*.asset')} == all_ids
    assert report['totalTriangles'] == sum(e['triangles'] for e in report['entries'])
    assert report['newMaterials'] == report['newSurfaceTextures'] == report['newShaders'] == 0
    material_guids = set()
    for mat in (ROOT / 'Assets/Art/PixelMaterials/Materials').rglob('*.mat'):
        meta = mat.with_suffix('.mat.meta').read_text(encoding='utf-8')
        material_guids.add(re.search(r'^guid: ([0-9a-f]{32})$', meta, re.M)[1])
    reference_hashes = {e['id']:e['sourceSHA256'] for e in json.loads((ROOT / 'Tools/Weapons/ReferenceHashes.json').read_text(encoding='utf-8-sig'))}
    checks = []
    for item in catalog['items']:
        key = item['id']
        entry = next(e for e in report['entries'] if e['id'] == key)
        assert item['minTriangles'] <= entry['triangles'] <= item['maxTriangles'], key
        assert entry['lengthError'] <= .003, key
        original = ROOT / item['referenceImage'] if item.get('referenceImage') else args.source / f'{key}.png'
        assert digest(original) == reference_hashes[key], f'Modified external reference image: {key}'
        assert entry['maxUvEdgeError'] < .00001, f'Non-metric UVs: {key}'
        assert entry['materials'] and all(m.startswith('Assets/Art/PixelMaterials/Materials/') for m in entry['materials'])
        prefab = (assets / f'Prefabs/W_{key}.prefab').read_text(encoding='utf-8')
        profile = (assets / f'Profiles/WP_{key}.asset').read_text(encoding='utf-8')
        material_blocks = re.findall(r'm_Materials:\s*\n((?:[ \t]+-.*\n)+)', prefab)
        assert material_blocks, f'No material references found: {key}'
        for block in material_blocks:
            refs = re.findall(r'guid: ([0-9a-f]{32})', block)
            assert refs and all(guid in material_guids for guid in refs), (key, block)
        for marker in ('AimFrame','Muzzle','PrimaryGrip','SupportGrip','StockContact','ActionHandle'):
            assert f'm_Name: {marker}\n' in prefab, (key, marker)
        if item['feed'] == 'Magazine':
            for marker in ('MagazineSocket','MagazineGrip'):
                assert f'm_Name: {marker}\n' in prefab, (key, marker)
        else:
            marker = 'LoadingPort' if item['feed'] == 'Tube' else 'FeedTray'
            assert f'm_Name: {marker}\n' in prefab, (key, marker)
        for pose in ('Aim','Sprint','Reload'):
            assert f'- name: {pose}\n' in profile
        for suffix in ('ThreeQuarter','Reverse','Side','Muzzle') if args.with_previews else ():
            preview = assets / f'Preview/{key}_{suffix}.png'
            assert preview.is_file() and preview.stat().st_size > 10000, preview
        checks.append({'id':key,'triangles':entry['triangles'],'lengthErrorMm':round(entry['lengthError']*1000,3),'sourceSHA256':digest(original),'maxUvEdgeError':entry['maxUvEdgeError'],'sharedMaterials':entry['materials']})
    # Every serialized reference in the new assets must resolve in the main project or packages.
    known = set()
    for base in (ROOT / 'Assets', ROOT / 'Packages', ROOT / 'Library/PackageCache'):
        if not base.exists():
            continue
        for meta in base.rglob('*.meta'):
            match = re.search(r'^guid: ([0-9a-f]{32})$', meta.read_text(encoding='utf-8', errors='replace'), re.M)
            if match:
                known.add(match[1])
    duplicates = {}
    for meta in assets.rglob('*.meta'):
        match = re.search(r'^guid: ([0-9a-f]{32})$', meta.read_text(encoding='utf-8'), re.M)
        assert match, str(meta)
        guid = match[1]
        assert guid not in duplicates, (meta, duplicates.get(guid))
        duplicates[guid] = str(meta)
    known.update(duplicates)
    for file in assets.rglob('*'):
        if file.suffix not in ('.asset','.mat','.prefab','.unity'):
            continue
        for guid in re.findall(r'guid: ([0-9a-f]{32})', file.read_text(encoding='utf-8')):
            assert guid in known or guid.startswith('0000000000000000'), (file, guid)
    baseline_count = 0
    if args.baseline.exists():
        for item in json.loads(args.baseline.read_text(encoding='utf-8-sig')):
            assert digest(Path(item['Path'])) == item['Hash'], item['Path']
            baseline_count += 1
    identity_count = 0
    identity_baseline = ROOT / 'Temp/WeaponIdentityBaseline.json'
    if identity_baseline.exists():
        for item in json.loads(identity_baseline.read_text(encoding='utf-8-sig')):
            assert digest(Path(item['Path'])) == item['Hash'], 'Changed asset identity: ' + item['Path']
            identity_count += 1
    audit = {'status':'PASS','count':12,'triangles':report['totalTriangles'],'newMaterials':0,'newSurfaceTextures':0,'newShaders':0,'sharedMaterials':len(report['sharedMaterials']),'albedoPixelsPerMetre':10,'normalPixelsPerMetre':20,'originalImagesUnchanged':True,'sharedMaterialFilesUnchanged':baseline_count,'assetIdentitiesPreserved':identity_count,'referencesResolved':True,'entries':checks}
    audit['supplementalAssets'] = len(extra_ids)
    report_path = args.report or (ROOT / 'Tools/Weapons/Verification.json' if args.with_previews else None)
    if report_path is not None:
        report_path.parent.mkdir(parents=True, exist_ok=True)
        report_path.write_text(json.dumps(audit,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    if args.with_previews:
        write_review(catalog, report)
    print(json.dumps({k:v for k,v in audit.items() if k!='entries'},ensure_ascii=False))


def write_review(catalog, report):
    esc = html.escape
    cards = []
    for item in catalog['items']:
        key = item['id']
        entry = next(e for e in report['entries'] if e['id']==key)
        prefix = f'../../Assets/Art/Weapons/Preview/{key}_'
        cards.append(f'''<article><h2>{esc(item['name'])} <small>{key}</small></h2>
<img class="preview" src="{prefix}ThreeQuarter.png" alt="{esc(item['name'])} Unity 实机预览">
<nav>{''.join(f'<button data-src="{prefix}{suffix}.png">{label}</button>' for suffix,label in [('ThreeQuarter','斜视'),('Side','侧面'),('Reverse','反面'),('Muzzle','枪口')])}</nav>
<p>{item['length']:.3f} m · {entry['triangles']:,} 三角面 · {len(entry['parts'])} 个分件组</p>
<p>共用材质：{' / '.join(esc(Path(m).stem.removeprefix('M_')) for m in entry['materials'])}</p>
<details><summary>造型参考与尺寸依据</summary><p>造型参考：{key}.png（仅用于比例和形状，不导入为表面贴图）</p><p>{esc(item['dimensionNote'])}</p><a href="{esc(item['source'])}">查看尺寸来源</a></details>
<a href="../../Assets/Art/Weapons/Prefabs/W_{key}.prefab">Prefab</a></article>''')
    page='''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>KOCP 武器资产审阅</title>
<style>body{margin:0;background:#141a20;color:#e0e7ef;font:16px/1.6 system-ui,sans-serif}header,main{max-width:1500px;margin:auto;padding:24px}h1{font-size:30px;margin:0}header p{color:#a8b7c7}main{display:grid;grid-template-columns:repeat(auto-fit,minmax(440px,1fr));gap:20px}article{background:#202a34;padding:18px;border:1px solid #354453;border-radius:12px}h2{font-size:19px;margin:0 0 12px}small{color:#8ea1b6;font-weight:400}.preview{width:100%;aspect-ratio:2;object-fit:contain;background:#252b33}.reference{max-width:100%;background:#fff}nav{display:flex;gap:8px;flex-wrap:wrap}button{background:#344659;border:0;color:white;padding:8px 16px;cursor:pointer;border-radius:5px}button.active{background:#326d96}a{color:#8ecbff}details{margin:12px 0}details p{font-size:13px;color:#b9c4cf}@media(max-width:550px){main{display:block;padding:12px}article{margin-bottom:16px}}</style>
<header><h1>武器资产 · 12 件</h1><p>Unity 6 / URP · 复用既有材质 · 漫射 10 px/m · 法线 20 px/m</p><p>明暗细节来自倒角、浅浮雕的网格法线与配套法线贴图；没有新增材质或表面贴图。原图仅作造型参考，型号和尺寸不确定性见各卡片。换弹配置已提供，完整换弹逻辑仍需消费这些数据。</p><a href="../../Assets/Art/Weapons/Preview/WeaponGallery.png">资源总览图</a> · <a href="../../Docs/standards/weapon-asset-production-standard.md">制作规范与使用说明</a></header><main>'''+''.join(cards)+'''</main><script>document.querySelectorAll('button[data-src]').forEach(b=>b.onclick=()=>{const a=b.closest('article');a.querySelector('.preview').src=b.dataset.src;a.querySelectorAll('button').forEach(x=>x.classList.remove('active'));b.classList.add('active')})</script></html>'''
    (ROOT / 'Tools/Weapons/review.html').write_text(page, encoding='utf-8')


if __name__ == '__main__':
    main()
