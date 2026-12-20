import {spawn} from 'node:child_process';
import {mkdtemp,writeFile,mkdir} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
const out=process.cwd()+'/output/armed-run-review';
const profile=await mkdtemp(join(tmpdir(),'kocp-run-reference-'));
const browser=spawn('C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',[
 '--headless=new','--remote-debugging-port=9346','--remote-allow-origins=*','--no-first-run',
 '--no-default-browser-check','--user-data-dir='+profile,'about:blank'],{windowsHide:true,stdio:'ignore'});
const delay=ms=>new Promise(r=>setTimeout(r,ms));
let socket;
try {
 let targets; for(let i=0;i<60;i++){try{targets=await(await fetch('http://127.0.0.1:9346/json')).json();break}catch{await delay(250)}}
 socket=new WebSocket(targets.find(x=>x.type==='page').webSocketDebuggerUrl);
 await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject});
 let id=0;const pending=new Map();
 socket.onmessage=({data})=>{const m=JSON.parse(data);if(m.id){const p=pending.get(m.id);pending.delete(m.id);if(p)(m.error?p.reject(m.error):p.resolve(m.result))}};
 const send=(method,params={})=>new Promise((resolve,reject)=>{const key=++id;pending.set(key,{resolve,reject});socket.send(JSON.stringify({id:key,method,params}))});
 const evaluate=async(expression)=>{const x=await send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(x.exceptionDetails)throw Error(JSON.stringify(x.exceptionDetails));return x.result.value};
 await send('Page.enable');await send('Runtime.enable');
 await send('Emulation.setDeviceMetricsOverride',{width:1280,height:900,deviceScaleFactor:1,mobile:false});
 const url='https://motioncaptureonline.com/#!/view/YXNzZXRzL1JpZmxlIFBybyAtIEFuaW1hdGlvbiBQbGF5ZXIvUmlmbGUgUHJvIC0gQW5pbWF0aW9uIFBsYXllci5mYng=';
 await send('Page.navigate',{url});await delay(3000);
 await evaluate('document.getElementById("playbtnonclick")?.click()');
 let ready=false;
 for(let i=0;i<60;i++){ready=await evaluate('!!window.AppUI?.viewer?.animations?.length');if(ready)break;await delay(1000)}
 if(!ready)throw Error('Public viewer failed to load: '+await evaluate('document.body.innerText.slice(0,1500)'));
 const data=await evaluate('({animations:AppUI.viewer.animations.map((x,i)=>({i,name:x.name,duration:x.duration})),viewerKeys:Object.keys(AppUI.viewer),camera:AppUI.viewer.camera?.position,controls:AppUI.viewer.controls?.target})');
 await writeFile(out+'/reference-viewer.json',JSON.stringify({url,...data},null,2));
 console.log(JSON.stringify({runs:data.animations.filter(x=>['W2_Run_F_Loop','W2_Jog_F_Loop','W2_Jog_Aim_F_Loop'].includes(x.name))}));
 await delay(8000);
 await evaluate(`(()=>{const v=AppUI.viewer; AppUI.playAnimation(193); v.manualMode=true; v.controls.enabled=false; v.controls.target.set(0,95,0); v.camera.fov=40;v.camera.position.set(-400,100,0); v.camera.lookAt(0,95,0);v.camera.updateProjectionMatrix();v.action.paused=false;v.updateSlider(0.2);v.action.paused=true;v.renderer.render(v.scene,v.camera);})()`);
 await delay(500);
 const shot=await send('Page.captureScreenshot',{format:'png'});await writeFile(out+'/reference-viewer.png',Buffer.from(shot.data,'base64'));
 console.log(await evaluate('({loader:getComputedStyle(document.querySelector(".loaderpage")).display,canvas:[...document.querySelectorAll("canvas")].map(x=>({w:x.width,h:x.height})),body:document.body.innerText.slice(-600)})'));
 await mkdir(out+'/reference-frames',{recursive:true});
 for(let frame=0;frame<18;frame++){
  const pose=await evaluate(`(()=>{const v=AppUI.viewer;v.action.paused=false;v.updateSlider(${frame/30});v.action.paused=true;v.scene.updateMatrixWorld(true);let hip;v.mixer.getRoot().traverse(o=>{if(o.isBone&&/hips|pelvis/i.test(o.name)&&!hip)hip=o;});if(!hip)throw Error('Reference hips not found');const p=hip.getWorldPosition(v.controls.target.clone());v.controls.update=()=>{};v.controls.target.set(p.x,95,p.z);v.camera.position.set(p.x-400,100,p.z);v.camera.lookAt(p.x,95,p.z);v.renderer.render(v.scene,v.camera);return {time:v.action.time,hip:hip.name,p};})()`);
  if(frame===0)console.log(JSON.stringify(pose));
  await delay(60);
  const png=await send('Page.captureScreenshot',{format:'png'});
  await writeFile(out+'/reference-frames/'+String(frame).padStart(4,'0')+'.png',Buffer.from(png.data,'base64'));
 }
 console.log('REFERENCE_CAPTURE_OK 18 frames, 30 fps, original 0.6 second loop');
}finally{if(socket)socket.close();browser.kill();}
