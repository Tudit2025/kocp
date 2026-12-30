"""Rebuild game gunshots from archived CC0 takes; requires ffmpeg and numpy, no new network requests."""
from pathlib import Path
import csv, hashlib, html, io, json, math, subprocess, wave
import numpy as np

ROOT=Path(__file__).resolve().parents[2]
HERE=Path(__file__).resolve().parent
OUT=ROOT/'Assets/Audio/Weapons'
RATE=48000
BANKS=[('Carbine300','T_27P.wav',.78),('Rifle556','D_32P.wav',.78),('Rifle762','C_28P.wav',.85),
       ('SMG9','G_31P.wav',.68),('PDW','P_30P.wav',.65),('ShotgunSemi','O_21P.wav',1.0),
       ('ShotgunPump','K_22P.wav',1.0),('HeavyRifle','W_29P.wav',1.10)]
MAPPINGS=[('300ss','Carbine300',1,0),('bcar','HeavyRifle',1.02,0),('bm4','ShotgunSemi',1,0),
          ('gali','Rifle556',1,0),('hka','Rifle556',1,0),('hks','SMG9',1,0),('hkt','PDW',1.08,-1),
          ('m500','ShotgunPump',1,0),('rambo','HeavyRifle',.95,-1),('sbar','Rifle556',.97,0),
          ('sr25sr93j1','HeavyRifle',1,0),('sscm','HeavyRifle',.92,1)]

def ffpcm(path):
    return np.frombuffer(subprocess.check_output(['ffmpeg','-v','error','-i',str(path),'-af',
        'pan=mono|c0=0.5*c0+0.5*c1,highpass=f=70,lowpass=f=14000','-ar',str(RATE),'-f','f32le','-']),dtype='<f4').copy()

def true_peak(samples):
    # Four-times oversampling with FFmpeg's resampler; measured after the final PCM quantization too.
    raw=subprocess.check_output(['ffmpeg','-v','error','-f','f32le','-ar',str(RATE),'-ac','1','-i','pipe:0',
        '-ar',str(RATE*4),'-f','f32le','pipe:1'],input=np.asarray(samples,dtype='<f4').tobytes())
    return float(np.max(np.abs(np.frombuffer(raw,dtype='<f4'))))

def db(x):return 20*math.log10(max(float(x),1e-12))
def write_wav(path,x):
    path.parent.mkdir(parents=True,exist_ok=True)
    pcm=np.round(np.clip(x,-1,1)*32767).astype('<i2')
    with wave.open(str(path),'wb') as w:w.setnchannels(1);w.setsampwidth(2);w.setframerate(RATE);w.writeframes(pcm.tobytes())
    return pcm.astype(np.float64)/32768

def main():
    manifest=json.loads((HERE/'Sources/manifest.json').read_text());source={r['filename']:r for r in manifest['files']}
    records=[];banks=[]
    for bank,filename,duration in BANKS:
        original=HERE/'Sources/Originals'/filename
        assert hashlib.sha256(original.read_bytes()).hexdigest()==source[filename]['sha256']
        x=ffpcm(original)
        windows=np.max(np.abs(x[:len(x)//480*480].reshape(-1,480)),axis=1)
        above=np.flatnonzero(windows>np.max(windows)*.25);groups=[]
        for i in above:
            if not groups or i-groups[-1][-1]>45:groups.append([int(i)])
            else:groups[-1].append(int(i))
        clips=[]
        for variant,group in enumerate(groups,1):
            near=max(0,group[0]*480-1920);end=min(len(x),(group[0]+10)*480)
            local=x[near:end];first=near+int(np.flatnonzero(abs(local)>np.max(abs(local))*.04)[0]);start=max(0,first-96)
            y=x[start:start+int(duration*RATE)].astype(np.float64);y-=np.mean(y)
            # 0.5 ms entry ramp and 100 ms cosine tail; remove neither the transient nor all its decay.
            attack=24;tail=4800;y[:attack]*=np.linspace(0,1,attack);y[-tail:]*=.5+.5*np.cos(np.linspace(0,np.pi,tail))
            rms=float(np.sqrt(np.mean(y[:5760]**2)))
            gain=min(10**(-24/20)/max(rms,1e-12),10**(-6.2/20)/max(true_peak(y),1e-12))
            y*=gain
            name=f'SG_{bank}_{variant:02}.wav';path=OUT/'Clips'/name;quantized=write_wav(path,y)
            tp=db(true_peak(quantized));active=db(np.sqrt(np.mean(quantized[:5760]**2)))
            assert tp<=-6.0 and -30<active<=-23.8,(name,tp,active)
            assert np.max(np.abs(quantized))<1 and abs(quantized[-1])<1/32768
            record={'bank':bank,'file':name,'source':filename,'source_start_seconds':round(start/RATE,6),'seconds':round(len(y)/RATE,3),
                    'sample_rate':RATE,'channels':1,'bits':16,'peak_dbfs':round(db(max(abs(quantized))),2),
                    'true_peak_dbtp':round(tp,2),'attack_120ms_rms_dbfs':round(active,2),'gain_db':round(db(gain),2),
                    'sha256':hashlib.sha256(path.read_bytes()).hexdigest()}
            records.append(record);clips.append('Assets/Audio/Weapons/Clips/'+name)
        banks.append({'id':bank,'clips':clips,'sourceModel':source[filename]['description'].split(', gunshot')[0]})
    mappings=[{'weaponId':wid,'bank':bank,'pitch':pitch,'gainDb':gain} for wid,bank,pitch,gain in MAPPINGS]
    (OUT/'AudioCatalog.json').write_text(json.dumps({'version':1,'banks':banks,'weapons':mappings},indent=2)+'\n',encoding='utf-8')
    (OUT/'CC0-1.0.txt').write_bytes((HERE/'Sources/LICENSE').read_bytes())
    (OUT/'Sources.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
    report={'status':'PASS','clips':len(records),'banks':len(banks),'weapons':len(mappings),'sourceRecordings':len(BANKS),
            'totalPCMBytes':sum((OUT/'Clips'/r['file']).stat().st_size for r in records),'standard':{'sampleRate':RATE,'channels':1,'bits':16,'truePeakCeilingDbTP':-6,'attackWindowMs':120,'targetAttackRmsDbFS':-24},'files':records}
    (OUT/'PreparationReport.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    with (HERE/'ClipMetrics.csv').open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f,fieldnames=records[0].keys());w.writeheader();w.writerows(records)
    # Offline audition approximates bank -3 dB, mixer -3 dB and the default 85% volume.
    # Native compression and spatial attenuation are verified separately in RuntimeMix.wav.
    audition=np.zeros(RATE*len(BANKS)*5,dtype=np.float64)
    for i,(bank,_,_) in enumerate(BANKS):
        files=[r['file'] for r in records if r['bank']==bank]
        for n,when in enumerate([0,.95,1.9,2.02,2.14,2.26,2.38]):
            with wave.open(str(OUT/'Clips'/files[n%len(files)]),'rb') as w:y=np.frombuffer(w.readframes(w.getnframes()),dtype='<i2')/32768
            pos=int((i*5+when)*RATE);audition[pos:pos+len(y)]+=y*10**(-6/20)*.85
    write_wav(HERE/'GunshotAudition.wav',audition)
    cards=[]
    for bank,_,_ in BANKS:
        entries=[r for r in records if r['bank']==bank];sample=entries[0]
        cards.append(f'<article><h2>{bank}</h2><p>{len(entries)} 个独立单发 · {sample["seconds"]} s · 峰值 {sample["true_peak_dbtp"]} dBTP</p><audio controls preload="none" src="../../Assets/Audio/Weapons/Clips/{sample["file"]}"></audio></article>')
    page='''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>KOCP 枪声审阅</title><style>body{background:#172028;color:#edf1f3;font:16px/1.6 system-ui;margin:30px auto;max-width:1100px;padding:20px}a{color:#9fd5ef}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(300px,1fr));gap:18px}article{background:#25343f;padding:18px;border-radius:10px}audio{width:100%}</style><h1>枪声素材与接入</h1><p>8 组 CC0 实录音源，22 个独立单发，供本批 12 件武器使用。属于类别近似配音，不是全部同型号实录。</p><p>48 kHz / 单声道 / PCM16；120 ms 瞬态窗口目标 −24 dBFS RMS，真峰值上限 −6 dBTP。按峰值余量限制增益，保留枪声瞬态。</p><p><a href="../../Docs/standards/weapon-audio-standard.md">制作与接入规范</a> · <a href="Sources/manifest.json">来源和授权</a> · <a href="ClipMetrics.csv">逐文件指标</a></p><h2>单发与连发对照（每组 5 秒）</h2><audio controls preload="none" src="GunshotAudition.wav"></audio><p>顺序：短卡宾、5.56 步枪、7.62 步枪、冲锋枪、PDW、半自动霰弹、泵动霰弹、重步枪。</p><div class="grid">'''+''.join(cards)+'</div></html>'
    page=page.replace('<div class="grid">','<h2>Unity 演示场实际混音</h2><audio controls preload="none" src="../../Assets/Audio/Weapons/Preview/RuntimeMix.wav"></audio><p><a href="../../Assets/Audio/Weapons/Preview/RuntimeMix.json">混音输出测量</a></p><div class="grid">')
    (HERE/'review.html').write_text(page,encoding='utf-8')
    print(json.dumps({k:v for k,v in report.items() if k!='files'},indent=2))

if __name__=='__main__':main()
