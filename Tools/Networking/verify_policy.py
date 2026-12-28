"""Static guardrails for the network ownership standard; behavioral coverage remains in Unity tests."""
from pathlib import Path
import json
import re

ROOT = Path(__file__).resolve().parents[2]
CODE = ROOT / 'Assets/Code'
errors = []
for file in CODE.rglob('*.asmdef'):
    data = json.loads(file.read_text(encoding='utf-8-sig'))
    if any(reference.startswith('FishNet') for reference in data.get('references', [])):
        if not data['name'].startswith('Kocp.Networking.'):
            errors.append(f'{file.relative_to(ROOT)}: gameplay assembly references FishNet')
for file in CODE.rglob('*.cs'):
    text = file.read_text(encoding='utf-8-sig')
    if re.search(r'\[(?:ServerRpc|ObserversRpc|TargetRpc)', text):
        if not any(part in file.parts for part in ('FishNet', 'Scenes')) or 'Networking' not in file.parts:
            errors.append(f'{file.relative_to(ROOT)}: RPC declared outside a transport/composition adapter')
    if 'Networking' in file.parts and 'Tests' not in file.parts:
        if re.search(r'new\s+(?:HealthState|WeaponSystem|SkillSession|ConsumableInventory|ProjectileInstance)\s*\(', text):
            errors.append(f'{file.relative_to(ROOT)}: network code creates a parallel gameplay state owner')
world = (CODE / 'Networking/Scenes/NetworkGameWorld.cs').read_text()
for method in re.finditer(r'\[ServerRpc[^\]]*\]\s*void\s+(\w+)\s*\(([^)]*)\)', world):
    if 'NetworkConnection sender = null' not in method.group(2):
        errors.append(f'{method.group(1)}: request must resolve its sender connection')
wire = (CODE / 'Networking/Scenes/NetworkWire.cs').read_text()
if 'output.Length + count > MaximumBytes' not in wire:
    errors.append('Snapshot decompression must enforce the expanded-size budget')
if errors:
    raise SystemExit('\n'.join(errors))
print('PASS: network dependency, RPC sender, state-owner and wire-budget guardrails.')
