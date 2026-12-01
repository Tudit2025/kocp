"""Bake fixed UV-space shard slopes, random values and edge distances (not color art)."""
from pathlib import Path
import math
import random
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / 'Assets/Art/VisualThemes/Textures/T_FracturedGlass_Data.png'
SIZE = 1024
rng = random.Random(1729)


def clip(poly, normal, offset):
    out = []
    previous = poly[-1]
    previous_d = np.dot(previous, normal) - offset
    for current in poly:
        current_d = np.dot(current, normal) - offset
        if (current_d >= 0) != (previous_d >= 0):
            out.append(previous + (current-previous) * previous_d / (previous_d-current_d))
        if current_d >= 0:
            out.append(current)
        previous, previous_d = current, current_d
    return np.asarray(out)


def area(poly):
    if len(poly) < 3:
        return 0
    following = np.roll(poly, -1, axis=0)
    return abs((poly[:, 0]*following[:, 1] - poly[:, 1]*following[:, 0]).sum()) / 2


cells = [np.array([[0., 0.], [1., 0.], [1., 1.], [0., 1.]])]
for angle in [-.3, .72, 1.8]:
    normal = np.array([math.cos(angle), math.sin(angle)])
    offset = np.dot(normal, [.57, .46])
    next_cells = []
    for poly in cells:
        for n, d in [(normal, offset), (-normal, -offset)]:
            part = clip(poly, n, d)
            if area(part) > 1e-8:
                next_cells.append(part)
    cells = next_cells

while len(cells) < 34:
    index = max(range(len(cells)), key=lambda i: area(cells[i]))
    poly = cells.pop(index)
    longest = max((b-a for a in poly for b in poly), key=lambda d: np.dot(d, d))
    angle = math.atan2(longest[1], longest[0]) + rng.uniform(-.4, .4)
    normal = np.array([math.cos(angle), math.sin(angle)])
    offset = np.dot(poly.mean(axis=0), normal) + rng.uniform(-.07, .07) * np.linalg.norm(longest)
    a, b = clip(poly, normal, offset), clip(poly, -normal, -offset)
    if min(area(a), area(b)) < 1e-6:
        cells.append(poly)
    else:
        cells.extend([a, b])

data = np.zeros((SIZE, SIZE, 4), dtype=np.float32)
coverage = np.zeros((SIZE, SIZE), dtype=np.uint8)
for poly in cells:
    low = np.maximum(0, np.floor(poly.min(axis=0)*SIZE).astype(int))
    high = np.minimum(SIZE, np.ceil(poly.max(axis=0)*SIZE).astype(int))
    xx, yy = np.meshgrid((np.arange(low[0], high[0])+.5)/SIZE,
                         (np.arange(low[1], high[1])+.5)/SIZE)
    distance = np.full(xx.shape, np.inf)
    for a, b in zip(poly, np.roll(poly, -1, axis=0)):
        edge = b-a
        length = np.linalg.norm(edge)
        if length < 1e-8:
            continue
        inward = np.array([-edge[1], edge[0]])/length
        distance = np.minimum(distance, (xx-a[0])*inward[0] + (yy-a[1])*inward[1])
    inside = distance >= -1e-8
    angle = rng.uniform(0, math.tau)
    magnitude = rng.uniform(.45, 1)
    color = [math.cos(angle)*magnitude*.5+.5, math.sin(angle)*magnitude*.5+.5, rng.random()]
    block = data[low[1]:high[1], low[0]:high[0]]
    block[inside, :3] = color
    block[inside, 3] = np.clip(distance[inside]*64, 0, 1)
    coverage[low[1]:high[1], low[0]:high[0]][inside] += 1

assert np.all(coverage == 1), 'Shard polygons must cover every pixel exactly once'
OUTPUT.parent.mkdir(parents=True, exist_ok=True)
Image.fromarray(np.uint8(np.clip(data[::-1], 0, 1)*255+.5), 'RGBA').save(OUTPUT)
print(f'Baked {len(cells)} shards, {SIZE}x{SIZE}, complete non-overlapping coverage: {OUTPUT}')
