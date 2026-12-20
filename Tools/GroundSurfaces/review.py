"""Build a local before/after viewer from unmodified Unity captures."""
from pathlib import Path
import base64
import json

root = Path(__file__).resolve().parents[2]
output = root / 'output/GroundSurfaces'
views = {}
for name in ('Detail', 'Gameplay', 'Surface', 'Paving', 'Dressing', 'Meadow'):
    views[name] = {}
    for phase in ('Before', 'After'):
        path = output / f'{name}_{phase}.png'
        views[name][phase] = 'data:image/png;base64,' + base64.b64encode(path.read_bytes()).decode()

page = '''<!doctype html>
<html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>公园地表 · 同机位对比</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#111714;color:#e6eadf;font:16px/1.6 system-ui,sans-serif}
main{max-width:1440px;margin:auto;padding:28px}h1{font-size:25px;margin:0 0 4px}p{color:#adb8a9;margin:0 0 20px}
nav{display:flex;flex-wrap:wrap;gap:8px;margin-bottom:18px}button{border:1px solid #4c594d;border-radius:6px;background:#202a23;color:inherit;padding:8px 18px;cursor:pointer}
button[aria-pressed=true]{background:#bad29b;color:#182014}.frame{--split:50%;position:relative;aspect-ratio:16/9;overflow:hidden;border:1px solid #455245;border-radius:8px}
.frame img{position:absolute;inset:0;width:100%;height:100%}.before{clip-path:inset(0 calc(100% - var(--split)) 0 0)}
.line{position:absolute;left:var(--split);top:0;bottom:0;width:2px;background:#d8ecc0;pointer-events:none}
.label{position:absolute;top:16px;background:#111b13dd;padding:4px 12px;border-radius:4px}.old{left:16px}.new{right:16px}
label{display:flex;gap:18px;align-items:center;margin-top:16px}input{flex:1;accent-color:#bad29b}small{color:#91a08f}
</style><main><h1>公园地表 · 同机位对比</h1><p>拖动滑杆检查草土过渡、法线细节与路面质感。左右保持相同镜头和灯光。</p>
<nav><button data-view="Detail" aria-pressed="true">草地与路沿</button><button data-view="Paving" aria-pressed="false">砖缝与倒角</button><button data-view="Meadow" aria-pressed="false">分层实体草</button><button data-view="Dressing" aria-pressed="false">随机杂物</button><button data-view="Gameplay" aria-pressed="false">场景全景</button><button data-view="Surface" aria-pressed="false">仅地表</button></nav>
<div class="frame"><img id="after" alt="改进后的公园地表"><img id="before" class="before" alt="改进前的公园地表"><div class="line"></div><span class="label old">改进前</span><span class="label new">改进后</span></div>
<label>对比分界<input id="split" type="range" min="0" max="100" value="50" aria-label="前后对比分界"></label>
<small>Unity 实际渲染：砖缝倒角与细裂纹、八种分层实体草，以及沿用现有组件库的随机垃圾。“仅地表”隐藏动态草丛以便检查底材。</small>
<script>const views=__VIEWS__;function select(name){document.getElementById('before').src=views[name].Before;document.getElementById('after').src=views[name].After;document.querySelectorAll('button').forEach(b=>b.setAttribute('aria-pressed',b.dataset.view===name));}document.querySelectorAll('button').forEach(b=>b.onclick=()=>select(b.dataset.view));document.getElementById('split').oninput=e=>document.querySelector('.frame').style.setProperty('--split',e.target.value+'%');select('Detail');</script></main></html>'''
(output / 'review.html').write_text(page.replace('__VIEWS__', json.dumps(views)), encoding='utf-8')
print(f'Ground review: {output / "review.html"}')
