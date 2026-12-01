"""Offline review from the delivered mesh and linear blend skinning."""
from pathlib import Path
import importlib.util
import json
import re
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
spec=importlib.util.spec_from_file_location('preview02',ROOT/'Tools/CharacterPrototype02/preview.py')
p=importlib.util.module_from_spec(spec);spec.loader.exec_module(p)
FONT='C:/Windows/Fonts/segoeui.ttf'

def make_previews(g,skin,normals,report):
    dest=HERE/'Preview';dest.mkdir(parents=True,exist_ok=True)
    relaxed=g.posed_vertices(skin,p.RELAXED);stress=g.posed_vertices(skin,p.STRESS)
    rn=p.pose_normals(g,skin,normals,p.RELAXED);sn=p.pose_normals(g,skin,normals,p.STRESS)
    font=ImageFont.truetype(FONT,21);title=ImageFont.truetype(FONT,30)
    views=[(relaxed,rn,0,0,'FRONT / RELAXED',False),
           (relaxed,rn,90,0,'SIDE / BALANCE',False),
           (relaxed,rn,32,15,'THREE-QUARTER / FORM',False),
           (g.V,normals,0,0,'T POSE / TOPOLOGY',True),
           (relaxed,rn,180,0,'BACK / STRUCTURE',False),
           (stress,sn,28,25,'ELBOW + KNEE / SKINNING',False)]
    sheet=Image.new('RGB',(1920,1510),(232,237,235));d=ImageDraw.Draw(sheet)
    d.text((30,14),'KOCP / PROTOTYPE 03 / ADULT BASE MESH',font=title,fill='#223a3b')
    d.text((30,56),f"{len(g.F):,} triangles  |  1.80 m  |  7.5 heads  |  22 bones  |  actual geometry / diagnostic clay lighting",font=font,fill='#526c69')
    for i,(v,n,yaw,elev,label,wire) in enumerate(views):
        x,y=(i%3)*640,100+(i//3)*700
        sheet.paste(p.render(v,g.F,n,yaw,elev,wire=wire),(x,y));d.text((x+22,y+5),label,font=font,fill='#223a3b')
    sheet.save(dest/'Prototype03_Review.png')
    hero=p.render(relaxed,g.F,rn,28,8,width=1000,height=1200)
    hero.save(dest/'Prototype03_Hero.png')
    data=dict(headRatio=7.5,skeletonNodes=22,faces=g.F.tolist(),vertices=g.V.tolist(),
              relaxed=relaxed.tolist(),stress=stress.tolist(),normals=normals.tolist(),
              relaxedNormals=rn.tolist(),stressNormals=sn.tolist())
    template=(ROOT/'Tools/CharacterPrototype02/preview_template.html').read_text(encoding='utf-8')
    template=template.replace('试制 02','试制 03').replace('let yaw=.56,elev=.91','let yaw=.49,elev=.14')
    template=template.replace('<button id="spin">','<button id="flat">项目纯色皮肤</button><button id="spin">')
    template=template.replace('uniform bool line;','uniform bool line;uniform bool flatSkin;')
    material=(ROOT/'Assets/Art/PixelMaterials/Materials/Character/M_Skin_Medium.mat').read_text(encoding='utf-8')
    match=re.search(r'_BaseColor: \{r: ([\d.]+), g: ([\d.]+), b: ([\d.]+)',material)
    color=','.join('%.8f'%float(c) for c in match.groups())
    template=template.replace('vec3(.682,.722,.725)*s','(flatSkin?vec3('+color+'):vec3(.682,.722,.725)*s)')
    template=template.replace("'scale','line'","'scale','line','flatSkin'")
    template=template.replace("const p=gl.getAttribLocation", "let flat=false;document.querySelector('#flat').onclick=e=>{flat=!flat;e.target.classList.toggle('active',flat);render()};\nconst p=gl.getAttribLocation")
    template=template.replace('gl.uniform1i(locations.line,0);','gl.uniform1i(locations.line,0);gl.uniform1i(locations.flatSkin,flat);')
    template=template.replace('真实网格与蒙皮','真实网格与蒙皮 · 灰模灯光用于检查形体；项目皮肤为无光照纯色')
    (dest/'Prototype03_Viewer.html').write_text(template.replace('__MESH_DATA__',json.dumps(data,separators=(',',':'))),encoding='utf-8')
    previous=json.loads((ROOT/'Tools/CharacterPrototype02/mesh.json').read_text(encoding='utf-8'))
    vec=lambda items:np.array([[p['x'],p['y'],p['z']] for p in items])
    before=vec(previous['positions']);bf=np.array(previous['triangles']).reshape(-1,3);bn=vec(previous['cornerNormals'])
    comparison=Image.new('RGB',(1720,950),(232,237,235));d=ImageDraw.Draw(comparison)
    comparison.paste(p.render(before,bf,bn,0,0,width=860,height=840),(0,100))
    comparison.paste(p.render(g.V,g.F,normals,0,0,width=860,height=840),(860,100))
    d.text((30,15),'SAME HEIGHT / SAME CAMERA / ORIGINAL GEOMETRY',font=title,fill='#223a3b')
    d.text((30,75),'PROTOTYPE 02 / 986 TRI / 7.2 HEADS',font=font,fill='#526c69')
    d.text((890,75),f'PROTOTYPE 03 / {len(g.F)} TRI / 7.5 HEADS',font=font,fill='#526c69')
    comparison.save(dest/'Prototype03_Comparison.png')
    # Inspect cropped actual geometry at high resolution rather than inventing facial detail.
    details=Image.new('RGB',(1600,900),(232,237,235));d=ImageDraw.Draw(details)
    for i,(center,scale,label) in enumerate([([0,1.68,0],5.0,'HEAD / FACIAL PLANES'),([.835,1.465,.02],6.0,'HAND / CONNECTED DIGITS')]):
        points=(g.V-np.array(center))*scale+[0,.9,0]
        selected=np.max(np.linalg.norm(g.V[g.F]-np.array(center),axis=2),axis=1)<(.24 if i==0 else .20)
        faces=g.F[selected];used=np.unique(faces);remap=np.full(len(g.V),-1,dtype=int);remap[used]=np.arange(len(used))
        panel=p.render(points[used],remap[faces],normals.reshape(-1,3,3)[selected].reshape(-1,3),35 if i==0 else 15,8 if i==0 else 60,width=800,height=800)
        details.paste(panel,(i*800,80));d.text((i*800+30,25),label,font=title,fill='#223a3b')
    details.save(dest/'Prototype03_Details.png')
