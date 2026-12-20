"""Generate an offline, skinned design study; production assets are read-only."""
from pathlib import Path
from collections import Counter, defaultdict
import hashlib
import json
import math
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / 'output/character-design04'
SOURCE = ROOT / 'Tools/CharacterPrototype03/mesh.json'


def gauss(x, c, w):
    return np.exp(-((x - c) / w) ** 2)


def normals(p, faces):
    n = np.zeros_like(p)
    f = np.asarray(faces, int)
    fn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
    for k in range(3):
        np.add.at(n, f[:, k], fn)
    return n / np.maximum(np.linalg.norm(n, axis=1)[:, None], 1e-12)


class Study:
    def __init__(self):
        source = json.loads(SOURCE.read_text(encoding='utf-8'))
        self.source = source
        self.original = np.array([[v[k] for k in 'xyz'] for v in source['positions']])
        self.faces = np.array(source['triangles'], int).reshape(-1, 3)
        self.skin = source['skin']
        self.bones = [dict(b, position=[b['position'][k] for k in 'xyz']) for b in source['bones']]
        self.names = {b['name']: i for i, b in enumerate(self.bones)}
        self.p = self.original.copy()
        x, y, z = self.original.T
        a = np.abs(x)
        # Retain all bind joints, hands and soles. Redistribute silhouette volume.
        torso = (y > .865) & (y < 1.52) & (a < .195)
        self.p[torso, 0] *= (1 + .065 * gauss(y, 1.38, .14) - .025 * gauss(y, 1.14, .11))[torso]
        self.p[torso, 2] *= (1 + .12 * gauss(y, 1.35, .16) + .05 * gauss(y, .96, .08))[torso]
        arm = (a >= .195) & (a < .73) & (y > 1.33)
        breadth = .12 * gauss(a, .255, .10) + .035 * gauss(a, .57, .055)
        self.p[arm, 1] = 1.465 + (y[arm] - 1.465) * (1 + breadth[arm])
        self.p[arm, 2] *= (1 + breadth[arm])
        leg = (y < .86) & (y > .16)
        cx = np.sign(x) * (.112 - .016 * gauss(y, .81, .14))
        self.p[leg, 0] = cx[leg] + (x[leg] - cx[leg]) * (1 + .065 * gauss(y[leg], .75, .12))
        self.p[leg, 2] += .009 * gauss(y[leg], .76, .12) * np.maximum(z[leg], 0) / .11
        head = y > 1.55
        self.p[head, 0] *= (1 + .07 * gauss(y, 1.61, .04))[head]
        self.p[head, 2] += (.005 * gauss(y, 1.58, .026) * gauss(x, 0, .06))[head]
        self.n = normals(self.p, self.faces)
        self.regions = [self.region(self.original[f].mean(axis=0)) for f in self.faces]
        self.parts = {}

    @staticmethod
    def region(q):
        x, y, z = q
        if y > 1.34 and abs(x) > .195:
            return 'hand' if abs(x) >= .7549 else 'upperarm' if abs(x) < .36 else 'forearm'
        return ('head' if y >= 1.55 else 'neck' if y >= 1.515 else 'torso' if y >= 1.075
                else 'waist' if y > .865 else 'thigh' if y > .565 else 'calf' if y > .26
                else 'ankle' if y > .125 else 'foot')

    def weight(self, q):
        # Preview details inherit the nearest source vertex. Production requires
        # barycentric surface transfer as specified in character-appearance-standard.
        i = int(np.argmin(np.sum((self.p - q) ** 2, axis=1)))
        return self.skin[i]

    def part(self, key, positions, faces, skin=None, material='cloth', regions=None, smooth=True):
        p = np.asarray(positions, float)
        f = np.asarray(faces, int).reshape(-1, 3)
        if len(f) == 0:
            return
        self.parts[key] = dict(p=p, f=f, skin=skin or [self.weight(q) for q in p],
                               material=material, regions=regions, smooth=smooth)

    def shell(self, key, covered, material, kind, open_front=False):
        p = self.p.copy()
        for i, q in enumerate(self.p):
            x, y, z = q
            a = abs(x)
            if kind in ('tee', 'shirt', 'leather', 'field'):
                thick = {'tee': .010, 'shirt': .017, 'leather': .028, 'field': .036}[kind]
                if a > .20 and y > 1.32:
                    axis = np.array([0, y - 1.465, z])
                    ease = thick * (1.1 if a < .56 else .6)
                    p[i] += axis / max(np.linalg.norm(axis), .01) * ease
                    if kind == 'field':
                        p[i, 1] -= .007 * gauss(a, .54, .07)
                else:
                    axis = np.array([x, 0, z])
                    ease = thick * (1 + .5 * gauss(y, 1.11, .10))
                    p[i] += axis / max(np.linalg.norm(axis), .01) * ease
                    # Independent garment drape: bridge the waist inward curve.
                    p[i, 0] += np.sign(x) * .014 * gauss(y, 1.14, .08) * abs(x) / .15
            elif kind in ('jeans', 'cargo', 'shorts'):
                thick = {'jeans': .011, 'cargo': .023, 'shorts': .018}[kind]
                center = np.array([np.sign(x) * .11 if y < .865 else 0, y, .005])
                axis = q - center
                p[i] += axis / max(np.linalg.norm(axis), .01) * thick
                # Straighter trouser legs, deliberately distinct from the calf anatomy.
                p[i, 0] += np.sign(x - center[0]) * (.011 if kind == 'cargo' else .005) * gauss(y, .28, .12)
            elif kind in ('trainers', 'boots'):
                center = np.array([np.sign(x) * .112, y, .045])
                axis = q - center
                p[i] += axis / max(np.linalg.norm(axis), .01) * (.012 if kind == 'boots' else .007)
                p[i, 1] = max(.027, y + .006)
            elif kind == 'gloves':
                p[i] += self.n[i] * .003
        selected = []
        for f, r in zip(self.faces, self.regions):
            center = self.p[f].mean(axis=0)
            if r not in covered:
                continue
            if open_front and center[2] > .04 and abs(center[0]) < .052:
                continue
            selected.append(f)
        # Reindex and add real thickness along garment openings.
        used = sorted(set(np.asarray(selected).flatten().tolist()))
        mapping = {v: i for i, v in enumerate(used)}
        points = [p[v].copy() for v in used]
        weights = [self.skin[v] for v in used]
        faces = [[mapping[v] for v in f] for f in selected]
        edge = defaultdict(list)
        for f in selected:
            for a, b in zip(f, np.roll(f, -1)):
                edge[tuple(sorted((a, b)))].append((a, b))
        for values in edge.values():
            if len(values) != 1:
                continue
            a, b = values[0]
            ia, ib = len(points), len(points) + 1
            points += [p[a] - self.n[a] * .004, p[b] - self.n[b] * .004]
            weights += [self.skin[a], self.skin[b]]
            faces += [[mapping[b], mapping[a], ia], [mapping[b], ia, ib]]
        labels = [self.region(self.original[f].mean(axis=0)) for f in selected]
        labels += ['hem'] * (len(faces) - len(labels))
        self.part(key, points, faces, weights, material, labels)

    def box(self, key, center, size, material, bone=None, bevel=.16):
        # Chamfered box: rings give pockets, soles and equipment readable edge planes.
        cx, cy, cz = center
        sx, sy, sz = np.asarray(size) / 2
        outline = [(-1+bevel,-1),(1-bevel,-1),(1,-1+bevel),(1,1-bevel),
                   (1-bevel,1),(-1+bevel,1),(-1,1-bevel),(-1,-1+bevel)]
        points = []
        for z, scale in [(-sz,.88),(-sz*.70,1),(sz*.70,1),(sz,.88)]:
            points.extend([[cx + x*sx*scale, cy + y*sy*scale, cz + z] for x,y in outline])
        faces = []
        for row in range(3):
            for j in range(8):
                a,b,c,d = row*8+j,row*8+(j+1)%8,(row+1)*8+(j+1)%8,(row+1)*8+j
                faces.extend([[a,b,c],[a,c,d]])
        for j in range(1,7):
            faces += [[0,j+1,j],[24,24+j,24+j+1]]
        skin = None if bone is None else [dict(indices=[self.names[bone]],weights=[1.0])] * len(points)
        self.part(key, points, faces, skin, material, smooth=False)

    def panel(self, key, points, material):
        # Two-sided visible folded panels; render backfaces consistently in the viewer.
        self.part(key, points, [[0,1,2],[0,2,3]], material=material, smooth=False)

    def collar(self, prefix, material, spread=.035, height=.055):
        for side in (-1,1):
            points = [[side*.057,1.516,.059],[side*(.057+spread),1.477,.111],
                      [side*.055,1.477-height,.143],[side*.032,1.488,.093]]
            self.panel(prefix+str(side),points,material)

    def build(self):
        self.part('body',self.p,self.faces,self.skin,'skin',self.regions)
        self.part('baseline',self.original,self.faces,self.skin,'skin',self.regions)
        for key, covered, mat, kind, opening in [
            ('tee',{'torso','upperarm'},'cloth','tee',False),
            ('shirt',{'torso','upperarm','forearm'},'plaid','shirt',False),
            ('leather',{'torso','upperarm','forearm'},'leather','leather',True),
            ('field',{'torso','upperarm','forearm'},'field','field',True),
            ('jeans',{'waist','thigh','calf','ankle'},'denim','jeans',False),
            ('cargo',{'waist','thigh','calf','ankle'},'cargo','cargo',False),
            ('shorts',{'waist','thigh'},'denim','shorts',False),
            ('trainers',{'foot'},'shoe','trainers',False),
            ('boots',{'ankle','foot'},'shoe','boots',False)]:
            self.shell(key,covered,mat,kind,opening)
        self.shell('gloves',{'hand'},'glove','gloves')
        self.collar('shirt.collar.','plaid')
        self.collar('leather.collar.','leather',.05,.075)
        self.collar('field.collar.','field',.048,.060)
        self.box('shirt.placket',[0,1.29,.143],[.019,.35,.006],'trim')
        for s in (-1,1):
            self.box('shirt.pocket.'+str(s),[s*.092,1.355,.146],[.071,.075,.007],'plaid')
            self.box('field.pocket.'+str(s),[s*.106,1.342,.165],[.087,.099,.025],'field')
            self.box('field.flap.'+str(s),[s*.106,1.382,.183],[.091,.022,.009],'trim')
            self.box('leather.pocket.'+str(s),[s*.102,1.165,.149],[.065,.012,.009],'metal')
            self.box('leather.zip.'+str(s),[s*.056,1.265,.166],[.006,.30,.006],'metal')
            self.box('cargo.pocket.'+str(s),[s*.190,.748,.031],[.035,.135,.109],'cargo')
            self.box('cargo.flap.'+str(s),[s*.205,.794,.031],[.018,.027,.116],'trim')
            side = 'L' if s > 0 else 'R'
            self.box('shoe.sole.'+str(s),[s*.112,.022,.070],[.119,.044,.285],'rubber','Foot_'+side)
            for j in range(3):
                self.box('shoe.lace.'+str(s)+'.'+str(j),[s*.112,.101-j*.010,.088+j*.024],[.064,.008,.008],'lace','Foot_'+side,bevel=.04)
            self.box('belt.loop.'+str(s),[s*.129,1.035,.083],[.014,.060,.012],'trim')
        self.box('belt.buckle',[0,1.040,.134],[.037,.028,.015],'metal','Hips')
        # Armor follows the upper torso. Clear shoulders and abdominal hinge.
        for key, width, height, thick in [('light',.265,.245,.045),('heavy',.302,.285,.067)]:
            self.box(key+'.plate',[0,1.343,.174],[width,height,thick],'armor','Chest',.23)
            self.box(key+'.panel',[0,1.364,.174+thick*.55],[width*.70,height*.63,.012],'armorPanel','Chest',.20)
            for s in (-1,1):
                self.box(key+'.strap.'+str(s),[s*.102,1.487,.036],[.046,.030,.245],'webbing','Chest')
                self.box(key+'.pouch.'+str(s),[s*.067,1.247,.215],[.096,.095,.045],'armor','Chest')
            self.box(key+'.badge',[0,1.395,.219 if key=='heavy' else .207],[.083,.024,.007],'badge','Chest')
        self.box('pack.main',[0,1.294,-.203],[.281,.351,.135],'pack','Chest',.24)
        self.box('pack.pocket',[0,1.233,-.283],[.225,.166,.045],'trim','Chest',.20)
        self.box('pack.roll',[0,1.491,-.202],[.285,.069,.106],'pack','Chest')
        for s in (-1,1):
            self.box('pack.strap.'+str(s),[s*.118,1.345,.155],[.028,.285,.016],'webbing','Chest')
        # Headwear has its own crown. Footwear remains independent of trousers.
        for key, height, rx, rz, y0 in [('cap',.091,.093,.116,1.713),('helmet',.128,.108,.133,1.684)]:
            points=[]; faces=[]
            for row in range(6):
                angle=row/6*math.pi/2
                for j in range(20):
                    a=j/20*2*math.pi
                    points.append([rx*math.cos(angle)*math.sin(a),y0+height*math.sin(angle),-.008+rz*math.cos(angle)*math.cos(a)])
            points.append([0,y0+height,-.008])
            for row in range(5):
                for j in range(20):
                    a,b=row*20+j,row*20+(j+1)%20;c,d=a+20,b+20
                    faces.extend([[a,c,d],[a,d,b]])
            for j in range(20):faces.append([100+j,120,100+(j+1)%20])
            self.part(key+'.crown',points,faces,[dict(indices=[self.names['Head']],weights=[1])]*len(points),'headwear')
        self.box('cap.visor',[0,1.715,.126],[.168,.012,.139],'headwear','Head',.30)
        for s in (-1,1):
            self.box('helmet.rail.'+str(s),[s*.106,1.727,-.003],[.012,.027,.111],'trim','Head')
        return self

    def pose(self, part, pose):
        transforms={}; skinmat=[]
        for b in self.bones:
            parent=next((q for q in self.bones if q['name']==b['parent']),None)
            position=np.array(b['position'])
            ax,ay,az=np.radians(pose.get(b['name'],[0,0,0]))
            rx=np.array([[1,0,0],[0,np.cos(ax),-np.sin(ax)],[0,np.sin(ax),np.cos(ax)]])
            ry=np.array([[np.cos(ay),0,np.sin(ay)],[0,1,0],[-np.sin(ay),0,np.cos(ay)]])
            rz=np.array([[np.cos(az),-np.sin(az),0],[np.sin(az),np.cos(az),0],[0,0,1]])
            local=np.eye(4);local[:3,:3]=rz@ry@rx
            local[:3,3]=position-(np.array(parent['position']) if parent else 0)
            world=transforms.get(b['parent'],np.eye(4))@local
            transforms[b['name']]=world
            inv=np.eye(4);inv[:3,3]=-position
            skinmat.append(world@inv)
        result=[]
        for q,w in zip(part['p'],part['skin']):
            h=np.append(q,1)
            result.append(sum((skinmat[i]@h)[:3]*value for i,value in zip(w['indices'],w['weights'])))
        return np.asarray(result)


POSES={
    'rest':{},
    'relaxed':{'UpperArm_L':[0,0,-73],'UpperArm_R':[0,0,73],
               'LowerArm_L':[0,-9,0],'LowerArm_R':[0,9,0]},
    'stride':{'UpperArm_L':[20,0,-72],'UpperArm_R':[-24,0,72],
              'LowerArm_L':[0,-32,0],'LowerArm_R':[0,22,0],
              'UpperLeg_L':[-30,0,-3],'LowerLeg_L':[18,0,0],
              'UpperLeg_R':[22,0,3],'LowerLeg_R':[42,0,0]},
    'crouch':{'Spine':[10,0,0],'UpperArm_L':[0,-18,-55],'UpperArm_R':[0,18,55],
               'LowerArm_L':[0,-80,0],'LowerArm_R':[0,80,0],
               'UpperLeg_L':[-65,0,-7],'UpperLeg_R':[-65,0,7],
               'LowerLeg_L':[105,0,0],'LowerLeg_R':[105,0,0],
               'Foot_L':[-40,0,0],'Foot_R':[-40,0,0]},
    'reach':{'UpperArm_L':[0,-25,-20],'UpperArm_R':[0,25,20],
             'LowerArm_L':[0,-80,0],'LowerArm_R':[0,80,0]},
}


def main():
    digest=hashlib.sha256(SOURCE.read_bytes()).hexdigest()
    study=Study().build(); OUT.mkdir(parents=True,exist_ok=True)
    data=dict(parts={},poses=list(POSES),sourceHash=digest,bodyTriangles=len(study.faces))
    report=dict(sourceHash=digest,bodyTriangles=len(study.faces),height=float(np.ptp(study.p[:,1])),
                rigNodes=len(study.bones),productionAssetsModified=False,parts={})
    for key,part in study.parts.items():
        p,f=part['p'],part['f']
        assert np.isfinite(p).all() and f.min()>=0 and f.max()<len(p),key
        area=np.linalg.norm(np.cross(p[f[:,1]]-p[f[:,0]],p[f[:,2]]-p[f[:,0]]),axis=1)/2
        assert area.min()>1e-10,(key,float(area.min()))
        for w in part['skin']:
            assert abs(sum(w['weights'])-1)<1e-5 and len(w['weights'])<=3,key
        posed={name:study.pose(part,pose).round(6).ravel().tolist() for name,pose in POSES.items()}
        data['parts'][key]=dict(poses=posed,faces=f.ravel().tolist(),material=part['material'],
                                regions=part['regions'],smooth=part['smooth'])
        report['parts'][key]=dict(triangles=len(f),vertices=len(p),minimumArea=float(area.min()))
    edges=Counter(tuple(sorted((a,b))) for f in study.faces for a,b in zip(f,np.roll(f,-1)))
    assert all(v==2 for v in edges.values())
    assert len(study.p)-len(edges)+len(study.faces)==2
    report['bodyBoundaryEdges']=sum(v==1 for v in edges.values())
    report['bodyNonManifoldEdges']=sum(v>2 for v in edges.values())
    assert digest==hashlib.sha256(SOURCE.read_bytes()).hexdigest(),'Source changed during build'
    template=(HERE/'preview.html').read_text(encoding='utf-8')
    (OUT/'index.html').write_text(template.replace('__STUDY_DATA__',json.dumps(data,separators=(',',':'))),encoding='utf-8')
    (OUT/'geometry-report.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({k:v for k,v in report.items() if k!='parts'},indent=2))
    print(f'{len(study.parts)} mesh parts -> {OUT / "index.html"}')


if __name__=='__main__':main()
