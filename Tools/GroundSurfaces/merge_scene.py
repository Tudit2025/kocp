"""Publish ground bindings/material slots without Unity reserializing unrelated scene state."""
from pathlib import Path
import argparse
import re


def merge(original: str, generated: str) -> str:
    split = re.compile(r'(?m)(?=^--- !u!)')
    identity = re.compile(r'^--- !u!(\d+) &(-?\d+)')
    owner = re.compile(r'(?m)^  m_GameObject: \{fileID: (-?\d+)\}')
    components = re.compile(r'(?m)^  m_Component:\n(?:  - component: [^\n]*\n)*')
    materials = re.compile(r'(?m)^  m_Materials:\n(?:  -[^\n]*\n)*')
    originals, outputs = split.split(original), split.split(generated)
    records = {identity.match(d).group(2): d for d in outputs if identity.match(d)}
    original_records = {identity.match(d).group(2): d for d in originals if identity.match(d)}
    def dressing_tree(source):
        objects = {key for key, doc in source.items() if identity.match(doc).group(1) == '1'
                   and re.search(r'(?m)^  m_Name: 11 Surface dressing$', doc)}
        transforms = {}
        for key, doc in source.items():
            if identity.match(doc).group(1) != '4' or not owner.search(doc):
                continue
            parent = re.search(r'(?m)^  m_Father: \{fileID: (-?\d+)\}', doc)
            transforms[key] = (owner.search(doc).group(1), parent.group(1))
        roots = {key for key, (go, parent) in transforms.items() if go in objects}
        owned = set(roots)
        while True:
            children = {key for key, (go, parent) in transforms.items() if parent in owned}
            if children <= owned:
                break
            owned |= children
        objects |= {go for key, (go, parent) in transforms.items() if key in owned}
        ids = {key for key, doc in source.items() if key in objects or (owner.search(doc) and owner.search(doc).group(1) in objects)}
        return ids, roots
    old_dressing, old_roots = dressing_tree(original_records)
    new_dressing, new_roots = dressing_tree(records)
    def field_block(doc, field):
        return re.search(r'(?ms)^  ' + field + r':[^\n]*\n.*?(?=^  [A-Za-z_]\w*:|\Z)', doc)
    bindings = {key: doc for key, doc in records.items()
                if 'm_EditorClassIdentifier: Kocp.GroundSurfaces::Kocp.GroundSurfaces.GroundSurfaceBinding' in doc}
    if not bindings:
        raise ValueError('Generated scene has no ground bindings.')
    owners = {owner.search(doc).group(1): key for key, doc in bindings.items()}
    result, used, seen_owners = [], set(), set()
    for doc in originals:
        match = identity.match(doc)
        if not match:
            result.append(doc)
            continue
        kind, key = match.groups()
        if key in old_dressing:
            continue
        if key in bindings:
            doc = bindings[key]
            used.add(key)
        elif kind == '1' and key in owners:
            component_block = components.search(doc)
            if component_block is None:
                raise ValueError(f'Missing components for ground object {key}.')
            binding_key = owners[key]
            entry = '  - component: {fileID: ' + binding_key + '}\n'
            if entry not in component_block.group():
                doc = doc[:component_block.end()] + entry + doc[component_block.end():]
            seen_owners.add(key)
        elif kind == '1' and re.search(r'(?m)^  m_Name: P_plants_ShortGrass[^\n]*$', doc):
            if key not in records:
                raise ValueError('Legacy grass ownership changed.')
            value = re.search(r'(?m)^  m_IsActive: [01]$', records[key])
            doc = re.sub(r'(?m)^  m_IsActive: [01]$', lambda _: value.group(), doc)
        elif kind == '1001' and re.search(r'(?m)^      value: P_plants_ShortGrass$', doc):
            activation = re.compile(r'(?m)^    - target: [^\n]*\n      propertyPath: m_IsActive\n      value: [01]\n      objectReference: [^\n]*\n')
            value = activation.search(records[key])
            if value is None:
                raise ValueError('Legacy grass prefab activation override was not saved.')
            doc = activation.sub(lambda _: value.group(), doc) if activation.search(doc) else doc.replace(
                '    m_Modifications:\n', '    m_Modifications:\n' + value.group(), 1)
        elif kind == '23' and owner.search(doc) and owner.search(doc).group(1) in owners:
            replacement = materials.search(records[key])
            if replacement is None or materials.search(doc) is None:
                raise ValueError(f'Missing material slots on ground renderer {key}.')
            doc = materials.sub(lambda _: replacement.group(), doc, count=1)
        elif 'm_EditorClassIdentifier: Kocp.SceneReview::Kocp.SceneReview.ParkGrassField' in doc:
            for field in ('SurfaceControl', 'SurfaceBounds'):
                pattern = re.compile(r'(?m)^  ' + field + r':[^\n]*\n')
                value = pattern.search(records[key])
                if value is None:
                    raise ValueError(f'Missing grass field setting: {field}')
                doc = pattern.sub(lambda _: value.group(), doc) if pattern.search(doc) else doc + value.group()
            before, after = field_block(doc, 'Patches'), field_block(records[key], 'Patches')
            if not before or not after:
                raise ValueError('Missing grass patch data.')
            doc = doc[:before.start()] + after.group() + doc[before.end():]
        elif 'm_EditorClassIdentifier: Kocp.WorldMap::Kocp.WorldMap.MapScene' in doc and new_dressing:
            before, after = field_block(doc, 'StaticContent'), field_block(records[key], 'StaticContent')
            if not before or not after:
                raise ValueError('Missing static map registration.')
            doc = doc[:before.start()] + after.group() + doc[before.end():]
        elif kind == '1660057539' and new_dressing:
            for root in old_roots:
                doc = doc.replace('  - {fileID: ' + root + '}\n', '')
            for root in sorted(new_roots):
                entry = '  - {fileID: ' + root + '}\n'
                if entry not in doc:
                    doc += entry
        result.append(doc)
    if seen_owners != set(owners):
        raise ValueError('Ground ownership changed; refusing to merge scene topology.')
    # Unity YAML references are by file ID, not document order.
    for key, doc in bindings.items():
        if key not in used:
            result.append(doc)
    for key, doc in records.items():
        if key in new_dressing:
            result.append(doc)
    return ''.join(result)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('original', type=Path)
    parser.add_argument('generated', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    value = merge(args.original.read_text(encoding='utf-8-sig'), args.generated.read_text(encoding='utf-8-sig'))
    args.output.write_text(value, encoding='utf-8', newline='\n')
