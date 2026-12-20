"""Derive the monochrome set from the previously validated local ComfyUI graph."""
from pathlib import Path
import json,hashlib,shutil

root=Path(__file__).resolve().parents[2]
task=root/'Tools/WeaponHud'
prior=Path(r'C:/Users/11447/Desktop/wkp/comfyui_park_hud')
source=Path(r'C:/Users/11447/Desktop/wkp/texs_normalized')
for sub in ['workflows','references','references_exact','generated','runtime/user','runtime/temp','runtime/input']:
 (task/sub).mkdir(parents=True,exist_ok=True)
catalog=json.loads((root/'Tools/Weapons/catalog.json').read_text(encoding='utf-8-sig'))
prompt='''Create a monochrome white weapon HUD pictogram from the single reference weapon. Preserve its identity and exact side-view proportions: barrel length, stock, sights, grip, magazine, trigger guard, orientation and all distinctive large openings. One whole weapon, centered horizontally, facing the same direction as the reference, generous empty margins, landscape 2:1 canvas.
Use one opaque pure white #FFFFFF silhouette. Remove photographic lighting, shading, texture, gradients, color panels and tiny mechanical detail. Preserve the stock and trigger openings as transparent negative space represented by the background color. Keep only a few essential negative-space separations for small-size readability. No labels, letters, numbers, badges, shadow, glow or outer stroke.
The entire background and every enclosed opening must be uniform pure magenta #FF00FF. No magenta on solid weapon parts. No scenery, no checkerboard, no extra objects. This is a game interface icon, clean and recognizable at 100 pixels wide.'''
graph=json.loads((prior/'ParkGuide_WeaponHUD_FLUX2_Local_api.json').read_text(encoding='utf-8'))
graph['1']['inputs'].update(directory=str(task/'references'),pattern='*.png',start=0,limit=12)
graph['6']['inputs']['text']=prompt
graph['18']['inputs']['subfolder']='weapon_hud_mono/raw'
graph['19']['inputs'].update(stroke=0,padding=16,palette='#FFFFFF,#FFFFFF')
graph['20']['inputs']['subfolder']='weapon_hud_mono'
graph['6']['_meta']['title']='Monochrome weapon silhouette / preserve identity'
graph['19']['_meta']['title']='White only / transparent alpha / no outer stroke'
graph['20']['_meta']['title']='Export 512 x 256 RGBA'
ui=json.loads((prior/'ParkGuide_WeaponHUD_FLUX2_Local.json').read_text(encoding='utf-8'))
for node in ui['nodes']:
 ident=str(node['id'])
 if ident not in graph: continue
 node['title']=graph[ident].get('_meta',{}).get('title',node.get('title',node['type']))
 if ident=='1': node['widgets_values']=[str(task/'references'),'*.png',0,12]
 elif ident=='6': node['widgets_values']=[prompt]
 elif ident=='18': node['widgets_values']=['weapon_hud_mono/raw']
 elif ident=='19': node['widgets_values']=[512,256,16,0,'#FF00FF',120,35,True,'#FFFFFF,#FFFFFF']
 elif ident=='20': node['widgets_values']=['weapon_hud_mono']
manifest=[]
for entry in catalog['items']:
 path=root/entry['referenceImage'] if entry.get('referenceImage') else source/(entry['id']+'.png')
 shutil.copy2(path,task/'references'/(entry['id']+'.png'))
 if entry['id'] in ('bm4','m500'):shutil.copy2(path,task/'references_exact'/path.name)
 manifest.append({'id':entry['id'],'name':entry['name'],'reference':str(path),'sha256':hashlib.sha256(path.read_bytes()).hexdigest(), 'renderMethod':'UnityMesh' if entry['id']=='gali' else 'ComfyUI'})
for name,data in [('WeaponHUD_Monochrome_FLUX2_api.json',graph),('WeaponHUD_Monochrome_FLUX2.json',ui)]:
 (task/'workflows'/name).write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
(task/'manifest.json').write_text(json.dumps({'prior_workflow':str(prior/'ParkGuide_WeaponHUD_FLUX2_Local_api.json'),'items':manifest},ensure_ascii=False,indent=2),encoding='utf-8')
(task/'prompt.txt').write_text(prompt,encoding='utf-8')
shutil.copy2(prior/'custom_nodes/park_hud/processing.py',task/'park_hud_processing.py')
exact=json.loads((prior/'ParkGuide_WeaponHUD_LocalRenderFinish_api.json').read_text(encoding='utf-8'))
exact['1']['inputs'].update(directory=str(task/'references_exact'),pattern='*.png',start=0,limit=2)
exact['19']['inputs'].update(padding=16,stroke=0,key_color='#FFFFFF',key_tolerance=35,key_softness=35,palette='#FFFFFF,#FFFFFF')
exact['20']['inputs']['subfolder']='weapon_hud_mono/exact'
exact_ui=json.loads((prior/'ParkGuide_WeaponHUD_LocalRenderFinish.json').read_text(encoding='utf-8'))
for node in exact_ui['nodes']:
 if node['id']==1:node['widgets_values']=[str(task/'references_exact'),'*.png',0,2]
 elif node['id']==19:node['widgets_values']=[512,256,16,0,'#FFFFFF',35,35,True,'#FFFFFF,#FFFFFF']
 elif node['id']==20:node['widgets_values']=['weapon_hud_mono/exact']
for name,data in [('WeaponHUD_ExactShotgunFinish_api.json',exact),('WeaponHUD_ExactShotgunFinish.json',exact_ui)]:
 (task/'workflows'/name).write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
print('Prepared',len(manifest),'weapon references and both ComfyUI workflow formats.')
