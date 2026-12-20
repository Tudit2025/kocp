"""Inject diagnostics only into the isolated performance project."""
from pathlib import Path
import json
import shutil

root = Path(__file__).resolve().parents[2]
stage = (root / 'Temp/ParkGameplayPerformance').resolve()
assert stage.is_relative_to((root / 'Temp').resolve())
runtime = stage / 'Assets/PerformanceProbe'
editor = runtime / 'Editor'
editor.mkdir(parents=True, exist_ok=True)
for source, destination in [('ParkGameplayProbe.cs', runtime), ('ParkGameplayBuild.cs', editor)]:
    shutil.copy2(Path(__file__).parent / source, destination / source)
references = ['Kocp.SceneReview', 'Kocp.WorldMap', 'Kocp.AI', 'Kocp.PlayerControl', 'Kocp.WeaponGameplay',
              'Kocp.WeaponGameplay.Characters', 'Kocp.CharacterMotion', 'Kocp.PlayerVisualHints',
              'Kocp.PlayerVisualHints.Vision', 'Kocp.PlayerVisualHints.Weapons', 'Kocp.ProceduralAnimation', 'Kocp.Combat', 'Kocp.Health', 'Kocp.Vegetation']
(runtime / 'Kocp.Diagnostics.asmdef').write_text(json.dumps({'name': 'Kocp.Diagnostics', 'references': references}), encoding='utf-8')
(editor / 'Kocp.Diagnostics.Editor.asmdef').write_text(json.dumps({'name': 'Kocp.Diagnostics.Editor', 'references': ['Kocp.Diagnostics'], 'includePlatforms': ['Editor']}), encoding='utf-8')
hooks = [
    ('WorldMap/Runtime/MapReplicaSystem.cs', 'public void Refresh()', 'Replicas'),
    ('WorldMap/Runtime/MapReplicaSystem.cs', 'public void RefreshContacts()', 'Replicas'),
    ('WorldMap/Runtime/MapReplica.cs', 'public void Synchronize()', 'ReplicaSync'),
    ('WorldMap/Runtime/MapWorld.cs', 'get\n            {', 'CollisionBounds'),
    ('SceneReview/ParkGrassField.cs', 'void Draw(ScriptableRenderContext context, Camera camera)', 'GrassDraw'),
    ('Vegetation/DynamicGrassController.cs', 'public void Tick(float dt)', 'GrassTick'),
    ('PlayerVisualHints/Vision/ScreenSpaceVisionHint.cs', 'public void Present(PlayerVisualState state)', 'Vision'),
    ('AI/Runtime/AiBrain.cs', 'void Update()', 'AI'),
    ('AI/Runtime/AiPerception.cs', 'public void Tick(float now, bool force = false)', 'Perception'),
]
for relative, signature, name in hooks:
    path = stage / 'Assets/Code' / relative
    text = path.read_text(encoding='utf-8-sig')
    field = 'PerformanceProbeMarker_' + name
    if 'ProfilerMarker ' + field + ' =' not in text:
        class_start = text.index('{', text.index('public sealed class'))
        text = text[:class_start+1] + '\n        static readonly Unity.Profiling.ProfilerMarker ' + field + ' = new Unity.Profiling.ProfilerMarker("KOCP.Profile.' + name + '");' + text[class_start+1:]
    start = text.index(signature)
    opening = text.index('{', start)
    if text[opening+1:].lstrip().startswith('using var performanceScope ='):
        continue
    text = text[:opening+1] + '\n            using var performanceScope = ' + field + '.Auto();' + text[opening+1:]
    path.write_text(text, encoding='utf-8', newline='\n')
print('PASS: diagnostics prepared in', stage)
