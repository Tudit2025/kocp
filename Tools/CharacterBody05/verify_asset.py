"""Independently read the exported GLB/OBJ and validate their serialized geometry."""
from pathlib import Path
import json
import struct
import numpy as np
from collections import Counter

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Assets/Art/Characters/Body05'
OUTPUT=ROOT/'output/character-body05'
raw=(ART/'Body05.glb').read_bytes()
magic,version,total=struct.unpack_from('<III',raw)
assert (magic,version,total)==(0x46546c67,2,len(raw))
length,kind=struct.unpack_from('<II',raw,12)
assert kind==0x4e4f534a and length%4==0
doc=json.loads(raw[20:20+length])
offset=20+length
blen,bkind=struct.unpack_from('<II',raw,offset)
assert bkind==0x004e4942 and offset+8+blen==len(raw)
blob=raw[offset+8:]


def accessor(index):
    a=doc['accessors'][index];v=doc['bufferViews'][a['bufferView']]
    dtype={5126:'<f4',5125:'<u4',5123:'<u2'}[a['componentType']]
    width={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']]
    start=v.get('byteOffset',0)+a.get('byteOffset',0)
    size=np.dtype(dtype).itemsize*a['count']*width
    assert start%4==0 and size<=v['byteLength'] and start+size<=len(blob)
    data=np.frombuffer(blob,dtype=dtype,count=a['count']*width,offset=start).reshape(a['count'],width)
    assert np.isfinite(data).all()
    return data


primitive=doc['meshes'][0]['primitives'][0];attrs=primitive['attributes']
p=accessor(attrs['POSITION']);n=accessor(attrs['NORMAL']);uv=accessor(attrs['TEXCOORD_0'])
j=accessor(attrs['JOINTS_0']);w=accessor(attrs['WEIGHTS_0']);f=accessor(primitive['indices']).reshape(-1,3)
assert 3000<=len(f)<=3600 and len(p)==len(f)*3 and int(f.max())<len(p)
assert np.max(abs(np.linalg.norm(n,axis=1)-1))<1e-5
assert np.max(abs(w.sum(axis=1)-1))<1e-6 and np.min(w)>=0
assert np.max(np.count_nonzero(w,axis=1))<=3 and np.all(w[:,3]==0)
assert len(doc['materials'])==1 and 'KHR_materials_unlit' in doc['materials'][0]['extensions']
for a,b in [(0,1),(1,2),(2,0)]:
    assert np.max(abs(np.linalg.norm(p[f[:,a]]-p[f[:,b]],axis=1)-np.linalg.norm(uv[f[:,a]]-uv[f[:,b]],axis=1)))<1e-6
skin=doc['skins'][0];inverse=accessor(skin['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1)
assert len(inverse)==len(skin['joints'])==22 and j.max()<22
world={}


def traverse(index,parent):
    node=doc['nodes'][index]
    local=np.eye(4);local[:3,3]=node.get('translation',[0,0,0])
    world[index]=parent@local
    for child in node.get('children',[]):traverse(child,world[index])


for root in doc['scenes'][doc['scene']]['nodes']:traverse(root,np.eye(4))
matrices=np.asarray([world[index]@inverse[i] for i,index in enumerate(skin['joints'])])
matrix_error=float(abs(matrices-np.eye(4)).max())
assert matrix_error<1e-6
h=np.column_stack([p,np.ones(len(p))]);skinned=np.zeros_like(p,dtype=float)
for k in range(4):skinned+=np.einsum('nij,nj->ni',matrices[j[:,k]],h)[:,:3]*w[:,k,None]
skin_error=float(np.linalg.norm(skinned-p,axis=1).max())
assert skin_error<1e-6
vertices=[];faces=[]
for line in (ART/'Body05.obj').read_text(encoding='utf-8').splitlines():
    if line.startswith('v '):vertices.append(list(map(float,line.split()[1:])))
    elif line.startswith('f '):faces.append(line.split()[1:])
assert len(faces)==len(f) and all(len(face)==3 for face in faces)
vertices=np.asarray(vertices);assert abs(np.ptp(vertices[:,1])-1.8)<1e-6
for face in faces:
    for entry in face:assert 1<=int(entry.split('/')[0])<=len(vertices)
objf=np.array([[int(v.split('/')[0])-1 for v in face] for face in faces])
edges=Counter(tuple(sorted((int(a),int(b)))) for face in objf for a,b in zip(face,np.roll(face,-1)))
assert all(count==2 for count in edges.values()) and len(vertices)-len(edges)+len(objf)==2
assert np.max(abs(vertices[objf]-p[f]))<1e-6
positions={tuple(v) for v in vertices}
assert all(tuple(v*[-1,1,1]) in positions for v in vertices)
assert np.min(np.linalg.norm(np.cross(vertices[objf[:,1]]-vertices[objf[:,0]],vertices[objf[:,2]]-vertices[objf[:,0]]),axis=1))>1e-9
report=dict(glbHeaderValid=True,glbRenderVertices=len(p),glbTriangles=len(f),rigNodes=22,maxInfluences=3,metricUv=True,symmetric=True,closedManifold=True,
            inverseBindMaxError=matrix_error,restSkinMaxError=skin_error,
            objTriangles=len(faces),objVertices=len(vertices),heightMetres=float(np.ptp(vertices[:,1])))
(OUTPUT/'export-report.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
print(json.dumps(report,indent=2))
