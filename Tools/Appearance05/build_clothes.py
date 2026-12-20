"""Fit the complete stable wardrobe to Body05's anatomical A-pose bind space.

All projection, clipping and skin transfer happen offline. Runtime only composes
prebuilt meshes. Region boundaries and garment openings use the same clipped faces.
"""
from pathlib import Path
import json
import sys
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT/'output/appearance05'
sys.path.insert(0, str(ROOT/'Tools/CharacterBody05'))
from build_body import skin_pose

raw = json.loads((ROOT/'Tools/CharacterBody05/body.json').read_text())
P = np.array([[p[k] for k in 'xyz'] for p in raw['positions']])
N = np.array([[p[k] for k in 'xyz'] for p in raw['normals']])
F = np.array(raw['triangles']).reshape(-1, 3)
J = np.array([w['indices'] for w in raw['skin']])
W = np.array([w['weights'] for w in raw['skin']])
B = [dict(b, position=np.array([b['position'][k] for k in 'xyz'])) for b in raw['bones']]
BN = {b['name']:i for i,b in enumerate(B)}
D = np.zeros((len(P),len(B)))
for k in range(4): np.add.at(D,(np.arange(len(P)),J[:,k]),W[:,k])
T = skin_pose(P,J,W,B,{'UpperArm_L':[0,0,35],'UpperArm_R':[0,0,-35]})
REGIONS = ['Skin','Hair','Torso','ShortSleeve','LongSleeve','Waist','Thigh','Calf','Ankle','Foot']
R = {n:i for i,n in enumerate(REGIONS)}


def unit(v): return v/max(np.linalg.norm(v),1e-12)
def pack(w):
    j=np.argsort(-w,kind='stable')[:3];v=w[j];v=v/v.sum()
    return dict(indices=[int(x) for x in j]+[0],weights=[float(x) for x in v]+[0.])
def rigid(name):
    w=np.zeros(len(B));w[BN[name]]=1;return w


class Mesh:
    def __init__(self,name,groups=3):
        self.name=name;self.p=[];self.n=[];self.w=[];self.uv=[];self.groups=[[] for _ in range(groups)];self.mapping=[]
    def tri(self,p,w,group=0,n=None,mapping=None):
        p=np.asarray(p);cross=np.cross(p[1]-p[0],p[2]-p[0]);area=np.linalg.norm(cross)
        if area<1e-10:return
        normal=cross/area;u=unit(p[1]-p[0]);v=np.cross(normal,u)
        uv=np.column_stack([(p-p[0])@u,(p-p[0])@v])
        for k in range(3):
            self.groups[group].append(len(self.p));self.p.append(p[k]);self.n.append(normal if n is None else n[k]);self.w.append(w[k]);self.uv.append(uv[k])
            if mapping is not None:self.mapping.append(mapping[k])
    def quad(self,p,w,group=0,outward=None):
        p=np.array(p);w=np.array(w)
        if outward is not None and np.dot(np.cross(p[1]-p[0],p[2]-p[0]),outward)<0:p=p[[0,3,2,1]];w=w[[0,3,2,1]]
        self.tri(p[[0,1,2]],w[[0,1,2]],group);self.tri(p[[0,2,3]],w[[0,2,3]],group)
    def export(self):
        vec=lambda p:dict(zip('xyz',map(float,p)))
        data=dict(name=self.name,positions=[vec(p) for p in self.p],normals=[vec(n) for n in self.n],
                  uv=[dict(x=float(p[0]),y=float(p[1])) for p in self.uv],skin=[pack(w) for w in self.w],
                  groups=[dict(triangles=g) for g in self.groups])
        if self.mapping:data['mapping']=[dict(indices=list(map(int,m[0])),weights=list(map(float,m[1]))) for m in self.mapping]
        return data
    @property
    def count(self):return len(self.p)//3


# Closest triangle surface with barycentric skin transfer. Inputs and returns are in bind space.
TA,TB,TC=P[F[:,0]],P[F[:,1]],P[F[:,2]]
AB,AC=TB-TA,TC-TA
NN=np.cross(AB,AC);NN/=np.maximum(np.linalg.norm(NN,axis=1)[:,None],1e-12)
D00=np.sum(AB*AB,axis=1);D01=np.sum(AB*AC,axis=1);D11=np.sum(AC*AC,axis=1)
DEN=np.maximum(D00*D11-D01*D01,1e-18)


def sample(query):
    q=np.asarray(query);ap=q-TA;d20=np.sum(ap*AB,axis=1);d21=np.sum(ap*AC,axis=1)
    v=(D11*d20-D01*d21)/DEN;w=(D00*d21-D01*d20)/DEN
    bary=np.column_stack([1-v-w,v,w]);point=TA+AB*v[:,None]+AC*w[:,None]
    distance=np.sum((point-q)**2,axis=1);distance[np.any(bary<0,axis=1)]=np.inf
    candidates=[(distance,point,bary)]
    for a,b,ia,ib in [(TA,TB,0,1),(TB,TC,1,2),(TC,TA,2,0)]:
        e=b-a;t=np.clip(np.sum((q-a)*e,axis=1)/np.maximum(np.sum(e*e,axis=1),1e-18),0,1)
        p=a+e*t[:,None];br=np.zeros((len(F),3));br[:,ia]=1-t;br[:,ib]=t
        candidates.append((np.sum((p-q)**2,axis=1),p,br))
    best=min(((float(a.min()),int(a.argmin()),p,b) for a,p,b in candidates),key=lambda x:x[0])
    _,i,p,br=best;bw=br[i];ids=F[i]
    return p[i],unit(bw@N[ids]),bw@D[ids]


def region(c):
    x,y,z=c;x=abs(x)
    if y>1.30 and x>.205:
        return R['ShortSleeve'] if x<.355 else R['LongSleeve'] if x<WRIST else R['Skin']
    return R['Hair'] if y>1.715 else R['Skin'] if y>1.515 else R['Torso'] if y>1.04 else R['Waist'] if y>.85 else R['Thigh'] if y>.56 else R['Calf'] if y>.24 else R['Ankle'] if y>.13 else R['Foot']


# Locate wrist in the canonical pose, independently of source mesh tessellation.
bone_positions=np.array([b['position'] for b in B]);identity=np.pad(np.arange(len(B))[:,None],((0,0),(0,3)))
one=np.zeros((len(B),4));one[:,0]=1
TBONES=skin_pose(bone_positions,identity,one,B,{'UpperArm_L':[0,0,35],'UpperArm_R':[0,0,-35]})
WRIST=TBONES[BN['Hand_L'],0]-.022


def split(poly,values):
    if min(values)>=-1e-9 or max(values)<=1e-9:return [poly]
    halves=[]
    for sign in [1,-1]:
        result=[]
        for i,a in enumerate(poly):
            b=poly[(i+1)%len(poly)];da=values[i]*sign;db=values[(i+1)%len(poly)]*sign
            if da>=-1e-9:result.append(a)
            if (da>1e-9 and db<-1e-9) or (da<-1e-9 and db>1e-9):result.append(a+(b-a)*(da/(da-db)))
        if len(result)>=3:halves.append(np.array(result))
    return halves


def partition():
    patches=[];body=Mesh('Body05_MetricRegions',len(REGIONS))
    for ids in F:
        polys=[np.eye(3)]
        planes=[(1,y) for y in [1.715,1.515,1.30,1.04,.85,.56,.24,.13]]
        if T[ids,1].max()>1.30 and T[ids,1].min()<1.515:
            planes += [(0,sign*x) for sign in [-1,1] for x in [.205,.355,WRIST]]
        for axis,cut in planes:
            if T[ids,axis].min()>=cut or T[ids,axis].max()<=cut:continue
            polys=[piece for poly in polys for piece in split(poly,(poly@T[ids])[:,axis]-cut)]
        for poly in polys:
            for i in range(1,len(poly)-1):
                bary=poly[[0,i,i+1]];p=bary@P[ids]
                if np.linalg.norm(np.cross(p[1]-p[0],p[2]-p[0]))<1e-10:continue
                n=np.array([unit(v) for v in bary@N[ids]]);w=bary@D[ids];r=region((bary@T[ids]).mean(axis=0))
                body.tri(p,w,r,n,[(ids,b) for b in bary]);patches.append((r,p,n,w))
    return body,patches


def shell(name,patches,regions,offset,groups=3,hem=True):
    mesh=Mesh(name,groups);edges={}
    def key(v):return tuple(np.round(v,7))
    for r,p,n,w in patches:
        if r not in regions:continue
        mesh.tri(p+n*offset,w,0,n)
        for a,b in [(0,1),(1,2),(2,0)]:
            k=tuple(sorted([key(p[a]),key(p[b])]))
            if k in edges:edges[k][0]+=1
            else:edges[k]=[1,p[a],p[b],n[a],n[b],w[a],w[b]]
    for count,a,b,na,nb,wa,wb in edges.values():
        if count!=1:continue
        # Inward return closes the cut edge and overlaps exposed skin slightly.
        mesh.quad([b+nb*offset,a+na*offset,a-na*.001,b-nb*.001],[wb,wa,wa,wb],1 if hem and groups>1 else 0)
    return mesh


def panel(mesh,center,u,v,width,height,depth=.012,group=0,clearance=.012):
    center=np.array(center);u=np.array(u);v=np.array(v)
    outline=[(-1,-1),(1,-1),(1,1),(-1,1)]
    if width>.14 and height>.13:
        outline=[(-1,-1),(0,-1),(1,-1),(1,0),(1,1),(0,1),(-1,1),(-1,0)]
    rings=[];weights=[]
    for scale,d in [(1,clearance),(.82,clearance+depth)]:
        row=[];rw=[]
        for x,y in outline:
            p,n,w=sample(center+u*x*width*.5*scale+v*y*height*.5*scale)
            row.append(p+n*d);rw.append(w)
        rings.append(row);weights.append(rw)
    p,n,w=sample(center);cap=p+n*(clearance+depth)
    count=len(outline)
    for i in range(count):
        j=(i+1)%count
        out=(rings[0][i]+rings[0][j]+rings[1][i]+rings[1][j])*.25-p
        mesh.quad([rings[0][i],rings[0][j],rings[1][j],rings[1][i]],[weights[0][i],weights[0][j],weights[1][j],weights[1][i]],group,out)
        points=np.array([cap,rings[1][i],rings[1][j]]);ws=np.array([w,weights[1][i],weights[1][j]])
        if np.dot(np.cross(points[1]-points[0],points[2]-points[0]),n)<0:points=points[[0,2,1]];ws=ws[[0,2,1]]
        mesh.tri(points,ws,group)


def ribbon(mesh,path,width=.025,clearance=.02,group=1,across=(1,0,0)):
    rows=[]
    # Follow body curvature along long straps instead of bridging it with a chord.
    dense=[]
    for a,b in zip(path,path[1:]):
        a=np.array(a);b=np.array(b);steps=max(1,int(np.ceil(np.linalg.norm(b-a)/.075)))
        dense.extend(a+(b-a)*t/steps for t in range(steps))
    dense.append(np.array(path[-1]))
    for center in dense:
        row=[]
        for sign in [-1,1]:
            query=np.array(center)+np.array(across)*width*.5*sign
            p,n,w=sample(query);distance=clearance(query) if callable(clearance) else clearance
            row.append((p+n*distance,w,n))
        rows.append(row)
    for a,b in zip(rows,rows[1:]):
        mesh.quad([a[0][0],a[1][0],b[1][0],b[0][0]],[a[0][1],a[1][1],b[1][1],b[0][1]],group,outward=a[0][2]+a[1][2])


def box(mesh,c,size,weight,group=0):
    c=np.array(c);h=np.array(size)*.5
    for axis in range(3):
        u=np.eye(3)[(axis+1)%3]*h[(axis+1)%3];v=np.eye(3)[(axis+2)%3]*h[(axis+2)%3]
        for sign in [-1,1]:
            normal=np.eye(3)[axis]*sign;center=c+normal*h[axis]
            mesh.quad([center-u-v,center+u-v,center+u+v,center-u+v],[weight]*4,group,outward=normal)


def beveled_box(mesh,c,size,weight,bevel=.012,group=0):
    c=np.array(c);half=np.array(size)*.5;axes=np.eye(3);bevel=min(bevel,float(half.min())*.8)
    for axis in range(3):
        u,v=(axis+1)%3,(axis+2)%3;du=axes[u]*(half[u]-bevel);dv=axes[v]*(half[v]-bevel)
        for sign in [-1,1]:
            center=c+axes[axis]*half[axis]*sign
            mesh.quad([center-du-dv,center+du-dv,center+du+dv,center-du+dv],[weight]*4,group,axes[axis]*sign)
    for a in range(3):
        for b in range(a+1,3):
            k=3-a-b;edge=axes[k]*(half[k]-bevel)
            for sa in [-1,1]:
                for sb in [-1,1]:
                    p=c+axes[a]*half[a]*sa+axes[b]*(half[b]-bevel)*sb
                    q=c+axes[a]*(half[a]-bevel)*sa+axes[b]*half[b]*sb
                    mesh.quad([p-edge,q-edge,q+edge,p+edge],[weight]*4,group,axes[a]*sa+axes[b]*sb)
    for x in [-1,1]:
        for y in [-1,1]:
            for z in [-1,1]:
                sign=np.array([x,y,z]);corner=c+(half-bevel)*sign
                p=np.array([corner+axes[k]*sign[k]*bevel for k in range(3)])
                if np.dot(np.cross(p[1]-p[0],p[2]-p[0]),sign)<0:p=p[[0,2,1]]
                mesh.tri(p,[weight]*3,group)


def contour(y,side=1,count=12,padding=.008,footprint=False):
    points=[]
    for ids in F:
        p=P[ids]
        if (side*p[:,0]).max()<=0 or p[:,1].min()>y or p[:,1].max()<y:continue
        for a,b in [(0,1),(1,2),(2,0)]:
            if (p[a,1]-y)*(p[b,1]-y)<0:points.append(p[a]+(p[b]-p[a])*(y-p[a,1])/(p[b,1]-p[a,1]))
    q=np.array(points)
    if footprint:q=P[(P[:,0]*side>0)&(P[:,1]<.13)].copy()
    center=np.array([(q[:,0].min()+q[:,0].max())*.5,y,(q[:,2].min()+q[:,2].max())*.5])
    result=[]
    # Intersect adjacent supporting LINES. A support distance is not the radial
    # distance at that angle: that substitution widened the old sole to 17 cm.
    angles=np.arange(count)*2*np.pi/count
    directions=np.column_stack([np.cos(angles),np.sin(angles)])
    support=np.max((q[:,[0,2]]-center[[0,2]])@directions.T,axis=0)+padding
    for i in range(count):
        pair=[i,(i+1)%count];xz=np.linalg.solve(directions[pair],support[pair])
        result.append(center+np.array([xz[0],0,xz[1]]))
    return np.array(result)


def shoes(boots):
    mesh=Mesh('Boots05' if boots else 'Shoes05',2)
    for side in [-1,1]:
        rings=[];rw=[];top=.24 if boots else .13
        for row,(y,source_y,full,padding) in enumerate([(.002,.04,True,.006),(.022,.04,True,.006),(.055,.04,True,.004),(.108,.10,False,.007),(top,top,False,.006)]):
            ring=contour(source_y,side,12,padding,full)
            z=ring[:,2];front=P[(P[:,0]*side>0)&(P[:,1]<.13),2].max()
            spring=.006*np.clip((z-(front-.065))/.065,0,1)**2
            ring[:,1]=y+spring
            if row==2:
                # Rounded toe box and raised vamp instead of a thin sole-to-ankle wedge.
                ring[:,1]=.046+.040*np.exp(-((z-.045)/.072)**2)+spring
            rings.append(ring);rw.append([sample(v)[2] for v in ring])
        for row in range(len(rings)-1):
            for i in range(12):
                j=(i+1)%12;out=rings[row][i]-rings[row].mean(axis=0)
                mesh.quad([rings[row][i],rings[row][j],rings[row+1][j],rings[row+1][i]],[rw[row][i],rw[row][j],rw[row+1][j],rw[row+1][i]],1 if row==0 else 0,out)
        # Closed sole and a turned collar edge. The upper opening is intentionally open.
        c=rings[0].mean(axis=0);cw=rigid('Foot_'+('L' if side>0 else 'R'))
        for i in range(12):mesh.tri([c,rings[0][i],rings[0][(i+1)%12]],[cw]*3,1)
        c=rings[-1].mean(axis=0);inner=c+(rings[-1]-c)*.88
        for i in range(12):
            j=(i+1)%12;mesh.quad([rings[-1][i],rings[-1][j],inner[j],inner[i]],[rw[-1][i],rw[-1][j],rw[-1][j],rw[-1][i]],1,outward=[0,1,0])
        x=B[BN['Foot_'+('L' if side>0 else 'R')]]['position'][0]
        upper_triangles=np.asarray(mesh.p)[np.array(mesh.groups[0]).reshape(-1,3)]
        def vamp(px,pz):
            hits=[]
            for tri in upper_triangles:
                a,b,c=tri;matrix=np.column_stack([(b-a)[[0,2]],(c-a)[[0,2]]])
                if abs(np.linalg.det(matrix))<1e-10:continue
                u,v=np.linalg.solve(matrix,np.array([px,pz])-a[[0,2]])
                if min(u,v,1-u-v)>=-1e-6:hits.append((a+(b-a)*u+(c-a)*v)[1])
            if not hits:raise ValueError('Lace misses authored vamp')
            return max(hits)
        for z in [.045,.070,.095]:
            top_points=np.array([[px,vamp(px,pz)+.003,pz] for px,pz in [(x-.020,z-.0025),(x+.020,z-.0025),(x+.020,z+.0025),(x-.020,z+.0025)]])
            bottom=top_points-[0,.003,0];weights=[sample(v)[2] for v in top_points]
            mesh.quad(top_points,weights,1,[0,1,0]);mesh.quad(bottom,weights,1,[0,-1,0])
            for i in range(4):
                j=(i+1)%4;out=top_points[i]-top_points.mean(axis=0)
                mesh.quad([top_points[i],bottom[i],bottom[j],top_points[j]],[weights[i],weights[i],weights[j],weights[j]],1,out)
    return mesh


def headwear(helmet):
    mesh=Mesh('Helmet05' if helmet else 'Cap05');w=rigid('Head');bottom=1.675 if helmet else 1.715
    scalp=P[P[:,1]>bottom];cx=(scalp[:,0].min()+scalp[:,0].max())*.5;cz=(scalp[:,2].min()+scalp[:,2].max())*.5
    rx=np.ptp(scalp[:,0])*.5+.012;rz=np.ptp(scalp[:,2])*.5+.012
    rings=[]
    for y,scale in [(bottom,1),(1.76,1),(1.805,.65),(1.819,.22)]:
        rings.append(np.array([[cx+np.cos(a)*rx*scale,y,cz+np.sin(a)*rz*scale] for a in np.arange(12)*np.pi/6]))
    for a,b in zip(rings,rings[1:]):
        for i in range(12):
            j=(i+1)%12;mesh.quad([a[i],a[j],b[j],b[i]],[w]*4,0,a[i]-[cx,a[i,1],cz])
    top=np.array([cx,1.825,cz])
    for i in range(12):mesh.tri([top,rings[-1][(i+1)%12],rings[-1][i]],[w]*3)
    if helmet:
        for side in [-1,1]:
            ribbon(mesh,[[side*.09,1.69,.04],[side*.08,1.62,.09],[side*.04,1.565,.10]],.012,.009)
            box(mesh,[side*(rx+.003),1.715,cz],[.014,.024,.072],w,2)
        box(mesh,[0,1.735,cz+rz+.008],[.042,.037,.014],w,2)
    else:
        outline=np.array([[-.075,bottom+.005,cz+.055],[-.088,bottom-.006,cz+.15],[-.055,bottom-.014,cz+.205],[.055,bottom-.014,cz+.205],[.088,bottom-.006,cz+.15],[.075,bottom+.005,cz+.055]])
        for i in range(1,5):
            mesh.tri(outline[[0,i+1,i]],[w]*3)
            mesh.tri(outline[[0,i,i+1]]-[0,.006,0],[w]*3)
        for i in range(6):
            j=(i+1)%6;mesh.quad([outline[i],outline[j],outline[j]-[0,.006,0],outline[i]-[0,.006,0]],[w]*4,1)
    return mesh


def armor(level):
    mesh=Mesh(['ArmorLight05','ArmorMedium05','ArmorHeavy05'][level])
    heavy=level==2;clearance=[.018,.028,.040][level]
    # Distinct silhouettes: minimalist carrier, CPC torso carrier, Osprey full vest.
    width=[.235,.285,.335][level];height=[.225,.31,.38][level]
    for z in [-.2,.2]:
        panel(mesh,[0,1.335 if level else 1.355,z],[1,0,0],[0,1,0],width,height,.018 if not heavy else .030,0,clearance)
    for side in [-1,1]:
        shoulder_fit=lambda q: .017+(clearance-.005)*np.clip((1.48-q[1])/.055,0,1)
        ribbon(mesh,[[side*.10,1.43,.17],[side*.125,1.475,.08],[side*.13,1.49,0],[side*.12,1.46,-.10],[side*.10,1.42,-.16]],.03 if level==0 else .052,shoulder_fit,0)
        ribbon(mesh,[[side*.11,1.27,.17],[side*.19,1.27,.08],[side*.20,1.27,-.05],[side*.11,1.27,-.16]], [.045,.13,.19][level],clearance+.012,0,across=(0,1,0))
        if level:
            panel(mesh,[side*.12,1.435,.2],[1,0,0],[0,1,0],.025,.030,.009,2,clearance+.025)
    if level:
        # Three separate magazine pouches plus visible flaps; same diffuse palette.
        for x in [-.085,0,.085]:
            panel(mesh,[x,1.255,.25],[1,0,0],[0,1,0],.074,.115,.048 if heavy else .032,0,clearance+.025)
            panel(mesh,[x,1.302,.25],[1,0,0],[0,1,0],.074,.027,.006,1,clearance+(.077 if heavy else .061))
        panel(mesh,[0,1.415,.25],[1,0,0],[0,1,0],.105,.043,.008,1,clearance+.023)
        for y in [1.35,1.375]:
            ribbon(mesh,[[-.10,y,.25],[0,y,.25],[.10,y,.25]],.009,clearance+.025,1,across=(0,1,0))
        for side in [-1,1]:
            panel(mesh,[side*.205,1.265,.055],[0,0,1],[0,1,0],.075,.105,.035,0,clearance+.022)
    if heavy:
        # Osprey-inspired collar, deltoid protection and overlapping abdominal flap.
        for side in [-1,1]:
            ribbon(mesh,[[side*.065,1.51,.09],[side*.085,1.535,0],[side*.065,1.51,-.085]],.058,.027,0,across=(0,1,0))
            panel(mesh,[side*.235,1.425,0],[0,0,1],[side*.82,-.57,0],.17,.17,.026,0,.025)
            panel(mesh,[side*.155,1.17,.22],[1,0,0],[0,1,0],.075,.105,.045,0,.065)
        panel(mesh,[0,1.105,.22],[1,0,0],[0,1,0],.235,.12,.025,0,.040)
        ribbon(mesh,[[-.10,1.12,.25],[0,1.12,.25],[.10,1.12,.25]],.015,.070,1,across=(0,1,0))
    return mesh


def backpack(level):
    mesh=Mesh('Pack05_'+str(level));w=rigid('Chest');back=sample([0,1.33,-.3])[0][2]-[0,.018,.045,.075][level]
    beveled_box(mesh,[0,1.32,back-.11],[.245,.31,.16],w,.016)
    beveled_box(mesh,[0,1.265,back-.205],[.18,.13,.035],w,.006)
    box(mesh,[0,1.475,back-.11],[.25,.025,.16],w,1)
    # Four declared fitting variants let the same backpack clear each armor layer.
    clearance=[.018,.040,.082,.105][level]
    def strap_fit(q):
        shoulder=np.clip((1.465-q[1])/.075,0,1)
        waist=np.clip((q[1]-1.22)/.06,0,1)
        return .016+(clearance-.016)*shoulder*waist
    for side in [-1,1]:
        ribbon(mesh,[[side*.10,1.22,.2],[side*.11,1.28,.2],[side*.11,1.36,.2],[side*.14,1.43,.12],[side*.14,1.48,.02],[side*.13,1.43,-.14],[side*.11,1.31,-.18]],.026,strap_fit)
        box(mesh,[side*.139,1.26,back-.11],[.033,.11,.10],w)
    box(mesh,[0,1.505,back-.11],[.075,.012,.012],w,1)
    for side in [-1,1]:box(mesh,[side*.0315,1.493,back-.11],[.012,.025,.012],w,1)
    return mesh


def resolve_clearance(mesh,margin):
    # Move coincident corners together so correction cannot open cracks at seams.
    p=np.array(mesh.p);faces=np.array(mesh.groups[0]).reshape(-1,3)
    keys=[tuple(np.round(v,7)) for v in p];buckets={}
    for i,key in enumerate(keys):buckets.setdefault(key,[]).append(i)
    for iteration in range(6):
        changes={}
        for tri in faces:
            q=p[tri].mean(axis=0);surface,n,w=sample(q);gap=float((q-surface)@n)
            if gap>=margin:continue
            delta=n*(margin-gap+.001)
            for i in tri:
                key=keys[i]
                if key not in changes or np.linalg.norm(changes[key])<np.linalg.norm(delta):changes[key]=delta
        if not changes:break
        for key,delta in changes.items():p[buckets[key]]+=delta
    result=Mesh(mesh.name,len(mesh.groups))
    for group,indices in enumerate(mesh.groups):
        for tri in np.array(indices).reshape(-1,3):result.tri(p[tri],np.array(mesh.w)[tri],group)
    return result


def main():
    body,patches=partition();meshes=[body];items=[]
    for style in ['vest','short','long']:
        regions=[R['Torso']]+([R['ShortSleeve']] if style!='vest' else [])+([R['LongSleeve']] if style=='long' else [])
        mesh=shell('upper_'+style+'05',patches,regions,.008)
        panel(mesh,[.085,1.355,.2],[1,0,0],[0,1,0],.055,.064,.006,0,.011)
        if style=='long':ribbon(mesh,[[0,y,.2] for y in [1.06,1.20,1.34,1.48]],.012,.014)
        meshes.append(mesh);items.append(dict(id='upper_'+style,mesh=mesh.name,regions=regions))
    for style in ['jeans','shorts','cargo']:
        regions=[R['Waist'],R['Thigh']]+([R['Calf']] if style!='shorts' else [])+([R['Ankle']] if style=='jeans' else [])
        mesh=shell('lower_'+style+'05',patches,regions,.012)
        for side in [-1,1]:
            panel(mesh,[side*.085,.965,-.2],[1,0,0],[0,1,0],.065,.064,.006,0,.017)
            for z in [-.2,.2]:ribbon(mesh,[[side*.08,1.005,z],[side*.08,1.045,z]],.012,.019)
            if style=='cargo':
                panel(mesh,[side*.20,.77,.025],[0,0,1],[0,1,0],.105,.12,.025,0,.017)
                panel(mesh,[side*.11,.53,.16],[1,0,0],[0,1,0],.074,.083,.012,2,.017)
        meshes.append(mesh);items.append(dict(id='lower_'+style,mesh=mesh.name,regions=regions,footwear='Boots05' if style=='cargo' else 'Shoes05'))
    meshes += [shoes(False),shoes(True),headwear(False),headwear(True)]
    items += [dict(id='head_none',mesh=''),dict(id='head_cap',mesh='Cap05'),dict(id='head_helmet',mesh='Helmet05')]
    for i,id in enumerate(['torso_vest_light','torso_vest','torso_vest_heavy']):
        mesh=armor(i);meshes.append(mesh);items.append(dict(id=id,mesh=mesh.name))
    meshes += [backpack(i) for i in range(4)];items.append(dict(id='torso_pack',mesh='Pack05_0'))
    meshes=[resolve_clearance(m,.014 if m.name.startswith('Armor') else .003) if m.name.startswith('Armor') or m.name=='Cap05' else m for m in meshes]
    data=dict(bodyId='Body05',body=body.name,items=items,meshes=[m.export() for m in meshes])
    (HERE/'clothes.json').write_text(json.dumps(data,separators=(',',':')))
    OUT.mkdir(parents=True,exist_ok=True)
    report=dict(bodyReferenceTriangles=len(F),partitionedBodyTriangles=body.count,meshes={m.name:m.count for m in meshes},wristCut=WRIST)
    (OUT/'geometry-report.json').write_text(json.dumps(report,indent=2)+'\n');print(json.dumps(report,indent=2))


if __name__=='__main__':main()
