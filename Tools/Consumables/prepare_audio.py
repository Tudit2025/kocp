"""Original deterministic game foley/synthesis; PCM16 mono 48 kHz, reproducible without downloads."""
from pathlib import Path
import json
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
DEST = ROOT / 'Assets/Audio/Consumables'
RATE = 48000
EVENTS = ['pin', 'throw', 'inject', 'repair', 'plating', 'firstaid', 'recovery', 'spray', 'cleanse', 'adrenaline',
          'blast', 'frag', 'emp', 'burn', 'concussion', 'gas', 'pulse', 'smoke']

def synth(event, variant):
    rng = np.random.default_rng(7619 + EVENTS.index(event) * 31 + variant)
    duration = {'blast': 1.8, 'frag': 1.5, 'burn': 1.6, 'gas': 1.5, 'smoke': 1.4,
                'emp': .8, 'concussion': 1., 'pulse': 1.1, 'spray': .8}.get(event, .48)
    t = np.arange(round(RATE * duration)) / RATE
    noise = rng.normal(0, 1, len(t))
    low = np.convolve(noise, np.ones(67)/67, 'same')
    mid = np.convolve(noise, np.ones(9)/9, 'same')
    if event in ('blast', 'frag', 'concussion'):
        freq = {'blast': 57, 'frag': 83, 'concussion': 42}[event]
        signal = .6*mid*np.exp(-t*7) + 1.8*low*np.exp(-t*2.7)
        signal += .25*np.sin(2*np.pi*(freq*t-14*t*t))*np.exp(-t*5)
        if event == 'frag':
            for when in (.06, .11, .18, .3): signal += .12*noise*np.exp(-np.maximum(0,t-when)*100)*(t>when)
    elif event in ('gas', 'smoke', 'spray', 'burn'):
        signal = mid * (1-np.exp(-t*90)) * np.exp(-t*2.5)
        signal += .15*noise*np.exp(-t*100)
        if event == 'burn': signal += .5*low*np.sin(2*np.pi*27*t)**2*np.exp(-t*2)
    elif event in ('emp', 'pulse'):
        freq = 180 if event == 'emp' else 540
        signal = .25*np.sin(2*np.pi*(freq*t+260*t*t))*np.exp(-t*4)*(1+.3*np.sin(2*np.pi*18*t))
        signal += .1*mid*np.exp(-t*16)
    elif event == 'throw':
        signal = mid*np.sin(np.pi*np.minimum(t/.4,1))**2*np.exp(-t*4)
    else:
        signal = .4*mid*np.exp(-t*38) + .12*noise*np.exp(-np.maximum(0,t-.17)*65)*(t>.17)
        freq = {'pin': 1450, 'inject': 380, 'repair': 210, 'plating': 780,
                'firstaid': 620, 'recovery': 920, 'cleanse': 1200, 'adrenaline': 440}.get(event, 500)
        signal += .035*np.sin(2*np.pi*freq*t)*np.exp(-t*12)
    signal -= np.mean(signal)
    signal *= np.minimum(1, t/.003)*np.minimum(1, (duration-t)/.06)
    rms = np.sqrt(np.mean(signal**2))
    signal *= min(10**(-27/20)/max(rms,1e-8), 10**(-16/20)/max(np.max(np.abs(signal)),1e-8))
    return signal

def main():
    DEST.mkdir(parents=True, exist_ok=True)
    entries = []
    for event in EVENTS:
        for variant in range(2):
            data = synth(event, variant)
            path = DEST / f'{event}_{variant+1:02}.wav'
            with wave.open(str(path), 'wb') as out:
                out.setnchannels(1); out.setsampwidth(2); out.setframerate(RATE)
                out.writeframes((data*32767).round().astype('<i2').tobytes())
            peak = float(20*np.log10(np.max(np.abs(data))))
            assert peak <= -15.99 and np.sqrt(np.mean(data**2)) > .005
            entries.append({'file': path.name, 'seconds': len(data)/RATE, 'peak_dbfs': round(peak,2), 'origin': 'Project-authored deterministic synthesis'})
    (DEST/'Sources.json').write_text(json.dumps({'generator': 'Tools/Consumables/prepare_audio.py', 'clips': entries}, indent=2)+'\n', encoding='utf-8')
    print(f'Prepared and checked {len(entries)} mono PCM16 clips at {RATE} Hz.')

if __name__ == '__main__': main()
