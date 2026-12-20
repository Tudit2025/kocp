"""Verify the delivered gunplay scene, source references, tuning and actual Unity test report."""
import argparse
import csv
import hashlib
import json
import re
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
parser = argparse.ArgumentParser()
parser.add_argument('--stage', default='Temp/MapPropsBroadcastBake')
args = parser.parse_args()
stage = ROOT / args.stage
out = ROOT / 'Assets/Game/WeaponInteractionDemo'
errors = []

def check(value, message):
    if not value:
        errors.append(message)

def hashes(folder):
    return {str(p.relative_to(folder)): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in folder.rglob('*') if p.is_file()}

tests = ET.parse(ROOT / 'Tools/Weapons/InteractionDemoTestResults.xml').getroot()
check(tests.get('result') == 'Passed' and tests.get('failed') == '0', 'Unity tests failed')
cases = tests.findall('.//test-case')
check(any('DemoHasWorkingIncomingFireAndActualPlayerGunplay' in c.get('name', '') and c.get('result') == 'Passed' for c in cases), 'Missing real incoming-fire Play Mode acceptance')
report = json.loads((out / 'BuildReport.json').read_text(encoding='utf-8-sig'))
check(report.get('status') == 'PASS' and report.get('weapons') == 12, 'Scene build report invalid')
materials = hashes(ROOT / 'Assets/Art/PixelMaterials')
check(materials == hashes(stage / 'Assets/Art/PixelMaterials'), 'Published shared material library differs from verified staging')
guids = {}
for p in (ROOT / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: ([a-f0-9]{32})$', p.read_text(encoding='utf-8-sig'), re.M)
    if match:
        guids[match[1]] = p
scene = ROOT / 'Assets/Scenes/CharacterDemo.unity'
assets = [scene, ROOT / 'Assets/Game/Weapons/Player_Weapons.prefab', *out.rglob('*.asset'), *out.rglob('*.prefab'), *(ROOT / 'Assets/Game/Weapons/Definitions').glob('*.asset')]
for p in assets:
    for ref in set(re.findall(r'guid: ([a-f0-9]{32})', p.read_text(encoding='utf-8-sig'))):
        check(ref.startswith('0000000000000000') or ref in guids, f'Unresolved GUID {ref} in {p.relative_to(ROOT)}')
for folder in [out, ROOT / 'Assets/Art/Weapons']:
    for p in folder.rglob('*'):
        check(p.suffix not in {'.mat', '.shader', '.shadergraph'}, f'Unexpected surface resource {p}')
        if p.suffix.lower() in {'.png', '.jpg', '.tga', '.exr'}:
            check('Preview' in p.parts, f'Unexpected surface texture {p}')
with (out / 'GunplayCatalog.csv').open(encoding='utf-8-sig', newline='') as f:
    tuning = {r['id']: r for r in csv.DictReader(f)}
check(len(tuning) == 12, 'Expected twelve gunplay definitions')
for name in ('bm4', 'm500'):
    for key, value in {'damage': 33 if name == 'm500' else 28, 'penetration': 1, 'aimedHalfAngleDegrees': .88, 'range': 12, 'pellets': 7, 'spacing': 3, 'bloomPerShotDegrees': 5.28*.30/.78, 'spreadRecoveryRate': 6*.60/.78, 'suppression': .2, 'unaimedHalfAngleDegrees': 3.52, 'maxHalfAngleDegrees': 6.16}.items():
        check(abs(float(tuning[name][key]) - value) < 1e-5, f'{name}: wrong v0.2 proposed {key}')
for p in (ROOT / 'Assets/Game/Weapons/Definitions').glob('*.asset'):
    if p.stem.removeprefix('WD_') in tuning:
        check('gunplayVersion: 6' in p.read_text(), f'Unmigrated primary definition {p.name}')
for name in ('Overview.png', 'Gunplay.png', 'GunplayRuntime.png', 'Station_1.png', 'Station_2.png', 'Station_3.png', 'Station_4.png'):
    p = out / 'Preview' / name
    check(p.exists() and p.stat().st_size > 1000, f'Missing preview {name}')
result = {'status': 'FAIL' if errors else 'PASS', 'unityTests': int(tests.get('total')), 'passed': int(tests.get('passed')),
          'weapons': len(tuning), 'sharedMaterialFilesUnchanged': len(materials), 'serializedAssetsChecked': len(assets),
          'newSurfaceMaterials': False, 'scene': str(scene.relative_to(ROOT)), 'errors': errors}
(ROOT / 'Tools/Weapons/GunplayVerification.json').write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps(result, ensure_ascii=True, indent=2))
raise SystemExit(bool(errors))
