"""Measure rifle-run arms from the supplied FBX sample and actual Unity output.

The reference root travel is removed before fitting. Runtime anatomical sides
are resolved from shoulder geometry, independently of the production role helper.
"""
from pathlib import Path
import hashlib
import json
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'output/right-run-after'
vec = lambda d: np.array([d[k] for k in 'xyz'])


def span(values):
    return dict(mean=np.mean(values, axis=0).tolist(), excursion=np.ptp(values, axis=0).tolist())


def reference():
    r = json.loads((ROOT / 'output/rifle-run-before/reference.json').read_text())
    p = np.array([[vec(v) for v in f['positions']] for f in r['frames'][:-1]])
    index = lambda n: r['names'].index('mixamorig:' + n)
    phase = np.array([f['time'] / r['duration'] - .3 for f in r['frames'][:-1]])
    a = phase * 2 * np.pi
    basis = np.array([np.ones(len(a)), np.sin(a), np.cos(a), np.sin(2*a), np.cos(2*a)]).T
    axis = p[:, index('LeftHand')] - p[:, index('RightHand')]
    angles = np.stack([np.degrees(np.arctan2(-axis[:, 1], np.linalg.norm(axis[:, [0, 2]], axis=1))),
                       np.degrees(np.unwrap(np.arctan2(axis[:, 0], axis[:, 2])))], axis=1)
    coefficients = np.linalg.lstsq(basis, angles, rcond=None)[0]
    result = dict(source='Docs/Rifle Run.fbx',
                  sha256=hashlib.sha256((ROOT / 'Docs/Rifle Run.fbx').read_bytes()).hexdigest(),
                  duration=r['duration'], handAxisPitchYawDegrees=span(angles),
                  fitBasis=['mean', 'sin(stride)', 'cos(stride)', 'sin(2*stride)', 'cos(2*stride)'],
                  handAxisCoefficients=coefficients.tolist(),
                  fitRmsDegrees=np.sqrt(np.mean((basis @ coefficients - angles)**2, axis=0)).tolist())
    for side in ('Right', 'Left'):
        for end in ('Hand', 'ForeArm'):
            result[side + end + 'RelativeShoulder'] = span(p[:, index(side + end)] - p[:, index(side + 'Arm')])
    return result


def runtime(folder):
    r = json.loads((folder / 'capture-data.json').read_text())
    s = [s for s in r['samples'] if 2 <= s['time'] < 6]
    index = {n: i for i, n in enumerate(r['boneNames'])}
    p = np.array([[vec(v) for v in f['bones']] for f in s])
    right = 'Left' if p[0, index['LeftUpperArm'], 0] > p[0, index['RightUpperArm'], 0] else 'Right'
    left = 'Right' if right == 'Left' else 'Left'
    stock = np.array([vec(f['stock']) for f in s])
    target = np.array([vec(f['stockTarget']) for f in s])
    gap = np.linalg.norm(stock - target, axis=1)
    result = dict(stockX=span(stock[:, 0]), stockGapMean=float(gap.mean()), stockGapMax=float(gap.max()),
                  rightShoulderFraction=float(np.mean(np.linalg.norm(stock-p[:, index[right+'UpperArm']], axis=1) <
                                                       np.linalg.norm(stock-p[:, index[left+'UpperArm']], axis=1))),
                  maxGripError=max(f['gripError'] for f in s), frames=len(s), fps=r['simulationFps'])
    for anatomical, slot in [('Right', right), ('Left', left)]:
        for end in ('Hand', 'LowerArm'):
            result[anatomical + end + 'RelativeShoulder'] = span(p[:, index[slot+end]]-p[:, index[slot+'UpperArm']])
    return result


if __name__ == '__main__':
    report = dict(reference=reference(), before=runtime(ROOT / 'output/right-run-before'))
    if (OUT / 'capture-data.json').exists():
        report['after'] = runtime(OUT)
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / 'arm-comparison.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(json.dumps(report, indent=2))
