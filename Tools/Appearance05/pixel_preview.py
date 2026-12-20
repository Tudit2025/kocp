"""Attach the authored neutral atlases to the offline geometry viewer."""
import base64
import json
import re

def upgrade(html, root):
    config=json.loads((root/'Tools/CharacterSurfaces/surfaces.json').read_text(encoding='utf8'))
    textures={k:base64.b64encode((root/f'Assets/Art/PixelMaterials/CharacterSurfaces/Textures/{k}.png').read_bytes()).decode() for k in ['PatternAtlas','NormalAtlas','ResponseAtlas','Body05_Anatomy']}
    html=html.replace('离线预览用于检查几何与配色；纹理和光照以 Unity 衣柜为准。','共享原始像素贴图；浏览器光照为近似预览，Unity 截图为实际效果。')
    html=html.replace('clay:true','clay:false').replace('<button id="clay" class="active">体块检查</button>','<button id="clay">体块检查</button>')
    html=html.replace('正交相机 · 平色 / 体块检查','像素织纹 / 分档光照')
    for slot,label in [('upper','上衣'),('lower','下装'),('head','头饰'),('armor','护具'),('pack','背包')]:
        html=html.replace(f'<button id="{slot}-color">{label}配色</button>',f'<button id="{slot}-color">{label}配色</button><button id="{slot}-surface">{label}面料</button>')
    html=html.replace("pack:false,skin:0,colors:","pack:false,skin:0,surfaces:{},colors:")
    html=html.replace('body.flat=[];', 'body.flat=[];body.restNormals=[];')
    html=html.replace('function append(name,colors,skip=new Set())', 'function append(name,colors,skip=new Set(),surface=0)')
    html=html.replace("body.flat.push(name==='Body05_MetricRegions'&&g!==1?1:0);", "body.flat.push(name==='Body05_MetricRegions'?(g===1?8:7):(g===0?surface:(name==='Shoes05'||name==='Boots05')?5:g===1?3:6));body.restNormals.push(...part.normals.reference.slice(k,k+3));")
    html=html.replace('dark,hard]);}',"dark,hard],new Set(),outfit.surfaces[slot]??(slot==='lower'?(id==='lower_jeans'?1:2):slot==='head'?(id==='head_helmet'?6:2):slot==='pack'||slot==='armor'?2:0));}")
    html=html.replace('footwear.length]),hard]);','footwear.length]),hard],new Set(),outfit.colors.shoe%3===2?5:4);')
    html=html.replace("outfit.colors[slot]=0;compose()", "outfit.colors[slot]=0;delete outfit.surfaces[slot];compose()")
    hook="""
for(const slot of ['upper','lower','head','armor','pack'])$('#'+slot+'-surface').onclick=()=>{const options=slot==='head'&&outfit.head==='head_helmet'?[6,2]:[0,1,2];const current=outfit.surfaces[slot]??(slot==='lower'?(outfit.lower==='lower_jeans'?1:2):slot==='upper'?0:slot==='head'&&outfit.head==='head_helmet'?6:2);outfit.surfaces[slot]=options[(options.indexOf(current)+1)%options.length];$('#'+slot+'-surface').textContent=({0:'帆布',1:'牛仔',2:'战术布',6:'金属'})[outfit.surfaces[slot]];compose()};
"""
    html=html.replace('window.wardrobeStudy={outfit,compose};',hook+'window.wardrobeStudy={outfit,compose};')
    html=html.replace('function buffers(p,n,r=p,c=null)', 'function buffers(p,n,r=p,c=null,rn=n)')
    html=html.replace('bc=gl.createBuffer();','bc=gl.createBuffer(),bnr=gl.createBuffer();')
    html=html.replace('return {p:bp,n:bn,r:br,c:bc,count:p.length/3}', 'gl.bindBuffer(gl.ARRAY_BUFFER,bnr);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(rn),gl.STATIC_DRAW);return {p:bp,n:bn,r:br,c:bc,rn:bnr,count:p.length/3}')
    html=html.replace('gl.deleteBuffer(b.c)', 'gl.deleteBuffer(b.c);gl.deleteBuffer(b.rn)')
    html=html.replace('mesh=buffers(pp,nn,rr,cc)', 'mesh=buffers(pp,nn,rr,cc,body.restNormals)')
    html=html.replace('attribute vec4 c;varying vec4 tint;', 'attribute vec4 c;attribute vec3 rn;varying vec3 restNormal;varying vec4 tint;')
    html=html.replace('normal=n;tint=c;', 'normal=n;tint=c;restNormal=rn;')
    html=html.replace("c:gl.getAttribLocation(program,'c')", "c:gl.getAttribLocation(program,'c'),rn:gl.getAttribLocation(program,'rn')")
    html=html.replace("draw(mesh,[1,1,1],false,!state.clay,false)","draw(mesh,[1,1,1],false,false,state.clay)")
    lookup=''
    for i,p in enumerate(config['profiles']):
        a=[p[k] for k in ['tileMetres','normalStrength','patternStrength','roughness']]
        b=[p[k] for k in ['metallic','specular','roughnessVariation']]+[int(p['anatomy'])]
        lookup+=f'if(layer=={i}.){{a=vec4({",".join(str(float(v)) for v in a)});b=vec4({",".join(str(float(v)) for v in b)});}}'
    fs='''precision highp float;varying vec4 tint;varying vec3 point;varying vec3 normal;varying vec3 restNormal;
uniform vec3 color;uniform vec3 eye;uniform vec3 keyLight;uniform vec3 fillLight;uniform bool unlit;uniform bool briefs;
uniform sampler2D PatternAtlas,NormalAtlas,ResponseAtlas,Body05_Anatomy;
vec2 tile(vec2 uv,float layer){vec2 p=floor(fract(uv)*32.)+.5;return vec2(p.x/32.,(p.y+layer*32.)/512.);}
void main(){if(unlit){gl_FragColor=vec4(color,1.);return;}float layer=floor(tint.a+.5);vec4 a=vec4(.5,.1,.2,.8),b=vec4(0.,.2,.1,0.);LOOKUP
vec3 n=normalize(normal),rn=normalize(restNormal),blend=pow(abs(rn),vec3(4.));blend/=max(dot(blend,vec3(1.)),.001);
vec3 p=point/a.x;vec2 tx=tile(p.zy,layer),ty=tile(p.xz,layer),tz=tile(p.xy,layer);
float pattern=texture2D(PatternAtlas,tx).r*blend.x+texture2D(PatternAtlas,ty).r*blend.y+texture2D(PatternAtlas,tz).r*blend.z;
vec3 response=texture2D(ResponseAtlas,tx).rgb*blend.x+texture2D(ResponseAtlas,ty).rgb*blend.y+texture2D(ResponseAtlas,tz).rgb*blend.z;
vec3 nx=texture2D(NormalAtlas,tx).rgb*2.-1.,ny=texture2D(NormalAtlas,ty).rgb*2.-1.,nz=texture2D(NormalAtlas,tz).rgb*2.-1.;
vec3 detail=vec3(nx.z,nx.y,nx.x)*blend.x+vec3(ny.x,ny.z,ny.y)*blend.y+nz*blend.z;
n=normalize(n+a.y*(detail-dot(detail,n)*n));
vec3 albedo=pow(tint.rgb,vec3(2.2))*mix(1.,pattern*2.,a.z);if(b.w>.5){vec2 uv=vec2((point.x+1.)/2.,point.y/4.+(rn.z<0.?.5:0.));albedo*=mix(1.,texture2D(Body05_Anatomy,uv).r*1.16,clamp(abs(rn.z)*2.,0.,1.));}
float dither=fract(dot(mod(floor(point.xy*128.),4.),vec2(.25,.6875)))-.5;
float diffuse=floor(clamp(dot(n,keyLight)+dither*.16/6.,0.,1.)*6.)/6.;float rough=clamp(a.w+(response.r-.5)*b.z,.12,1.);
float spec=pow(max(0.,dot(n,normalize(eye+keyLight))),mix(96.,7.,rough))*b.y*response.b;spec=max(0.,floor(spec*8.+dither*.25)/8.);
vec3 result=albedo*(vec3(.16,.18,.21)+vec3(1.05)*(.18+.82*diffuse))*mix(vec3(.48,.52,.62),vec3(1.),diffuse)*(1.-b.x*.55)+spec*mix(vec3(.65,.67,.7),albedo,b.x);
if(briefs)result=vec3(.4,.43,.4)*(.3+.7*diffuse);
result=pow(max(result,vec3(0.)),vec3(1./2.2));result=floor(result*32.+dither*.16+.5)/32.;gl_FragColor=vec4(result,1.);}'''.replace('LOOKUP',lookup)
    html=re.sub(r'const fs=`.*?`;',lambda _: 'const fs=`'+fs+'`;',html,flags=re.S)
    initialization='''Object.keys(pixelTextures).forEach((name,i)=>{gl.activeTexture(gl.TEXTURE0+i);gl.bindTexture(gl.TEXTURE_2D,pixelTextures[name]);gl.uniform1i(gl.getUniformLocation(program,name),i)});'''
    html=html.replace('let p=[],n=[];for(let i=0;i<80;i++)',initialization+'let p=[],n=[];for(let i=0;i<80;i++)')
    load='''const pixelTextures={};const pixelSources=TEXTURES;
Promise.all(Object.entries(pixelSources).map(([name,base64])=>new Promise((resolve,reject)=>{const image=new Image();image.onload=()=>{const t=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,t);gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,true);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGB,gl.RGB,gl.UNSIGNED_BYTE,image);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.NEAREST);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.NEAREST);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.REPEAT);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.REPEAT);pixelTextures[name]=t;resolve()};image.onerror=reject;image.src='data:image/png;base64,'+base64}))).then(()=>{try{initialize()}catch(e){$('#error').style.display='block';$('#error').textContent=e.message;console.error(e)}}).catch(e=>{console.error(e);$('#error').textContent='像素贴图加载失败';$('#error').style.display='block'});'''.replace('TEXTURES',json.dumps(textures))
    html=re.sub(r"try\{initialize\(\)\}catch\(e\)\{\$\('#error'\).*?console.error\(e\)\}",lambda _:load,html,flags=re.S)
    return html
