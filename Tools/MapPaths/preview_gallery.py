"""Copy actual Unity renders into a local, self-contained review gallery."""
from pathlib import Path
import html
import json
import shutil

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "Temp/MapPathsValidation/output/MapPathWallCatalog"
OUTPUT = ROOT / "output/MapPathWallCatalog"
LABELS = {
    "ParkRedBrick": "公园红砖墙",
    "VillaLightBrick": "别墅浅砖墙",
    "ConcreteLow": "混凝土矮墙",
    "ConcreteBoundary": "混凝土高墙",
    "GardenStone": "花园石矮墙",
    "StoneBoundary": "石质围墙",
}


def main():
    catalog = json.loads((ROOT / "Tools/MapPaths/catalog.json").read_text(encoding="utf-8-sig"))
    expected = ["PivotPier_ContactSheet.png", "Rounded_ContactSheet.png", "Layout75.png"]
    for family in catalog["families"]:
        for corner in ("PivotPier", "Rounded"):
            expected.append(f"{family['id']}_{corner}.png")
            if family["id"] in ("ParkRedBrick", "StoneBoundary"):
                expected.append(f"{family['id']}_{corner}_Detail.png")
    for name in expected:
        if not (SOURCE / name).is_file():
            raise SystemExit(f"Missing Unity render: {name}; run the Capture phase first.")
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for name in expected:
        shutil.copy2(SOURCE / name, OUTPUT / name)
    cards = []
    for index, family in enumerate(catalog["families"], 1):
        for mode, label in (("PivotPier", "墙轴转角"), ("Rounded", "平滑圆弧")):
            file = f"{family['id']}_{mode}.png"
            detail = f"{family['id']}_{mode}_Detail.png"
            detail_link = f'<a href="{detail}" target="_blank">查看转角近景 ↗</a>' if (OUTPUT / detail).exists() else ""
            title = html.escape(LABELS[family["id"]])
            cards.append(f'''<article data-mode="{mode}"><a href="{file}" target="_blank"><img src="{file}" alt="{title} · {label}"></a>
<div class="info"><span class="num">{index:02}</span><h2>{title}</h2><span class="tag">{label}</span>
<p>墙高 {family['height']:g} m · 墙厚 {family['width']:g} m · 弯曲半径 {family['bendRadius']:g} m</p>{detail_link}</div></article>''')
    page = '''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>KOCP · 路径墙资产预览</title><style>
*{box-sizing:border-box}body{margin:0;background:#121a24;color:#edf2f6;font:16px/1.6 system-ui,"Microsoft YaHei",sans-serif}
main{max-width:1500px;padding:48px 28px;margin:auto}small{color:#99b7ce;letter-spacing:.2em}h1{font-size:clamp(28px,4vw,48px);margin:12px 0}header p{color:#b7c5d3;max-width:820px}
nav{display:flex;gap:12px;flex-wrap:wrap;margin:26px 0}button,.link{border:1px solid #496075;background:#202f40;color:#e6edf4;border-radius:24px;padding:10px 20px;text-decoration:none;cursor:pointer}
button.active{background:#b4d4e7;color:#142331;border-color:#b4d4e7}.grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:22px}
article{border:1px solid #344252;background:#1d2835;border-radius:12px;overflow:hidden}img{display:block;width:100%;height:auto}.info{padding:18px 22px}.num{color:#92b4ca;float:right}h2{font-size:21px;margin:0 0 8px}.tag{font-size:13px;color:#bdd8e6;border:1px solid #527083;border-radius:5px;padding:3px 8px}.info p{font-size:14px;color:#aebfcd}.info a{color:#b4d4e7}footer{padding:26px 0;color:#94a9ba;font-size:14px}article[hidden]{display:none}@media(max-width:760px){.grid{grid-template-columns:1fr}main{padding:26px 16px}}
</style><main><header><small>KOCP / ENVIRONMENT ASSETS</small><h1>路径墙资产 · 六个系列</h1><p>6 个系列 × 2 种转角，共 12 件。以下均为实际 Unity 资产渲染，使用一致的路径、摄像机和光照。点击图片可查看原图。</p></header>
<nav><button class="active" data-filter="all">全部 12 件</button><button data-filter="PivotPier">墙轴转角</button><button data-filter="Rounded">平滑圆弧</button><a class="link" href="Layout75.png" target="_blank">75° 俯视总览 ↗</a></nav><section class="grid">'''
    page += "\n".join(cards)
    page += '''</section><footer>共用项目 MapSurfaces 材质；墙身、基座、腰线与压顶均为实体几何。石质系列使用石材表面，并非逐块砌石模型。地图采用专用 MSFR 路径烘焙流程。</footer></main>
<script>document.querySelectorAll('button[data-filter]').forEach(button=>button.onclick=()=>{document.querySelectorAll('button').forEach(b=>b.classList.toggle('active',b===button));document.querySelectorAll('article').forEach(card=>card.hidden=button.dataset.filter!=='all'&&card.dataset.mode!==button.dataset.filter)});</script></html>'''
    (OUTPUT / "index.html").write_text(page, encoding="utf-8")
    print(f"Prepared {len(expected)} Unity renders and {OUTPUT / 'index.html'}")


if __name__ == "__main__":
    main()
