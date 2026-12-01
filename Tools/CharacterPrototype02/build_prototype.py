"""Reference-led Prototype02 geometry; original modeling, no downloaded mesh data.

Primary visual reference: vukhiemton's 674-triangle Male Character Base.
Sources, original preview images and their individual roles are in References/.
The earlier prototype module supplies geometry validation and camera utilities only.
"""
from pathlib import Path
from collections import defaultdict
import importlib.util
import json
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Assets/Art/Characters/Prototype02'
PREVIEW = HERE / 'Preview'
spec = importlib.util.spec_from_file_location('mesh_util', ROOT / 'Tools/CharacterPrototype/build_prototype.py')
g = importlib.util.module_from_spec(spec)
spec.loader.exec_module(g)
g.V, g.F, g.REGIONS, g.BONES = [], [], [], []

HEIGHT = 1.80
CHIN_HEIGHT = 1.55
ARM_HEIGHT = 1.445

# A bevelled rectangular cross section: broad front/back planes and narrow side bevels.
SECTION = [(0, 1), (.64, 1), (1, .60), (1, 0), (1, -.60), (.64, -1),
           (0, -1), (-.64, -1), (-1, -.60), (-1, 0), (-1, .60), (-.64, 1)]


def ring(y, width, depth, region, z=0, section=SECTION):
    return [g.vertex((x * width, y, z + zz * depth), region) for x, zz in section]


def build_geometry():
    body = [ring(y, w, d, 'torso', z) for y, w, d, z in [
        (.91, .160, .110, -.003), (1.035, .170, .114, -.008),
        (1.16, .155, .103, 0), (1.33, .177, .115, .008),
        (1.42, .185, .122, .004), (1.49, .175, .094, 0)]]
    for row in range(5):
        for j in range(12):
            if row in (3, 4) and j in (2, 3, 8, 9):
                continue
            k = (j + 1) % 12
            g.quad(body[row][j], body[row][k], body[row + 1][k], body[row + 1][j])
    last = body[-1]
    for y, w, d in [(1.515, .056, .060), (1.545, .054, .061)]:
        neck = ring(y, w, d, 'neck')
        g.bridge(last, neck)
        last = neck
    # Broad brow, bevelled cheeks, separate chin and rounded crown, rather than a cylinder.
    head = []
    for i, (y, w, d, z) in enumerate([(CHIN_HEIGHT, .052, .064, .012),
                                      (1.59, .083, .085, .009),
                                      (1.665, .090, .101, 0),
                                      (1.73, .088, .102, -.006),
                                      (1.78, .074, .080, -.010),
                                      (HEIGHT, .043, .050, -.010)]):
        current = ring(y, w, d, 'head', z)
        for j in range(12):
            # Side quads become small ears; keep the facial plane simple like the references.
            if i == 2 and j in (3, 8):
                continue
            k = (j + 1) % 12
            g.quad(last[j], last[k], current[k], current[j])
        head.append(current)
        last = current
    g.cap(last)
    for sign, j in [(1, 3), (-1, 8)]:
        k = (j + 1) % 12
        inner = [head[1][j], head[1][k], head[2][k], head[2][j]]
        outer = []
        for index in inner:
            x, y, z = g.V[index]
            outer.append(g.vertex((sign * .107, 1.6275 + (y - 1.6275) * .70,
                                   -.028 + (z + .028) * .60), 'head'))
        g.bridge(inner, outer)
        g.cap(outer)

    crotch = g.vertex((0, .85, -.003), 'torso')
    for sign, side in [(1, 'L'), (-1, 'R')]:
        a, b, c = [2, 3, 4] if sign == 1 else [10, 9, 8]
        last = [body[3][a], body[3][b], body[3][c], body[4][c],
                body[5][c], body[5][b], body[5][a], body[4][a]]
        arm = []
        # Three closely spaced elbow rings preserve flexion under a tight triangle budget.
        for row, (x, ry, rz) in enumerate([(.23, .067, .066), (.36, .062, .056),
                                          (.455, .047, .047), (.49, .046, .046),
                                          (.525, .052, .051), (.63, .054, .050),
                                          (.74, .027, .033), (.81, .024, .047),
                                          (.91, .018, .037)]):
            current = []
            for j in range(8):
                angle = math.radians(135 + 45 * j)
                current.append(g.vertex((sign * x, ARM_HEIGHT + ry * math.cos(angle),
                                         rz * math.sin(angle)), 'arm_' + side))
            for j in range(8):
                if row == 7 and j == 7:
                    continue
                k = (j + 1) % 8
                g.quad(last[j], last[k], current[k], current[j])
            arm.append(current)
            last = current
        g.cap(last)
        # An actual connected thumb branch, separated from the mitten silhouette.
        last = [arm[6][7], arm[6][0], arm[7][0], arm[7][7]]
        for cx, cy, z, rx, ry in [(.766, ARM_HEIGHT - .014, .074, .018, .015),
                                  (.751, ARM_HEIGHT - .026, .101, .012, .012)]:
            current = [g.vertex((sign * (cx + dx * rx), cy + dy * ry, z), 'hand_' + side)
                       for dx, dy in [(-1, 1), (-1, -1), (1, -1), (1, 1)]]
            g.bridge(last, current)
            last = current
        g.cap(last)

        indices = [0, 1, 2, 3, 4, 5, 6] if sign == 1 else [0, 11, 10, 9, 8, 7, 6]
        last = [body[0][j] for j in indices] + [crotch]
        for y, rx, rz, cx, cz in [(.825, .087, .101, .097, -.006),
                                  (.735, .085, .100, .102, -.003),
                                  (.58, .065, .073, .109, .014),
                                  (.53, .055, .065, .111, .023),
                                  (.48, .059, .066, .112, .010),
                                  (.37, .064, .073, .113, -.007),
                                  (.23, .047, .053, .113, -.006),
                                  (.125, .036, .047, .112, .004),
                                  (.065, .053, .116, .112, .045),
                                  (0, .054, .125, .112, .055)]:
            current = []
            for j in range(8):
                t = math.radians(-45 + 45 * j)
                current.append(g.vertex((sign * (cx + rx * math.sin(t)), y,
                                         cz + rz * math.cos(t)), 'leg_' + side))
            g.bridge(last, current)
            last = current
        g.cap(last)


def build_skeleton():
    g.skeleton()
    for b in g.BONES:
        name = b['name']
        sign = -1 if name.endswith('_R') else 1
        if name == 'Hips': b['position'] = [0, .98, 0]
        elif name == 'Spine': b['position'] = [0, 1.16, 0]
        elif name == 'Chest': b['position'] = [0, 1.34, 0]
        elif name == 'Neck': b['position'] = [0, 1.51, 0]
        elif name == 'Head': b['position'] = [0, CHIN_HEIGHT, 0]
        elif name.startswith('Shoulder'): b['position'] = [sign * .105, ARM_HEIGHT, 0]
        elif name.startswith('UpperArm'): b['position'] = [sign * .19, ARM_HEIGHT, 0]
        elif name.startswith('LowerArm'): b['position'] = [sign * .49, ARM_HEIGHT, 0]
        elif name.startswith('Hand'): b['position'] = [sign * .74, ARM_HEIGHT, 0]
        elif name.startswith('UpperLeg'): b['position'] = [sign * .097, .94, 0]
        elif name.startswith('LowerLeg'): b['position'] = [sign * .111, .53, .023]
        elif name.startswith('Foot'): b['position'] = [sign * .112, .105, .004]
        elif name.startswith('Toes'): b['position'] = [sign * .112, .025, .128]


def build_skin():
    names = {b['name']: i for i, b in enumerate(g.BONES)}
    skin = []
    def mix(a, b, t):
        t = float(np.clip(t, 0, 1))
        return {a: 1 - t, b: t}
    for (x, y, z), region in zip(g.V, g.REGIONS):
        if region == 'head': w = {'Head': 1}
        elif region == 'neck': w = mix('Neck', 'Head', (y - 1.51) / .05)
        elif region.startswith('hand'): w = {'Hand_' + region[-1]: 1}
        elif region.startswith('arm'):
            suffix, x = region[-1], abs(x)
            if x < .30: w = mix('Shoulder_' + suffix, 'UpperArm_' + suffix, (x - .18) / .07)
            elif x < .60: w = mix('UpperArm_' + suffix, 'LowerArm_' + suffix, (x - .445) / .09)
            else: w = mix('LowerArm_' + suffix, 'Hand_' + suffix, (x - .705) / .06)
        elif region.startswith('leg'):
            suffix = region[-1]
            if y > .78: w = mix('UpperLeg_' + suffix, 'Hips', (y - .78) / .17)
            elif y > .40: w = mix('LowerLeg_' + suffix, 'UpperLeg_' + suffix, (y - .48) / .10)
            elif y > .065: w = mix('Foot_' + suffix, 'LowerLeg_' + suffix, (y - .095) / .10)
            else: w = mix('Foot_' + suffix, 'Toes_' + suffix, (z - .09) / .09)
        else:
            w = mix('Hips', 'Spine', (y - 1.02) / .14) if y < 1.16 else mix('Spine', 'Chest', (y - 1.18) / .16)
            if y > 1.32 and abs(x) > .13:
                t = float(np.clip((abs(x) - .13) / .075, 0, .85))
                w = {k: weight * (1 - t) for k, weight in w.items()}
                w['Shoulder_' + ('L' if x > 0 else 'R')] = t
        entries = [(names[k], weight) for k, weight in w.items() if weight > 1e-6]
        skin.append({'indices': [i for i, weight in entries], 'weights': [weight for i, weight in entries]})
    assert all(abs(sum(s['weights']) - 1) < 1e-6 and len(s['weights']) <= 4 for s in skin)
    return skin


def corner_normals():
    """Angle-weighted normals; keep hard bevels while softening small triangulation changes."""
    normals, corners = [], defaultdict(list)
    for fi, face in enumerate(g.F):
        points = g.V[face]
        n = np.cross(points[1] - points[0], points[2] - points[0])
        n /= np.linalg.norm(n)
        normals.append(n)
        for i in range(3):
            a, b = points[(i + 1) % 3] - points[i], points[(i + 2) % 3] - points[i]
            angle = math.acos(float(np.clip(np.dot(a, b) / np.linalg.norm(a) / np.linalg.norm(b), -1, 1)))
            corners[int(face[i])].append((fi, angle))
    normals = np.array(normals)
    result = []
    for fi, face in enumerate(g.F):
        for vi in face:
            threshold = math.cos(math.radians(38))
            weighted = sum(normals[other] * angle for other, angle in corners[int(vi)]
                           if np.dot(normals[fi], normals[other]) > threshold)
            result.append(weighted / np.linalg.norm(weighted))
    return np.array(result)


def export(skin, normals, report):
    lines = ['# Prototype02: original reference-led mannequin. Metres, Y up, Z forward.',
             '# %d triangles, %d geometric vertices.' % (len(g.F), len(g.V)),
             'mtllib Prototype02.mtl', 'o Prototype02', 'usemtl PrototypeClay']
    lines += ['v %.7f %.7f %.7f' % tuple(p) for p in g.V]
    lines += ['vn %.7f %.7f %.7f' % tuple(n) for n in normals]
    for fi, f in enumerate(g.F):
        lines.append('f ' + ' '.join('%d//%d' % (vi + 1, fi * 3 + c + 1) for c, vi in enumerate(f)))
    (OUT / 'Prototype02.obj').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    (OUT / 'Prototype02.mtl').write_text('newmtl PrototypeClay\nKd 0.63 0.67 0.68\nKs 0.04 0.04 0.04\nNs 10\nillum 2\n', encoding='utf-8')
    as_vec = lambda p: {'x': float(p[0]), 'y': float(p[1]), 'z': float(p[2])}
    source = {'name': 'Prototype02', 'outputFolder': 'Assets/Art/Characters/Prototype02',
              'materialColor': {'x': .63, 'y': .67, 'z': .68},
              'positions': [as_vec(p) for p in g.V], 'cornerNormals': [as_vec(n) for n in normals],
              'triangles': g.F.reshape(-1).tolist(), 'skin': skin,
              'bones': [dict(b, position=as_vec(b['position'])) for b in g.BONES],
              'sockets': [{'name': name, 'parent': parent, 'position': as_vec(position)}
                          for name, parent, position in [
                              ('Socket_Hand_L', 'Hand_L', (.065, 0, .018)),
                              ('Socket_Hand_R', 'Hand_R', (-.065, 0, .018)),
                              ('Socket_Back', 'Chest', (0, .030, -.135)),
                              ('Socket_Hip_L', 'Hips', (.175, .015, 0)),
                              ('Socket_Hip_R', 'Hips', (-.175, .015, 0))]]}
    (HERE / 'mesh.json').write_text(json.dumps(source, indent=2) + '\n', encoding='utf-8')
    (OUT / 'GeometryReport.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')


def main():
    raise SystemExit('Prototype02 authoring is retired. Use Tools/CharacterPrototype03/build_prototype.py; shared geometry helpers remain available.')
    OUT.mkdir(parents=True, exist_ok=True)
    PREVIEW.mkdir(parents=True, exist_ok=True)
    build_geometry()
    report = g.clean_orient_validate()
    build_skeleton()
    skin = build_skin()
    normals = corner_normals()
    report.update({'skeletonNodes': len(g.BONES), 'maxInfluencesPerVertex': max(len(s['indices']) for s in skin),
                   'headToBodyRatio': round(HEIGHT / (HEIGHT - CHIN_HEIGHT), 2),
                   'headHeightMetres': round(HEIGHT - CHIN_HEIGHT, 3),
                   'proportionRevision': 'Adult-oriented proportions: smaller head, raised shoulder line, narrower hands and feet.',
                   'referenceManifest': 'Tools/CharacterPrototype02/References/sources.json',
                   'primaryReference': 'https://sketchfab.com/3d-models/low-poly-male-character-base-2b3175c81e2549bebd3ec39e9df616d1',
                   'geometryOrigin': 'Original topology, modeled after inspecting reference images; no third-party mesh imported.',
                   'uv': 'Prototype triangle atlas; not a production paint unwrap.',
                   'normals': 'Angle-weighted corner normals with 38-degree crease threshold.',
                   'pose': 'T-pose', 'units': 'metres', 'up': '+Y', 'forward': '+Z'})
    export(skin, normals, report)
    from preview import make_previews
    make_previews(g, skin, normals, PREVIEW)
    print(json.dumps(report, indent=2))


if __name__ == '__main__':
    main()
