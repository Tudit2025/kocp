"""Create a local comparison page from the actual Unity inspection captures."""
from pathlib import Path
import json

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "output/MapPropsVisual"
SAMPLES = {
    "tree_MediumSpreading": "树木 · 枝叶与轮廓", "bench_Backrest": "长椅 · 木材与金属", "villa_SingleStorey": "建筑 · 砖石与瓦片",
    "vehicle_Sedan": "车辆 · 车身与内饰", "cabin_Porch": "木屋 · 木材与结构", "em_medtent_Open": "医疗帐篷 · 织物与框架",
    "bin_Round": "垃圾桶", "lamp_Street": "路灯", "sign_Map": "地图标牌", "rock_Cluster": "岩石",
    "statue_Person": "雕像", "supply_Open": "补给箱", "em_generator_Enclosed": "发电机", "slide_Curved": "滑梯"
}

HTML = r'''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Map Props · 风格化视觉对比</title><style>
*{box-sizing:border-box}body{margin:0;background:#171b1d;color:#e7e4da;font:15px/1.6 system-ui,"Microsoft YaHei",sans-serif}
main{max-width:1320px;margin:auto;padding:32px 24px}header{display:flex;justify-content:space-between;align-items:end;gap:24px;border-bottom:1px solid #394045;padding-bottom:20px}
.eyebrow{color:#a6b391;letter-spacing:2px;font-size:12px}h1{font-size:30px;margin:6px 0;font-weight:600}p{color:#a6afb0;margin:0}.stats{text-align:right;font-size:13px}.stats strong{color:#e7e4da;font-size:24px}
.controls{display:flex;gap:12px;align-items:center;flex-wrap:wrap;padding:20px 0}select,button{background:#272e31;color:inherit;border:1px solid #465156;border-radius:5px;padding:10px 14px;font:inherit}button{cursor:pointer}button.active{border-color:#bfcea4;background:#374137}label{color:#a6afb0}
.frame{position:relative;aspect-ratio:1.4;background:#343a3f;overflow:hidden;border:1px solid #4b5559;border-radius:6px}.frame img{position:absolute;width:100%;height:100%;object-fit:contain;inset:0}.after{clip-path:inset(0 0 0 50%)}
.divider{position:absolute;top:0;bottom:0;width:2px;background:#e2e8d0;left:50%;pointer-events:none}.divider:after{content:'↔';position:absolute;top:50%;left:-18px;width:38px;height:38px;border-radius:50%;display:grid;place-items:center;background:#e2e8d0;color:#263028;font-size:22px}
.badge{position:absolute;top:16px;padding:4px 12px;background:#14191ddd;border-radius:3px;font-size:13px}.beforeBadge{left:16px}.afterBadge{right:16px;color:#dbe9c6}.range{width:100%;accent-color:#bfcea4;margin:16px 0 2px}footer{display:flex;justify-content:space-between;gap:20px;font-size:12px;color:#a6afb0;margin-top:8px}.note{margin-top:20px;padding:18px 20px;border-left:2px solid #a6b391;background:#22292b}
.thumbs{display:grid;grid-template-columns:repeat(auto-fill,minmax(155px,1fr));gap:10px;margin-top:24px}.thumb{padding:0;text-align:left;overflow:hidden}.thumb img{width:100%;display:block;aspect-ratio:1.4;object-fit:cover}.thumb span{display:block;padding:7px 10px;font-size:12px}
@media(max-width:650px){main{padding:20px 12px}header{display:block}.stats{text-align:left;margin-top:10px}h1{font-size:25px}.controls{gap:8px}select{max-width:100%}footer{display:block}.badge{font-size:11px;top:8px}}
</style><main><header><div><div class="eyebrow">MAP PROPS / VISUAL REVIEW</div><h1>地图道具 · 视觉升级</h1><p>同一机位与灯光下的 Unity 引擎渲染</p></div><div class="stats"><strong>581</strong> 个预制体 · <strong>49</strong> 种共享表面<br>14 个代表样本 · 近景与 75° 俯视</div></header>
<div class="controls"><label for="sample">风格化资产</label><select id="sample"></select><button id="close" class="active">近景</button><button id="top">游戏俯视</button><button id="beforeOnly">只看升级前</button><button id="afterOnly">只看升级后</button><button id="compare" class="active">对比</button></div>
<div class="frame"><img id="before" alt="升级前"><img id="after" class="after" alt="升级后"><div class="divider" id="divider"></div><span class="badge beforeBadge">升级前</span><span class="badge afterBadge">升级后</span></div>
<input aria-label="对比位置" class="range" id="split" type="range" min="0" max="100" value="50"><footer><span>拖动分界线，检查材质、轮廓、接缝与结构。</span><span id="status"></span></footer>
<div class="note" id="note"></div><div class="thumbs" id="thumbs"></div>
</main><script>
const samples=__SAMPLES__;
const notes={tree_MediumSpreading:'球状树冠替换为锥形分枝与折面叶片；保留枝间空隙，并加入叶片背光透亮。',bench_Backrest:'恢复高精度木纹与表面法线；金属支撑和木质坐面采用不同的反射响应。',villa_SingleStorey:'恢复砖石表面细节，加入实体叠瓦、屋脊与烟囱凹口。',vehicle_Sedan:'车身重新建模：开放轮拱、弧面车顶、车窗密封条、仪表台与座椅。'};
let key=Object.keys(samples)[0],isTop=false;
const $=id=>document.getElementById(id);
for(const [id,title]of Object.entries(samples)){const option=document.createElement('option');option.value=id;option.textContent=title;$('sample').append(option);const button=document.createElement('button');button.className='thumb';button.innerHTML=`<img loading="lazy" src="build/${id}.png" alt=""><span>${title}</span>`;button.onclick=()=>{key=id;$('sample').value=id;load()};$('thumbs').append(button)}
function position(value){$('split').value=value;$('after').style.clipPath=`inset(0 0 0 ${value}%)`;$('divider').style.left=value+'%';$('divider').hidden=value==0||value==100}
function load(){const file=key+(isTop?'_Top':'')+'.png';$('before').src='before/'+file;$('after').src='build/'+file;$('status').textContent=key+(isTop?' · 75°':' · 26°');$('note').textContent=notes[key]||'共享 PBR 表面升级。请同时检查近景材质和游戏俯视下的辨识度；此样本未承诺逐件重建全部造型。';$('close').classList.toggle('active',!isTop);$('top').classList.toggle('active',isTop)}
$('sample').onchange=e=>{key=e.target.value;load()};$('close').onclick=()=>{isTop=false;load()};$('top').onclick=()=>{isTop=true;load()};$('split').oninput=e=>position(e.target.value);$('beforeOnly').onclick=()=>position(100);$('afterOnly').onclick=()=>position(0);$('compare').onclick=()=>position(50);load();
</script></html>'''


def main():
    for sample in SAMPLES:
        for phase in ("before", "build"):
            for view in ("", "_Top"):
                path = OUT / phase / (sample + view + ".png")
                if not path.is_file():
                    raise RuntimeError("Missing capture: " + str(path))
    (OUT / "index.html").write_text(HTML.replace("__SAMPLES__", json.dumps(SAMPLES, ensure_ascii=False)), encoding="utf-8")
    print(OUT / "index.html")


if __name__ == "__main__":
    main()
