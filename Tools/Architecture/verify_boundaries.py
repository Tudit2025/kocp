"""Check module boundaries without launching Unity. Run from any directory."""
from pathlib import Path
import json
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
CODE = ROOT / 'Assets/Code'
errors = []
assemblies = {}
guid_names = {}
for path in (ROOT / 'Assets').rglob('*.asmdef'):
    definition = json.loads(path.read_text(encoding='utf-8-sig'))
    name = definition['name']
    if name in assemblies:
        errors.append(f'Duplicate assembly: {name}')
    assemblies[name] = (path, definition.get('references', []))
    metadata = path.with_name(path.name + '.meta')
    if metadata.exists():
        match = re.search(r'^guid: (\w+)', metadata.read_text(encoding='utf-8-sig'), re.M)
        if match:
            guid_names[match.group(1)] = name

# Nested asmrefs can redirect source into another assembly despite an ancestor asmdef.
# Audited modules declare their boundaries with asmdefs; reject such unreviewed redirects.
for path in CODE.rglob('*.asmref'):
    errors.append(f'Assembly redirect bypasses module boundary: {path.relative_to(ROOT)}')

for module in ('Health', 'Skills', 'MatchFlow'):
    if 'Kocp.' + module in assemblies:
        definition = json.loads(assemblies['Kocp.' + module][0].read_text(encoding='utf-8-sig'))
        if not definition.get('noEngineReferences', False):
            errors.append(f'{module} must remain engine-independent: noEngineReferences is required')

# Unity supports both names and GUID references. Resolve them before applying the same policy.
for name, (path, references) in list(assemblies.items()):
    normalized = []
    for reference in references:
        if reference.startswith('GUID:'):
            resolved = guid_names.get(reference[5:])
            if not resolved:
                errors.append(f'{name}: unresolved assembly reference {reference}')
            normalized.append(resolved or reference)
        else:
            normalized.append(reference)
    assemblies[name] = (path, normalized)

allowed = {
    'Kocp.Inventory.Characters': {'Kocp.WeaponGameplay', 'Kocp.Combat', 'Kocp.Skills.Characters', 'Kocp.PlayerControl', 'Kocp.Operations', 'Kocp.Skills', 'Kocp.Spatial', 'Kocp.Consumables', 'Kocp.WorldMap', 'Kocp.Consumables.Characters', 'Kocp.WeaponGameplay.Characters'},
    'Kocp.Operations': set(),
    'Kocp.Operations.Unity': {'Kocp.Operations'},
    'Kocp.MatchFlow': set(),
    'Kocp.MatchFlow.Unity': {'Kocp.MatchFlow'},
    'Kocp.MatchFlow.Integration': {'Kocp.MatchFlow', 'Kocp.MatchFlow.Unity', 'Kocp.Combat', 'Kocp.PlayerControl'},
    'Kocp.MatchFlow.Scenes': {'Kocp.MatchFlow', 'Kocp.MatchFlow.Unity', 'Kocp.SceneReview'},
    'Kocp.Networking.Integration': {'Kocp.Operations', 'Kocp.Inventory.Characters', 'Kocp.CharacterMotion', 'Kocp.Combat', 'Kocp.WeaponGameplay', 'Kocp.WeaponGameplay.Characters', 'Kocp.ProceduralAnimation', 'Kocp.PlayerControl', 'Kocp.WorldMap', 'Kocp.AI', 'Kocp.Consumables', 'Kocp.Consumables.Characters', 'Kocp.Skills', 'Kocp.Skills.Characters', 'Kocp.Throwables', 'Kocp.Throwables.Animation', 'Kocp.WeaponAssets', 'Kocp.Appearance'},
    'Kocp.Networking.Scenes': {'Kocp.Operations', 'Kocp.Inventory.Characters', 'FishNet.Runtime', 'Kocp.Networking.Integration', 'Kocp.Networking.FishNet', 'Kocp.CharacterMotion', 'Kocp.Combat', 'Kocp.Consumables', 'Kocp.Consumables.Characters', 'Kocp.Consumables.Samples', 'Kocp.PlayerControl', 'Kocp.PlayerVisualHints.Combat', 'Kocp.PlayerVisualHints.Weapons', 'Kocp.SceneReview', 'Kocp.Skills.Characters', 'Kocp.Skills.Samples', 'Kocp.Throwables.Samples', 'Kocp.WeaponGameplay', 'Kocp.WeaponGameplay.Characters', 'Kocp.WeaponGameplay.Samples', 'Kocp.WorldMap', 'Kocp.WorldMap.Samples', 'Kocp.Projectiles', 'Kocp.Projectiles.Presentation', 'Kocp.Audio', 'Kocp.Spatial', 'Kocp.Skills', 'Kocp.Combat.Presentation', 'Unity.InputSystem', 'Kocp.Projectiles.Samples', 'Kocp.Throwables', 'Kocp.Appearance', 'Kocp.WorldMap.Gameplay'},
    'Kocp.Networking.FishNet': {'FishNet.Runtime', 'Kocp.Networking.Integration', 'Kocp.CharacterMotion', 'Kocp.PlayerControl', 'Kocp.WorldMap'},
    'Kocp.MapPaths': set(),
    'Kocp.Skills': {'Kocp.Operations'},
    'Kocp.Skills.Characters': {'Kocp.Skills', 'Kocp.Combat', 'Kocp.Health', 'Kocp.Spatial'},
    'Kocp.GroundSurfaces': set(),
    'Kocp.Consumables': {'Kocp.Operations', 'Kocp.Health', 'Kocp.Audio', 'Kocp.Projectiles', 'Kocp.Throwables'},
    'Kocp.Consumables.Characters': {'Kocp.Consumables', 'Kocp.Health', 'Kocp.Audio', 'Kocp.Combat', 'Kocp.CharacterMotion', 'Kocp.ProceduralAnimation', 'Kocp.Throwables', 'Kocp.Throwables.Animation', 'Kocp.Projectiles', 'Kocp.Projectiles.Combat', 'Kocp.Spatial'},
    'Kocp.Audio': set(),
    'Kocp.Audio.Footsteps': {'Kocp.Audio', 'Kocp.Spatial'},
    'Kocp.Audio.Animation': {'Kocp.Audio', 'Kocp.Audio.Footsteps', 'Kocp.ProceduralAnimation'},
    'Kocp.Spatial': set(),
    'Kocp.Projectiles': {'Kocp.Spatial'},
    'Kocp.Projectiles.Presentation': {'Kocp.Projectiles', 'Kocp.Spatial'},
    'Kocp.Projectiles.Combat': {'Kocp.Projectiles', 'Kocp.Spatial', 'Kocp.Combat', 'Kocp.Health'},
    'Kocp.PlayerVisualHints.Projectiles': {'Kocp.Projectiles', 'Kocp.Spatial', 'Kocp.Projectiles.Presentation'},
    'Kocp.WorldMap': {'Kocp.Spatial'},
    'Kocp.WorldMap.Gameplay': {'Kocp.Throwables.Combat', 'Kocp.Skills.Characters', 'Kocp.WorldMap.Combat', 'Kocp.Spatial', 'Kocp.ProceduralAnimation', 'Kocp.Combat', 'Kocp.Combat.Presentation', 'Kocp.Audio', 'Kocp.WorldMap', 'Kocp.AI', 'Kocp.WeaponGameplay', 'Kocp.WeaponGameplay.Characters', 'Kocp.Throwables'},
    'Kocp.WorldMap.Combat': {'Kocp.WorldMap', 'Kocp.Combat'},
    'Kocp.Health': set(),
    'Kocp.Combat': {'Kocp.Health'},
    'Kocp.Combat.CharacterMotion': {'Kocp.Combat', 'Kocp.CharacterMotion'},
    'Kocp.CharacterMotion': set(),
    'Kocp.ProceduralAnimation': set(),
    'Kocp.Throwables': {'Kocp.Spatial', 'Kocp.Projectiles'},
    'Kocp.PlayerVisualHints': set(),
    'Kocp.Vegetation': set(),
    'Kocp.WeaponAssets': set(),
    'Kocp.Vision': {'Kocp.Spatial'},
    'Kocp.AI': {'Kocp.Spatial', 'Kocp.Vision'},
    'Kocp.PlayerVisualHints.Vision': {'Kocp.Vision', 'Kocp.PlayerVisualHints', 'Unity.ugui', 'Unity.RenderPipelines.Core.Runtime', 'Unity.RenderPipelines.Universal.Runtime'},
    'Kocp.Appearance': {'Unity.RenderPipelines.Core.Runtime', 'Unity.RenderPipelines.Universal.Runtime'},
    'Kocp.WeaponGameplay': {'Kocp.Operations', 'Kocp.Spatial', 'Kocp.WeaponAssets', 'Kocp.Combat', 'Kocp.Projectiles'},
    'Kocp.WeaponGameplay.Standalone.Tests': {'Kocp.WeaponGameplay', 'Kocp.WeaponAssets', 'Kocp.Combat'},
    'Kocp.Throwables.Combat': {'Kocp.Throwables', 'Kocp.Combat'},
    'Kocp.PlayerVisualHints.Combat': {'Kocp.Spatial', 'Kocp.PlayerVisualHints', 'Kocp.Combat', 'Kocp.Vision', 'Kocp.PlayerVisualHints.Vision'},
    'Kocp.PlayerVisualHints.Weapons': {'Kocp.Spatial', 'Kocp.PlayerVisualHints', 'Kocp.WeaponGameplay', 'Kocp.WeaponGameplay.Characters', 'Kocp.Combat', 'Kocp.ProceduralAnimation'},
    'Kocp.Combat.ProceduralAnimation': {'Kocp.Combat', 'Kocp.ProceduralAnimation'},
    'Kocp.Combat.Presentation': {'Kocp.Combat', 'Kocp.Audio'},
    'Kocp.Throwables.Animation': {'Kocp.Throwables', 'Kocp.ProceduralAnimation'},
    'Kocp.PlayerVisualHints.Trajectory': {'Kocp.PlayerVisualHints', 'Kocp.Spatial'},
    'Kocp.PlayerVisualHints.Throwables': {'Kocp.PlayerVisualHints', 'Kocp.Throwables'},
    'Kocp.WeaponGameplay.Characters': {'Kocp.Spatial', 'Kocp.WeaponGameplay', 'Kocp.WeaponAssets', 'Kocp.Combat', 'Kocp.ProceduralAnimation', 'Kocp.Audio', 'Kocp.Projectiles'},
    'Kocp.PlayerControl': {'Kocp.CharacterMotion', 'Kocp.Combat', 'Kocp.WeaponGameplay', 'Kocp.WeaponAssets',
                           'Kocp.WeaponGameplay.Characters', 'Kocp.ProceduralAnimation', 'Unity.InputSystem'},
    'Kocp.AI.Characters': {'Kocp.AI', 'Kocp.WeaponGameplay', 'Kocp.ProceduralAnimation', 'Kocp.WeaponAssets',
                          'Kocp.Combat', 'Kocp.CharacterMotion', 'Kocp.WeaponGameplay.Characters'},
    'Kocp.SceneReview': {'Kocp.WorldMap', 'Kocp.Appearance', 'Kocp.ProceduralAnimation', 'Kocp.WeaponGameplay', 'Kocp.PlayerVisualHints',
                         'Kocp.PlayerVisualHints.Combat', 'Kocp.PlayerVisualHints.Weapons', 'Kocp.PlayerVisualHints.Vision',
                         'Kocp.Vegetation', 'Unity.InputSystem', 'Kocp.Combat', 'Kocp.Combat.Presentation', 'Kocp.PlayerControl', 'Kocp.CharacterMotion',
                         'Kocp.WeaponGameplay.Characters', 'Kocp.Audio', 'Kocp.Audio.Footsteps', 'Kocp.Audio.Animation'},
    'Kocp.AI.ParkDemo': {'Kocp.PlayerVisualHints.Combat', 'Kocp.WeaponAssets', 'Kocp.Appearance', 'Kocp.PlayerVisualHints', 'Kocp.PlayerVisualHints.Vision', 'Kocp.AI',
                        'Kocp.AI.Characters', 'Kocp.SceneReview', 'Kocp.WeaponGameplay', 'Unity.InputSystem',
                        'Kocp.WeaponGameplay.Characters', 'Kocp.PlayerControl', 'Kocp.Combat'},
}
for name, permitted in allowed.items():
    if name not in assemblies:
        errors.append(f'Missing runtime assembly: {name}')
        continue
    unexpected = set(assemblies[name][1]) - permitted
    if unexpected:
        errors.append(f'{name}: forbidden dependencies {sorted(unexpected)}')

composition = {'Kocp.SceneReview', 'Kocp.AI.ParkDemo', 'Kocp.Networking.Scenes', 'Kocp.MatchFlow.Scenes'}
for name, (_, references) in assemblies.items():
    if not name.endswith(('.Samples', '.Tests', '.Editor')):
        if name not in allowed:
            errors.append(f'Runtime assembly has no boundary policy: {name}')
        for dependency in references:
            if dependency.endswith(('.Samples', '.Tests', '.Editor')) and not (name == 'Kocp.Networking.Scenes' and dependency.endswith('.Samples')):
                errors.append(f'Runtime depends on development module: {name} -> {dependency}')
            if name not in composition and dependency in composition:
                errors.append(f'Runtime depends on scene composition: {name} -> {dependency}')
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

sources = {path: path.read_text(encoding='utf-8-sig') for path in CODE.rglob('*.cs')}
for path in (ROOT / 'Assets').rglob('*.cs'):
    if path in sources or 'Editor' in path.parts:
        continue
    errors.append(f'Runtime code outside audited modules: {path.relative_to(ROOT)}')
for class_name in ['HealthState', 'DamageableTarget', 'CharacterMotor', 'WeaponGameInput', 'ProceduralAnimator',
                   'ThrowSession', 'PlayerVisualHintSystem', 'GameWeaponController', 'WeaponSystem', 'SoundVoicePool',
                   'SphereCollisionQuery', 'ProjectileFuse', 'ProjectileSimulation']:
    definitions = [p for p, source in sources.items() if re.search(r'\bclass\s+' + class_name + r'\b', source)]
    if len(definitions) != 1:
        errors.append(f'{class_name}: expected one implementation, found {len(definitions)}')

# Guard known duplicate responsibilities, including differently named implementations in samples.
# These are targeted guardrails, not a claim that text analysis proves semantic independence.
single_owners = [
    (r'AddComponent\s*<\s*AudioSource\s*>', 'Audio/Runtime/SoundVoicePool.cs', 'AudioSource allocation'),
    (r'\bstatic\s+int\s+PickVariant\s*\(', 'Audio/Runtime/SoundPlaybackSystem.cs', 'sound variant selection'),
    (r'\bfloat\s+Health\s*\{\s*get\s*;\s*private\s+set\s*;', 'Health/Runtime/HealthState.cs', 'mutable health'),
    (r'\bint\s+Rounds\s*\{\s*get\s*;\s*private\s+set\s*;', 'WeaponGameplay/WeaponState.cs', 'ammunition'),
]
assembly_directories = {path.parent for path, _ in assemblies.values()}
for path, source in sources.items():
    if not any(parent in assembly_directories for parent in path.parents):
        errors.append(f'Code has no assembly boundary: {path.relative_to(ROOT)}')
    if 'Tests' in path.parts or 'Editor' in path.parts:
        continue
    for pattern, owner, responsibility in single_owners:
        if path != CODE / owner and re.search(pattern, source):
            errors.append(f'Duplicate {responsibility}: {path.relative_to(ROOT)}; owner is {owner}')
    if re.search(r'\bExternalActionActive\s*=(?!=|>)', source):
        errors.append(f'Action block bypasses owner registration: {path.relative_to(ROOT)}')
    if path == CODE / 'PlayerVisualHints/Combat/CombatPlayerVisualSource.cs' and 'HealthConfiguration' in source:
        errors.append('Vitals presentation reads authoring configuration instead of current-life state')
    if 'PlayerVisualHints/Throwables' in path.as_posix() and re.search(r'GetComponent\s*<\s*SphereCollider\s*>|\bRigidbodyThrowableSpawner\b|\bProjectileTrigger\b|Physics\.GetIgnoreLayerCollision', source):
        errors.append(f'Throw preview bypasses launch contract: {path.relative_to(ROOT)}')
    if 'PlayerVisualHints/Trajectory' in path.as_posix() and re.search(r'Physics\.(?:SphereCast|OverlapSphere)', source):
        errors.append(f'Throw preview bypasses spatial queries: {path.relative_to(ROOT)}')

for path in CODE.rglob('*'):
    if path.is_dir() or path.suffix in ('.cs', '.asmdef', '.shader', '.compute'):
        if not path.with_name(path.name + '.meta').exists():
            errors.append(f'Missing Unity metadata: {path.relative_to(ROOT)}')

guids = {}
for path in (ROOT / 'Assets').rglob('*.meta'):
    match = re.search(r'^guid: (\S+)\s*$', path.read_text(encoding='utf-8-sig'), re.M)
    if not match or not re.fullmatch(r'[0-9a-f]{32}', match.group(1)):
        errors.append(f'Invalid Unity asset GUID: {path.relative_to(ROOT)}')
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

scene_inventory = json.loads((ROOT / 'ProjectSettings/KocpSceneInventory.json').read_text(encoding='utf-8-sig'))['scenes']
expected_scenes = {scene['path'] for scene in scene_inventory}
if len(expected_scenes) != len(scene_inventory):
    errors.append('Duplicate scene inventory entry')
for scene in scene_inventory:
    path = scene['path']
    if not path.startswith('Assets/') or not path.endswith('.unity') or '..' in Path(path).parts:
        errors.append(f'Invalid scene inventory path: {path}')
    if type(scene.get('inBuild')) is not bool or not scene.get('purpose', '').strip():
        errors.append(f'Scene requires a build role and purpose: {path}')
build_settings = (ROOT / 'ProjectSettings/EditorBuildSettings.asset').read_text(encoding='utf-8-sig')
build_scenes = re.findall(r'^  - enabled: ([01])\s*\n    path: (.+)$', build_settings, re.M)
expected_build = [("1", scene['path']) for scene in scene_inventory if scene['inBuild']]
if build_scenes != expected_build:
    errors.append(f'Build scenes differ from scene inventory: {build_scenes}')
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
print(f'PASS: {len(assemblies)} assemblies; all runtime boundaries covered; no cycles, forbidden dependencies, duplicate owners or asset GUIDs.')
