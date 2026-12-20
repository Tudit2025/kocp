"""Orthographic foot shape comparison and geometry regression checks."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'output/foot05';OUT.mkdir(parents=True,exist_ok=True)
before=json.loads((ROOT/'Temp/Foot05Before/body.json').read_text())
after=json.loads((ROOT/'Tools/CharacterBody05/body.json').read_text())
def vec(values):return np.array([[v[k] for k in 'xyz'] for v in values])
old,new=vec(before['positions']),vec(after['positions'])
assert before['triangles']==after['triangles']
assert np.array_equal(old[old[:,1]>=.17],new[old[:,1]>=.17]),'Unrelated body anatomy changed'
assert min(new[:,1])==0 and max(new[:,1])==1.8
for a,b in zip(before['bones'],after['bones']):
    if not a['name'].startswith('Toes_'):assert a==b,'Ankle/leg pivots changed'

def sources(root,body_path,clothes_path):
    body=json.loads((root/body_path).read_text());clothes=json.loads((root/clothes_path).read_text())
    result=[('Bare foot',vec(body['positions']),np.array(body['triangles']).reshape(-1,3),None)]
    for name in ['Shoes05','Boots05']:
        m=next(m for m in clothes['meshes'] if m['name']==name)
        groups=[np.array(g['triangles']).reshape(-1,3) for g in m['groups']]
        result.append((name,vec(m['positions']),np.concatenate(groups),np.concatenate([np.full(len(g),i) for i,g in enumerate(groups)])))
    return result
sets=[sources(ROOT,'Temp/Foot05Before/body.json','Temp/Foot05Before/clothes.json'),sources(ROOT,'Tools/CharacterBody05/body.json','Tools/Appearance05/clothes.json')]
report={}
image=Image.new('RGB',(1680,1110),'#e9ede9');draw=ImageDraw.Draw(image)
font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',16)
title=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',25)
draw.text((28,20),'Body05 feet / before and after / identical orthographic scale',fill='#304237',font=title)
for col,meshes in enumerate(sets):
    for row,(name,p,f,groups) in enumerate(meshes):
        choose=np.all(p[f,0]>0,axis=1)&np.any(p[f,1]<.14,axis=1) if row==0 else np.all(p[f,0]>0,axis=1)
        if row==0:choose&=np.all(p[f,1]<.20,axis=1)
        f=f[choose];groups=groups[choose] if groups is not None else np.zeros(len(f),int)
        footprint=p[(p[:,0]>0)&(p[:,1]<.13)]
        width,length=np.ptp(footprint[:,0]),np.ptp(footprint[:,2])
        report[f'{"before" if col==0 else "after"}_{name}']=dict(widthCm=round(width*100,2),lengthCm=round(length*100,2))
        if col==1:
            assert .24<length<.275 and .08<width<.115,(name,width,length)
            if row>0:assert width<np.ptp(new[(new[:,0]>0)&(new[:,1]<.13),0])+.014,(name,'Sole flare')
        normal=np.cross(p[f[:,1]]-p[f[:,0]],p[f[:,2]]-p[f[:,0]])
        assert np.min(np.linalg.norm(normal,axis=1))>1e-9
        normal/=np.linalg.norm(normal,axis=1)[:,None]
        base=np.array([.67,.48,.35]) if row==0 else np.array([.39,.45,.40])
        colors=np.tile(base,(len(f),1));colors[groups==1]=[.12,.15,.16]
        for view in range(2):
            axis=[2,1] if view==0 else [2,0];depth=0 if view==0 else 1
            order=np.argsort(p[f,depth].mean(axis=1))
            light=np.clip(normal@np.array([.65,.75,.13]),0,1)*.35+.65
            polygons=p[f][:,:,axis]*100
            left=20+(col*2+view)*415;top=70+row*340
            draw.rectangle((left,top,left+400,top+326),fill='#f5f6f1')
            draw.text((left+10,top+8),f'{"BEFORE" if col==0 else "AFTER"} / {name} / {"SIDE" if view==0 else "TOP"}',fill='#304237',font=font)
            for value in range(-5,25,5):
                xx=left+32+(value+9)*10;draw.line((xx,top+35,xx,top+290),fill='#dde3dc')
            for index in order:
                points=[(left+32+(a+9)*10,top+290-b*10) for a,b in polygons[index]]
                color=tuple((np.clip(colors[index]*light[index],0,1)*255).astype('uint8'))
                draw.polygon(points,fill=color)
            draw.text((left+10,top+302),f'Length {length*100:.1f} cm / width {width*100:.1f} cm',fill='#304237',font=font)
image.save(OUT/'Foot05_BeforeAfter.png')
(OUT/'measurements.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report,indent=2))
