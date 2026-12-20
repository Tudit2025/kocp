"""Generate stable Unity metadata for new projectile sources, then check assembly policy."""
from pathlib import Path
import json
import uuid

ROOT = Path(__file__).resolve().parents[2]
roots = ['Assets/Code/Projectiles', 'Assets/Code/PlayerVisualHints/Projectiles',
         'Assets/Editor/Projectiles', 'Assets/Art/ThirdParty', 'Assets/Game/Projectiles', 'Assets/Code/Spatial']
for relative in roots:
    base = ROOT / relative
    for path in [base, *base.rglob('*')]:
        if path.suffix == '.meta':
            continue
        meta = path.with_name(path.name + '.meta')
        if meta.exists():
            continue
        guid = uuid.uuid5(uuid.NAMESPACE_URL, 'kocp/projectiles/' + path.relative_to(ROOT).as_posix()).hex
        text = 'fileFormatVersion: 2\nguid: ' + guid + '\n'
        if path.is_dir():
            text += 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        elif path.suffix == '.cs':
            text += 'MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        elif path.suffix == '.asmdef':
            text += 'AssemblyDefinitionImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        elif path.suffix == '.png':
            text += 'TextureImporter:\n  externalObjects: {}\n  textureType: 0\n  textureShape: 1\n  alphaIsTransparency: 1\n  textureSettings:\n    filterMode: 1\n    wrapU: 1\n    wrapV: 1\n    wrapW: 1\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
        meta.write_text(text, encoding='utf-8')

# These existing tests now inspect a field whose type lives in the projectile core.
for relative in ['Assets/Code/WeaponGameplay/Tests/Editor/Kocp.WeaponGameplay.Tests.asmdef',
                 'Assets/Code/Throwables/Tests/Editor/Kocp.Throwables.Tests.asmdef']:
    path = ROOT / relative
    data = json.loads(path.read_text(encoding='utf-8-sig'))
    if 'Kocp.Projectiles' not in data['references']:
        data['references'].append('Kocp.Projectiles')
        path.write_text(json.dumps(data, indent=2) + '\n', encoding='utf-8')
print('Projectile metadata prepared.')
