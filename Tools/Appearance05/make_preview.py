"""Offline review from the same fitted meshes used by the Unity importer."""
from pathlib import Path
import json
import sys
import numpy as np

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
OUT=ROOT/'output/appearance05'
sys.path.insert(0,str(ROOT/'Tools/CharacterBody05'))
from build_body import skin_pose

source=json.loads((HERE/'clothes.json').read_text())
body=json.loads((ROOT/'Tools/CharacterBody05/body.json').read_text())
study=json.loads((ROOT/'output/character-body05/body-data.json').read_text())
bones=[dict(b,position=np.array([b['position'][k] for k in 'xyz'])) for b in body['bones']]
angles=dict(reference={},relaxed={'UpperArm_L':[0,0,-43],'UpperArm_R':[0,0,43]},
            tpose={'UpperArm_L':[0,0,35],'UpperArm_R':[0,0,-35]},
            bend={'UpperArm_L':[0,0,-25],'UpperArm_R':[0,0,25],'LowerArm_L':[0,-85,0],'LowerArm_R':[0,85,0],
                  'UpperLeg_L':[-40,0,0],'UpperLeg_R':[-40,0,0],'LowerLeg_L':[80,0,0],'LowerLeg_R':[80,0,0]})
parts={}
for mesh in source['meshes']:
    p=np.array([[v[k] for k in 'xyz'] for v in mesh['positions']]);j=np.array([w['indices'] for w in mesh['skin']]);w=np.array([w['weights'] for w in mesh['skin']])
    n=np.array([[v[k] for k in 'xyz'] for v in mesh['normals']]);poses={};normals={}
    for name,a in angles.items():
        posed=skin_pose(p,j,w,bones,a);pn=skin_pose(p+n,j,w,bones,a)-posed
        pn/=np.maximum(np.linalg.norm(pn,axis=1)[:,None],1e-12)
        poses[name]=posed.round(6).ravel().tolist();normals[name]=pn.round(6).ravel().tolist()
    parts[mesh['name']]=dict(positions=p.round(6).ravel().tolist(),groups=[g['triangles'] for g in mesh['groups']],poses=poses,normals=normals)
palette=json.loads((OUT/'palette.json').read_text())
data=dict(parts=parts,items=source['items'],palette=palette,poses={},faces=[],polygons=[],positions=[],colors=[],bones=study['bones'],measurements=study['measurements'])
template=(ROOT/'Tools/CharacterBody05/preview.html').read_text(encoding='utf-8')
template=template.replace('风格化素体 · 3,562 三角面','Body05 · 人物衣柜').replace('1.80 m / 保留成人比例 / 项目低面数规格','服装、护具与背包 · 共用 Body05 骨架')
template=template.replace('KOCP / BODY STUDY 05','KOCP / WARDROBE 05')
template=template.replace('<b>3,562</b><span>三角面 / 预算 3,600</span>','<b id="outfit-count">—</b><span>可见三角面 / 预算 6,000</span>')
controls='''<div class="controls wardrobe" style="padding:12px 30px;background:#f4f4f0;gap:8px">
<select id="upper" aria-label="上衣"><option value="upper_short">短袖</option><option value="upper_long">长袖</option><option value="upper_vest">背心</option></select><button id="upper-color">上衣配色</button>
<select id="lower" aria-label="下装"><option value="lower_jeans">长裤与低帮鞋</option><option value="lower_cargo">工装裤与短靴</option><option value="lower_shorts">短裤与低帮鞋</option></select><button id="lower-color">下装配色</button><button id="shoe-color">鞋子配色</button>
<select id="head" aria-label="头饰"><option value="head_none">无头饰</option><option value="head_cap">棒球帽</option><option value="head_helmet">头盔</option></select><button id="head-color">头饰配色</button>
<select id="armor" aria-label="护具"><option value="">无护具</option><option value="torso_vest_light">轻型护具</option><option value="torso_vest">中型护具</option><option value="torso_vest_heavy">重型护具</option></select><button id="armor-color">护具配色</button>
<button id="pack">背包</button><button id="pack-color">背包配色</button><button id="skin-color">肤色</button></div>'''
template=template.replace('<section class="workspace">',controls+'<section class="workspace">')
template=template.replace('height:calc(100vh - 182px)','height:calc(100vh - 240px)')
start=template.index('<div class="panel">');end=template.index('</div>',start)+6
template=template[:start]+'''<div class="panel"><strong>Body05 衣装标准</strong><br>22 骨骼 · 最多 3 权重<br>上衣 / 下装 / 头饰 / 护具 / 背包<br><br>背包随护具自动切换贴合版本。<br><br><a href="Appearance05_Review.png">查看 Unity 材质与动作截图 →</a><br><span>离线预览用于检查几何与配色；纹理和光照以 Unity 衣柜为准。</span></div>'''+template[end:]
template=template.replace('<button id="briefs" class="active">内衣遮罩</button>','<button id="briefs" class="active" style="display:none">内衣遮罩</button>')
template=template.replace('clay:false','clay:true')
template=template.replace('<button id="clay">体块检查</button>','<button id="clay" class="active">体块检查</button>')
template=template.replace('<a href="../../Assets/Art/Characters/Body05/Body05.obj" download>下载低面数 OBJ</a> · <a href="../../Assets/Art/Characters/Body05/Body05.glb" download>下载带绑定 GLB</a> · <a href="../../Docs/guides/character-body05.md">尺寸与制作说明</a>',
                          '<a href="../../Assets/Scenes/AppearanceWardrobe.unity">Unity 衣柜场景</a> · <a href="../../Assets/Game/Appearance05/Character05_Appearance.prefab">着装角色 Prefab</a> · <a href="../../Docs/standards/character-appearance-standard.md">衣装规格</a>')
# Use a vertex color stream so all material groups can share this inspection draw.
template=template.replace('function buffers(p,n,r=p){','function buffers(p,n,r=p,c=null){')
template=template.replace('br=gl.createBuffer();','br=gl.createBuffer(),bc=gl.createBuffer();')
template=template.replace('return {p:bp,n:bn,r:br,count:p.length/3}',"gl.bindBuffer(gl.ARRAY_BUFFER,bc);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(c||new Array(p.length/3*4).fill(1)),gl.STATIC_DRAW);return {p:bp,n:bn,r:br,c:bc,count:p.length/3}")
template=template.replace('gl.deleteBuffer(b.r)','gl.deleteBuffer(b.r);gl.deleteBuffer(b.c)')
template=template.replace('const pp=[],nn=[],ll=[],rr=[];','const pp=[],nn=[],ll=[],rr=[],cc=[];')
template=template.replace('pp.push(...p.slice(v*3,v*3+3));','pp.push(...p.slice(v*3,v*3+3));cc.push(...body.colors.slice(v*3,v*3+3),body.flat[v]);')
template=template.replace('mesh=buffers(pp,nn,rr);','mesh=buffers(pp,nn,rr,cc);')
template=template.replace('nn.push(...norm(Array.from(smooth.slice(v*3,v*3+3))))','nn.push(...body.normals[state.pose].slice(v*3,v*3+3))')
template=template.replace('attribute vec3 r;','attribute vec3 r;attribute vec4 c;varying vec4 tint;')
template=template.replace('point=r;normal=n;','point=r;normal=n;tint=c;')
template=template.replace('precision highp float;varying vec3 point;','precision highp float;varying vec4 tint;varying vec3 point;')
template=template.replace('vec3 c=color;','vec3 c=color*tint.rgb;')
template=template.replace('vec3 outColor=unlit?c:', 'vec3 outColor=(unlit||tint.a>.5)?c:')
template=template.replace('gl.vertexAttribPointer(a,3,gl.FLOAT,false,0,0)',"gl.vertexAttribPointer(a,key==='c'?4:3,gl.FLOAT,false,0,0)")
template=template.replace("r:gl.getAttribLocation(program,'r')","r:gl.getAttribLocation(program,'r'),c:gl.getAttribLocation(program,'c')")
template=template.replace('draw(mesh,state.clay?[.72,.75,.71]:[.65882355,.45882353,.32941177],false,!state.clay,state.briefs)','draw(mesh,[1,1,1],false,!state.clay,false)')
template=template.replace("setMesh();requestAnimationFrame(loop);","compose();requestAnimationFrame(loop);")
logic='''
const outfit={upper:'upper_short',lower:'lower_jeans',head:'head_none',armor:'',pack:false,skin:0,colors:{upper:0,lower:0,head:0,armor:0,pack:1,shoe:0}};
const rgb=c=>[c.r,c.g,c.b],dark=[.075,.08,.075],hard=[.045,.05,.045];
function compose(){
 const defs=Object.fromEntries(body.items.map(i=>[i.id,i])),pal=Object.fromEntries(body.palette.items.map(i=>[i.id,i]));
 body.positions=[];body.faces=[];body.polygons=[];body.colors=[];body.flat=[];body.poses=Object.fromEntries(['reference','relaxed','tpose','bend'].map(p=>[p,[]]));body.normals=Object.fromEntries(Object.keys(body.poses).map(p=>[p,[]]));
 let hidden=new Set([...(defs[outfit.upper].regions||[]),...(defs[outfit.lower].regions||[]),9]);if(outfit.lower==='lower_cargo')hidden.add(8);if(outfit.head!=='head_none')hidden.add(1);
 function append(name,colors,skip=new Set()) {const part=body.parts[name];for(let g=0;g<part.groups.length;g++){if(skip.has(g))continue;const color=colors[g]||colors[0];for(const index of part.groups[g]){const k=index*3,v=body.positions.length/3;body.faces.push(v);body.positions.push(...part.positions.slice(k,k+3));body.colors.push(...color);body.flat.push(name==='Body05_MetricRegions'&&g!==1?1:0);for(const pose of Object.keys(body.poses)){body.poses[pose].push(...part.poses[pose].slice(k,k+3));body.normals[pose].push(...part.normals[pose].slice(k,k+3));}}}}
 const bodyColors=Array.from({length:10},(_,r)=>rgb(r===1?body.palette.hair[0]:body.palette.skin[outfit.skin]));append('Body05_MetricRegions',bodyColors,hidden);
 for(const slot of ['upper','lower','head','armor','pack']){const id=slot==='pack'?(outfit.pack?'torso_pack':''):outfit[slot];if(!id||!defs[id]?.mesh)continue;let mesh=defs[id].mesh;if(slot==='pack')mesh='Pack05_'+(['','torso_vest_light','torso_vest','torso_vest_heavy'].indexOf(outfit.armor));append(mesh,[rgb(pal[id].colors[outfit.colors[slot]%pal[id].colors.length]),dark,hard]);}
 append(defs[outfit.lower].footwear,[rgb(pal[outfit.lower].footwear[outfit.colors.shoe%pal[outfit.lower].footwear.length]),hard]);
 for(let i=0;i<body.faces.length;i+=3)body.polygons.push(body.faces.slice(i,i+3));
 const count=body.faces.length/3;$('#outfit-count').textContent=count.toLocaleString();$('#stats').textContent=`${count} 可见三角面 / 预算 6,000 · 22 骨骼 · Body05 衣装`;if(count>6000)throw Error('Outfit budget exceeded');setMesh();
}
for(const slot of ['upper','lower','head','armor'])$('#'+slot).onchange=e=>{outfit[slot]=e.target.value;outfit.colors[slot]=0;compose()};
$('#pack').onclick=()=>{outfit.pack=!outfit.pack;$('#pack').classList.toggle('active',outfit.pack);compose()};
for(const slot of ['upper','lower','head','armor','pack','shoe'])$('#'+slot+'-color').onclick=()=>{outfit.colors[slot]++;compose()};
$('#skin-color').onclick=()=>{outfit.skin=(outfit.skin+1)%body.palette.skin.length;compose()};
'''
template=template.replace('try{initialize()}',logic+'window.wardrobeStudy={outfit,compose};try{initialize()}')
from pixel_preview import upgrade
(OUT/'index.html').write_text(upgrade(template,ROOT).replace('__BODY_DATA__',json.dumps(data,separators=(',',':'))),encoding='utf-8')
print('Offline Body05 wardrobe preview generated.')
