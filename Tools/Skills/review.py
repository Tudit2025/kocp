"""Build an HTML review from fresh Unity renders without altering image files."""
from pathlib import Path
import csv

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'output/Skills'
labels = {
    'shield': ('护盾发生器', '展开式盾面 / 后置电池与握把'),
    'hammer': ('破门锤', '动力冲击头 / 液压支撑 / 双手握持'),
    'station': ('补给平台', '手提箱体 / 破碎顶盖 / 控制面板'),
    'turret': ('炮塔', '三脚支撑 / 俯仰与转向节点 / 独立枪口'),
    'drone': ('无人机', '四旋翼护圈 / 起落滑橇 / 下置传感器'),
    'hive': ('蜂巢', '六角机体 / 六枚微型机舱 / 背部挂载轨'),
}
with (ROOT / 'Assets/Art/Skills/AssetCatalog.csv').open(encoding='utf-8-sig', newline='') as source:
    rows = list(csv.DictReader(source))
assert [r['id'] for r in rows] == list(labels)
cards = []
for index, row in enumerate(rows, 1):
    key = row['id']
    for suffix in ('', '_top'):
        assert (OUT / f'{key}{suffix}.png').is_file()
    assert int(row['fractured_surfaces']) > 0 and int(row['triangles']) > 0
    assert all(float(row[k]) > 0 for k in ('width_m', 'height_m', 'depth_m'))
    title, description = labels[key]
    dimensions = ' × '.join(f'{float(row[k]):.2f}' for k in ('width_m','height_m','depth_m'))
    cards.append(f'''<article><div class="label"><small>0{index} / BASE FORM</small><h2>{title}</h2><p>{description}</p></div>
<a href="{key}.png"><img src="{key}.png" alt="{title}三分之四视图"></a>
<details><summary>查看 65° 俯视轮廓</summary><a href="{key}_top.png"><img src="{key}_top.png" alt="{title}俯视图"></a></details>
<footer>{dimensions} m · {row['triangles']} 三角面 · {row['renderers']} 渲染部件</footer></article>''')
page = '''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>六类技能 · 基础资产打样</title><style>
*{box-sizing:border-box}body{margin:0;background:#0e141d;color:#e8eef3;font:16px/1.6 system-ui,"Microsoft YaHei",sans-serif}
main{max-width:1480px;margin:auto;padding:52px 28px}header{margin-bottom:36px;border-bottom:1px solid #314250;padding-bottom:28px}
small{color:#8fcce4;letter-spacing:.15em}h1{font-size:38px;margin:10px 0}h2{font-size:23px;margin:5px 0}p{color:#a8bac7;margin:8px 0}
.grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:22px}article{background:#15212d;border:1px solid #2d4152;border-radius:12px;overflow:hidden}
.label{padding:22px 22px 0}img{display:block;width:100%;height:auto}footer{padding:16px 22px;color:#8ca6b7;font-size:13px;border-top:1px solid #283c4d}
summary{cursor:pointer;padding:12px 22px;color:#a4d8ed}a{color:inherit}aside{margin-top:32px;color:#a8bac7}
@media(max-width:1000px){.grid{grid-template-columns:repeat(2,minmax(0,1fr))}}@media(max-width:620px){.grid{grid-template-columns:1fr}main{padding:24px 16px}h1{font-size:28px}}
</style><main><header><small>KOCP / TACTICAL DEVICES / PROTOTYPE 01</small><h1>六类技能 · 基础资产打样</h1>
<p>机械骨架 × 空间破碎表面。Unity 直接渲染；单体视图按各自大小取景。</p>
<p>复用现有破碎玻璃、破碎镜面与道具材质。尺寸为宽 × 高 × 深，单位：米。</p></header><section class="grid">'''
page += '\n'.join(cards)
page += '''</section><aside>包含独立预制体、网格、语义挂点及生成脚本。当前为美术打样，尚未接入技能效果、输入、碰撞、耗电和角色握持动画。
<p><a href="gallery.png">打开六件设备同尺度合览</a> · Unity：Tools → KOCP → Skills → Open Base Prototype Gallery</p></aside></main></html>'''
(OUT / 'index.html').write_text(page, encoding='utf-8')
print('PASS: six catalog entries and twelve rendered views;', OUT / 'index.html')
