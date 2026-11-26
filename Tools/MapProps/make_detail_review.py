"""Make a local side-by-side review of real Unity renders, using matched cameras."""
from pathlib import Path
import html
import json

root = Path(__file__).resolve().parents[2]
report = json.loads((root / "Assets/Art/MapProps/BuildReport.json").read_text(encoding="utf-8"))
entries = {e["id"] + "_" + e["variant"]: e for e in report["entries"]}
folder = root / "Assets/Art/MapProps/Preview/Detail"
cards = []
for before in sorted(folder.glob("*_Before.png")):
    name = before.stem.removesuffix("_Before")
    after = folder / (name + "_After.png")
    assert after.is_file(), after
    e = entries[name]
    images = []
    for suffix, label, triangles in [("Before", "升级前", e["previousTriangles"]), ("After", "升级后", e["triangles"])]:
        src = "../../Assets/Art/MapProps/Preview/Detail/" + name + "_" + suffix + ".png"
        images.append(f'<figure><a href="{src}" target="_blank"><img loading="lazy" src="{src}" alt="{html.escape(e["source"])} {label}"></a><figcaption>{label} · {triangles:,} 三角面</figcaption></figure>')
    cards.append(f'<section><h2>{html.escape(e["source"])} · {html.escape(e["variant"])} <small>{e["triangleMultiplier"]:.2f} 倍</small></h2><div class="pair">{"".join(images)}</div></section>')
page = f'''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>地图资产精细度对比</title><style>
body{{margin:0;background:#171e25;color:#dce4e9;font:16px/1.65 system-ui,sans-serif}}main{{max-width:1380px;margin:auto;padding:32px 24px}}h1{{font-size:28px;margin:0 0 12px}}h2{{font-size:19px;font-weight:600}}small{{font-weight:400;color:#9cd6bc;margin-left:18px}}p{{color:#b7c6cf}}section{{margin:36px 0 48px}}.pair{{display:grid;grid-template-columns:1fr 1fr;gap:16px}}figure{{margin:0;background:#202a33;border-radius:8px;overflow:hidden}}img{{width:100%;display:block}}figcaption{{padding:10px 16px}}a{{color:#9cd6bc}}@media(max-width:650px){{.pair{{grid-template-columns:1fr}}main{{padding:20px 12px}}}}
</style><main><h1>地图资产精细度对比</h1>
<p>原有 {report["baselinePrefabs"]} 个预制体全部达到第一版面数的 2 倍以上。该批三角面：{report["previousTotalTriangles"]:,} → {report["baselineTriangles"]:,}（{report["triangleMultiplier"]:.2f} 倍）。当前库另含 {report["addedPrefabs"]} 个新增资产，按各自登记的面数预算验收。</p>
<p>以下均为 Unity 实际渲染，升级前后使用相同相机、光照及配套材质。点击图片查看原尺寸。漫射 10 px/m、法线 20 px/m 保持不变。</p>
<p><a href="../../Assets/Art/MapProps/DetailComparison.csv">全部预制体的面数对照 CSV</a> · <a href="../../Assets/Art/MapProps/Preview/ParkAssembly.png">公园拼装预览</a></p>
{"".join(cards)}</main></html>'''
(Path(__file__).parent / "detail-review.html").write_text(page, encoding="utf-8")
print(f"Wrote {len(cards)} before/after comparisons to Tools/MapProps/detail-review.html")
