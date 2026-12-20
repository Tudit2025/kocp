import {spawn} from 'node:child_process';
import {writeFile,mkdir} from 'node:fs/promises';
import {fileURLToPath,pathToFileURL} from 'node:url';
import path from 'node:path';
const here=path.dirname(fileURLToPath(import.meta.url)),out=path.resolve(here,'../../output/character-body05'),port=9365;
await mkdir(path.join(out,'browser-profile'),{recursive:true});
const proc=spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',['--headless=new','--no-first-run','--no-default-browser-check',`--remote-debugging-port=${port}`,`--user-data-dir=${path.join(out,'browser-profile')}`,'about:blank'],{windowsHide:true,stdio:'ignore'});
const delay=ms=>new Promise(r=>setTimeout(r,ms));let ws,id=0;const pending=new Map(),errors=[];
function call(method,params={}){return new Promise((resolve,reject)=>{const seq=++id,timer=setTimeout(()=>{pending.delete(seq);reject(Error(method+' timeout'))},20000);pending.set(seq,{resolve:v=>{clearTimeout(timer);resolve(v)},reject:e=>{clearTimeout(timer);reject(e)}});ws.send(JSON.stringify({id:seq,method,params}))})}
async function evaluate(expression){const r=await call('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value}
async function screenshot(name){const s=await call('Page.captureScreenshot',{format:'png'});await writeFile(path.join(out,name),Buffer.from(s.data,'base64'))}
try{
 let targets;for(let i=0;i<100;i++){try{targets=await(await fetch(`http://127.0.0.1:${port}/json/list`)).json();if(targets.length)break}catch{}await delay(100)}if(!targets?.length)throw Error('Edge did not start');
 ws=new WebSocket(targets.find(t=>t.type==='page').webSocketDebuggerUrl);await new Promise((r,j)=>{ws.onopen=r;ws.onerror=j});ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.id){const p=pending.get(m.id);pending.delete(m.id);if(p)m.error?p.reject(Error(JSON.stringify(m.error))):p.resolve(m.result)}if(m.method==='Runtime.exceptionThrown')errors.push(m.params.exceptionDetails)};
 await call('Runtime.enable');await call('Page.enable');await call('Emulation.setDeviceMetricsOverride',{width:1560,height:1150,deviceScaleFactor:1,mobile:false});await call('Page.navigate',{url:pathToFileURL(path.join(out,'index.html')).href});await delay(800);
 const report=await evaluate(`(()=>{const d=bodyStudy,gl=d.gl,checks=[];function check(label){d.render();const p=new Uint8Array(gl.drawingBufferWidth*gl.drawingBufferHeight*4);gl.readPixels(0,0,gl.drawingBufferWidth,gl.drawingBufferHeight,gl.RGBA,gl.UNSIGNED_BYTE,p);let visible=0,sum=0;for(let i=0;i<p.length;i+=4){if(p[i]<180)visible++;sum=(sum+p[i]*(i%211+1))%2147483647}if(visible<1000||gl.getError())throw Error('Render failed: '+label);checks.push({label,visible,checksum:sum})}for(const pose of ['reference','tpose','relaxed','bend']){document.querySelector('#pose').value=pose;document.querySelector('#pose').dispatchEvent(new Event('change'));check(pose)}for(const view of ['front','side','back','sheet','top','three']){document.querySelector('[data-view="'+view+'"]').click();check(view)}for(const toggle of ['wire','guides','briefs','clay']){document.querySelector('#'+toggle).click();check(toggle);document.querySelector('#'+toggle).click()}return {checks,error:document.querySelector('#error').textContent}})()`);
 if(report.error||errors.length)throw Error(JSON.stringify({report,errors}));
 const topology=await evaluate(`({triangles:mesh.count/3,lineVertices:lines.count,expectedLineVertices:body.faces.length*2})`);
 if(topology.lineVertices!==topology.expectedLineVertices)throw Error('Wireframe edge count differs from triangle topology');
 await evaluate(`document.querySelector('#pose').value='relaxed';document.querySelector('#pose').dispatchEvent(new Event('change'))`);
 await screenshot('Body05_ThreeQuarter.png');
 await evaluate(`document.querySelector('#clay').click()`);await screenshot('Body05_Clay.png');
 await evaluate(`document.querySelector('[data-view="sheet"]').click()`);await screenshot('Body05_Orthographic.png');
 await evaluate(`document.querySelector('#pose').value='reference';document.querySelector('#pose').dispatchEvent(new Event('change'));document.querySelector('[data-view="front"]').click();document.querySelector('#wire').click()`);await screenshot('Body05_Topology.png');
 await evaluate(`document.querySelector('#wire').click();document.querySelector('#pose').value='relaxed';document.querySelector('#pose').dispatchEvent(new Event('change'));document.querySelector('[data-view="top"]').click()`);await screenshot('Body05_TopDown.png');
 await evaluate(`document.querySelector('#pose').value='bend';document.querySelector('#pose').dispatchEvent(new Event('change'));document.querySelector('[data-view="three"]').click()`);await screenshot('Body05_Bent.png');
 await evaluate(`document.querySelector('#pose').value='relaxed';document.querySelector('#pose').dispatchEvent(new Event('change'))`);
 await call('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:true});await evaluate(`document.querySelector('[data-view="three"]').click()`);await delay(100);const mobile=await evaluate(`({width:innerWidth,scroll:document.documentElement.scrollWidth})`);if(mobile.scroll>mobile.width)throw Error('Mobile overflow');await screenshot('Body05_Mobile.png');
 await writeFile(path.join(out,'browser-report.json'),JSON.stringify({checks:report.checks,topology,mobile,errors},null,2)+'\n');console.log(JSON.stringify({checks:report.checks.length,topology,mobile,errors}));
}finally{if(ws?.readyState===WebSocket.OPEN){try{await call('Browser.close')}catch{}ws.close()}else proc.kill()}
