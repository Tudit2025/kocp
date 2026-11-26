"""Independently verify delivered WAVs, provenance, Unity references and runtime capture."""
import hashlib
import json
import math
import re
import subprocess
import wave
import xml.etree.ElementTree as ET
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
AUDIO = ROOT / 'Assets/Audio/Weapons'
errors = []


def check(condition, message):
    if not condition:
        errors.append(message)


def read_json(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def guid(path):
    return re.search(r'^guid: ([0-9a-f]{32})$', Path(str(path)+'.meta').read_text(), re.M)[1]


def db(value):
    return 20*math.log10(max(float(value), 1e-12))


def wav(path, channels):
    with wave.open(str(path), 'rb') as source:
        check(source.getnchannels() == channels, f'{path.name}: channel count')
        check(source.getframerate() == 48000, f'{path.name}: sample rate')
        check(source.getsampwidth() == 2 and source.getcomptype() == 'NONE', f'{path.name}: PCM16')
        values = np.frombuffer(source.readframes(source.getnframes()), dtype='<i2').astype(np.float64)/32768
    check(np.max(np.abs(values)) < .999, f'{path.name}: clipped PCM')
    return values


def true_peak(path):
    data = subprocess.run(['ffmpeg', '-v', 'error', '-i', str(path), '-ar', '192000',
                           '-f', 'f32le', 'pipe:1'], check=True, capture_output=True).stdout
    return float(np.max(np.abs(np.frombuffer(data, dtype='<f4'))))


manifest = read_json(HERE/'Sources/manifest.json')
check(manifest['license'] == 'CC0-1.0', 'Missing CC0 provenance')
check(read_json(AUDIO/'Sources.json') == manifest, 'Published provenance differs')
check(sha(AUDIO/'CC0-1.0.txt') == sha(HERE/'Sources/LICENSE'), 'Published license differs')
for source in manifest['files']:
    check(sha(HERE/'Sources/Originals'/source['filename']) == source['sha256'], 'Original changed: '+source['filename'])

report = read_json(AUDIO/'PreparationReport.json')
catalog = read_json(AUDIO/'AudioCatalog.json')
check(len(report['files']) == 22 and len(catalog['banks']) == 8 and len(catalog['weapons']) == 12, 'Wrong catalog size')
check({p.name for p in (AUDIO/'Clips').glob('*.wav')} == {x['file'] for x in report['files']}, 'Clip set differs')
peaks = []
for record in report['files']:
    path = AUDIO/'Clips'/record['file']
    check(sha(path) == record['sha256'], path.name+': hash differs')
    values = wav(path, 1)
    peak = db(true_peak(path)); peaks.append(peak)
    rms = db(np.sqrt(np.mean(values[:5760]**2)))
    check(peak <= -6 and abs(peak-record['true_peak_dbtp']) < .03, path.name+': true peak')
    check(-30 < rms <= -23.8 and abs(rms-record['attack_120ms_rms_dbfs']) < .03, path.name+': attack RMS')
    check(.65 <= len(values)/48000 <= 1.10 and values[-1] == 0, path.name+': cut/fade')
    meta = Path(str(path)+'.meta').read_text()
    for field, value in {'loadType': 0, 'sampleRateOverride': 48000, 'compressionFormat': 0,
                         'preloadAudioData': 1, 'forceToMono': 1, 'normalize': 0}.items():
        check(re.search(r'^\s*'+field+r': '+str(value)+r'$', meta, re.M), path.name+': import '+field)

mixer = AUDIO/'Gunshots.mixer'
check('m_EffectName: Compressor' in mixer.read_text(), 'Missing gunshot bus compressor')
for bank in catalog['banks']:
    profile = AUDIO/'Profiles'/('WA_'+bank['id']+'.asset')
    content = profile.read_text()
    check(guid(mixer) in content, profile.name+': no mixer')
    check(len(bank['clips']) >= 2, bank['id']+': not enough variants')
    for clip in bank['clips']:
        check(guid(ROOT/clip) in content, profile.name+': missing '+clip)
for mapping in catalog['weapons']:
    definition = ROOT/'Assets/Game/Weapons/Definitions'/('WD_'+mapping['weaponId']+'.asset')
    check(guid(AUDIO/'Profiles'/('WA_'+mapping['bank']+'.asset')) in definition.read_text(), definition.name+': bank mismatch')
focus = guid(ROOT/'Assets/Code/WeaponGameplay/WeaponAudioFocus.cs')
for name in ['WeaponInteractionDemo', 'WeaponsGameplay']:
    check(focus in (ROOT/'Assets/Scenes'/(name+'.unity')).read_text(), name+': listener missing')

tests = ET.parse(ROOT/'Tools/Weapons/InteractionDemoTestResults.xml').getroot()
check(tests.get('result') == 'Passed' and tests.get('failed') == '0', 'Unity suite failed')
audio_tests = [t for t in tests.iter('test-case') if t.get('classname', '').endswith('WeaponAudioTests')]
check(len(audio_tests) == 7 and all(t.get('result') == 'Passed' for t in audio_tests), 'Seven audio acceptance cases must pass')
mix = AUDIO/'Preview/RuntimeMix.wav'
samples = wav(mix, 2)
capture = read_json(AUDIO/'Preview/RuntimeMix.json')
mix_peak = true_peak(mix)
check(capture['status'] == 'PASS' and len(samples) == capture['samples'], 'Runtime capture incomplete')
check(.01 < mix_peak < .98 and np.sqrt(np.mean(samples**2)) > .0001, 'Runtime capture silent or clipped')
check(abs(np.max(np.abs(samples))-capture['peak']) < .0001, 'Runtime capture peak differs')

result = {'status': 'FAIL' if errors else 'PASS', 'weapons': len(catalog['weapons']),
          'banks': len(catalog['banks']), 'clips': len(report['files']), 'sourceFilesVerified': len(manifest['files']),
          'runtimePCMBytes': sum(p.stat().st_size for p in (AUDIO/'Clips').glob('*.wav')),
          'maximumClipTruePeakDbTP': round(max(peaks), 2), 'runtimeMixTruePeakDbTP': round(db(mix_peak), 2),
          'unityTestsPassed': int(tests.get('passed')), 'audioTestsPassed': sum(t.get('result') == 'Passed' for t in audio_tests),
          'errors': errors}
(HERE/'Verification.json').write_text(json.dumps(result, indent=2)+'\n', encoding='utf-8')
print(json.dumps(result, indent=2))
raise SystemExit(bool(errors))
