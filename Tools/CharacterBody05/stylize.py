"""Budgeted symmetric surface, project rig and metric per-face UVs."""
from pathlib import Path
from collections import Counter
import hashlib
import json
import subprocess
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUTPUT = ROOT / 'output/character-body05'
BUDGET = 3600


def refine_feet(positions, bones):
    """Compact anatomical feet without changing topology, ankle pivots or leg lengths."""
    p = np.asarray(positions).copy()
    for side in (-1, 1):
        anchor = next(b['position'] for b in bones if b['name'] == 'Foot_'+('L' if side > 0 else 'R'))
        ids = np.flatnonzero((p[:, 0]*side > 0) & (p[:, 1] < .17))
        q = p[ids].copy(); y=q[:, 1]; z=q[:, 2]-anchor[2]
        fade=np.clip((.17-y)/.09,0,1);fade=fade*fade*(3-2*fade)
        p[ids, 0]=anchor[0]+(q[:, 0]-anchor[0])*(1-.06*fade)
        p[ids, 2]=q[:, 2]-z*fade*np.where(z>0,.08,.02)
        # Lift the dorsal midfoot, while preserving heel and forefoot ground contacts.
        upper=np.clip((y-.018)/.042,0,1);upper=upper*upper*(3-2*upper)
        instep=.012*np.exp(-((z-.055)/.060)**2)*upper*fade
        medial=np.clip((abs(anchor[0])-abs(q[:,0]))/.035+.25,0,1)
        arch=.010*np.sin(np.clip(z/.125,0,1)*np.pi)**2*medial*np.exp(-(y/.025)**2)
        p[ids, 1]+=instep+arch
    return p


def project_rig(source, joints, weights):
    # Reuse stable project names/order, but bind them to this body's anatomy.
    definitions = json.loads((ROOT/'Tools/CharacterPrototype03/mesh.json').read_text())['bones']
    byname = {b['name']: b for b in source}
    anchors = dict(Hips='root', Spine='spine03', Chest='spine01', Neck='neck01', Head='neck03')
    limbs = dict(Shoulder='clavicle', UpperArm='upperarm01', LowerArm='lowerarm01', Hand='wrist',
                 UpperLeg='upperleg01', LowerLeg='lowerleg01', Foot='foot', Toes='toe3-1')
    for side in ['L', 'R']:
        for name, anchor in limbs.items(): anchors[name+'_'+side] = anchor+'.'+side
    bones = []
    for definition in definitions:
        name = definition['name']
        b = byname[anchors[name]] if name != 'Root' else dict(position=np.zeros(3), tail=np.array([0., .1, 0.]))
        bones.append(dict(definition, position=b['position'].copy(), tail=b['tail'].copy()))
    # Enforce bilateral bind symmetry, including the small source landmark offsets.
    for b in bones:
        if b['name'].endswith('_R'):
            left = next(q for q in bones if q['name'] == b['name'][:-1]+'L')
            b['position'] = left['position'] * [-1, 1, 1]
            b['tail'] = left['tail'] * [-1, 1, 1]
        elif not b['name'].endswith('_L'):
            b['position'][0] = b['tail'][0] = 0
    names = {b['name']: i for i, b in enumerate(bones)}
    def target(name):
        base, _, side = name.partition('.')
        if base in ['root', 'spine05'] or base.startswith('pelvis'): return 'Hips'
        if base in ['spine04', 'spine03']: return 'Spine'
        if base in ['spine02', 'spine01'] or base.startswith('breast'): return 'Chest'
        if base in ['neck01', 'neck02']: return 'Neck'
        for prefix, result in [('clavicle','Shoulder'), ('shoulder','Shoulder'), ('upperarm','UpperArm'),
                               ('lowerarm','LowerArm'), ('wrist','Hand'), ('finger','Hand'), ('metacarpal','Hand'),
                               ('upperleg','UpperLeg'), ('lowerleg','LowerLeg'), ('foot','Foot'), ('toe','Toes')]:
            if base.startswith(prefix): return result+'_'+side
        return 'Head'
    remap = np.array([names[target(b['name'])] for b in source])
    dense = np.zeros((len(joints), len(bones)))
    for k in range(4): np.add.at(dense, (np.arange(len(joints)), remap[joints[:, k]]), weights[:, k])
    return bones, dense


def pack_weights(dense):
    j = np.argsort(-dense, axis=1, kind='stable')[:, :3]
    w = np.take_along_axis(dense, j, axis=1)
    w /= w.sum(axis=1)[:, None]
    return np.pad(j, ((0, 0), (0, 1))).astype(np.uint16), np.pad(w, ((0, 0), (0, 1))).astype(np.float32)


def reduce_surface(p, faces, dense, bones, normals, locked_sources):
    vendor = HERE/'Vendor/meshoptimizer'
    manifest = json.loads((vendor/'manifest.json').read_text())
    for entry in manifest['files']:
        assert hashlib.sha256((vendor/entry['path']).read_bytes()).hexdigest() == entry['sha256']
    p = p.copy()
    p[np.abs(p[:, 0]) < .0005, 0] = 0  # submillimetre source bind asymmetry at the median seam
    x = p[faces, 0]
    assert not np.any((x.min(axis=1) < 0) & (x.max(axis=1) > 0)), 'Source crosses the median seam'
    half = faces[x.min(axis=1) >= 0]
    used = np.unique(half)
    locked = np.zeros(len(p), dtype=np.uint8)
    locked[locked_sources] = 1
    # Preserve height, hand reach, foot length and sole contact landmarks exactly.
    for region in [used, used[p[used, 1] < .13], used[p[used, 0] > .55]]:
        for axis in range(3):
            locked[region[np.argmin(p[region, axis])]] = 1
            locked[region[np.argmax(p[region, axis])]] = 1
    attributes = np.column_stack([normals, dense])
    source = dict(positions=p.ravel().tolist(), faces=half.ravel().tolist(),
                  attributes=attributes.ravel().tolist(), attributeWeights=[.025]*3+[.08]*len(bones),
                  locked=locked.tolist(), target=BUDGET//2)
    OUTPUT.mkdir(parents=True, exist_ok=True)
    input_path, output_path = OUTPUT/'simplify-input.json', OUTPUT/'simplify-output.json'
    input_path.write_text(json.dumps(source, separators=(',', ':')))
    subprocess.run(['node', str(HERE/'simplify.mjs'), str(input_path), str(output_path)], check=True)
    result = json.loads(output_path.read_text())
    half = np.asarray(result['faces']).reshape(-1, 3)
    # Collapse can leave opposite duplicate faces on tiny finger folds and caps
    # lying entirely in the mirror plane. Remove these zero-volume remnants.
    counts = Counter(tuple(sorted(q)) for q in half)
    half = np.asarray([q for q in half if counts[tuple(sorted(q))] == 1 and not np.all(p[q, 0] == 0)])
    used = np.unique(half); lookup = {v: i for i, v in enumerate(used)}
    half = np.array([[lookup[v] for v in face] for face in half])
    hp = p[used]; hw = dense[used].copy()
    names = {b['name']: i for i, b in enumerate(bones)}
    mirror_bones = np.array([names.get(b['name'][:-1]+('R' if b['name'].endswith('_L') else 'L'), i)
                             if b['name'].endswith(('_L', '_R')) else i for i, b in enumerate(bones)])
    center = hp[:, 0] == 0
    hw[center] = (hw[center] + hw[center][:, mirror_bones])*.5
    off_center = np.flatnonzero(~center)
    mirror = np.arange(len(hp)); mirror[off_center] = len(hp)+np.arange(len(off_center))
    lowp = np.concatenate([hp, hp[off_center]*[-1, 1, 1]])
    loww = np.concatenate([hw, hw[off_center][:, mirror_bones]])
    lowf = np.concatenate([half, mirror[half[:, ::-1]]])
    edges = Counter(tuple(sorted((int(a), int(b)))) for q in lowf for a,b in zip(q, np.roll(q, -1)))
    assert len(lowf) <= BUDGET and all(v == 2 for v in edges.values()), 'Reduction broke the closed surface'
    assert len(lowp)-len(edges)+len(lowf) == 2
    j, w = pack_weights(loww)
    return lowp, lowf, j, w, dict(algorithm='meshoptimizer 1.3.0; symmetric half; locked median seam',
        combinedAttributeError=result['error'], lockedVertices=int(locked[used].sum()), sourceTriangles=len(faces))


def metric_surface(p, normals, faces, joints, weights):
    # Independent UV triangles with metre lengths. They intentionally overlap.
    index = faces.ravel()
    triangles = p[faces]
    ab, ac = triangles[:, 1]-triangles[:, 0], triangles[:, 2]-triangles[:, 0]
    length = np.linalg.norm(ab, axis=1)
    u = np.sum(ab*ac, axis=1)/length
    v = np.sqrt(np.maximum(0, np.sum(ac*ac, axis=1)-u*u))
    uv = np.zeros((len(faces), 3, 2)); uv[:, 1, 0] = length; uv[:, 2, 0] = u; uv[:, 2, 1] = v
    return p[index], normals[index], uv.reshape(-1, 2), np.arange(len(index)).reshape(-1, 3), joints[index], weights[index]
