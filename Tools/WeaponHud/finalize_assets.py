"""Import reviewed outputs; retain exact shotgun geometry through the same ParkHUDFinish function."""
from pathlib import Path
import json,hashlib
import numpy as np
from PIL import Image,ImageDraw,ImageFont
from park_hud_processing import finish_icon

task=Path(__file__).resolve().parent
destination=task.parents[1]/'Assets/Resources/CombatHud/Weapons'
destination.mkdir(parents=True,exist_ok=True)
manifest=json.loads((task/'manifest.json').read_text(encoding='utf-8'))
checks=[]
for entry in manifest['items']:
 identifier=entry['id']
 if entry.get('renderMethod')=='UnityMesh':
  img=Image.open(destination/(identifier+'.png')).convert('RGBA')
  method='Unity mesh silhouette; regenerate with Tools/Weapons/build-gali.ps1'
 elif identifier in ('bm4','m500'):
  # FLUX added nonexistent detachable magazines to both tube-fed shotguns.
  # Their source backgrounds are white, so the original finish node can extract the exact silhouette.
  img,_=finish_icon(Image.open(task/'references_exact'/(identifier+'.png')),
    padding=16,stroke=0,key_color='#FFFFFF',key_tolerance=35,key_softness=35,palette='#FFFFFF,#FFFFFF')
  method='Reference silhouette + original ParkHUDFinish (white key); removes AI-invented magazine'
 else:
  candidates=sorted((task/'generated/weapon_hud_mono').glob(identifier+'_*.png'))
  if not candidates:raise RuntimeError('Missing output '+identifier)
  img=Image.open(candidates[-1]).convert('RGBA')
  method='FLUX.2 reference-conditioned output + ParkHUDFinish'
 pixels=np.array(img);alpha=pixels[:,:,3]
 if img.size!=(512,256):raise RuntimeError('Wrong dimensions: '+identifier)
 if alpha.max()!=255 or not (300 < np.count_nonzero(alpha) < alpha.size*.65):raise RuntimeError('Invalid foreground: '+identifier)
 if np.any(alpha[0]) or np.any(alpha[-1]) or np.any(alpha[:,0]) or np.any(alpha[:,-1]):raise RuntimeError('Clipped icon: '+identifier)
 pixels[:,:,:3]=np.where(alpha[:,:,None]>0,255,0)
 img=Image.fromarray(pixels);target=destination/(identifier+'.png');img.save(target)
 checks.append({'id':identifier,'method':method,'size':list(img.size),'bounds':list(img.getbbox()),
  'foreground_pixels':int(np.count_nonzero(alpha)),'sha256':hashlib.sha256(target.read_bytes()).hexdigest()})
sheet=Image.new('RGB',(1200,740),'#111214');draw=ImageDraw.Draw(sheet)
try:font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',18)
except OSError:font=ImageFont.load_default()
for i,entry in enumerate(manifest['items']):
 x=24+(i%3)*392;y=16+(i//3)*180
 icon=Image.open(destination/(entry['id']+'.png')).convert('RGBA');icon.thumbnail((360,150))
 sheet.paste(icon,(x,y),icon);draw.text((x+12,y+148),entry['id'],font=font,fill='white')
sheet.save(task/'weapon-hud-contact-sheet.png')
(task/'verification.json').write_text(json.dumps({'count':len(checks),'results':checks},indent=2),encoding='utf-8')
print('Imported',len(checks),'reviewed white alpha HUD textures.')
