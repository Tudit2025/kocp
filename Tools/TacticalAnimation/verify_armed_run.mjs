import {spawn} from 'node:child_process';
import {mkdtemp,writeFile,readFile,access} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import {join,resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
const out=resolve(process.argv[2]||'output/armed-run-review'),profile=await mkdtemp(join(tmpdir(),'kocp-run-check-'));
const browser=spawn('C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',['--headless=new','--remote-debugging-port=9348','--remote-allow-origins=*','--no-first-run','--user-data-dir='+profile,'about:blank'],{windowsHide:true,stdio:'ignore'});
const delay=ms=>new Promise(r=>setTimeout(r,ms));let socket;
try{
 let targets;for(let i=0;i<50;i++){try{targets=await(await fetch('http://127.0.0.1:9348/json')).json();break}catch{await delay(200)}}
 socket=new WebSocket(targets.find(x=>x.type==='page').webSocketDebuggerUrl);await new Promise((r,j)=>{socket.onopen=r;socket.onerror=j});
 let id=0;const pending=new Map(),errors=[];
 socket.onmessage=({data})=>{const m=JSON.parse(data);if(m.id){const p=pending.get(m.id);pending.delete(m.id);if(p)(m.error?p.j(m.error):p.r(m.result))}if(m.method==='Runtime.exceptionThrown')errors.push(m.params.exceptionDetails)};
 const send=(method,params={})=>new Promise((r,j)=>{const i=++id;pending.set(i,{r,j});socket.send(JSON.stringify({id:i,method,params}))});
 const evaluate=async expression=>(await send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true})).result.value;
 await send('Page.enable');await send('Runtime.enable');await send('Emulation.setDeviceMetricsOverride',{width:1280,height:1000,deviceScaleFactor:1,mobile:false});
 await send('Page.navigate',{url:pathToFileURL(join(out,'review.html')).href});await delay(2500);
 const state=await evaluate(`({title:document.title,videos:[...document.querySelectorAll('video')].map(v=>({duration:v.duration,width:v.videoWidth,height:v.videoHeight,error:v.error?.message||null})),images:[...document.images].map(i=>({src:i.getAttribute('src'),loaded:i.complete&&i.naturalWidth>0})),overflow:document.documentElement.scrollWidth>innerWidth})`);
 await evaluate(`document.querySelector('[data-rate="0.5"]').click()`);state.halfSpeed=await evaluate('document.querySelector("#compare").playbackRate');
 await evaluate(`document.querySelector('[data-rate="1"]').click();document.querySelector('#next').click()`);state.stepTime=await evaluate('document.querySelector("#compare").currentTime');
 const png=await send('Page.captureScreenshot',{format:'png'});await writeFile(join(out,'review-preview.png'),Buffer.from(png.data,'base64'));
 const html=await readFile(join(out,'review.html'),'utf8');state.missingFiles=[];
 for(const [,href] of html.matchAll(/(?:src|href)="([^"#]+)"/g)){if(/^(https?:|data:)/.test(href))continue;try{await access(resolve(out,href))}catch{state.missingFiles.push(href)}}
 state.errors=errors;await writeFile(join(out,'verification.json'),JSON.stringify(state,null,2));
 if(state.videos[0].duration!==4||state.videos[1].duration!==10||state.videos.some(v=>v.error)||state.images.some(i=>!i.loaded)||state.missingFiles.length||errors.length||state.halfSpeed!==.5)throw Error(JSON.stringify(state));
 console.log(JSON.stringify(state));
}finally{socket?.close();browser.kill()}
