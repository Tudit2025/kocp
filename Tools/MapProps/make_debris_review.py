"""Build a local review page from actual Unity renders and the exported report."""
from html import escape
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
report = json.loads((ROOT / "Assets/Art/MapProps/DebrisReport.json").read_text(encoding="utf-8"))
prefix = "../../Assets/Art/MapProps/Preview/Debris/"
cards = []
for entry in report["entries"]:
    key = entry["id"] + "_" + entry["variant"]
    size = " × ".join(f"{entry['size'][axis]:.3f}" for axis in "xyz")
    fronts = "".join(
        f'<a href="{prefix}Detail/{key}_{side}.png"><img loading="lazy" src="{prefix}Detail/{key}_{side}.png" alt="{escape(key)} {side}"></a>'
        for side in ("Front", "Rear")
    )
    prefab = "../../" + entry["prefab"]
    cards.append(f'<article><div class="views">{fronts}</div><h3>{entry["index"]} · {escape(entry["source"])}</h3>'
                 f'<a href="{prefab}">{escape(entry["variant"])}</a><p>{size} m · {entry["triangles"]} 三角面 · {entry["renderers"]} 材质组</p>'
                 f'<p class="materials">{escape(" / ".join(entry["materials"]))}</p></article>')
page = '''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>地图垃圾装饰 · 资产审阅</title><style>
:root{color-scheme:dark}*{box-sizing:border-box}body{margin:0;background:#171d21;color:#e4e8e9;font:15px/1.7 system-ui,"Microsoft YaHei",sans-serif}
main{max-width:1500px;margin:auto;padding:40px 24px}h1{font-size:30px;margin:0 0 8px}h2{font-size:21px;margin:36px 0 12px}h3{font-size:15px;margin:12px 0 4px}p{margin:5px 0;color:#bdc8cc}a{color:#a9d5c2}img{display:block;width:100%;height:auto}.overview{display:grid;grid-template-columns:1fr 1fr;gap:18px}.overview img{border-radius:8px}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(310px,1fr));gap:18px}article{background:#242d33;border:1px solid #37444b;border-radius:9px;padding:12px}.views{display:grid;grid-template-columns:1fr 1fr;gap:5px}.views img{border-radius:5px}.materials{font-size:12px;color:#90a4ad;overflow-wrap:anywhere}.note{padding:14px 18px;margin:20px 0;background:#23372f;border-left:3px solid #91c0a8}@media(max-width:700px){.overview{grid-template-columns:1fr}main{padding:24px 14px}}
</style><main><h1>地图垃圾装饰 · 第一批</h1>'''
page += f'<p>24 个独立 Prefab · 6 套散布参考配方 · {report["totalTriangles"]:,} 个目录汇总三角面 · 全部图片为 Unity 实际渲染</p>'
page += '<div class="note">沿用现有像素材质：漫射 10 px/m，法线 20 px/m。模型根缩放为 1，无碰撞体。支持地面与近水平物件表面；运行时自动散布尚未接入。</div>'
page += '<h2>整体效果与使用环境</h2><div class="overview">'
for image, title in (("Gallery", "整批陈列"), ("Scatter", "六种散布示例"), ("TopDown", "正俯视"), ("PropSurface", "现有桌面上的装饰")):
    page += f'<div><a href="{prefix}{image}.png"><img src="{prefix}{image}.png" alt="{title}"></a><p>{title}</p></div>'
page += '</div><h2>逐件检查 · 正面与背面</h2><div class="grid">' + "".join(cards) + '</div><p style="margin-top:32px"><a href="debris-decorations.md">资产说明、材质替代和构建方式</a></p></main></html>'
target = Path(__file__).with_name("debris-review.html")
target.write_text(page, encoding="utf-8")
print(target)
