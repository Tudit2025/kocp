"""Bake a periodic 3D Voronoi shard field. GPU work is one volume sample, no cell search."""
from pathlib import Path
import json
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Temp/FracturedWorldShards.rgba'
SIZE, PERIOD, COUNT = 128, 4.0, 64
rng = np.random.default_rng(27617)
# Irregular seeds give a mixture of large facets and narrow fragments.
sites = rng.uniform(0, PERIOD, (COUNT, 3)).astype(np.float32)
grains = rng.normal(size=(COUNT, 3)).astype(np.float32)
grains /= np.linalg.norm(grains, axis=1, keepdims=True)
result = np.empty((SIZE, SIZE, SIZE, 4), dtype=np.uint8)
xy = (np.arange(SIZE, dtype=np.float32) + .5) * PERIOD / SIZE


def displacement(site, points):
    return (site - points + PERIOD / 2) % PERIOD - PERIOD / 2


def sample(points):
    nearest_sq = np.full(points.shape[:-1], np.inf, dtype=np.float32)
    nearest_delta = np.zeros(points.shape, dtype=np.float32)
    owner = np.zeros(points.shape[:-1], dtype=np.int32)
    for index, site in enumerate(sites):
        delta = displacement(site, points)
        sq = np.sum(delta * delta, axis=-1)
        better = sq < nearest_sq
        nearest_sq[better] = sq[better]
        nearest_delta[better] = delta[better]
        owner[better] = index
    edge = np.full(points.shape[:-1], np.inf, dtype=np.float32)
    # Actual distance to the nearest separating plane, rather than F2-F1.
    for index, site in enumerate(sites):
        delta = displacement(site, points)
        separation = np.linalg.norm(delta - nearest_delta, axis=-1)
        plane_distance = (np.sum(delta * delta, axis=-1) - nearest_sq) / np.maximum(2 * separation, 1e-8)
        plane_distance[owner == index] = np.inf
        edge = np.minimum(edge, plane_distance)
    data = np.empty((*owner.shape, 4), dtype=np.float32)
    data[..., :3] = grains[owner] * .5 + .5
    # A=1 is half a cell; shader converts this to world units using ShardSize.
    data[..., 3] = np.clip(edge * 2, 0, 1)
    return data


for start in range(0, SIZE, 8):
    zz, yy, xx = np.meshgrid(xy[start:start+8], xy, xy, indexing='ij')
    points = np.stack((xx, yy, zz), axis=-1)
    data = sample(points)
    assert np.isfinite(data).all()
    result[start:start+8] = np.uint8(np.clip(data, 0, 1) * 255 + .5)

# Mathematical field invariants, including all three tile borders and negative positions.
points = rng.uniform(-8, 8, (256, 3)).astype(np.float32)
reference = sample(points)
errors = []
for axis in range(3):
    shift = np.eye(3, dtype=np.float32)[axis] * PERIOD
    error = float(np.max(np.abs(reference - sample(points + shift))))
    assert error < 1e-4, f'Periodicity failed on axis {axis}: {error}'
    errors.append(error)
OUT.parent.mkdir(parents=True, exist_ok=True)
OUT.write_bytes(result.tobytes(order='C'))
report = {'size': SIZE, 'period_cells': PERIOD, 'cells': COUNT,
          'base_bytes': result.nbytes, 'periodicity_max_errors': errors,
          'mip_chain_bytes': sum((SIZE >> mip)**3 * 4 for mip in range(8))}
(ROOT/'Tools/FracturedSpace/WorldBakeValidation.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
print(json.dumps(report))
