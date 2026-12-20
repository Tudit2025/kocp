"""Submit the local graph, retain raw output, validate and import white alpha icons."""
from pathlib import Path
import json,time,urllib.request

task=Path(__file__).resolve().parent
root=task.parents[1]
server='http://127.0.0.1:8190'
def request(path,payload=None):
 data=None if payload is None else json.dumps(payload).encode()
 req=urllib.request.Request(server+path,data=data,headers={'Content-Type':'application/json'})
 with urllib.request.urlopen(req,timeout=30) as response:return json.load(response)

graph=json.loads((task/'workflows/WeaponHUD_Monochrome_FLUX2_api.json').read_text(encoding='utf-8'))
for attempt in range(90):
 try: schemas=request('/object_info');break
 except Exception:
  if attempt==89:raise
  time.sleep(2)
for node in graph.values():
 if node['class_type'] not in schemas:raise RuntimeError('Missing node: '+node['class_type'])
run=request('/prompt',{'prompt':graph,'client_id':'kocp-weapon-hud-mono'})
(task/'run.json').write_text(json.dumps(run,indent=2),encoding='utf-8')
if run.get('node_errors'):raise RuntimeError(str(run))
identifier=run['prompt_id'];print('Submitted',identifier,flush=True)
while True:
 history=request('/history/'+identifier)
 if identifier in history:
  result=history[identifier]
  if result['status'].get('status_str')=='error':
   (task/'run-result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
   raise RuntimeError(str(result['status']))
  if result['status'].get('completed'):break
 time.sleep(3)
(task/'run-result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
import runpy,subprocess,os
try:
 import scipy
except ImportError:
 finish_python=os.environ.get('KOCP_COMFY_PYTHON',r'D:\Comfy-Desktop\ComfyUI-Installs\t1t\ComfyUI\.venv\Scripts\python.exe')
 subprocess.run([finish_python,'-B',str(task/'finalize_assets.py')],check=True)
else:
 runpy.run_path(str(task/'finalize_assets.py'),run_name='__main__')
