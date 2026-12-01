"""Original continuous adult mannequin, metres / Y up / Z forward.

Reference images guide volumes; all vertices and topology are authored here.
No downloaded mesh, texture, Blender installation or runtime generator is needed.
"""
from pathlib import Path
from collections import defaultdict, deque
import importlib.util
import json
import math
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'Assets/Art/Characters/Prototype03'
PREVIEW = HERE / 'Preview'

def module(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m

old = module('prototype02', ROOT / 'Tools/CharacterPrototype02/build_prototype.py')
g = old.g
g.V, g.F, g.REGIONS, g.BONES = [], [], [], []
HEIGHT, CHIN, ARM = 1.8, 1.56, 1.465
BUDGET = 3600
ANGLES = np.radians([0, 12, 24, 38, 54, 72, 90, 108, 126, 142, 156, 168,
                     180, 192, 204, 218, 234, 252, 270, 288, 306, 322, 336, 348])

def gauss(x, center, width):
    return math.exp(-((x-center)/width)**2)

def ring(y, rx, front, back, region, cz=0):
    result=[]
    for t in ANGLES:
        x = rx * math.sin(t)
        c = math.cos(t)
        z = cz + (front if c >= 0 else back) * c
        if region == 'torso':
            if c > 0:
                # Pectoral masses, soft sternum valley, costal arch and abdominal taper.
                z += .016*gauss(abs(x), .09, .065)*gauss(y, 1.37, .07)*c
                z -= .006*gauss(x, 0, .023)*gauss(y, 1.38, .09)
                z += .005*gauss(abs(x), .047, .032)*gauss(y, 1.18, .12)*c
                z -= .004*gauss(x, 0, .019)*gauss(y, 1.085, .025)
            else:
                z -= .016*gauss(abs(x), .085, .06)*gauss(y, .94, .085)*(-c)
                z += .006*gauss(x, 0, .022)*gauss(y, 1.23, .24)*(-c)
        elif region == 'head' and c > 1e-6:
            # Nose bridge/tip, brow, eye sockets, cheekbones, lips and chin.
            z += .026*gauss(x, 0, .018)*gauss(y, 1.662, .023)
            z += .013*gauss(x, 0, .013)*gauss(y, 1.692, .029)
            z -= .013*gauss(abs(x), .036, .016)*gauss(y, 1.682, .010)
            z += .007*gauss(abs(x), .035, .024)*gauss(y, 1.703, .010)
            z += .005*gauss(abs(x), .048, .024)*gauss(y, 1.654, .018)
            z += .006*gauss(x, 0, .028)*gauss(y, 1.622, .006)
            z -= .003*gauss(x, 0, .030)*gauss(y, 1.616, .004)
            z += .005*gauss(x, 0, .026)*gauss(y, 1.609, .006)
        result.append(g.vertex((x,y,z),region))
    return result

def build_geometry():
    rows=[(.90,.170,.093,.104,-.006),(.955,.169,.106,.119,-.008),
          (1.015,.153,.109,.110,-.006),(1.075,.140,.107,.090,0),
          (1.14,.132,.104,.086,.005),(1.205,.146,.108,.090,.003),
          (1.27,.168,.114,.099,0),(1.325,.181,.118,.105,0),
          (1.375,.186,.119,.107,0),(1.44,.181,.104,.098,-.002),
          (1.495,.163,.077,.077,-.006)]
    body=[ring(y,w,f,b,'torso',z) for y,w,f,b,z in rows]
    for i in range(len(body)-1):
        for j in range(24):
            if i in (8,9) and j in (*range(4,8),*range(16,20)): continue
            k=(j+1)%24
            g.quad(body[i][j],body[i][k],body[i+1][k],body[i+1][j])
    last=body[-1]
    for y,w,f,b,z in [(1.516,.085,.063,.064,-.007),(1.536,.053,.054,.058,-.010),
                       (1.549,.048,.049,.056,-.012)]:
        cur=ring(y,w,f,b,'neck',z);g.bridge(last,cur);last=cur
    heads=[]
    for i,(y,w,f,b,z) in enumerate([
        (1.56,.042,.064,.052,.006),(1.58,.055,.070,.065,.006),
        (1.605,.067,.078,.074,.004),(1.616,.069,.079,.079,.002),
        (1.625,.071,.078,.084,0),(1.649,.076,.081,.092,-.002),
        (1.665,.077,.082,.097,-.003),(1.684,.078,.084,.101,-.004),
        (1.703,.078,.086,.102,-.006),(1.731,.077,.086,.100,-.008),
        (1.758,.068,.078,.088,-.009),(1.781,.048,.057,.065,-.009),
        (1.795,.022,.028,.032,-.009)]):
        cur=ring(y,w,f,b,'head',z)
        for j in range(24):
            if i in (6,7) and j in (6,17): continue
            k=(j+1)%24
            g.quad(last[j],last[k],cur[k],cur[j])
        heads.append(cur);last=cur
    top=g.vertex((0,HEIGHT,-.009),'head')
    for j in range(24): g.F.append((last[j],last[(j+1)%24],top))
    # Connected ear rims; the root spans two facial rings.
    for sign,j in [(1,6),(-1,17)]:
        k=j+1
        last=[heads[5][j],heads[5][k],heads[6][k],heads[7][k],heads[7][j],heads[6][j]]
        for extent,scale in [(.092,.88),(.096,.65),(.090,.42)]:
            cur=[]
            for vi in [heads[5][j],heads[5][k],heads[6][k],heads[7][k],heads[7][j],heads[6][j]]:
                x,y,z=g.V[vi]
                cur.append(g.vertex((sign*extent,1.665+(y-1.665)*scale,-.021+(z+.021)*scale),'head'))
            g.bridge(last,cur);last=cur
        g.cap(last)
    crotch=g.vertex((0,.865,.004),'torso')
    for sign,side in [(1,'L'),(-1,'R')]:
        js=list(range(4,9)) if sign==1 else list(range(20,15,-1))
        last=[body[8][j] for j in js]+[body[9][js[-1]]]+[body[10][j] for j in reversed(js)]+[body[9][js[0]]]
        arms=[]
        for row,(x,ry,rz,cy,cz) in enumerate([
            (.205,.060,.062,ARM,0),(.245,.066,.065,ARM,0),(.295,.064,.060,ARM,-.001),
            (.36,.062,.054,ARM,-.002),(.43,.048,.044,ARM,-.002),
            (.475,.039,.040,ARM,0),(.50,.038,.038,ARM,.003),(.525,.043,.043,ARM,.003),
            (.575,.051,.048,ARM,.001),(.64,.043,.041,ARM,0),
            (.705,.029,.032,ARM,0),(.755,.023,.029,ARM,0),(.800,.023,.043,ARM,0)]):
            cur=[]
            for j in range(12):
                t=math.radians(-30-30*j)
                cur.append(g.vertex((sign*x,cy+ry*math.sin(t),cz+rz*math.cos(t)),'arm_'+side))
            for j in range(12):
                if row==12 and j in (10,11): continue
                k=(j+1)%12;g.quad(last[j],last[k],cur[k],cur[j])
            arms.append(cur);last=cur
        # Palm ends in a strip with shared web vertices and four connected fingers.
        outline=[(-1,.04),(-1,.02),(-1,0),(-1,-.02),(-1,-.04),(0,-.043),
                 (1,-.04),(1,-.02),(1,0),(1,.02),(1,.04),(0,.043)]
        palm=[g.vertex((sign*.838,ARM+yy*.018,zz),'hand_'+side) for yy,zz in outline]
        g.bridge(last,palm)
        roots=[[palm[4],palm[3],palm[7],palm[6],palm[5]],
               [palm[3],palm[2],palm[8],palm[7]],
               [palm[2],palm[1],palm[9],palm[8]],
               [palm[1],palm[0],palm[11],palm[10],palm[9]]]
        for finger,(root,length,zc) in enumerate(zip(roots,[.061,.083,.091,.078],[-.030,-.010,.010,.030])):
            last=root
            base=np.array([g.V[v] for v in root])
            for t,s in [(.18,.80),(.52,.75),(.83,.65),(1,.42)]:
                cur=[]
                for p in base:
                    cur.append(g.vertex((sign*(.838+length*t),ARM+(p[1]-ARM)*s-.004*t,
                                         zc+(p[2]-zc)*s+zc*.16*t),'hand_'+side))
                g.bridge(last,cur);last=cur
            g.cap(last)
        last=[arms[11][10],arms[11][11],arms[11][0],arms[12][0],arms[12][11],arms[12][10]]
        for x,z,rx,ry in [(.791,.056,.019,.017),(.800,.079,.015,.014),(.811,.096,.010,.011)]:
            cur=[g.vertex((sign*(x+rx*math.cos(t)),ARM-.006+ry*math.sin(t),z),'hand_'+side)
                 for t in np.radians([150,210,270,330,30,90])]
            g.bridge(last,cur);last=cur
        g.cap(last)
        js=list(range(13)) if sign==1 else [0]+list(range(23,11,-1))
        last=[body[0][j] for j in js]+[crotch]
        # 14-sided leg sections align to the pelvic boundary, including the medial crotch.
        for y,rx,front,back,cx,cz in [
            (.855,.086,.100,.108,.090,-.005),(.80,.087,.104,.103,.096,-.006),
            (.72,.080,.098,.090,.103,-.002),(.63,.064,.079,.069,.108,.008),
            (.565,.051,.062,.056,.109,.014),(.535,.047,.061,.052,.110,.017),
            (.505,.047,.055,.052,.111,.014),(.47,.050,.053,.061,.112,.002),
            (.405,.060,.057,.078,.113,-.006),(.34,.058,.052,.074,.114,-.012),
            (.26,.043,.040,.055,.114,-.008),(.18,.031,.035,.040,.113,-.002),
            (.125,.030,.038,.043,.112,.001),(.085,.038,.081,.053,.112,.030),
            (.045,.048,.150,.082,.112,.052),(.013,.049,.153,.085,.112,.054)]:
            cur=[]
            for j in range(14):
                # The half-body root runs front -> lateral -> back -> medial.
                t=-math.pi/2+2*math.pi*(j+1)/14
                s,c=math.sin(t),math.cos(t)
                xx=cx+rx*s
                zz=cz+(front if c>0 else back)*c
                yy=y
                if y<.06:
                    yy=max(0,y-.013)
                    # Raise the medial sole into a modest arch, retaining heel/toe contact.
                    yy+=.015*max(0,-s)*gauss(zz,.035,.055)
                cur.append(g.vertex((sign*xx,yy,zz),'leg_'+side))
            g.bridge(last,cur);last=cur
        g.cap(last)

def validate():
    used=sorted({v for f in g.F for v in f})
    remap={v:i for i,v in enumerate(used)}
    g.V=np.array([g.V[v] for v in used],dtype=float)
    g.REGIONS=[g.REGIONS[v] for v in used]
    faces=[tuple(remap[v] for v in f) for f in g.F]
    edges=defaultdict(list)
    for i,f in enumerate(faces):
        for a,b in zip(f,f[1:]+f[:1]): edges[tuple(sorted((a,b)))].append((i,a,b))
    assert all(len(v)==2 for v in edges.values()), [(k,len(v)) for k,v in edges.items() if len(v)!=2][:10]
    adjacent=defaultdict(list)
    for (i,a,b),(j,c,d) in edges.values():
        adjacent[i].append((j,a==c));adjacent[j].append((i,a==c))
    flips={0:False};queue=deque([0])
    while queue:
        i=queue.popleft()
        for j,same in adjacent[i]:
            value=flips[i]^same
            if j in flips: assert flips[j]==value
            else: flips[j]=value;queue.append(j)
    assert len(flips)==len(faces),'Disconnected surface'
    g.F=np.array([f[::-1] if flips[i] else f for i,f in enumerate(faces)])
    volume=np.einsum('ij,ij->i',g.V[g.F[:,0]],np.cross(g.V[g.F[:,1]],g.V[g.F[:,2]])).sum()/6
    if volume<0:g.F=g.F[:,::-1]
    areas=np.linalg.norm(np.cross(g.V[g.F[:,1]]-g.V[g.F[:,0]],g.V[g.F[:,2]]-g.V[g.F[:,0]]),axis=1)/2
    assert areas.min()>1e-9,areas.min()
    assert len(g.F)<=BUDGET,len(g.F)
    assert len(g.V)-len(edges)+len(g.F)==2
    verts={tuple(np.round(p,6)) for p in g.V}
    assert all(tuple(np.round(p*[-1,1,1],6)) in verts for p in g.V)
    return dict(triangles=len(g.F),topologicalVertices=len(g.V),connectedComponents=1,boundaryEdges=0,
                nonManifoldEdges=0,degenerateTriangles=0,eulerCharacteristic=2,bilaterallySymmetric=True,
                heightMetres=round(float(np.ptp(g.V[:,1])),4),widthMetresTPose=round(float(np.ptp(g.V[:,0])),4),
                triangleBudget=BUDGET,minTriangleArea=float(areas.min()))

def skeleton():
    old.build_skeleton()
    for b in g.BONES:
        n=b['name'];sign=-1 if n.endswith('_R') else 1
        if n=='Head':b['position']=[0,CHIN,0]
        if n=='Neck':b['position']=[0,1.525,-.008]
        if n.startswith('Shoulder'):b['position']=[sign*.105,ARM,0]
        if n.startswith('UpperArm'):b['position']=[sign*.205,ARM,0]
        if n.startswith('LowerArm'):b['position']=[sign*.50,ARM,.003]
        if n.startswith('Hand'):b['position']=[sign*.755,ARM,0]
        if n.startswith('UpperLeg'):b['position']=[sign*.090,.94,-.005]
        if n.startswith('LowerLeg'):b['position']=[sign*.110,.535,.017]

def skin_weights():
    skin=old.build_skin()
    names={b['name']:i for i,b in enumerate(g.BONES)}
    def blend(a,b,t):
        t=float(np.clip(t,0,1));weights=[(a,1-t),(b,t)]
        return {'indices':[names[n] for n,w in weights if w>1e-6],
                'weights':[w for n,w in weights if w>1e-6]}
    for i,((x,y,z),region) in enumerate(zip(g.V,g.REGIONS)):
        if region.startswith('arm'):
            side=region[-1];x=abs(x)
            if x<.32: skin[i]=blend('Shoulder_'+side,'UpperArm_'+side,(x-.145)/.08)
            elif x<.62:skin[i]=blend('UpperArm_'+side,'LowerArm_'+side,(x-.463)/.074)
            else:skin[i]=blend('LowerArm_'+side,'Hand_'+side,(x-.725)/.055)
        elif region=='torso' and y>1.35 and abs(x)>.125:
            side='L' if x>0 else 'R'
            skin[i]=blend('Chest','UpperArm_'+side,(abs(x)-.125)/.11)
    return skin

def normals():
    # Smooth angle-weighted normals on organic forms. Sole edges retain a hard boundary.
    ns=np.cross(g.V[g.F[:,1]]-g.V[g.F[:,0]],g.V[g.F[:,2]]-g.V[g.F[:,0]])
    ns/=np.linalg.norm(ns,axis=1)[:,None]
    groups=defaultdict(list)
    for fi,f in enumerate(g.F):
        for k,v in enumerate(f):
            a=g.V[f[(k+1)%3]]-g.V[v];b=g.V[f[(k+2)%3]]-g.V[v]
            angle=math.acos(float(np.clip(np.dot(a,b)/np.linalg.norm(a)/np.linalg.norm(b),-1,1)))
            groups[int(v)].append((fi,angle))
    result=[]
    for fi,f in enumerate(g.F):
        for v in f:
            n=sum(ns[j]*a for j,a in groups[int(v)] if np.dot(ns[fi],ns[j])>.25)
            result.append(n/np.linalg.norm(n))
    return np.array(result)

def main():
    OUT.mkdir(parents=True,exist_ok=True);PREVIEW.mkdir(parents=True,exist_ok=True)
    build_geometry();report=validate();skeleton()
    skin=skin_weights();ns=normals()
    report.update(skeletonNodes=len(g.BONES),maxInfluencesPerVertex=max(len(s['indices']) for s in skin),
                  headToBodyRatio=7.5,headHeightMetres=.24,pose='T-pose',units='metres',up='+Y',forward='+Z',
                  geometryOrigin='Original procedural topology; author preview images used for visual reference only.',
                  referenceManifest='Tools/CharacterPrototype03/References/sources.json',
                  uv='Per-triangle metric UV0; for shared project tiling materials, not unique skin painting.',
                  material='Existing shared KOCP/Character Flat Skin material; lit clay is inspection only.',
                  fingers='Five connected digits per hand; hand bones plus shared curl blendshapes; no individual finger skeleton.',
                  compatibility='22-bone names/hierarchy retained; new bind positions. Existing wardrobe must be refitted; not replaced automatically.')
    # Keep the established exporter format but direct every output to this independent asset.
    as_vec=lambda p:dict(zip(('x','y','z'),map(float,p)))
    source=dict(name='Prototype03',outputFolder='Assets/Art/Characters/Prototype03',triangleBudget=BUDGET,
                sharedMaterial='Assets/Art/PixelMaterials/Materials/Character/M_Skin_Medium.mat',metricUV=True,handShapes=True,
                positions=[as_vec(p) for p in g.V],cornerNormals=[as_vec(n) for n in ns],
                triangles=g.F.ravel().tolist(),skin=skin,
                bones=[dict(b,position=as_vec(b['position'])) for b in g.BONES],
                sockets=[dict(name=n,parent=p,position=as_vec(v)) for n,p,v in [
                    ('Socket_Hand_L','Hand_L',(.065,0,.018)),('Socket_Hand_R','Hand_R',(-.065,0,.018)),
                    ('Socket_Back','Chest',(0,.03,-.122)),('Socket_Hip_L','Hips',(.16,.015,0)),('Socket_Hip_R','Hips',(-.16,.015,0))]])
    (HERE/'mesh.json').write_text(json.dumps(source,separators=(',',':'))+'\n',encoding='utf-8')
    (OUT/'GeometryReport.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    lines=['# Original KOCP Prototype03; metres Y-up Z-forward. OBJ is static geometry; prefab contains rig.', 'o Prototype03']
    lines+=['v %.7f %.7f %.7f'%tuple(p) for p in g.V]
    lines+=['vn %.7f %.7f %.7f'%tuple(n) for n in ns]
    for i,f in enumerate(g.F):lines.append('f '+' '.join('%d//%d'%(v+1,i*3+k+1) for k,v in enumerate(f)))
    (OUT/'Prototype03.obj').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    from preview import make_previews
    make_previews(g,skin,ns,report)
    print(json.dumps(report,indent=2))

if __name__=='__main__':main()
