"""Compare Unity-sampled Rifle Run.fbx with before/after runtime skeletons.

Run after analyze_armed_run.py for each capture. No animation is synthesized here.
All source animation data stays in output; the runtime uses only RunCycle's shapes.
"""
import json
import hashlib
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
BEFORE = ROOT / 'output/rifle-run-before'
AFTER = ROOT / 'output/rifle-run-after'
reference = json.loads((BEFORE / 'reference.json').read_text())
before = json.loads((BEFORE / 'capture-data.json').read_text())
after = json.loads((AFTER / 'capture-data.json').read_text())
vec = lambda v: np.array([v[k] for k in 'xyz'])
ref = np.array([[vec(v) for v in f['positions']] for f in reference['frames']])
ref_length = np.mean(np.linalg.norm(ref[:, 2] - ref[:, 3], axis=1) + np.linalg.norm(ref[:, 3] - ref[:, 4], axis=1))

def stats(a):
    return dict(min=float(np.min(a)), mean=float(np.mean(a)), max=float(np.max(a)), range=float(np.ptp(a)))

def pitch(points, a, b):
    delta = points[:, b] - points[:, a]
    return np.degrees(np.arctan2(delta[:, 2], delta[:, 1]))

def runtime(data, folder):
    samples = [s for s in data['samples'] if 2 <= s['time'] < 6]
    points = np.array([[vec(v) for v in s['bones']] for s in samples])
    indices = {b: i for i, b in enumerate(data['boneNames'])}
    measures = json.loads((folder / 'measurements.json').read_text())
    measures['geometricTrunkPitch'] = stats(pitch(points, indices['Hips'], indices['Neck']))
    measures['pelvisExcursionPerLeg'] = measures['hipsY']['range'] / data['legLength']
    return measures

report = dict(
    source='Docs/Rifle Run.fbx; Generic import, compression disabled, 120 Hz Unity sampling',
    sourceSha256=hashlib.sha256((ROOT / 'Docs/Rifle Run.fbx').read_bytes()).hexdigest(),
    reference=dict(duration=reference['duration'], stepsPerSecond=2 / reference['duration'],
                   legLength=ref_length, pelvisY=stats(ref[:, 1, 1]),
                   pelvisExcursionPerLeg=float(np.ptp(ref[:, 1, 1]) / ref_length),
                   geometricTrunkPitch=stats(pitch(ref, 1, 39)),
                   pelvisPitch=stats(pitch(ref, 1, 12)), chestPitch=stats(pitch(ref, 14, 39))),
    before=runtime(before, BEFORE), after=runtime(after, AFTER))
(AFTER / 'reference-comparison.json').write_text(json.dumps(report, indent=2), encoding='utf-8')

font_path = 'C:/Windows/Fonts/msyh.ttc'
font = ImageFont.truetype(font_path, 22)
small = ImageFont.truetype(font_path, 18)
title = ImageFont.truetype(font_path, 28)
bg = '#101923'
sheet = Image.new('RGB', (1680, 1240), bg)
draw = ImageDraw.Draw(sheet)
draw.text((20, 10), 'Rifle Run.fbx / 修改前 / 程序化还原 — 对齐触地相位', font=title, fill='white')
links = [(1, 12), (12, 13), (13, 14), (14, 39), (39, 40), (40, 41),
         (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (1, 7), (7, 8), (8, 9), (9, 10), (10, 11),
         (14, 15), (15, 16), (16, 17), (17, 18), (14, 43), (43, 44), (44, 45), (45, 46)]
for col in range(6):
    phase = col / 6
    ri = round(((phase + .3) % 1) * (len(ref) - 1))
    p = ref[ri].copy()
    p[:, 2] -= p[1, 2]
    # Use a fixed scale and ground; keep the measured vertical motion visible.
    xy = [(col * 280 + 138 + v[2] * 140 / ref_length, 365 - v[1] * 140 / ref_length) for v in p]
    draw.line([(col * 280 + 10, 366), (col * 280 + 270, 366)], fill='#526571', width=2)
    for a, b in links:
        color = '#70cde2' if a in (1, 2, 3, 4, 5, 14, 15, 16, 17) else '#a8e4ef'
        draw.line([xy[a], xy[b]], fill=color, width=5)
    for i in (1, 2, 3, 4, 7, 8, 9, 14, 39, 40):
        x, y = xy[i]
        draw.ellipse((x - 4, y - 4, x + 4, y + 4), fill='#e5f6f6')
    draw.text((col * 280 + 14, 65), f'相位 {phase:.2f}', font=font, fill='#9bd7e5')
    for row, (data, folder, label) in enumerate([(before, BEFORE, '修改前'), (after, AFTER, '修改后')]):
        candidates = [(i, s) for i, s in enumerate(data['samples']) if 2 <= s['time'] < 4 and i % 2 == 0]
        i, sample = min(candidates, key=lambda item: abs((item[1]['phase'] - phase + .5) % 1 - .5))
        im = Image.open(folder / 'frames/side' / f'{i // 2:04}.png').resize((280, 320))
        y = 430 + row * 405
        sheet.paste(im, (col * 280, y))
        draw.text((col * 280 + 14, y + 325), f'{label}  {sample["time"]:.2f}s', font=small, fill='white')
draw.text((20, 387), '参考：0.667 秒/周期；骨架按腿长归一化。下方均为 Unity 实际蒙皮输出。', font=font, fill='#9bd7e5')
sheet.save(AFTER / 'reference-keyframes.png')

# Original-speed comparison: do not time-warp the old, faster gait to look synchronized.
process = subprocess.Popen(['ffmpeg', '-y', '-v', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24',
    '-s', '1120x735', '-r', '30', '-i', '-', '-an', '-c:v', 'libx264', '-crf', '19',
    '-vf', 'pad=ceil(iw/2)*2:ceil(ih/2)*2', '-pix_fmt', 'yuv420p', '-movflags', '+faststart',
    str(AFTER / 'comparison.mp4')], stdin=subprocess.PIPE)
for frame in range(120):
    im = Image.new('RGB', (1120, 735), bg)
    d = ImageDraw.Draw(im)
    for col, (folder, label, color) in enumerate([(BEFORE, '修改前 · 4 步/秒', '#d6a4a0'), (AFTER, '修改后 · 3 步/秒', '#81d9b0')]):
        im.paste(Image.open(folder / 'frames/side' / f'{frame + 60:04}.png'), (col * 560, 55))
        d.text((col * 560 + 20, 12), label, font=title, fill=color)
    d.text((20, 701), '同角色 / 同速度 4.2 m/s / 原速播放 / 程序化 IK', font=small, fill='white')
    process.stdin.write(im.tobytes())
    if frame == 30:
        im.save(AFTER / 'comparison.png')
process.stdin.close()
if process.wait():
    raise RuntimeError('Comparison encoding failed')
print(json.dumps(report, indent=2))
