// Exercise the shipped local WebGL viewer in an isolated headless Edge session.
import {spawn} from 'node:child_process';
import {writeFile, mkdir} from 'node:fs/promises';
import {fileURLToPath, pathToFileURL} from 'node:url';
import path from 'node:path';
const here=path.dirname(fileURLToPath(import.meta.url));
const port=9347;
await mkdir(path.join(here,'.build/EdgeCheck'),{recursive:true});
const proc=spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',[
  '--headless=new','--no-first-run','--no-default-browser-check',`--remote-debugging-port=${port}`,
  `--user-data-dir=${path.join(here,'.build/EdgeCheck')}`,'about:blank'
],{windowsHide:true,stdio:'ignore'});
const delay=ms=>new Promise(r=>setTimeout(r,ms));
let ws,seq=0;const pending=new Map(),errors=[];
function call(method,params={}){
  return new Promise((resolve,reject)=>{
    const id=++seq;const timer=setTimeout(()=>{pending.delete(id);reject(Error(`Timeout: ${method}`))},15000);
    pending.set(id,{resolve:r=>{clearTimeout(timer);resolve(r)},reject:e=>{clearTimeout(timer);reject(e)}});
    ws.send(JSON.stringify({id,method,params}));
  });
}
try{
  let targets;
  for(let i=0;i<100;i++){
    try{targets=await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();if(targets.length)break}catch{}
    await delay(100);
  }
  if(!targets?.length)throw Error('Headless Edge did not start.');
  ws=new WebSocket(targets.find(t=>t.type==='page').webSocketDebuggerUrl);
  await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});
  ws.onmessage=e=>{
    const m=JSON.parse(e.data);
    if(m.id){const p=pending.get(m.id);pending.delete(m.id);if(p)m.error?p.reject(Error(JSON.stringify(m.error))):p.resolve(m.result)}
    if(m.method==='Runtime.exceptionThrown')errors.push(m.params.exceptionDetails);
  };
  await call('Runtime.enable');await call('Page.enable');
  await call('Emulation.setDeviceMetricsOverride',{width:1440,height:1100,deviceScaleFactor:1,mobile:false});
  await call('Page.navigate',{url:pathToFileURL(path.join(here,'Preview/Prototype03_Viewer.html')).href});
  await delay(1500);
  const expression=`(()=>{
    const checks=[];
    function check(label){render();const pixels=new Uint8Array(canvas.width*canvas.height*4);gl.readPixels(0,0,canvas.width,canvas.height,gl.RGBA,gl.UNSIGNED_BYTE,pixels);
      let visible=0,checksum=0;for(let i=0;i<pixels.length;i+=4){if(Math.abs(pixels[i]-232)+Math.abs(pixels[i+1]-237)+Math.abs(pixels[i+2]-235)>30)visible++;checksum=(checksum+pixels[i]*(i%251+1))%2147483647}
      checks.push({label,visible,checksum,glError:gl.getError()});}
    for(const value of ['vertices','relaxed','stress']){const select=document.querySelector('#pose');select.value=value;select.dispatchEvent(new Event('change'));check(value)}
    for(const id of ['front','side','back','top','wire','flat']){document.querySelector('#'+id).click();check(id)}
    document.querySelector('#wire').click();document.querySelector('#flat').click();
    document.querySelector('#pose').value='relaxed';document.querySelector('#pose').dispatchEvent(new Event('change'));
    yaw=.49;elev=.14;render();
    return {stats:document.querySelector('#stats').textContent,checks};
  })()`;
  const result=await call('Runtime.evaluate',{expression,returnByValue:true});
  if(result.exceptionDetails)errors.push(result.exceptionDetails);
  const report={...result.result.value,errors};
  await writeFile(path.join(here,'ViewerValidation.json'),JSON.stringify(report,null,2)+'\n');
  if(errors.length||!report.checks?.length||report.checks.some(c=>c.visible<1000||c.glError!==0))throw Error(JSON.stringify(report));
  if(new Set(report.checks.slice(0,3).map(c=>c.checksum)).size!==3)throw Error('Pose controls did not change the image.');
  const shot=await call('Page.captureScreenshot',{format:'png'});
  await writeFile(path.join(here,'Preview/Prototype03_ViewerCheck.png'),Buffer.from(shot.data,'base64'));
  console.log(JSON.stringify(report,null,2));
}finally{
  if(ws?.readyState===WebSocket.OPEN){try{await call('Browser.close')}catch{}ws.close()}
  else proc.kill();
}
