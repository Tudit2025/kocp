"""Prepare walk/run variants from archived Kenney CC0 impacts; no downloads."""
from pathlib import Path
import hashlib
import json
import math
import re
import subprocess
import uuid
import wave
import zipfile
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
OUT = ROOT / 'Assets/Audio/Footsteps'
RATE = 48000


def db(x):
    return 20 * math.log10(max(float(x), 1e-12))


def ff(args, data):
    return subprocess.run(['ffmpeg', '-v', 'error', *args], input=data, capture_output=True, check=True).stdout


def meta(path):
    target = Path(str(path) + '.meta')
    if target.exists() and path.suffix != '.wav': return
    guid = re.search(r'^guid: (\w+)', target.read_text('utf-8'), re.M)[1] if target.exists() else uuid.uuid5(uuid.NAMESPACE_URL, 'kocp/' + path.relative_to(ROOT).as_posix()).hex
    header = f'fileFormatVersion: 2\nguid: {guid}\n'
    if path.is_dir(): content = header + 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n'
    elif path.suffix == '.wav':
        content = header + '''AudioImporter:
  externalObjects: {}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 2
    sampleRateOverride: 48000
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {}
  forceToMono: 1
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
'''
    else: content = header
    target.write_text(content, 'utf-8')


def main():
    manifest = json.loads((ROOT / 'Tools/GameplayAudio/Sources/manifest.json').read_text('utf-8'))
    source = next(x for x in manifest['sources'] if x['id'] == 'impact')
    archive = ROOT / 'Tools/GameplayAudio/Sources/impact' / source['filename']
    assert hashlib.sha256(archive.read_bytes()).hexdigest() == source['sha256']
    records = []
    with zipfile.ZipFile(archive) as z:
        for surface in ('grass', 'concrete', 'wood'):
            for gait, target, ceiling, lowpass in [('walk', -29, -17, 4800), ('run', -25, -13, 6500)]:
                for i in range(5):
                    member = f'Audio/footstep_{surface}_{i:03}.ogg'; original = z.read(member)
                    raw = ff(['-i', 'pipe:0', '-ac', '1', '-ar', str(RATE), '-af', f'highpass=f=65,lowpass=f={lowpass}', '-f', 'f32le', '-'], original)
                    x = np.frombuffer(raw, '<f4').copy()
                    indices = np.flatnonzero(abs(x) > max(abs(x)) * .001)
                    x = x[max(0, indices[0]-96):min(len(x), indices[-1]+960)]
                    n = min(96, len(x)//8); x[:n] *= np.linspace(0,1,n)
                    n = min(960, len(x)//8); x[-n:] *= np.linspace(1,0,n)
                    active = x[abs(x) > max(abs(x))*.05]
                    tp = np.frombuffer(ff(['-f','f32le','-ar',str(RATE),'-ac','1','-i','pipe:0','-ar',str(RATE*4),'-f','f32le','-'],x.tobytes()),'<f4')
                    gain = min(target - db(np.sqrt(np.mean(active.astype(np.float64)**2))), ceiling-.3-db(max(abs(tp))))
                    x *= 10**(gain/20)
                    path = OUT/'Clips'/f'{gait}_{surface}_{i+1:02}.wav'; path.parent.mkdir(parents=True,exist_ok=True)
                    with wave.open(str(path),'wb') as w:
                        w.setnchannels(1);w.setsampwidth(2);w.setframerate(RATE);w.writeframes(np.round(x*32767).astype('<i2').tobytes())
                    decoded=np.frombuffer(ff(['-i',str(path),'-ar',str(RATE*4),'-f','f32le','-'],None),'<f4')
                    peak=db(max(abs(decoded))); assert peak <= ceiling
                    records.append(dict(file=path.relative_to(ROOT).as_posix(), gait=gait,surface=surface,seconds=len(x)/RATE,
                                        truePeakDbTP=round(peak,2),sourceMember=member,sourceSha256=hashlib.sha256(original).hexdigest(),
                                        sha256=hashlib.sha256(path.read_bytes()).hexdigest()))
    (OUT/'Sources.json').write_text(json.dumps(dict(source=source,processing='Same source takes; walk uses softer EQ and 4 dB lower active RMS target than run. Not separate running field recordings.',files=records),indent=2)+'\n','utf-8')
    (OUT/'CC0-1.0.txt').write_bytes((ROOT/'Assets/Audio/Gameplay/CC0-1.0.txt').read_bytes())
    (OUT/'CREDITS.txt').write_text('Impact Sounds — Kenney\nhttps://kenney.nl/assets/impact-sounds\nCC0-1.0\nArchived source: Tools/GameplayAudio/Sources/impact\nEdits: trim, EQ, gain, fades, PCM conversion; separate walk/run treatments of the same takes.\n','utf-8')
    for base in (OUT, ROOT/'Assets/Code/Audio', ROOT/'Assets/Editor/Audio'):
        if base.exists():
            for p in [base,*base.rglob('*')]:
                if p.suffix!='.meta': meta(p)
    meta(ROOT/'Assets/Code/ProceduralAnimation/Runtime/Core/FootPlant.cs')
    print(json.dumps(dict(status='PASS',clips=len(records),highestTruePeakDbTP=max(x['truePeakDbTP'] for x in records))))


if __name__=='__main__': main()
