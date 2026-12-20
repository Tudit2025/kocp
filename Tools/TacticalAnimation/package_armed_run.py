"""Build a source-attributed visual comparison from recorded frames only."""
import json
import subprocess
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[2]/'output/armed-run-review'
fontpath='C:/Windows/Fonts/msyh.ttc'
font=ImageFont.truetype(fontpath,25);small=ImageFont.truetype(fontpath,18)
refs=[Image.open(ROOT/'reference-frames'/f'{i:04}.png').convert('RGB') for i in range(18)]
assert len({im.tobytes() for im in refs})==18,'Reference playback did not advance'
# Only recenter framing horizontally; preserve source pose, duration, and playback speed.
centers=[]
for im in refs:
    pixels=np.asarray(im)[170:350]
    yy,xx=np.where((pixels[:,:,0]<50)&(pixels[:,:,1]<50)&(pixels[:,:,2]<50))
    centers.append(float(np.median(xx)))
track=np.polyval(np.polyfit(range(18),centers,1),range(18))
refcrops=[]
for i,im in enumerate(refs):
    x=int(track[i]);refcrops.append(im.crop((x-184,60,x+184,480)).resize((560,640),Image.Resampling.LANCZOS))
proc=subprocess.Popen(['ffmpeg','-y','-v','error','-f','rawvideo','-pix_fmt','rgb24','-s','1120x780','-r','30','-i','-',
    '-an','-c:v','libx264','-crf','19','-pix_fmt','yuv420p','-movflags','+faststart',str(ROOT/'comparison.mp4')],stdin=subprocess.PIPE)
for i in range(120):
    im=Image.new('RGB',(1120,780),'#101923');draw=ImageDraw.Draw(im)
    draw.text((20,12),'网络参考 · MoCap Online',font=font,fill='#88c9d6')
    draw.text((580,12),'本项目 · HK416 持械奔跑',font=font,fill='#edbc6d')
    draw.text((20,49),'W2_Run_F_Loop · 原速 · 0.600 秒/周期',font=small,fill='white')
    draw.text((580,49),'当前原速 · 4.2 m/s · 0.417 秒/周期',font=small,fill='white')
    im.paste(refcrops[i%18],(0,82));im.paste(Image.open(ROOT/'frames/side'/f'{60+i:04}.png'),(560,82))
    draw.text((20,736),'来源：mocaponline.com/products/rifle',font=small,fill='#88c9d6')
    draw.text((580,736),'等高排版；不同骨架/速度，不作生理标准',font=small,fill='#b5c1cc')
    proc.stdin.write(im.tobytes())
    if i==36:im.save(ROOT/'comparison.png')
proc.stdin.close()
if proc.wait():raise RuntimeError('Comparison encoding failed')
subprocess.run(['ffmpeg','-y','-v','error','-framerate','30','-i',str(ROOT/'reference-frames/%04d.png'),
    '-c:v','libx264','-pix_fmt','yuv420p','-movflags','+faststart',str(ROOT/'reference-original-cycle.mp4')],check=True)
sheet=Image.new('RGB',(1680,470),'#101923');draw=ImageDraw.Draw(sheet)
draw.text((16,10),'MoCap Online / W2_Run_F_Loop · 0.60 s 原始循环 · 仅重新取景',font=font,fill='white')
for j,i in enumerate([0,3,6,9,12,15]):
    sheet.paste(refcrops[i].resize((280,320)),(j*280,65))
    draw.text((j*280+12,405),f'{i/30:.2f} s',font=font,fill='#88c9d6')
sheet.save(ROOT/'reference-keyframes.png')
manifest={'reference':'MoCap Online / Motus Digital','page':'https://mocaponline.com/products/rifle',
 'viewer':'https://mocaponline.com/pages/animviewer/rifle-pro','clip':'W2_Run_F_Loop','durationSeconds':0.6000000238418579,
 'referenceCapture':'18 browser screenshots at source times 0/30 through 17/30 seconds. No FBX assets imported into project.',
 'comparison':'4 seconds at each source original speed. Reference crop follows translation horizontally and resizes for readable body height; no temporal warping.',
 'project':'CharacterDemo Player; HK416 D10; original settings; 60 Hz animation/weapon evaluation, 30 fps Unity rendering. Scripted flat-ground position, velocity and turn inputs; not a full gameplay/physics recording.',
 'date':'2026-12-08','files':['project-armed-run.mp4','comparison.mp4','reference-original-cycle.mp4','project-run-loop.gif','project-keyframes.png','reference-keyframes.png','measurements.json','measurements.csv','review.html']}
(ROOT/'sources.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print('PACKAGED: comparison video, source cycle, keyframes, source manifest')
