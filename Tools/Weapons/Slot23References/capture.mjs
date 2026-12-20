import {spawn} from 'node:child_process';
import {writeFile,mkdtemp} from 'node:fs/promises';
import {join,dirname} from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {tmpdir} from 'node:os';

const root=dirname(fileURLToPath(import.meta.url));
const profile=await mkdtemp(join(tmpdir(),'aw-weapon-reference-'));
const browser=spawn('C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',[
  '--headless=new','--remote-debugging-port=9446','--remote-allow-origins=*','--no-first-run',
  '--no-default-browser-check','--disable-background-networking','--disable-extensions',
  '--user-data-dir='+profile,'about:blank'
],{windowsHide:true,stdio:'ignore'});
const delay=ms=>new Promise(r=>setTimeout(r,ms));
let socket;
try{
  let targets;
  for(let i=0;i<80;i++){
    try{targets=await (await fetch('http://127.0.0.1:9446/json')).json();break;}
    catch{await delay(200);}
  }
  if(!targets)throw Error('Isolated browser unavailable');
  socket=new WebSocket(targets.find(x=>x.type==='page').webSocketDebuggerUrl);
  await new Promise((resolve,reject)=>{socket.onopen=resolve;socket.onerror=reject;});
  let id=0;const pending=new Map();
  socket.onmessage=({data})=>{
    const msg=JSON.parse(data);
    if(msg.id){const p=pending.get(msg.id);pending.delete(msg.id);if(p)(msg.error?p.reject(msg.error):p.resolve(msg.result));}
  };
  const send=(method,params={})=>new Promise((resolve,reject)=>{
    const key=++id;pending.set(key,{resolve,reject});socket.send(JSON.stringify({id:key,method,params}));
  });
  const evaluate=async expression=>{
    const r=await send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});
    if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));
    return r.result.value;
  };
  await send('Page.enable');await send('Runtime.enable');
  await send('Emulation.setDeviceMetricsOverride',{width:1500,height:1200,deviceScaleFactor:1,mobile:false});
  const checks=[];
  for(const slot of [2,3]){
    await send('Page.navigate',{url:pathToFileURL(join(root,`slot${slot}.html`)).href});
    for(let i=0;i<50;i++){
      await delay(150);
      if(await evaluate(`document.readyState==='complete' && document.querySelectorAll('img').length===6 && [...document.images].every(i=>i.complete && i.naturalWidth>0)`))break;
    }
    const result=await evaluate(`(()=>{const s=document.querySelector('.sheet'),r=s.getBoundingClientRect();return {width:r.width,height:r.height,images:[...document.images].map(i=>({alt:i.alt,loaded:i.complete&&i.naturalWidth>0})),overflow:[...document.querySelectorAll('.card')].filter(c=>c.scrollWidth>c.clientWidth).map(c=>c.id),text:document.body.innerText}})()`);
    if(result.images.length!==6||result.images.some(i=>!i.loaded)||result.overflow.length)throw Error(JSON.stringify(result));
    const shot=await send('Page.captureScreenshot',{format:'png',captureBeyondViewport:true,clip:{x:0,y:0,width:result.width,height:result.height,scale:1}});
    await writeFile(join(root,`slot${slot}-references.png`),Buffer.from(shot.data,'base64'));
    checks.push({slot,...result});
  }
  await writeFile(join(root,'review-check.json'),JSON.stringify(checks,null,2));
  console.log(JSON.stringify(checks.map(({slot,width,height,images,overflow})=>({slot,width,height,images:images.length,allLoaded:images.every(i=>i.loaded),overflow}))));
  await send('Browser.close');
}finally{
  if(socket)socket.close();browser.kill();
}
