"""Independent checks on exported source: rest-pose crossings and rig contracts.

Crossing check excludes adjacent triangles and coplanar contacts. It is not a
proof that all animation poses are free of self-intersection.
"""
from pathlib import Path
from collections import Counter
import json
import numpy as np

HERE=Path(__file__).resolve().parent

def crossings(vertices,faces):
    tris=vertices[faces];lo=tris.min(axis=1);hi=tris.max(axis=1)
    result=set();eps=1e-8
    for i,tri in enumerate(tris):
        mask=np.all(hi>lo[i]+eps,axis=1)&np.all(lo<hi[i]-eps,axis=1)
        mask[:i+1]=False
        mask&=~np.any(np.isin(faces,faces[i]),axis=1)
        js=np.flatnonzero(mask)
        if not len(js):continue
        for reverse in (False,True):
            a=tris[js] if reverse else np.broadcast_to(tri,(len(js),3,3))
            b=np.broadcast_to(tri,(len(js),3,3)) if reverse else tris[js]
            e1=b[:,1]-b[:,0];e2=b[:,2]-b[:,0]
            for k in range(3):
                origin=a[:,k];direction=a[:,(k+1)%3]-origin
                h=np.cross(direction,e2);det=np.einsum('ij,ij->i',e1,h)
                valid=np.abs(det)>1e-12
                inv=np.divide(1,det,out=np.zeros_like(det),where=valid)
                s=origin-b[:,0];u=np.einsum('ij,ij->i',s,h)*inv
                q=np.cross(s,e1);v=np.einsum('ij,ij->i',direction,q)*inv
                t=np.einsum('ij,ij->i',e2,q)*inv
                hits=valid&(u>eps)&(v>eps)&(u+v<1-eps)&(t>eps)&(t<1-eps)
                for j in js[hits]:result.add((i,int(j)))
    return sorted(result)

def main():
    source=json.loads((HERE/'mesh.json').read_text(encoding='utf-8'))
    v=np.array([[p[k] for k in ('x','y','z')] for p in source['positions']])
    f=np.array(source['triangles']).reshape(-1,3)
    edges=Counter(tuple(sorted((int(a),int(b)))) for tri in f for a,b in zip(tri,np.roll(tri,-1)))
    assert all(count==2 for count in edges.values())
    assert np.isfinite(v).all() and f.min()>=0 and f.max()<len(v)
    assert len(f)<=source['triangleBudget']
    assert abs(np.ptp(v[:,1])-1.80)<1e-6
    assert len(source['bones'])==22
    previous=json.loads((HERE.parent/'CharacterPrototype02/mesh.json').read_text(encoding='utf-8'))
    assert [(b['name'],b['parent'],b['human']) for b in source['bones']]==[(b['name'],b['parent'],b['human']) for b in previous['bones']]
    for skin in source['skin']:
        assert 1<=len(skin['indices'])<=3 and len(skin['indices'])==len(skin['weights'])
        assert all(0<=i<22 for i in skin['indices'])
        assert all(np.isfinite(w) and w>0 for w in skin['weights'])
        assert abs(sum(skin['weights'])-1)<1e-6
    hits=crossings(v,f)
    report=dict(restPoseNonAdjacentTriangleCrossings=len(hits),crossingPairs=hits,
                limitations='Segment/triangle check excludes adjacent triangles and coplanar contact; does not certify all animation poses.',
                skeletonNamesHierarchyAndHumanoidMapMatchPrototype02=True,
                weightsNormalized=True,triangleBudgetRespected=True)
    (HERE/'Verification.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    print(json.dumps(report,indent=2))
    assert not hits, 'Rest-pose mesh has non-adjacent triangle crossings.'

if __name__=='__main__':main()
