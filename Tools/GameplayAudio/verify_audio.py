"""Decode every delivered clip, validate provenance and produce a 45 s review mix."""
from pathlib import Path
import hashlib
import json
import subprocess
import zipfile

import numpy as np

from prepare_audio import HERE, ROOT, OUT, RATE, db, pcm_args, run, true_peak


def read(path, channels=2):
    data = run(['-i', str(path), '-ac', str(channels), '-ar', str(RATE), '-f', 'f32le', 'pipe:1'])
    return np.frombuffer(data, '<f4').reshape(-1, channels).copy()


def main():
    catalog = json.loads((OUT / 'AudioCatalog.json').read_text('utf-8'))
    report = json.loads((OUT / 'PreparationReport.json').read_text('utf-8'))
    sources = json.loads((OUT / 'Sources.json').read_text('utf-8'))['sources']
    metrics = {m['path']: m for m in report['files']}
    assert len(metrics) == len(report['files'])
    ids = [e['id'] for e in catalog['events']]
    assert len(ids) == len(set(ids))
    for s in sources:
        base = HERE / 'Sources' / s['id']
        assert hashlib.sha256((base / s['filename']).read_bytes()).hexdigest() == s['sha256']
        evidence = (base / 'publisher.html').read_bytes()
        assert hashlib.sha256(evidence).hexdigest() == s['evidence_sha256']
        assert b'creativecommons.org/publicdomain/zero/1.0' in evidence
        if s['filename'].endswith('.zip'):
            with zipfile.ZipFile(base / s['filename']) as z:
                for member in z.namelist():
                    if member.lower().endswith(('license.txt', 'readme.txt')):
                        # Retain the author's included readme/credit text alongside the archive.
                        (base / ('included-' + Path(member).name)).write_bytes(z.read(member))
    checked = []
    for event in catalog['events']:
        for rel in event['clips']:
            path = ROOT / rel
            m = metrics[rel]
            assert hashlib.sha256(path.read_bytes()).hexdigest() == m['sha256'], rel
            info = json.loads(subprocess.check_output(['ffprobe', '-v', 'error', '-show_streams', '-of', 'json', str(path)]))['streams'][0]
            assert int(info['sample_rate']) == RATE and int(info['channels']) == m['channels'], rel
            x = read(path, m['channels'])
            assert np.isfinite(x).all() and np.max(np.abs(x)) < 1, rel
            assert np.max(np.abs(x)) > 1e-5 and len(x) > RATE * .005, rel
            assert abs(len(x) / RATE - m['seconds']) < .002, rel
            tp = true_peak(x)
            assert tp <= m['peakCeilingDbTP'] + .3, (rel, tp)
            if event['loop']:
                jump = db(np.max(np.abs(x[-1] - x[0])))
                assert jump < -45, (rel, 'loop seam', jump)
                assert m['integratedLufs'] <= m['targetLufs'] + .5
            else:
                # Encoded helicopter is a long one-shot, not a loop.
                assert np.max(np.abs(x[0])) < .002 and np.max(np.abs(x[-1])) < .002, rel
            meta = Path(str(path) + '.meta').read_text('utf-8')
            assert 'normalize: 0' in meta and 'sampleRateOverride: 48000' in meta
            if event['group'] in ('Music', 'Ambience', 'Support'):
                assert 'loadType: 2' in meta
            else:
                assert 'compressionFormat: 0' in meta and 'forceToMono: 1' in meta
            checked.append({'path': rel, 'truePeakDbTP': round(tp, 2)})
    events = {e['id']: e for e in catalog['events']}
    mix = np.zeros((RATE * 45, 2), np.float32)

    def overlay(key, at, length=None, offset=0, fade_in=0, fade_out=0, gain=0):
        x = read(ROOT / events[key]['clips'][0])
        start = int(offset * RATE)
        x = x[start:start + int(length * RATE)] if length else x[start:]
        n = int(fade_in * RATE)
        if n:
            x[:n] *= np.linspace(0, 1, n)[:, None]
        n = int(fade_out * RATE)
        if n:
            x[-n:] *= np.linspace(1, 0, n)[:, None]
        pos = int(at * RATE); n = min(len(x), len(mix) - pos)
        mix[pos:pos+n] += x[:n] * 10 ** (gain / 20)

    overlay('music_menu', 0, 17, fade_in=1, fade_out=3)
    overlay('music_roam', 14, 18, offset=20, fade_in=3, fade_out=3)
    overlay('music_koth', 29, 16, offset=32, fade_in=3, fade_out=1)
    overlay('ambient_park', 0, 45, fade_in=1, fade_out=1, gain=-6)
    for key, when in [('ui_confirm', 7), ('interact_complete', 23), ('loot_resource', 26), ('koth_begin', 29), ('koth_captured', 38), ('hit_metal', 42)]:
        overlay(key, when)
    gun = ROOT / 'Assets/Audio/Weapons/Clips/SG_Rifle556_01.wav'
    shot = read(gun) * (10 ** (-6 / 20) * .85)
    for at in [33, 33.13, 33.26, 35, 35.13, 35.26, 40, 40.13, 40.26, 42]:
        i = int(at * RATE); mix[i:i+len(shot)] += shot
    assert np.max(np.abs(mix)) < .95
    run([*pcm_args(2), '-c:a', 'libvorbis', '-q:a', '5', '-map_metadata', '-1', '-y', str(HERE / 'PhaseAudition.ogg')], mix.tobytes())
    mix_tp = true_peak(read(HERE / 'PhaseAudition.ogg'))
    assert mix_tp < -6
    result = dict(status='PASS', scope='Offline files, source integrity, encoded peaks, loop waveform seams, Unity importer metadata, preview mix; no Unity runtime or listening test.',
                  sources=len(sources), events=len(events), clips=len(checked), loops=sum(e['loop'] for e in events.values()),
                  deliveredAudioBytes=sum(m['bytes'] for m in metrics.values()),
                  highestTruePeakDbTP=max(m['truePeakDbTP'] for m in checked), previewTruePeakDbTP=round(mix_tp, 2),
                  previewGunshotSource=gun.relative_to(ROOT).as_posix(),
                  previewGunshotSha256=hashlib.sha256(gun.read_bytes()).hexdigest(), files=checked)
    (HERE / 'Verification.json').write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', 'utf-8')
    print(json.dumps({k: v for k, v in result.items() if k != 'files'}, ensure_ascii=False, indent=2))


if __name__ == '__main__':
    main()
