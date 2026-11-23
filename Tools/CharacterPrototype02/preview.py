"""Render the generated geometry and actual skinning; no synthetic concept images."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFont

RELAXED = {'UpperArm_L': [0, 0, -72], 'UpperArm_R': [0, 0, 72],
           'LowerArm_L': [0, -12, 0], 'LowerArm_R': [0, 12, 0]}
STRESS = {'UpperArm_L': [0, 0, -42], 'UpperArm_R': [0, 0, 55],
          'LowerArm_L': [0, -90, 0], 'LowerArm_R': [0, 75, 0],
          'UpperLeg_L': [-35, 0, 0], 'LowerLeg_L': [65, 0, 0],
          'UpperLeg_R': [12, 0, 0], 'LowerLeg_R': [15, 0, 0]}


def pose_normals(g, skin, normals, pose):
    rotations = {}
    for b in g.BONES:
        x, y, z = np.radians(pose.get(b['name'], [0, 0, 0]))
        rx = np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
        ry = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
        rz = np.array([[np.cos(z), -np.sin(z), 0], [np.sin(z), np.cos(z), 0], [0, 0, 1]])
        rotations[b['name']] = rotations.get(b['parent'], np.eye(3)) @ rz @ ry @ rx
    result = []
    for index, n in zip(g.F.flatten(), normals):
        s = skin[index]
        changed = sum(rotations[g.BONES[i]['name']] @ n * w for i, w in zip(s['indices'], s['weights']))
        result.append(changed / np.linalg.norm(changed))
    return np.array(result)


def render(points, faces, normals, yaw, elevation, width=640, height=700, wire=False):
    yaw, elevation = np.radians([yaw, elevation])
    eye = np.array([np.sin(yaw) * np.cos(elevation), np.sin(elevation), np.cos(yaw) * np.cos(elevation)])
    right = np.array([np.cos(yaw), 0, -np.sin(yaw)])
    up = np.cross(eye, right)
    q = points - [0, .9, 0]
    projected = np.column_stack([q @ right, q @ up, q @ eye])
    scale = min((width - 65) / max(np.ptp(projected[:, 0]), 1.35), (height - 110) / 1.8)
    projected[:, 0] = projected[:, 0] * scale + width / 2
    projected[:, 1] = -projected[:, 1] * scale + height / 2 + 12
    pixels = np.empty((height, width, 3), dtype=np.uint8)
    pixels[:] = [232, 237, 235]
    depth = np.full((height, width), -np.inf)
    light = np.array([-.4, .8, .55])
    light /= np.linalg.norm(light)
    for fi, face in enumerate(faces):
        a, b, c = projected[face]
        face_normal = np.cross(points[face[1]] - points[face[0]], points[face[2]] - points[face[0]])
        if face_normal @ eye <= 0:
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
        n0, n1, n2 = normals[fi * 3:fi * 3 + 3]
        n = w0[..., None] * n0 + w1[..., None] * n1 + w2[..., None] * n2
        n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-8)
        shade = .46 + .46 * np.maximum(0, n @ light) + .08 * np.maximum(0, n[..., 1])
        colors = np.clip(shade[..., None] * [174, 184, 185], 0, 255).astype(np.uint8)
        if wire:
            edge = np.minimum(np.minimum(w0, w1), w2) < .035
            colors[edge] = [47, 67, 71]
        pixels[ymin:ymax + 1, xmin:xmax + 1][inside] = colors[inside]
        target[inside] = zz[inside]
    return Image.fromarray(pixels)


def make_previews(g, skin, normals, destination):
    head = g.V[np.array(g.REGIONS) == 'head']
    head_ratio = float(np.ptp(g.V[:, 1]) / np.ptp(head[:, 1]))
    relaxed = g.posed_vertices(skin, RELAXED)
    stress = g.posed_vertices(skin, STRESS)
    relaxed_normals = pose_normals(g, skin, normals, RELAXED)
    stress_normals = pose_normals(g, skin, normals, STRESS)
    views = [(g.V, normals, 0, 0, 'FRONT / T POSE', False),
             (g.V, normals, 90, 0, 'SIDE / PROFILE', False),
             (relaxed, relaxed_normals, 32, 52, 'GAME CAMERA / 52 DEG', False),
             (g.V, normals, 0, 0, 'TOPOLOGY / %d TRIANGLES' % len(g.F), True),
             (relaxed, relaxed_normals, 180, 15, 'BACK / RELAXED', False),
             (stress, stress_normals, 28, 30, 'ELBOW + KNEE / POSE CHECK', False)]
    sheet = Image.new('RGB', (1920, 1510), (232, 237, 235))
    draw = ImageDraw.Draw(sheet)
    font_path = Path('C:/Windows/Fonts/segoeui.ttf')
    font = ImageFont.truetype(str(font_path), 22)
    title = ImageFont.truetype(str(font_path), 32)
    draw.text((30, 15), 'KOCP / CHARACTER PROTOTYPE 02 / REFERENCE STUDY', font=title, fill=(34, 58, 59))
    draw.text((30, 59), '%d triangles  |  %d welded vertices  |  %.1f heads  |  %d skeleton nodes' %
              (len(g.F), len(g.V), head_ratio, len(g.BONES)), font=font, fill=(64, 88, 88))
    for i, (v, n, yaw, elev, label, wire) in enumerate(views):
        panel = render(v, g.F, n, yaw, elev, wire=wire)
        x, y = (i % 3) * 640, 100 + (i // 3) * 700
        sheet.paste(panel, (x, y))
        draw.text((x + 22, y + 5), label, font=font, fill=(34, 58, 59))
    sheet.save(destination / 'Prototype02_Review.png')
    hero = render(relaxed, g.F, relaxed_normals, 32, 52, width=900, height=950)
    hero.save(destination / 'Prototype02_TopDown.png')
    data = {'headRatio': round(head_ratio, 1), 'skeletonNodes': len(g.BONES),
            'faces': g.F.tolist(), 'vertices': g.V.tolist(), 'relaxed': relaxed.tolist(), 'stress': stress.tolist(),
            'normals': normals.tolist(), 'relaxedNormals': relaxed_normals.tolist(), 'stressNormals': stress_normals.tolist()}
    template = (Path(__file__).parent / 'preview_template.html').read_text(encoding='utf-8')
    (destination / 'Prototype02_Viewer.html').write_text(template.replace('__MESH_DATA__', json.dumps(data, separators=(',', ':'))), encoding='utf-8')

    # Equal camera and scale for the proportions comparison; the backup lives outside shipped assets.
    before_file = Path(__file__).parent / '.build/BeforeProportions/mesh.json'
    if before_file.exists():
        before = json.loads(before_file.read_text(encoding='utf-8'))
        vertices = np.array([[p['x'], p['y'], p['z']] for p in before['positions']])
        before_normals = np.array([[p['x'], p['y'], p['z']] for p in before['cornerNormals']])
        before_faces = np.array(before['triangles']).reshape(-1, 3)
        previous_report = json.loads(before_file.with_name('GeometryReport.json').read_text(encoding='utf-8'))
        comparison = Image.new('RGB', (1720, 870), (232, 237, 235))
        comparison.paste(render(vertices, before_faces, before_normals, 0, 0, width=860, height=760), (0, 100))
        comparison.paste(render(g.V, g.F, normals, 0, 0, width=860, height=760), (860, 100))
        annotation = ImageDraw.Draw(comparison)
        annotation.text((30, 15), 'PROPORTION UPDATE / SAME HEIGHT, SAME CAMERA', font=title, fill=(34, 58, 59))
        annotation.text((30, 77), 'BEFORE / %.1f HEADS' % previous_report['headToBodyRatio'], font=font, fill=(64, 88, 88))
        annotation.text((890, 77), 'AFTER / %.1f HEADS / %d TRIANGLES' % (head_ratio, len(g.F)), font=font, fill=(64, 88, 88))
        comparison.save(destination / 'Prototype02_ProportionComparison.png')
