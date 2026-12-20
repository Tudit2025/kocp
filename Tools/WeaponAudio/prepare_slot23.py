"""Slot 2/3 audio: pinned CC0 pistol takes + original deterministic launcher/bow design."""
from pathlib import Path
import csv, hashlib, json, math, ssl, urllib.request, urllib.parse
import numpy as np
from prepare_audio import RATE, ffpcm, true_peak, write_wav, db

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
OUT=ROOT/'Assets/Audio/Weapons/Slot23'
COMMIT='beb2f4041f3d6740fa0aeaf0e71159bd65a78c1b'
SOURCES=[('Pistol9','Walther PPQ','X_39P.wav'),('Revolver357','Smith & Wesson 642','V_27P.wav')]

def context():
    ctx=ssl.create_default_context()
    for store in ('ROOT','CA'):
        for certificate,encoding,_ in ssl.enum_certificates(store):
            if encoding=='x509_asn':
                try:ctx.load_verify_locations(cadata=ssl.DER_cert_to_PEM_cert(certificate))
                except ssl.SSLError:pass
    return ctx

def synthetic(bank,variant):
    rng=np.random.default_rng(7300+variant*101+sum(map(ord,bank)))
    duration={'Launcher':1.15,'GrenadeLauncher':.8,'Crossbow':.58}[bank]
    t=np.arange(int(duration*RATE))/RATE
    noise=rng.normal(0,1,len(t));low=np.convolve(noise,np.ones(17)/17,'same')
    if bank=='Launcher':
        # Air transient, low launch thump, then a short pressure tail.
        y=noise*np.exp(-t*55)*.26+low*np.exp(-t*6)*.8+np.sin(2*np.pi*(115*t-24*t*t))*np.exp(-t*16)*.65
    elif bank=='GrenadeLauncher':
        y=noise*np.exp(-t*95)*.22+low*np.exp(-t*21)*.4+np.sin(2*np.pi*(91*t-19*t*t))*np.exp(-t*23)*.8
        y+=np.sin(2*np.pi*1120*t)*np.exp(-t*90)*.06
    else:
        # String snap and decaying resonances, with a quieter latch click.
        y=noise*np.exp(-t*110)*.28
        for f,a in [(214,.2),(473,.1),(915,.065),(1621,.025)]:
            y+=np.sin(2*np.pi*(f+variant*2)*t)*np.exp(-t*(12+f/180))*a
        y+=np.where(t>.09,noise*np.exp(-np.maximum(0,t-.09)*150)*.075,0)
    return y

def finish(bank,variant,y,source,records):
    y=y.astype(np.float64);y-=np.mean(y)
    y[:24]*=np.linspace(0,1,24)
    tail=min(4800,len(y)//3);y[-tail:]*=.5+.5*np.cos(np.linspace(0,np.pi,tail))
    rms=np.sqrt(np.mean(y[:5760]**2))
    y*=min(10**(-24/20)/max(rms,1e-12),10**(-6.3/20)/max(true_peak(y),1e-12))
    path=OUT/f'SG_{bank}_{variant:02}.wav';q=write_wav(path,y)
    peak=db(true_peak(q));assert peak<=-6 and abs(q[-1])<1/32768
    records.append(dict(bank=bank,file=path.name,source=source,seconds=round(len(q)/RATE,4),sampleRate=RATE,channels=1,bits=16,
        truePeakDbTP=round(peak,2),rms120msDbFS=round(db(np.sqrt(np.mean(q[:5760]**2))),2),sha256=hashlib.sha256(path.read_bytes()).hexdigest()))

def glock_audition(records):
    """Review-only cadence mix. Runtime continues to schedule one sound per accepted shot."""
    import wave
    takes=[]
    for record in records:
        if record['bank']!='Pistol9':continue
        with wave.open(str(OUT/record['file']),'rb') as w:q=np.frombuffer(w.readframes(w.getnframes()),dtype='<i2')/32768
        takes.append(np.interp(np.arange(0,len(q),1.08),np.arange(len(q)),q)*10**(-1/20))
    mix=np.zeros(RATE*5)
    times=[.1,.8]+[1.8+i*.05 for i in range(10)]+[3.3+i*.05 for i in range(6)]
    for i,when in enumerate(times):
        q=takes[i%len(takes)];start=int(when*RATE);mix[start:start+len(q)]+=q
    mix*=min(1,10**(-6.3/20)/max(true_peak(mix),1e-12))
    write_wav(ROOT/'Tools/Weapons/Slot23/Glock18Audition.wav',mix)

def main():
    OUT.mkdir(parents=True,exist_ok=True);sources=[];records=[]
    archive=HERE/'Sources/Slot23';archive.mkdir(parents=True,exist_ok=True)
    manifest=OUT/'SourceManifest.json';prior=json.loads(manifest.read_text()) if manifest.exists() else {}
    for bank,model,filename in SOURCES:
        relative=f'Prepared SFX/{model}/{filename}'
        url=f'https://raw.githubusercontent.com/buddingmonkey/FreeFirearmsSFXLibrary/{COMMIT}/'+urllib.parse.quote(relative)
        path=archive/filename
        if not path.exists():path.write_bytes(urllib.request.urlopen(url,context=context(),timeout=60).read())
        digest=hashlib.sha256(path.read_bytes()).hexdigest()
        old=next((s for s in prior.get('recordings',[]) if s['file']==filename),None)
        if old:assert old['sha256']==digest,'Archived source changed'
        sources.append(dict(file=filename,model=model,url=url,sha256=digest,bytes=path.stat().st_size,license='CC0-1.0'))
        x=ffpcm(path);windows=np.max(abs(x[:len(x)//480*480].reshape(-1,480)),axis=1)
        groups=[]
        for i in np.flatnonzero(windows>max(windows)*.25):
            if not groups or i-groups[-1][-1]>45:groups.append([int(i)])
            else:groups[-1].append(int(i))
        assert len(groups)>=2,(model,groups)
        for variant,group in enumerate(groups[:4],1):
            near=max(0,group[0]*480-1920);local=x[near:min(len(x),(group[0]+10)*480)]
            start=max(0,near+int(np.flatnonzero(abs(local)>max(abs(local))*.04)[0])-96)
            finish(bank,variant,x[start:start+int(.78*RATE)],filename,records)
    for bank in ('Launcher','GrenadeLauncher','Crossbow'):
        for variant in range(1,5):finish(bank,variant,synthetic(bank,variant),'Original procedural synthesis; seed and recipe in prepare_slot23.py',records)
    manifest.write_text(json.dumps(dict(recordings=sources,sourceLicense='https://github.com/buddingmonkey/FreeFirearmsSFXLibrary/blob/'+COMMIT+'/LICENSE',
        authors=['Ben Jaszczak','Brian Nelson','Kevin Heras','Matthew Nanney'],
        adaptation='Glock 18 and M9A3 use Pistol9 / Walther PPQ 9mm category recordings, not same-model recordings. Glock 18 playback uses pitch 1.08 and gain -1 dB, with one clip per accepted automatic shot. Revolver357 uses S&W 642 .38 Special. Launcher, grenade and crossbow are original synthesized game sounds.',
        proceduralLicense='Original project-authored assets; no third-party samples.',clips=records),indent=2)+'\n',encoding='utf-8')
    (OUT/'CC0-1.0.txt').write_bytes((HERE/'Sources/LICENSE').read_bytes())
    # One labelled bank every four seconds; no game volume or spatial mixing baked into clips.
    audition=np.zeros(RATE*20)
    for i,bank in enumerate(('Pistol9','Revolver357','Launcher','GrenadeLauncher','Crossbow')):
        y=synthetic(bank,1) if bank in ('Launcher','GrenadeLauncher','Crossbow') else None
        import wave
        first=next(r for r in records if r['bank']==bank)
        with wave.open(str(OUT/first['file']),'rb') as w:q=np.frombuffer(w.readframes(w.getnframes()),dtype='<i2')/32768
        for when in (0,1.4):
            pos=int((i*4+when)*RATE);audition[pos:pos+len(q)]+=q*.5
    write_wav(HERE/'Slot23Audition.wav',audition)
    glock_audition(records)
    print(json.dumps({'banks':5,'clips':len(records),'sourceRecordings':len(sources),'maxTruePeak':max(r['truePeakDbTP'] for r in records)}))

if __name__=='__main__':main()
