"""Render-output checks for world anchoring, arbitrary mesh UVs and transform scale."""
from pathlib import Path
import json
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent
report = json.loads((ROOT / 'WorldCapture.json').read_text(encoding='utf-8-sig'))
images = {name: np.asarray(Image.open(ROOT / (name + '.png')).convert('RGB'), dtype=np.float32)
          for name in ['WorldSingle', 'WorldStitched', 'WorldScaled', 'WorldLegacyUV']}
reference = images['WorldSingle']
height, width, _ = reference.shape
r = report['surface']
x0 = int(np.ceil(r['x'] * width)) + 5
x1 = int(np.floor((r['x'] + r['width']) * width)) - 5
y0 = int(np.ceil((1-r['y']-r['height']) * height)) + 5
y1 = int(np.floor((1-r['y']) * height)) - 5
metrics = {}
for label, image in [('stitched', images['WorldStitched']), ('scaled', images['WorldScaled'])]:
    delta = np.abs(image[y0:y1, x0:x1] - reference[y0:y1, x0:x1])
    metrics[label + '_overlap_mean_error'] = float(delta.mean())
    metrics[label + '_overlap_large_error_fraction'] = float((delta.max(axis=2) > 8).mean())
    assert delta.mean() < .35, f'{label}: world-space pattern drifted'
    assert metrics[label + '_overlap_large_error_fraction'] < .005, f'{label}: visible discontinuity'
for index in [1, 2]:
    x = round((r['x'] + r['width'] * index / 3) * width)
    delta = abs(images['WorldStitched'][y0:y1, x-3:x+3] - reference[y0:y1, x-3:x+3])
    metrics[f'join_{index}_mean_error'] = float(delta.mean())
    assert delta.mean() < .35, 'Visible seam at the mesh join'
legacy_difference = abs(images['WorldLegacyUV'][y0:y1, x0:x1] - reference[y0:y1, x0:x1])
metrics['legacy_mapping_mean_difference'] = float(legacy_difference.mean())
assert legacy_difference.mean() > 5, 'Mapping mode did not change the rendered pattern'
assert report['volumeFormat'] == 'R8G8B8A8_UNorm', 'Volume data must be linear'
assert report['cameraBehaviours'] == ['UnityEngine.Rendering.Universal.UniversalAdditionalCameraData']
metrics['shard_size_world_units'] = report['shardSize']
metrics['blue_line_width_world_units'] = report['blueLineWidth']
metrics['status'] = 'passed'
(ROOT/'WorldValidation.json').write_text(json.dumps(metrics, indent=2)+'\n', encoding='utf-8')
print(json.dumps(metrics, indent=2))
