import {spawn} from 'node:child_process';
import {writeFile,mkdtemp} from 'node:fs/promises';
import {join,dirname} from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {tmpdir} from 'node:os';

const root=dirname(fileURLToPath(import.meta.url));
const profile=await mkdtemp(join(tmpdir(),'aw-slot23-review-'));
const browser=spawn('C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',[
  '--headless=new','--remote-debugging-port=9452','--remote-allow-origins=*','--no-first-run','--no-default-browser-check',
  '--disable-background-networking','--disable-extensions','--user-data-dir='+profile,'about:blank'
],{windowsHide:true,stdio:'ignore'});
const delay=ms=>new Promise(r=>setTimeout(r,ms));let socket;
try{
  let targets;
  for(let i=0;i<70;i++){try{targets=await(await fetch('http://127.0.0.1:9452/json')).json();break;}catch{await delay(200);}}
  if(!targets)throw Error('Review browser unavailable');
  socket=new WebSocket(targets.find(t=>t.type==='page').webSocketDebuggerUrl);
  await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject;});
  let id=0;const pending=new Map();
  socket.onmessage=({data})=>{const m=JSON.parse(data);if(m.id){const p=pending.get(m.id);pending.delete(m.id);if(p)(m.error?p.reject(m.error):p.resolve(m.result));}};
  const send=(method,params={})=>new Promise((resolve,reject)=>{const key=++id;pending.set(key,{resolve,reject});socket.send(JSON.stringify({id:key,method,params}));});
  const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value;};
  await send('Page.enable');await send('Runtime.enable');await send('Emulation.setDeviceMetricsOverride',{width:1440,height:1000,deviceScaleFactor:1,mobile:false});
  const checks=[];
  for(const name of ['overview','back-carry','review']){
    await send('Page.navigate',{url:pathToFileURL(join(root,name+'.html')).href});
    for(let i=0;i<70;i++){await delay(100);if(await evaluate("document.readyState==='complete' && [...document.images].every(i=>i.complete&&i.naturalWidth>0)"))break;}
    const result=await evaluate("(()=>({width:document.documentElement.scrollWidth,height:document.documentElement.scrollHeight,images:[...document.images].map(i=>({alt:i.alt,loaded:i.complete&&i.naturalWidth>0})),overflow:document.documentElement.scrollWidth>innerWidth}))()");
    if(result.images.some(i=>!i.loaded)||result.overflow)throw Error(JSON.stringify(result));
    if(name!=='review'){
      const shot=await send('Page.captureScreenshot',{format:'png',captureBeyondViewport:true,clip:{x:0,y:0,width:result.width,height:result.height,scale:1}});
      await writeFile(join(root,name+'.png'),Buffer.from(shot.data,'base64'));
    }else{
      for(const weapon of ['glock18','m9a3','sw686','m72','nlaw','chinalake','m32a1','r10','repeater'])for(const pose of ['aim','sprint','kneel','reload']){
        await evaluate(`document.querySelector('#weapon').value='${weapon}';document.querySelector('#pose').value='${pose}';document.querySelector('#weapon').dispatchEvent(new Event('change'))`);
        const loaded=await evaluate("new Promise(r=>{const i=document.querySelector('#action');if(i.complete)r(i.naturalWidth>0);else{i.onload=()=>r(true);i.onerror=()=>r(false)}})");
        if(!loaded)throw Error(weapon+' '+pose+' image missing');
      }
      result.actionViews=36;
    }
    checks.push({page:name,...result});
  }
  await writeFile(join(root,'PageValidation.json'),JSON.stringify(checks,null,2));
  console.log(JSON.stringify(checks.map(({page,images,actionViews,overflow})=>({page,images:images.length,actionViews,overflow}))));
  await send('Browser.close');
}finally{if(socket)socket.close();browser.kill();}
