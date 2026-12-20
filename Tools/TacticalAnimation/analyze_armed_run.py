"""Measure and package actual Unity frames; does not regenerate any animation."""
import csv
import sys
import json
import subprocess
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(sys.argv[1]).resolve() if len(sys.argv)>1 else Path(__file__).resolve().parents[2] / 'output/armed-run-review'
d = json.loads((ROOT/'capture-data.json').read_text(encoding='utf-8'))
samples = d['samples']
steady = [s for s in samples if 2 <= s['time'] < 6]
vec = lambda v: np.array([v['x'],v['y'],v['z']])
def stats(key):
    a = np.array([s[key] for s in steady])
    return dict(min=float(a.min()),mean=float(a.mean()),max=float(a.max()),range=float(np.ptp(a)))
phase = np.unwrap(np.array([s['phase'] for s in steady])*2*np.pi)/(2*np.pi)
rate = 2*(phase[-1]-phase[0])/(steady[-1]['time']-steady[0]['time'])
summary = dict(steadyWindowSeconds=[2,6],fps=d['videoFps'],frames=d['videoFrames'],weapon=d['weapon'],
    speed=d['runSpeed'],stepsPerSecond=float(rate),fullStrideSeconds=2/float(rate),
    distancePerStep=d['runSpeed']/float(rate),flightFraction=sum(not s.get('leftSupported',s['leftPlanted']) and not s.get('rightSupported',s['rightPlanted']) for s in steady)/len(steady),
    torsoPitch=stats('torsoPitch'),hipsY=stats('hipsY'),headY=stats('headY'),weaponPitch=stats('weaponPitch'),gripErrorMeters=stats('gripError'))
for side in ('left','right'):
    distances=[]
    for a,b in zip(steady,steady[1:]):
        if a[side+'Planted'] and b[side+'Planted']:
            distances.append(np.linalg.norm(vec(b[side+'Foot'])-vec(a[side+'Foot'])))
    summary[side+'PlantedFrameDriftMeters'] = dict(max=float(max(distances)),mean=float(np.mean(distances)))
    angles=[]
    ids=[d['boneNames'].index(side.title()+x) for x in ('UpperLeg','LowerLeg','Foot')]
    for s in steady:
        hip,knee,ankle=[vec(s['bones'][i]) for i in ids]
        u,v=hip-knee,ankle-knee
        angles.append(180-np.degrees(np.arccos(np.clip(np.dot(u,v)/np.linalg.norm(u)/np.linalg.norm(v),-1,1))))
    summary[side+'KneeFlexionDegrees']=dict(min=float(min(angles)),max=float(max(angles)))
(ROOT/'measurements.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8')
with (ROOT/'measurements.csv').open('w',newline='',encoding='utf-8-sig') as f:
    columns=['time','speed','phase','torsoPitch','hipsY','headY','weaponPitch','gripError','leftPlanted','rightPlanted']
    w=csv.DictWriter(f,fieldnames=columns,extrasaction='ignore');w.writeheader();w.writerows(samples)
fontpath='C:/Windows/Fonts/msyh.ttc'
font=ImageFont.truetype(fontpath,24);small=ImageFont.truetype(fontpath,19);title=ImageFont.truetype(fontpath,32)
def state(t):
    if t<1:return '持枪待机'
    if t<1.55:return '起步加速'
    if t<6:return '直线奔跑'
    if t<7:return '转弯（脚本轨迹）'
    if t<8:return '转后奔跑'
    if t<8.65:return '松开冲刺 / 减速'
    return '恢复待机'
views=[('side','侧面'),('front','正面'),('three_quarter','斜前方')]
def contact(sample, side):
    if sample[side+'Planted']: return '支撑'
    return '前掌支撑' if sample.get(side+'Supported',False) else '摆动'
args=['ffmpeg','-y','-v','error','-f','rawvideo','-pix_fmt','rgb24','-s','1680x790','-r','30','-i','-',
      '-an','-c:v','libx264','-preset','fast','-crf','19','-pix_fmt','yuv420p','-movflags','+faststart',str(ROOT/'project-armed-run.mp4')]
proc=subprocess.Popen(args,stdin=subprocess.PIPE)
for i in range(300):
    s=samples[i*2];im=Image.new('RGB',(1680,790),'#101923');draw=ImageDraw.Draw(im)
    draw.text((25,15),'KOCP 当前持械奔跑 · HK416 D10',font=title,fill='#eff4ef')
    draw.text((1100,26),f'{state(i/30)}   {i/30:05.2f} s',font=font,fill='#edbc6d')
    for col,(view,label) in enumerate(views):
        im.paste(Image.open(ROOT/'frames'/view/f'{i:04}.png'),(col*560,85))
        draw.text((col*560+20,58),label,font=small,fill='#9bc8d4')
    draw.text((25,737),f"速度 {s['speed']:.2f} m/s    躯干前倾 {s['torsoPitch']:.1f}°    握点最大误差 {s['gripError']*100:.1f} cm",font=font,fill='#e4eae6')
    draw.text((1080,741),'Unity 实际动画求解 · 60 Hz 采样 / 30 fps',font=small,fill='#a4b4c4')
    proc.stdin.write(im.tobytes())
    if i==90:im.save(ROOT/'project-three-views.png')
proc.stdin.close()
if proc.wait()!=0:raise RuntimeError('Video encode failed')
# Sample one full stride at its measured duration.
sheet=Image.new('RGB',(1680,840),'#101923');draw=ImageDraw.Draw(sheet)
draw.text((24,14),f'当前动作：一周期关键帧（约 {summary["fullStrideSeconds"]:.3f} 秒）',font=title,fill='white')
for j,frame in enumerate([90+round(j*summary['fullStrideSeconds']*30/6) for j in range(6)]):
    cell=Image.open(ROOT/'frames/side'/f'{frame:04}.png').resize((280,320))
    sheet.paste(cell,(280*j,80));s=samples[frame*2]
    draw.text((280*j+12,410),f'{frame/30:.3f}s',font=font,fill='#edbc6d')
    draw.text((280*j+12,445),f"L {contact(s,'left')} / R {contact(s,'right')}",font=small,fill='white')
    cell=Image.open(ROOT/'frames/front'/f'{frame:04}.png').resize((280,320));sheet.paste(cell,(280*j,495))
sheet.save(ROOT/'project-keyframes.png')
subprocess.run(['ffmpeg','-y','-v','error','-ss','2','-t','2','-i',str(ROOT/'project-armed-run.mp4'),
    '-vf','fps=15,scale=1008:-1:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse',str(ROOT/'project-run-loop.gif')],check=True)
print(json.dumps(summary,ensure_ascii=False,indent=2))
