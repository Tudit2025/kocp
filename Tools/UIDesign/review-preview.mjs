import {spawn} from 'node:child_process';
import {mkdtempSync,readFileSync,writeFileSync,existsSync,mkdirSync} from 'node:fs';
import {tmpdir} from 'node:os';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

const here=path.dirname(fileURLToPath(import.meta.url));
const out=path.join(here,'Preview');
mkdirSync(out,{recursive:true});
const profile=mkdtempSync(path.join(tmpdir(),'kocp-ui-review-'));
const browser=spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',[
  '--headless=new','--disable-gpu','--remote-debugging-port=0','--no-first-run',
  '--no-default-browser-check','--disable-background-networking',`--user-data-dir=${profile}`,'about:blank'
],{windowsHide:true,stdio:'ignore'});
const delay=ms=>new Promise(r=>setTimeout(r,ms));
let ws;
try{
  for(let i=0;i<100&&!existsSync(path.join(profile,'DevToolsActivePort'));i++)await delay(100);
  const port=readFileSync(path.join(profile,'DevToolsActivePort'),'utf8').split('\n')[0];
  const targets=await (await fetch(`http://127.0.0.1:${port}/json`)).json();
  ws=new WebSocket(targets.find(t=>t.type==='page').webSocketDebuggerUrl);
  await new Promise((r,j)=>{ws.addEventListener('open',r,{once:true});ws.addEventListener('error',j,{once:true});});
  let id=0;const pending=new Map(),contexts=new Map(),exceptions=[];
  ws.addEventListener('message',event=>{const m=JSON.parse(event.data);if(m.id){const p=pending.get(m.id);if(p){pending.delete(m.id);m.error?p.reject(m.error):p.resolve(m.result);}}if(m.method==='Target.attachedToTarget')call('Runtime.enable',{},m.params.sessionId).catch(()=>{});if(m.method==='Runtime.executionContextCreated')contexts.set((m.sessionId||'')+'/'+m.params.context.id,{id:m.params.context.id,sessionId:m.sessionId});if(m.method==='Runtime.executionContextDestroyed')contexts.delete((m.sessionId||'')+'/'+m.params.executionContextId);if(m.method==='Runtime.exceptionThrown')exceptions.push(m.params.exceptionDetails.text+' '+(m.params.exceptionDetails.exception?.description||''));});
  const call=(method,params={},sessionId)=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params,...(sessionId?{sessionId}:{})}));});
  await call('Page.enable');await call('Runtime.enable');
  await call('Target.setAutoAttach',{autoAttach:true,waitForDebuggerOnStart:false,flatten:true});
  await call('Emulation.setDeviceMetricsOverride',{width:1056,height:990,deviceScaleFactor:1,mobile:false});
  await call('Page.navigate',{url:new URL('./Preview/review.html',import.meta.url).href});
  let context;
  for(let i=0;i<100&&!context;i++){
    await delay(100);
    for(const current of contexts.values()){
      try{
        const result=await call('Runtime.evaluate',{expression:"Boolean(document.getElementById('kocp-wetland-ui')?.querySelector('.scene-image'))",contextId:current.id,returnByValue:true},current.sessionId);
        if(result.result?.value) {context=current;break;}
      }catch(error){if(error.code!==-32000)throw error;}
    }
  }
  if(!context){console.log(JSON.stringify({contexts:[...contexts.values()],exceptions}));throw new Error('UI fragment did not load');}
  const evaluate=async expression=>{const r=await call('Runtime.evaluate',{expression,contextId:context.id,returnByValue:true,awaitPromise:true},context.sessionId);if(r.exceptionDetails)throw new Error(JSON.stringify(r.exceptionDetails));return r.result.value;};
  await delay(1800);
  const report={checks:[],screenshots:[],exceptions};
  const check=async(name,expression)=>{const result=await evaluate(expression);if(!result)throw new Error(name+' failed');report.checks.push(name);};
  const click=selector=>evaluate(`document.querySelector(${JSON.stringify(selector)}).click()`);
  const capture=async name=>{await delay(150);const shot=await call('Page.captureScreenshot',{format:'png',captureBeyondViewport:false});writeFileSync(path.join(out,name+'.png'),Buffer.from(shot.data,'base64'));report.screenshots.push(name+'.png');};
  await check('Four preview states rendered',"document.querySelectorAll('[data-scene]').length===4");
  await check('Background embedded',"getComputedStyle(document.getElementById('kocp-wetland-ui')).getPropertyValue('--park-photo').includes('data:image/webp;base64,')");
  await capture('hud-normal');
  await click('[data-scene="pickup"]');
  await check('Pickup panel opens',"!document.querySelector('.interaction-sign').hidden");
  await capture('hud-pickup');
  await click('.collect-button');
  await check('Supply grants ammunition once',"document.querySelector('.reserve-value').textContent==='120'&&document.querySelector('.collect-button').disabled");
  await click('[data-scene="danger"]');
  await check('Independent vitals and urgent cue',"document.querySelector('.health-value').textContent==='180'&&document.querySelector('.head-value').textContent==='0'&&document.querySelector('.torso-value').textContent==='45'&&!document.querySelector('.urgent-sign').hidden");
  await capture('hud-danger');
  await click('.reload-button');
  await check('Reload moves reserve into magazine',"document.querySelector('.ammo-value').textContent==='30'&&document.querySelector('.reserve-value').textContent==='68'");
  await click('[data-scene="map"]');
  await capture('directory');
  await click('.location-list [data-place="04"]');
  await check('Map and index selection synchronized',"document.querySelector('.map-location.selected').dataset.place==='04'&&document.querySelector('.location-detail h4').textContent==='地下通道'");
  await click('.set-destination');
  await check('Selected destination transfers to HUD',"document.querySelector('.objective-name').textContent==='地下通道'&&document.querySelector('.directory').hidden");
  await click('[data-weapon="1"]');
  await check('Weapon slots update current weapon',"document.querySelector('.weapon-title>span').textContent==='手枪'");
  await click('[data-weapon="0"]');
  for(const width of [768,352]){
    await call('Emulation.setDeviceMetricsOverride',{width,height:1180,deviceScaleFactor:1,mobile:false});
    await delay(150);
    report['overflow'+width]=await evaluate("({viewport:innerWidth,client:document.documentElement.clientWidth,scroll:document.documentElement.scrollWidth,offenders:[...document.querySelectorAll('#kocp-wetland-ui *')].filter(e=>e.getBoundingClientRect().right>innerWidth+2).slice(0,10).map(e=>({tag:e.tagName,cls:e.className,right:e.getBoundingClientRect().right}))})");
    await check('No horizontal overflow at '+(width-32)+'px',"document.documentElement.scrollWidth<=document.documentElement.clientWidth+1");
    await click('[data-scene="pickup"]');
    await capture('pickup-'+(width-32));
    if(width===352){
      report.mobileOverlap=await evaluate("(()=>{const a=document.querySelector('.interaction-sign').getBoundingClientRect(),b=document.querySelector('.hud-bottom').getBoundingClientRect();return {interactionBottom:a.bottom,hudTop:b.top,overlap:a.bottom>b.top};})()");
      await check('Pickup does not overlap vitals',"document.querySelector('.interaction-sign').getBoundingClientRect().bottom<=document.querySelector('.hud-bottom').getBoundingClientRect().top");
    }
    await click('[data-scene="map"]');
    await capture('directory-'+(width-32));
    await check('Directory actions fit above footer at '+(width-32)+'px',"document.querySelector('.set-destination').getBoundingClientRect().bottom<=document.querySelector('.directory-footer').getBoundingClientRect().top+1");
    await check('All map markers remain clickable at '+(width-32)+'px',"[...document.querySelectorAll('.map-location')].every(e=>{const r=e.getBoundingClientRect();return e.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2));})");
    report['layout'+width]=await evaluate("[...document.querySelectorAll('button')].filter(e=>e.getClientRects().length&&(e.scrollWidth>e.clientWidth+2)).map(e=>e.textContent.trim())");
  }
  report.iconCount=await evaluate("document.querySelectorAll('svg.lucide').length");
  writeFileSync(path.join(out,'verification.json'),JSON.stringify(report,null,2));
  console.log(JSON.stringify(report,null,2));
}finally{
  if(ws?.readyState===WebSocket.OPEN){try{ws.send(JSON.stringify({id:999999,method:'Browser.close'}));}catch{}ws.close();}
  await delay(300);
  if(browser.exitCode===null)browser.kill();
}
