"""Build a connected <1000 triangle mannequin and reproducible review assets.

Run from any directory: python Tools/CharacterPrototype/build_prototype.py
Coordinates are metres, +Y up, +Z forward, character left is +X.
Only numpy and Pillow are required; no downloaded models or textures.
"""
from pathlib import Path
from collections import Counter, defaultdict, deque
import json
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Art/Characters/Prototype01'
REVIEW = ROOT / 'Tools/CharacterPrototype/Preview'
V, F, REGIONS = [], [], []
BONES = []


def vertex(p, region):
    V.append(tuple(float(t) for t in p))
    REGIONS.append(region)
    return len(V) - 1


def quad(a, b, c, d):
    F.extend(((a, b, c), (a, c, d)))


def bridge(a, b):
    assert len(a) == len(b)
    for j in range(len(a)):
        k = (j + 1) % len(a)
        quad(a[j], a[k], b[k], b[j])


def cap(loop):
    for j in range(1, len(loop) - 1):
        F.append((loop[0], loop[j], loop[j + 1]))


def horizontal(y, rx, rz, region, cx=0, cz=0, n=12, phase=0):
    return [vertex((cx + rx * math.sin(t), y, cz + rz * math.cos(t)), region)
            for t in (phase + 2 * math.pi * j / n for j in range(n))]


def make_mesh():
    torso = [horizontal(y, rx, rz, 'torso', cz=cz) for y, rx, rz, cz in [
        (.88, .225, .132, -.008), (.97, .228, .142, -.012),
        (1.075, .183, .115, 0), (1.18, .225, .145, .003),
        (1.285, .257, .153, 0), (1.39, .242, .118, -.008)]]
    for i in range(5):
        for j in range(12):
            if i in (3, 4) and j in (2, 3, 8, 9):
                continue
            k = (j + 1) % 12
            quad(torso[i][j], torso[i][k], torso[i + 1][k], torso[i + 1][j])
    last = torso[-1]
    neck = horizontal(1.435, .073, .073, 'neck', cz=-.005)
    bridge(last, neck)
    last = neck
    heads = []
    for y, rx, rz, cz in [(1.46, .095, .092, .021), (1.515, .145, .127, .012),
                          (1.645, .171, .147, -.005), (1.745, .152, .133, -.012),
                          (1.8, .105, .095, -.012)]:
        ring = horizontal(y, rx, rz, 'head', cz=cz)
        for j in range(12):
            if len(heads) == 2 and j in (0, 11):
                continue
            k = (j + 1) % 12
            quad(last[j], last[k], ring[k], ring[j])
        heads.append(ring)
        last = ring
    cap(last)
    # One integrated nose vertex, replacing the two central face quads.
    nose = vertex((0, 1.565, .202), 'head')
    rim = [heads[1][11], heads[1][0], heads[1][1], heads[2][1], heads[2][0], heads[2][11]]
    for j in range(6):
        F.append((rim[j], rim[(j + 1) % 6], nose))

    crotch = vertex((0, .817, -.008), 'torso')
    for sign, side in [(1, 'L'), (-1, 'R')]:
        # Each shoulder is stitched to the boundary of a 2x2 torso patch.
        if sign == 1:
            indices = [2, 3, 4]
        else:
            indices = [10, 9, 8]
        a, b, c = indices
        last = [torso[3][a], torso[3][b], torso[3][c], torso[4][c],
                torso[5][c], torso[5][b], torso[5][a], torso[4][a]]
        for x, ry, rz in [(.315, .104, .105), (.395, .091, .094),
                          (.49, .079, .08), (.56, .066, .066),
                          (.60, .065, .064), (.64, .068, .069),
                          (.745, .069, .067), (.845, .043, .048),
                          (.925, .04, .078), (1.015, .031, .06)]:
            ring = []
            for j in range(8):
                t = math.radians(135 + 45 * j)
                y = 1.285 + ry * math.cos(t)
                z = rz * math.sin(t)
                # A broad thumb silhouette without a separate finger chain.
                if abs(x - .925) < .001 and z > 0:
                    z *= 1.38
                ring.append(vertex((sign * x, y, z), 'arm_' + side))
            bridge(last, ring)
            last = ring
        cap(last)

        idx = [0, 1, 2, 3, 4, 5, 6] if sign == 1 else [0, 11, 10, 9, 8, 7, 6]
        last = [torso[0][j] for j in idx] + [crotch]
        for y, rx, rz, cx, cz in [(.80, .108, .12, .125, -.008),
                                  (.72, .105, .112, .133, -.006),
                                  (.60, .09, .096, .14, .004),
                                  (.535, .077, .078, .143, .008),
                                  (.49, .073, .077, .145, .012),
                                  (.445, .079, .082, .147, 0),
                                  (.34, .084, .09, .15, -.01),
                                  (.23, .066, .071, .152, -.008),
                                  (.16, .057, .063, .153, 0),
                                  (.095, .086, .139, .153, .047),
                                  (0, .093, .166, .153, .064)]:
            ring = []
            for j in range(8):
                t = math.radians(-45 + j * 45)
                ring.append(vertex((sign * (cx + rx * math.sin(t)), y,
                                    cz + rz * math.cos(t)), 'leg_' + side))
            bridge(last, ring)
            last = ring
        cap(last)


def clean_orient_validate():
    global V, F, REGIONS
    used = sorted({v for f in F for v in f})
    remap = {v: i for i, v in enumerate(used)}
    V = np.array([V[i] for i in used], dtype=float)
    REGIONS = [REGIONS[i] for i in used]
    F = [tuple(remap[v] for v in f) for f in F]
    edges = defaultdict(list)
    for fi, face in enumerate(F):
        for a, b in zip(face, face[1:] + face[:1]):
            edges[tuple(sorted((a, b)))].append((fi, a, b))
    assert all(len(v) == 2 for v in edges.values()), 'Nonmanifold/open edge'
    adjacency = defaultdict(list)
    for pair in edges.values():
        (i, a, b), (j, c, d) = pair
        adjacency[i].append((j, a == c))
        adjacency[j].append((i, a == c))
    flip = {0: False}
    queue = deque([0])
    while queue:
        i = queue.popleft()
        for j, same in adjacency[i]:
            wanted = flip[i] ^ same
            if j in flip:
                assert flip[j] == wanted, 'Non-orientable surface'
            else:
                flip[j] = wanted
                queue.append(j)
    assert len(flip) == len(F), 'Disconnected mesh'
    F = np.array([f[::-1] if flip[i] else f for i, f in enumerate(F)], dtype=int)
    signed_volume = np.einsum('ij,ij->i', V[F[:, 0]], np.cross(V[F[:, 1]], V[F[:, 2]])).sum() / 6
    if signed_volume < 0:
        F = F[:, ::-1]
    areas = np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=1) / 2
    assert np.min(areas) > 1e-8
    assert len(F) <= 1000
    assert len(V) - len(edges) + len(F) == 2
    rounded = {tuple(np.round(p, 6)) for p in V}
    assert all(tuple(np.round(p * [-1, 1, 1], 6)) in rounded for p in V), 'Asymmetry'
    return {'triangles': len(F), 'topologicalVertices': len(V), 'connectedComponents': 1,
            'boundaryEdges': 0, 'nonManifoldEdges': 0, 'degenerateTriangles': 0,
            'eulerCharacteristic': 2, 'bilaterallySymmetric': True,
            'heightMetres': round(float(V[:, 1].max()), 4),
            'widthMetresTPose': round(float(np.ptp(V[:, 0])), 4)}


def add_bone(name, parent, p, human=''):
    BONES.append({'name': name, 'parent': parent, 'position': list(p), 'human': human})


def skeleton():
    add_bone('Root', '', (0, 0, 0))
    add_bone('Hips', 'Root', (0, .90, 0), 'Hips')
    add_bone('Spine', 'Hips', (0, 1.04, 0), 'Spine')
    add_bone('Chest', 'Spine', (0, 1.20, 0), 'Chest')
    add_bone('Neck', 'Chest', (0, 1.405, 0), 'Neck')
    add_bone('Head', 'Neck', (0, 1.465, 0), 'Head')
    for sign, suffix, human in [(1, 'L', 'Left'), (-1, 'R', 'Right')]:
        add_bone('Shoulder_' + suffix, 'Chest', (sign * .15, 1.285, 0), human + 'Shoulder')
        add_bone('UpperArm_' + suffix, 'Shoulder_' + suffix, (sign * .29, 1.285, 0), human + 'UpperArm')
        add_bone('LowerArm_' + suffix, 'UpperArm_' + suffix, (sign * .60, 1.285, 0), human + 'LowerArm')
        add_bone('Hand_' + suffix, 'LowerArm_' + suffix, (sign * .845, 1.285, 0), human + 'Hand')
        add_bone('UpperLeg_' + suffix, 'Hips', (sign * .125, .86, 0), human + 'UpperLeg')
        add_bone('LowerLeg_' + suffix, 'UpperLeg_' + suffix, (sign * .145, .49, .012), human + 'LowerLeg')
        add_bone('Foot_' + suffix, 'LowerLeg_' + suffix, (sign * .153, .12, 0), human + 'Foot')
        add_bone('Toes_' + suffix, 'Foot_' + suffix, (sign * .153, .035, .15), human + 'Toes')


def weights():
    names = {b['name']: i for i, b in enumerate(BONES)}
    result = []

    def blend(a, b, t):
        t = float(np.clip(t, 0, 1))
        return {a: 1 - t, b: t}

    for p, region in zip(V, REGIONS):
        x, y, z = p
        if region == 'head':
            w = {'Head': 1.0}
        elif region == 'neck':
            w = {'Neck': .8, 'Head': .2}
        elif region.startswith('arm'):
            side = region[-1]
            x = abs(x)
            if x < .36:
                w = blend('Shoulder_' + side, 'UpperArm_' + side, (x - .27) / .09)
            elif x < .68:
                w = blend('UpperArm_' + side, 'LowerArm_' + side, (x - .545) / .11)
            else:
                w = blend('LowerArm_' + side, 'Hand_' + side, (x - .80) / .09)
        elif region.startswith('leg'):
            side = region[-1]
            if y > .73:
                w = blend('UpperLeg_' + side, 'Hips', (y - .73) / .16)
            elif y > .37:
                w = blend('LowerLeg_' + side, 'UpperLeg_' + side, (y - .435) / .11)
            elif y > .08:
                w = blend('Foot_' + side, 'LowerLeg_' + side, (y - .10) / .12)
            else:
                w = blend('Foot_' + side, 'Toes_' + side, (z - .1) / .12)
        else:
            if y < 1.06:
                w = blend('Hips', 'Spine', (y - .96) / .12)
            else:
                w = blend('Spine', 'Chest', (y - 1.08) / .12)
            if y > 1.17 and abs(x) > .18:
                side = 'L' if x > 0 else 'R'
                t = float(np.clip((abs(x) - .18) / .09, 0, .85))
                w = {k: value * (1 - t) for k, value in w.items()}
                w['Shoulder_' + side] = t
        entries = [(names[k], v) for k, v in w.items() if v > 1e-6]
        result.append({'indices': [i for i, w in entries], 'weights': [w for i, w in entries]})
    assert max(len(w['indices']) for w in result) <= 4
    assert all(abs(sum(w['weights']) - 1) < 1e-6 for w in result)
    return result


def posed_vertices(skin, pose):
    matrices, bind = {}, {}
    for b in BONES:
        name, parent = b['name'], b['parent']
        p = np.array(b['position'])
        parent_p = np.array(next(q['position'] for q in BONES if q['name'] == parent)) if parent else np.zeros(3)
        local = np.eye(4)
        local[:3, 3] = p - parent_p
        angles = pose.get(name, [0, 0, 0])
        ax, ay, az = np.radians(angles)
        rx = np.array([[1, 0, 0], [0, np.cos(ax), -np.sin(ax)], [0, np.sin(ax), np.cos(ax)]])
        ry = np.array([[np.cos(ay), 0, np.sin(ay)], [0, 1, 0], [-np.sin(ay), 0, np.cos(ay)]])
        rz = np.array([[np.cos(az), -np.sin(az), 0], [np.sin(az), np.cos(az), 0], [0, 0, 1]])
        local[:3, :3] = rz @ ry @ rx
        matrices[name] = matrices.get(parent, np.eye(4)) @ local
        inv = np.eye(4)
        inv[:3, 3] = -p
        bind[name] = matrices[name] @ inv
    out = []
    for p, w in zip(V, skin):
        h = np.append(p, 1)
        out.append(sum((bind[BONES[i]['name']] @ h)[:3] * weight for i, weight in zip(w['indices'], w['weights'])))
    return np.array(out)


def write_obj(skin, report):
    lines = ['# KOCP Prototype01 | connected 5-head mannequin | metres Y-up Z-forward',
             '# %d triangles; %d topological vertices' % (len(F), len(V)),
             'mtllib Prototype01.mtl', 'o Prototype01', 'usemtl PrototypeClay', 's off']
    lines += ['v %.7f %.7f %.7f' % tuple(p) for p in V]
    lines += ['f %d %d %d' % tuple(f + 1) for f in F]
    (OUT / 'Prototype01.obj').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    (OUT / 'Prototype01.mtl').write_text('newmtl PrototypeClay\nKa 0.18 0.18 0.18\nKd 0.57 0.65 0.66\nKs 0.04 0.04 0.04\nNs 8\nd 1\nillum 2\n', encoding='utf-8')
    payload = {'name': 'Prototype01', 'positions': [{'x': p[0], 'y': p[1], 'z': p[2]} for p in V],
               'triangles': F.reshape(-1).tolist(), 'skin': skin,
               'bones': [dict(b, position={'x': b['position'][0], 'y': b['position'][1], 'z': b['position'][2]}) for b in BONES],
               'report': report}
    (ROOT / 'Tools/CharacterPrototype/mesh.json').write_text(json.dumps(payload, indent=2) + '\n', encoding='utf-8')


def render_panel(points, yaw, elevation, width=640, height=720, wire=False):
    # Orthographic software rasterizer with a depth buffer, rendering the actual mesh.
    y, e = np.radians([yaw, elevation])
    eye = np.array([np.sin(y) * np.cos(e), np.sin(e), np.cos(y) * np.cos(e)])
    right = np.array([np.cos(y), 0, -np.sin(y)])
    up = np.cross(eye, right)
    q = points - [0, .9, 0]
    projected = np.column_stack([q @ right, q @ up, q @ eye])
    scale = min((width - 80) / max(np.ptp(projected[:, 0]), 1.3), (height - 90) / max(np.ptp(projected[:, 1]), 1.75))
    projected[:, 0] = projected[:, 0] * scale + width / 2
    projected[:, 1] = -projected[:, 1] * scale + height / 2
    pixels = np.zeros((height, width, 3), dtype=np.uint8)
    pixels[:] = (232, 237, 235)
    depth = np.full((height, width), -np.inf)
    light = np.array([-.4, .8, .55])
    light /= np.linalg.norm(light)
    for face in F:
        a, b, c = projected[face]
        norm = np.cross(points[face[1]] - points[face[0]], points[face[2]] - points[face[0]])
        norm /= np.linalg.norm(norm)
        if norm @ eye <= 0:
            continue
        xmin, ymin = np.maximum(np.floor(np.min([a[:2], b[:2], c[:2]], axis=0)).astype(int), 0)
        xmax, ymax = np.minimum(np.ceil(np.max([a[:2], b[:2], c[:2]], axis=0)).astype(int), [width - 1, height - 1])
        xx, yy = np.meshgrid(np.arange(xmin, xmax + 1) + .5, np.arange(ymin, ymax + 1) + .5)
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-10:
            continue
        w0 = ((b[1] - c[1]) * (xx - c[0]) + (c[0] - b[0]) * (yy - c[1])) / den
        w1 = ((c[1] - a[1]) * (xx - c[0]) + (a[0] - c[0]) * (yy - c[1])) / den
        w2 = 1 - w0 - w1
        zz = w0 * a[2] + w1 * b[2] + w2 * c[2]
        target = depth[ymin:ymax + 1, xmin:xmax + 1]
        inside = (w0 >= 0) & (w1 >= 0) & (w2 >= 0) & (zz > target)
        shade = .48 + .45 * max(0, norm @ light) + .07 * max(0, norm[1])
        color = np.clip(np.array([149, 174, 174]) * shade, 0, 255).astype(np.uint8)
        colors = np.broadcast_to(color, (*xx.shape, 3)).copy()
        if wire:
            edge = np.minimum(np.minimum(w0, w1), w2) < .045
            colors[edge] = (52, 78, 80)
        pixels[ymin:ymax + 1, xmin:xmax + 1][inside] = colors[inside]
        target[inside] = zz[inside]
    return Image.fromarray(pixels)


def previews(skin, report):
    relaxed = {'UpperArm_L': [0, 0, -72], 'UpperArm_R': [0, 0, 72],
               'LowerArm_L': [0, -12, 0], 'LowerArm_R': [0, 12, 0]}
    stress = {'UpperArm_L': [0, 0, -42], 'UpperArm_R': [0, 0, 55],
              'LowerArm_L': [0, -90, 0], 'LowerArm_R': [0, 75, 0],
              'UpperLeg_L': [-35, 0, 0], 'LowerLeg_L': [65, 0, 0],
              'UpperLeg_R': [12, 0, 0], 'LowerLeg_R': [15, 0, 0]}
    neutral = posed_vertices(skin, relaxed)
    bent = posed_vertices(skin, stress)
    views = [(V, 0, 0, 'FRONT / T POSE', False), (V, 90, 0, 'SIDE / PROFILE', False),
             (neutral, 32, 52, 'GAME CAMERA / 52 DEG', False),
             (V, 0, 0, 'TOPOLOGY / %d TRIANGLES' % len(F), True),
             (neutral, 180, 18, 'BACK / RELAXED', False), (bent, 28, 30, 'ELBOW + KNEE / POSE CHECK', False)]
    sheet = Image.new('RGB', (1920, 1540), (232, 237, 235))
    draw = ImageDraw.Draw(sheet)
    font_path = Path('C:/Windows/Fonts/segoeui.ttf')
    font = ImageFont.truetype(str(font_path), 22) if font_path.exists() else ImageFont.load_default()
    title = ImageFont.truetype(str(font_path), 32) if font_path.exists() else font
    draw.text((35, 16), 'KOCP / CHARACTER PROTOTYPE 01', font=title, fill=(34, 58, 59))
    draw.text((35, 61), '%d triangles   |   %d welded vertices   |   1.80 m   |   22 skeleton nodes' % (len(F), len(V)), font=font, fill=(64, 88, 88))
    for i, (points, yaw, elevation, label, wire) in enumerate(views):
        panel = render_panel(points, yaw, elevation, wire=wire)
        x, y = (i % 3) * 640, 105 + (i // 3) * 710
        sheet.paste(panel, (x, y))
        draw.text((x + 24, y + 5), label, font=font, fill=(34, 58, 59))
    sheet.save(REVIEW / 'Prototype01_Review.png')
    data = {'vertices': V.tolist(), 'faces': F.tolist(), 'relaxed': neutral.tolist(), 'stress': bent.tolist()}
    template = (Path(__file__).parent / 'preview_template.html').read_text(encoding='utf-8')
    (REVIEW / 'Prototype01_Viewer.html').write_text(template.replace('__MESH_DATA__', json.dumps(data, separators=(',', ':'))), encoding='utf-8')


def main():
    raise SystemExit('Prototype01 authoring is retired. Use Tools/CharacterPrototype03/build_prototype.py; shared geometry helpers remain available.')
    OUT.mkdir(parents=True, exist_ok=True)
    REVIEW.mkdir(parents=True, exist_ok=True)
    make_mesh()
    report = clean_orient_validate()
    skeleton()
    skin = weights()
    report.update({'skeletonNodes': len(BONES), 'maxInfluencesPerVertex': max(len(w['indices']) for w in skin),
                   'pose': 'T-pose', 'forward': '+Z', 'up': '+Y', 'units': 'metres',
                   'uv': 'Unity mesh gets non-overlapping per-triangle atlas islands; prototype use only.',
                   'selfIntersectionCheck': 'Not automated; inspect posed review renders.',
                   'scope': 'Base mannequin. No detailed fingers, facial rig, clothing or production animations.'})
    write_obj(skin, report)
    previews(skin, report)
    (OUT / 'GeometryReport.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(report, indent=2))


if __name__ == '__main__':
    main()
