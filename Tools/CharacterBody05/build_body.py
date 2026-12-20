"""Build an anatomically based adult body from pinned CC0 MakeHuman asset data.

No MakeHuman application code is imported. Source helpers are excluded from the
body mesh, while their landmark positions locate the original skeleton.
"""
from pathlib import Path
from collections import defaultdict, Counter
import hashlib
import json
import struct
import numpy as np
from stylize import project_rig, reduce_surface, metric_surface, refine_feet, BUDGET

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SOURCE = HERE / 'Sources/MakeHuman'
ART = ROOT / 'Assets/Art/Characters/Body05'
OUTPUT = ROOT / 'output/character-body05'


def read_source():
    manifest = json.loads((SOURCE/'manifest.json').read_text(encoding='utf-8'))
    for item in manifest['files']:
        assert hashlib.sha256((SOURCE/item['path']).read_bytes()).hexdigest() == item['sha256'], item['path']
    positions, uv, groups = [], [], defaultdict(list)
    group = ''
    for line in (SOURCE/'base.obj').read_text(encoding='utf-8').splitlines():
        s = line.split()
        if not s: continue
        if s[0] == 'v': positions.append([float(v) for v in s[1:4]])
        elif s[0] == 'vt': uv.append([float(v) for v in s[1:3]])
        elif s[0] == 'g': group = s[1]
        elif s[0] == 'f': groups[group].append([tuple(int(v)-1 for v in corner.split('/')[:2]) for corner in s[1:]])
    positions = np.asarray(positions, float)
    # Adult male, average mass and moderate athletic development. Shape targets
    # are displacements from the same hm08 basis and sum in that common space.
    recipe = [('caucasian-male-young.target', 1.0),
              ('universal-male-young-averagemuscle-averageweight.target', .65),
              ('universal-male-young-maxmuscle-averageweight.target', .35)]
    for name, factor in recipe:
        for line in (SOURCE/name).read_text(encoding='utf-8').splitlines():
            s=line.split()
            if not s or s[0].startswith('#'): continue
            positions[int(s[0])] += np.asarray(s[1:4], float)*factor
    body_indices = sorted({v for face in groups['body'] for v,t in face})
    bottom = positions[body_indices,1].min()
    scale = 1.8/np.ptp(positions[body_indices,1])
    positions[:,1] -= bottom
    positions *= scale
    return positions, np.asarray(uv), groups, recipe, manifest


def triangle_faces(quads):
    return np.asarray([[q[0],q[i],q[i+1]] for q in quads for i in range(1,len(q)-1)], int)


def vertex_normals(p,f):
    n=np.zeros_like(p)
    face=np.cross(p[f[:,1]]-p[f[:,0]],p[f[:,2]]-p[f[:,0]])
    for i in range(3): np.add.at(n,f[:,i],face)
    return n/np.maximum(np.linalg.norm(n,axis=1)[:,None],1e-12)


def skeleton(all_positions):
    data=json.loads((SOURCE/'default.mhskel').read_text(encoding='utf-8'))
    definitions=data['bones']; bones=[]
    def add(name):
        if any(b['name']==name for b in bones): return
        b=definitions[name]
        if b['parent']: add(b['parent'])
        head=all_positions[data['joints'][b['head']]].mean(axis=0)
        tail=all_positions[data['joints'][b['tail']]].mean(axis=0)
        bones.append(dict(name=name,parent=b['parent'] or '',position=head,tail=tail))
    for name in definitions: add(name)
    names={b['name']:i for i,b in enumerate(bones)}
    raw=json.loads((SOURCE/'default_weights.mhw').read_text(encoding='utf-8'))['weights']
    weights=[{} for _ in all_positions]
    for name, pairs in raw.items():
        for vertex,weight in pairs: weights[vertex][names[name]]=weight
    joints=np.zeros((len(all_positions),4),dtype=np.uint16)
    values=np.zeros((len(all_positions),4),dtype=np.float32)
    for i,w in enumerate(weights):
        pairs=sorted(w.items(),key=lambda p:-p[1])[:4]
        if not pairs: pairs=[(names['root'],1.)]
        total=sum(v for k,v in pairs)
        for j,(bone,weight) in enumerate(pairs): joints[i,j]=bone; values[i,j]=weight/total
    return bones,joints,values


def skin_pose(p,joints,weights,bones,rotations):
    world={}; transforms=[]
    for b in bones:
        pos=b['position']; parent=next((q for q in bones if q['name']==b['parent']),None)
        x,y,z=np.radians(rotations.get(b['name'],[0,0,0]))
        rx=np.array([[1,0,0],[0,np.cos(x),-np.sin(x)],[0,np.sin(x),np.cos(x)]])
        ry=np.array([[np.cos(y),0,np.sin(y)],[0,1,0],[-np.sin(y),0,np.cos(y)]])
        rz=np.array([[np.cos(z),-np.sin(z),0],[np.sin(z),np.cos(z),0],[0,0,1]])
        local=np.eye(4);local[:3,:3]=rz@ry@rx
        local[:3,3]=pos-(parent['position'] if parent else 0)
        world[b['name']]=world.get(b['parent'],np.eye(4))@local
        inv=np.eye(4);inv[:3,3]=-pos
        transforms.append(world[b['name']]@inv)
    mats=np.asarray(transforms); h=np.column_stack([p,np.ones(len(p))])
    result=np.zeros_like(p)
    for k in range(4): result+=np.einsum('nij,nj->ni',mats[joints[:,k]],h)[:,:3]*weights[:,k,None]
    return result


def align(a,b):
    a=a/np.linalg.norm(a);b=b/np.linalg.norm(b)
    v=np.cross(a,b);c=float(a@b)
    if c>.99999999:return np.eye(3)
    assert c>-.999999,'Opposite-vector rotation requires an explicit axis'
    k=np.array([[0,-v[2],v[1]],[v[2],0,-v[0]],[-v[1],v[0],0]])
    return np.eye(3)+k+k@k/(1+c)


def calibrate_pose(p,joints,weights,bones,arm_angle=35):
    """Rebind to a straight-arm A pose and balanced, parallel-foot stance."""
    byname={b['name']:b for b in bones}; world={}; mats=[];new_bones=[]
    for bone in bones:
        name=bone['name'];parent=byname.get(bone['parent'])
        parent_world=world.get(bone['parent'],np.eye(4));pr=parent_world[:3,:3]
        rotation=np.eye(3)
        sign=1 if name.endswith('.L') else -1
        next_name=None; target=None
        if name.startswith('upperarm01.'):
            next_name='lowerarm01.'+name[-1];a=np.radians(arm_angle)
            target=np.array([sign*np.cos(a),-np.sin(a),0.])
        elif name.startswith('lowerarm01.'):
            next_name='wrist.'+name[-1];a=np.radians(arm_angle+3)
            target=np.array([sign*np.cos(a),-np.sin(a),.025])
        elif name.startswith('upperleg01.'):
            next_name='lowerleg01.'+name[-1];target=np.array([0.,-1.,.035])
        elif name.startswith('lowerleg01.'):
            next_name='foot.'+name[-1];target=np.array([0.,-1.,-.025])
        if next_name:
            current=pr@(byname[next_name]['position']-bone['position'])
            rotation=pr.T@align(current,target)@pr
        elif name.startswith('foot.'):
            rotation=pr.T
        local=np.eye(4);local[:3,:3]=rotation
        local[:3,3]=bone['position']-(parent['position'] if parent else 0)
        world[name]=parent_world@local
        inv=np.eye(4);inv[:3,3]=-bone['position'];mat=world[name]@inv;mats.append(mat)
        new_bones.append(dict(bone,position=world[name][:3,3],tail=(mat@np.append(bone['tail'],1))[:3]))
    mats=np.asarray(mats);h=np.column_stack([p,np.ones(len(p))]);result=np.zeros_like(p)
    for k in range(4):result+=np.einsum('nij,nj->ni',mats[joints[:,k]],h)[:,:3]*weights[:,k,None]
    return result,new_bones


def export_glb(path, p, n, uv, faces, joints, weights, bones):
    blob=bytearray();views=[];accessors=[]
    def access(data,component,kind,target=None):
        a=np.ascontiguousarray(data)
        while len(blob)%4:blob.append(0)
        offset=len(blob);blob.extend(a.tobytes());view=dict(buffer=0,byteOffset=offset,byteLength=a.nbytes)
        if target:view['target']=target
        vi=len(views);views.append(view)
        acc=dict(bufferView=vi,componentType=component,count=len(a),type=kind)
        if kind=='VEC3':acc.update(min=a.min(axis=0).astype(float).tolist(),max=a.max(axis=0).astype(float).tolist())
        accessors.append(acc);return len(accessors)-1
    pos=access(p.astype('<f4'),5126,'VEC3',34962)
    normal=access(n.astype('<f4'),5126,'VEC3',34962)
    tex=access(uv.astype('<f4'),5126,'VEC2',34962)
    joint=access(joints.astype('<u2'),5123,'VEC4',34962)
    weight=access(weights.astype('<f4'),5126,'VEC4',34962)
    index=access(faces.reshape(-1).astype('<u4'),5125,'SCALAR',34963)
    inverse=[]
    for b in bones:
        m=np.eye(4);m[:3,3]=-b['position'];inverse.append(m.T.reshape(16))
    ibm=access(np.asarray(inverse,dtype='<f4'),5126,'MAT4')
    names={b['name']:i+1 for i,b in enumerate(bones)}
    nodes=[dict(name='Body05',children=[])]
    for b in bones:
        parent=next((q for q in bones if q['name']==b['parent']),None)
        nodes.append(dict(name=b['name'],translation=(b['position']-(parent['position'] if parent else 0)).tolist(),children=[]))
    for b in bones:nodes[names.get(b['parent'],0)]['children'].append(names[b['name']])
    nodes[0]['children'].append(len(nodes));nodes.append(dict(name='BodySurface',mesh=0,skin=0))
    for node in nodes:
        if node.get('children')==[]:node.pop('children')
    doc=dict(asset=dict(version='2.0',generator='KOCP Body05; MakeHuman CC0 source data'),scene=0,
        scenes=[dict(nodes=[0])],nodes=nodes,buffers=[dict(byteLength=len(blob))],bufferViews=views,accessors=accessors,
        extensionsUsed=['KHR_materials_unlit'],
        materials=[dict(name='M_Skin_Medium',extensions={'KHR_materials_unlit':{}},pbrMetallicRoughness=dict(baseColorFactor=[.65882355,.45882353,.32941177,1],metallicFactor=0,roughnessFactor=1))],
        meshes=[dict(name='Body05',primitives=[dict(attributes=dict(POSITION=pos,NORMAL=normal,TEXCOORD_0=tex,JOINTS_0=joint,WEIGHTS_0=weight),indices=index,material=0)])],
        skins=[dict(name='KOCP_22BoneRig',inverseBindMatrices=ibm,joints=list(range(1,len(bones)+1)),skeleton=names['Root'])])
    js=json.dumps(doc,separators=(',',':')).encode('utf-8');js+=b' ' *((-len(js))%4)
    blob.extend(b'\0'*((-len(blob))%4))
    path.write_bytes(struct.pack('<III',0x46546c67,2,12+8+len(js)+8+len(blob))+struct.pack('<II',len(js),0x4e4f534a)+js+struct.pack('<II',len(blob),0x004e4942)+blob)


def main():
    all_p,uv,groups,recipe,manifest=read_source()
    bones,all_joints,all_weights=skeleton(all_p)
    all_p,bones=calibrate_pose(all_p,all_joints,all_weights,bones)
    face_pairs=groups['body']
    used=sorted({v for q in face_pairs for v,t in q});mapping={v:i for i,v in enumerate(used)}
    bottom=all_p[used,1].min();scale=1.8/np.ptp(all_p[used,1])
    all_p[:,1]-=bottom;all_p*=scale
    for b in bones:
        b['position']=(b['position']-[0,bottom,0])*scale
        b['tail']=(b['tail']-[0,bottom,0])*scale
    sourcep=all_p[used];sourcef=triangle_faces([[mapping[v] for v,t in q] for q in face_pairs])
    source_bones=bones
    bones,dense=project_rig(bones,all_joints[used],all_weights[used])
    p,f,joints,weights,reduction=reduce_surface(sourcep,sourcef,dense,bones,vertex_normals(sourcep,sourcef),[mapping[787]])
    p=refine_feet(p,bones)
    # The toes follow the revised ball of the foot; ankle and leg pivots stay fixed.
    for b in bones:
        if b['name'].startswith('Toes_'):
            b['position'],b['tail']=refine_feet(np.array([b['position'],b['tail']]),bones)
    normals=vertex_normals(p,f)
    renderp,rendern,renderuv,renderf,renderj,renderw=metric_surface(p,normals,f,joints,weights)
    ART.mkdir(parents=True,exist_ok=True);OUTPUT.mkdir(parents=True,exist_ok=True)
    lines=['# Body05; metres, Y up, Z forward; MakeHuman CC0-derived adult body.','o Body05','s 1']
    lines+=['v %.7f %.7f %.7f'%tuple(v) for v in p]
    lines+=['vt %.7f %.7f'%tuple(v) for v in renderuv]
    lines+=['vn %.7f %.7f %.7f'%tuple(v) for v in normals]
    for fi,q in enumerate(f):lines.append('f '+' '.join(f'{v+1}/{fi*3+k+1}/{v+1}' for k,v in enumerate(q)))
    (ART/'Body05.obj').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    export_glb(ART/'Body05.glb',renderp,rendern,renderuv,renderf,renderj,renderw,bones)
    poses={'reference':{},'relaxed':{'UpperArm_L':[0,0,-43],'UpperArm_R':[0,0,43]},
           'tpose':{'UpperArm_L':[0,0,35],'UpperArm_R':[0,0,-35]},
           'bend':{'UpperArm_L':[0,0,-25],'UpperArm_R':[0,0,25],
                   'LowerArm_L':[0,-85,0],'LowerArm_R':[0,85,0],
                   'UpperLeg_L':[-40,0,0],'UpperLeg_R':[-40,0,0],
                   'LowerLeg_L':[80,0,0],'LowerLeg_R':[80,0,0]}}
    posed={name:skin_pose(p,joints,weights,bones,angles) for name,angles in poses.items()}
    byname={b['name']:b for b in source_bones}
    chin=float(all_p[787,1])  # hm08 median underside-of-chin landmark, not a neck joint.
    head_height=1.8-chin
    # Detailed circumferences are source landmarks; locked chin/height are exact on the low mesh.
    relaxed=skin_pose(sourcep,all_joints[used],all_weights[used],source_bones,
                      {'upperarm01.L':[0,0,-43],'upperarm01.R':[0,0,43]})
    shoulder_band=relaxed[(relaxed[:,1]>1.42)&(relaxed[:,1]<1.48)]
    pelvis_band=sourcep[(abs(sourcep[:,1]-.96)<.008)&(abs(sourcep[:,0])<.25)]
    crotch=sourcep[(abs(sourcep[:,0])<.008)&(sourcep[:,1]>.70)&(sourcep[:,1]<1.03)]
    foot=p[(p[:,0]>0)&(p[:,1]<.13)]
    measurements=dict(height=1.8,headHeight=head_height,headRatio=1.8/head_height,
        chinHeight=chin,shoulderEnvelopeWidth=float(np.ptp(shoulder_band[:,0])),
        shoulderJointWidth=float(byname['upperarm01.L']['position'][0]-byname['upperarm01.R']['position'][0]),
        pelvisEnvelopeWidth=float(np.ptp(pelvis_band[:,0])),crotchHeight=float(crotch[:,1].min()),
        hipJointHeight=float(byname['upperleg01.L']['position'][1]),kneeJointHeight=float(byname['lowerleg01.L']['position'][1]),
        ankleJointHeight=float(byname['foot.L']['position'][1]),footLength=float(np.ptp(foot[:,2])),footWidth=float(np.ptp(foot[:,0])),
        tposeArmSpan=float(np.ptp(posed['tpose'][:,0])))
    edges=Counter(tuple(sorted((int(a),int(b)))) for q in f for a,b in zip(q,np.roll(q,-1)))
    area=np.linalg.norm(np.cross(p[f[:,1]]-p[f[:,0]],p[f[:,2]]-p[f[:,0]]),axis=1)/2
    assert np.isfinite(p).all() and np.isfinite(normals).all()
    assert float(area.min())>1e-12
    assert np.max(abs(weights.sum(axis=1)-1))<1e-6 and np.max(np.count_nonzero(weights,axis=1))<=3
    assert all(count==2 for count in edges.values()),'Body contains boundary/nonmanifold edges'
    assert len(p)-len(edges)+len(f)==2 and len(f)<=BUDGET and len(bones)==22
    for v in posed.values():assert np.isfinite(v).all()
    data=dict(positions=p.round(6).ravel().tolist(),faces=f.ravel().tolist(),polygons=f.tolist(),
              poses={k:v.round(6).ravel().tolist() for k,v in posed.items()},
              bones=[dict(b,position=b['position'].round(6).tolist(),tail=b['tail'].round(6).tolist()) for b in bones],measurements=measurements)
    (OUTPUT/'body-data.json').write_text(json.dumps(data,separators=(',',':')),encoding='utf-8')
    stats=dict(heightMetres=float(np.ptp(p[:,1])),triangles=len(f),triangleBudget=BUDGET,vertices=len(p),renderVertices=len(renderp),bones=len(bones),recipe=recipe,
        sourceRevision=manifest['revision'],license='CC0-1.0',bodyBounds=dict(min=p.min(axis=0).tolist(),max=p.max(axis=0).tolist()),
        measurements=measurements,boundaryEdges=0,nonmanifoldEdges=0,minTriangleArea=float(area.min()),maxInfluences=3,
        reduction=reduction,reductionPercent=100*(1-len(f)/len(sourcef)),metricUv=True,material='KOCP/Character Pixel Surface (Unity); unlit geometry-preview material (GLB)')
    (OUTPUT/'report.json').write_text(json.dumps(stats,indent=2)+'\n',encoding='utf-8')
    vec=lambda v:dict(zip('xyz',map(float,v)))
    unity=dict(name='Body05',positions=[vec(v) for v in renderp],normals=[vec(v) for v in rendern],
        uv=[dict(x=float(v[0]),y=float(v[1])) for v in renderuv],triangles=renderf.ravel().tolist(),
        skin=[dict(indices=list(map(int,j)),weights=list(map(float,w))) for j,w in zip(renderj,renderw)],
        bones=[dict(name=b['name'],parent=b['parent'],human=b['human'],position=vec(b['position'])) for b in bones])
    (HERE/'body.json').write_text(json.dumps(unity,separators=(',',':')),encoding='utf-8')
    print(json.dumps(stats,indent=2))
    template=HERE/'preview.html'
    if template.exists():(OUTPUT/'index.html').write_text(template.read_text(encoding='utf-8').replace('__BODY_DATA__',json.dumps(data,separators=(',',':'))),encoding='utf-8')


if __name__=='__main__':main()
