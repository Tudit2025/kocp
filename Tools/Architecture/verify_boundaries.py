"""Check module boundaries without launching Unity. Run from any directory."""
from pathlib import Path
import json
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
CODE = ROOT / 'Assets/Code'
errors = []
assemblies = {}
for path in CODE.rglob('*.asmdef'):
    definition = json.loads(path.read_text(encoding='utf-8-sig'))
    name = definition['name']
    if name in assemblies:
        errors.append(f'Duplicate assembly: {name}')
    assemblies[name] = (path, definition.get('references', []))

allowed = {
    'Kocp.WorldMap': set(),
    'Kocp.WorldMap.Combat': {'Kocp.WorldMap', 'Kocp.Combat'},
    'Kocp.Combat': set(),
    'Kocp.CharacterMotion': set(),
    'Kocp.ProceduralAnimation': set(),
    'Kocp.Throwables': set(),
    'Kocp.PlayerVisualHints': set(),
    'Kocp.Vegetation': set(),
    'Kocp.WeaponAssets': set(),
    'Kocp.Vision': set(),
    'Kocp.AI': {'Kocp.Vision'},
    'Kocp.PlayerVisualHints.Vision': {'Kocp.Vision', 'Kocp.PlayerVisualHints', 'Unity.ugui'},
    'Kocp.Appearance': {'Unity.RenderPipelines.Core.Runtime', 'Unity.RenderPipelines.Universal.Runtime'},
    'Kocp.WeaponGameplay': {'Kocp.WeaponAssets', 'Kocp.Combat'},
    'Kocp.WeaponGameplay.Standalone.Tests': {'Kocp.WeaponGameplay', 'Kocp.WeaponAssets', 'Kocp.Combat'},
    'Kocp.Throwables.Combat': {'Kocp.Throwables', 'Kocp.Combat'},
    'Kocp.PlayerVisualHints.Combat': {'Kocp.PlayerVisualHints', 'Kocp.Combat'},
    'Kocp.PlayerVisualHints.Weapons': {'Kocp.PlayerVisualHints', 'Kocp.WeaponGameplay', 'Kocp.WeaponGameplay.Characters', 'Kocp.Combat', 'Kocp.ProceduralAnimation'},
    'Kocp.Combat.ProceduralAnimation': {'Kocp.Combat', 'Kocp.ProceduralAnimation'},
    'Kocp.Combat.Presentation': {'Kocp.Combat'},
}
for name, permitted in allowed.items():
    if name not in assemblies:
        errors.append(f'Missing runtime assembly: {name}')
        continue
    unexpected = set(assemblies[name][1]) - permitted
    if unexpected:
        errors.append(f'{name}: forbidden dependencies {sorted(unexpected)}')

for name, (_, references) in assemblies.items():
    if not name.endswith(('.Samples', '.Tests', '.Editor')):
        for dependency in references:
            if dependency.endswith(('.Samples', '.Tests', '.Editor')):
                errors.append(f'Runtime depends on development module: {name} -> {dependency}')
    for dependency in references:
        if dependency.startswith('Kocp.') and dependency not in assemblies:
            errors.append(f'Missing dependency: {name} -> {dependency}')

visited = set()
def visit(name, stack):
    if name in stack:
        errors.append('Dependency cycle: ' + ' -> '.join(stack + [name]))
        return
    if name in visited:
        return
    for dependency in assemblies[name][1]:
        if dependency in assemblies:
            visit(dependency, stack + [name])
    visited.add(name)
for name in assemblies:
    visit(name, [])

for class_name in ['DamageableTarget', 'CharacterMotor', 'WeaponGameInput', 'ProceduralAnimator',
                   'ThrowSession', 'PlayerVisualHintSystem', 'GameWeaponController', 'WeaponSystem']:
    definitions = [p for p in CODE.rglob('*.cs') if re.search(r'\bclass\s+' + class_name + r'\b', p.read_text(encoding='utf-8-sig'))]
    if len(definitions) != 1:
        errors.append(f'{class_name}: expected one implementation, found {len(definitions)}')

for path in CODE.rglob('*'):
    if path.is_dir() or path.suffix in ('.cs', '.asmdef', '.shader', '.compute'):
        if not path.with_name(path.name + '.meta').exists():
            errors.append(f'Missing Unity metadata: {path.relative_to(ROOT)}')

guids = {}
for path in (ROOT / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: (\w+)', path.read_text(encoding='utf-8-sig'), re.M)
    if not match:
        continue
    guid = match.group(1)
    if guid in guids:
        errors.append(f'Duplicate asset GUID: {guids[guid]} and {path.relative_to(ROOT)}')
    guids[guid] = path.relative_to(ROOT)

for path in (ROOT / 'Assets/Art/Weapons/Profiles').glob('*.asset'):
    text = path.read_text(encoding='utf-8-sig')
    if 'name: LowReady' in text or 'maximumStockDistance:' in text:
        errors.append(f'Obsolete weapon tuning: {path.relative_to(ROOT)}')
    poses = re.findall(r'^  - name: (Aim|Sprint|Reload)$', text, re.M)
    if sorted(poses) != ['Aim', 'Reload', 'Sprint']:
        errors.append(f'Invalid supported poses: {path.relative_to(ROOT)}')

expected_scenes = {
    'Assets/Scenes/WorldMapDemo.unity',
    'Assets/Scenes/ParkPrototype03.unity',
    'Assets/Scenes/CharacterDemo.unity',
    'Assets/Scenes/AppearanceWardrobe.unity',
}
actual_scenes = {path.relative_to(ROOT).as_posix() for path in (ROOT / 'Assets').rglob('*.unity')}
if actual_scenes != expected_scenes:
    errors.append(f'Scene inventory differs: extra={sorted(actual_scenes - expected_scenes)}, missing={sorted(expected_scenes - actual_scenes)}')
for retired in ('Assets/Art/Characters/Prototype01', 'Assets/Art/Characters/Prototype02',
                'Assets/Art/Characters/Appearance', 'Assets/Game/Appearance'):
    if (ROOT / retired).exists():
        errors.append(f'Retired character assets returned: {retired}')

if errors:
    print('\n'.join(errors))
    sys.exit(1)
print(f'PASS: {len(assemblies)} assemblies; no cycles, forbidden dependencies, duplicate owners or asset GUIDs.')
