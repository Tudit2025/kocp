"""Create a local, searchable review page from the actual Unity build report."""
from pathlib import Path
import argparse
import json

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", type=Path, default=ROOT)
    args = parser.parse_args()
    report = json.loads((args.project / "Assets/Art/MapProps/EmercomReport.json").read_text(encoding="utf-8"))
    data = json.dumps(report["entries"], ensure_ascii=False).replace("</", "<\\/")
    page = '''<!doctype html>
<html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Emercom 营地资产 · KOCP</title>
<style>
:root{color-scheme:dark;font-family:system-ui,"Microsoft YaHei",sans-serif;background:#171e24;color:#e3eaf0}*{box-sizing:border-box}body{margin:0}main{max-width:1440px;margin:auto;padding:32px 24px}h1{font-size:36px;letter-spacing:.03em;margin:10px 0}p{color:#aebcc8;line-height:1.7}a{color:#92c8ec}header{border-bottom:1px solid #36444f;margin-bottom:24px}.eyebrow{letter-spacing:.2em;color:#89b8d4;font-size:12px}#hero{width:100%;border-radius:8px;display:block}nav{display:flex;gap:20px;flex-wrap:wrap;padding:18px 0}.controls{display:flex;gap:12px;flex-wrap:wrap;position:sticky;top:0;padding:18px 0;background:#171e24ed;z-index:2}input,select,button{background:#25313b;color:#e3eaf0;border:1px solid #51616e;border-radius:5px;font:inherit;padding:10px 14px}input{flex:1;min-width:200px}button{cursor:pointer}button[aria-pressed=true]{background:#35617b}#grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(280px,1fr));gap:16px}.card{background:#202b33;border:1px solid #34444f;border-radius:7px;overflow:hidden}.card img{width:100%;aspect-ratio:1.25;object-fit:contain;display:block}.body{padding:16px}.card h2{font-size:17px;margin:0 0 6px}.variant{color:#91c6e5;margin-bottom:14px}.stats{display:flex;justify-content:space-between;gap:10px;font-size:12px;color:#b4c1cc}code{display:block;overflow-wrap:anywhere;margin-top:12px;font-size:11px;color:#8e9eaa}details{margin-top:12px;font-size:12px;color:#c3ced6}summary{cursor:pointer}#count{margin:0 0 20px}.small{font-size:13px}footer{padding:30px 0;border-top:1px solid #36444f;margin-top:32px}
</style>
<main><header><div class="eyebrow">KOCP / MAP PROPS / EMERCOM</div><h1>应急救援营地</h1><p id="intro"></p></header>
<a href="../../Assets/Art/MapProps/Preview/Emercom/CampAssembly.png"><img id="hero" src="../../Assets/Art/MapProps/Preview/Emercom/CampAssembly.png" alt="Emercom 营地实际 Unity 渲染"></a>
<nav><a href="../../Assets/Art/MapProps/Preview/Emercom/CampTopDown.png">75° 俯视</a><a href="../../Assets/Art/MapProps/Preview/Emercom/MedicalInterior.png">医疗区内部</a><a href="../../Assets/Art/MapProps/Preview/Emercom/UtilityDetail.png">后勤设备</a><a href="emercom-camp.md">规格与使用说明</a></nav>
<div class="controls"><input id="query" type="search" placeholder="搜索名称、变体或资产 ID" aria-label="搜索资产"><select id="family" aria-label="物件类别"><option value="">全部物件</option></select><button id="rear" aria-pressed="false">显示背面</button></div><p id="count" aria-live="polite"></p><section id="grid" aria-label="资产预览"></section>
<footer><p class="small">所有图片均为实际预制体的 Unity 渲染。点击图片查看原尺寸。尺寸包含全部可见附件，以宽 × 高 × 深表示。静态外观与必要碰撞已交付；交互、实际照明、自动遮挡及 LOD 需由后续系统接入。</p></footer></main>
<script>const entries=__DATA__;
const grid=document.querySelector('#grid'),query=document.querySelector('#query'),family=document.querySelector('#family'),rear=document.querySelector('#rear');
let isRear=false;
document.querySelector('#intro').textContent=`${new Set(entries.map(e=>e.id)).size} 项物件 · ${entries.length} 个预制体 · ${entries.reduce((n,e)=>n+e.triangles,0).toLocaleString()} 个可见三角面（每个变体各计一次）· 复用现有材质`;
for(const e of entries)if(![...family.options].some(o=>o.value===e.id)){const option=document.createElement('option');option.value=e.id;option.textContent=e.source;family.append(option)}
function render(){grid.replaceChildren();const q=query.value.trim().toLowerCase();const shown=entries.filter(e=>(!family.value||family.value===e.id)&&(`${e.source} ${e.variant} ${e.id}`.toLowerCase().includes(q)));document.querySelector('#count').textContent=`显示 ${shown.length} / ${entries.length} 个预制体`;
for(const e of shown){const article=document.createElement('article');article.className='card';const link=document.createElement('a');link.href=`../../Assets/Art/MapProps/Preview/Emercom/Detail/${e.id}_${e.variant}_${isRear?'Rear':'Front'}.png`;const img=document.createElement('img');img.loading='lazy';img.src=link.href;img.alt=`${e.source} ${e.variant} ${isRear?'背面':'正面'}`;link.append(img);article.append(link);const body=document.createElement('div');body.className='body';const title=document.createElement('h2');title.textContent=`${e.index} · ${e.source}`;const variant=document.createElement('div');variant.className='variant';variant.textContent=e.variant;const stats=document.createElement('div');stats.className='stats';const triangles=document.createElement('span');triangles.textContent=`${e.triangles.toLocaleString()} tris`;const size=document.createElement('span');size.textContent=[e.size.x,e.size.y,e.size.z].map(v=>v.toFixed(2)).join(' × ')+' m';stats.append(triangles,size);const path=document.createElement('code');path.textContent=e.prefab;const details=document.createElement('details');const summary=document.createElement('summary');summary.textContent=`材质 ${e.materials.length} · 碰撞体 ${e.colliders}`;const materials=document.createElement('p');materials.textContent=e.materials.join(' / ');details.append(summary,materials);body.append(title,variant,stats,path,details);article.append(body);grid.append(article)}}
query.addEventListener('input',render);family.addEventListener('change',render);rear.addEventListener('click',()=>{isRear=!isRear;rear.setAttribute('aria-pressed',String(isRear));rear.textContent=isRear?'显示正面':'显示背面';render()});render();</script></html>'''
    target = ROOT / "Tools/MapProps/emercom-review.html"
    target.write_text(page.replace("__DATA__", data), encoding="utf-8")
    print(f"Wrote {target}: {len(report['entries'])} variants")


if __name__ == "__main__":
    main()
