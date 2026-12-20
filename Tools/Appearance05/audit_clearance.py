"""Rest-pose surface probes; animation regression remains in Unity tests."""
import json
from pathlib import Path
import numpy as np
import build_clothes as g
root=Path(__file__).resolve().parents[2]
report={}
for m in json.loads((root/'Tools/Appearance05/clothes.json').read_text())['meshes']:
 if not m['name'].startswith(('Armor','Pack','Cap','Helmet')):continue
 p=np.array([[v[k] for k in 'xyz'] for v in m['positions']]);f=np.array(m['groups'][0]['triangles']).reshape(-1,3)
 distances=[]
 for q in p[f].mean(1):
  surface,n,w=g.sample(q);distances.append(float((q-surface)@n))
 report[m['name']]={'samples':len(distances),'insideBody':sum(d<-.001 for d in distances),'minimumMm':round(min(distances)*1000,2)}
 assert min(distances)>=-.001,(m['name'],min(distances))
 if m['name'].startswith('Armor'):assert min(distances)>=.010,(m['name'],'inner clothing clearance')
(root/'output/appearance05/clearance-report.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report,indent=2))
