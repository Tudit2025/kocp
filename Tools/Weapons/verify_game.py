"""Validate published weapon game assets and produce the local review page."""
from pathlib import Path
import csv
import html
import json
import re
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Game/Weapons"
REPORT = json.loads((OUT / "IntegrationReport.json").read_text(encoding="utf-8-sig"))
CATALOG = json.loads((ROOT / "Tools/Weapons/catalog.json").read_text(encoding="utf-8-sig"))
IDS = [item["id"] for item in CATALOG["items"]]
EXTRA_REPORT = ROOT / 'Assets/Art/Weapons/Slot23BuildReport.json'
EXTRA_IDS = [item['id'] for item in json.loads(EXTRA_REPORT.read_text(encoding='utf-8'))['entries']] if EXTRA_REPORT.exists() else []
TESTS = ET.parse(ROOT / "Tools/Weapons/GameTestResults.xml").getroot()
errors = []

def check(condition, message):
    if not condition:
        errors.append(message)

check(REPORT["status"] == "PASS", "Pose acceptance did not pass")
check(REPORT["definitions"] == len(IDS), "Definition count mismatch")
check(REPORT["maximumHandError"] <= .04 and REPORT["maximumPoseError"] <= .04, "Hand reach exceeds 4 cm")
check(TESTS.get("result") == "Passed" and TESTS.get("failed") == "0", "Unity tests did not pass")
check({p.stem.removeprefix('WD_') for p in (OUT / 'Definitions').glob('WD_*.asset')} == set(IDS + EXTRA_IDS), "Definition asset set mismatch")

guids = {}
for path in (ROOT / "Assets").rglob("*.meta"):
    found = re.search(r"^guid: ([a-f0-9]{32})$", path.read_text(encoding="utf-8-sig"), re.M)
    if found:
        guids[found[1]] = path

def guid(path):
    return re.search(r"^guid: ([a-f0-9]{32})$", Path(str(path) + ".meta").read_text(), re.M)[1]

scene = ROOT / "Assets/Scenes/CharacterDemo.unity"
check(scene.exists(), "Missing gameplay scene")
settings = (ROOT / "ProjectSettings/EditorBuildSettings.asset").read_text()
check("path: Assets/Scenes/CharacterDemo.unity" in settings and guid(scene) in settings, "Scene missing from Build Settings")

for path in [scene, *OUT.rglob("*.asset"), *OUT.rglob("*.prefab")]:
    contents = path.read_text(encoding="utf-8-sig")
    for ref in set(re.findall(r"guid: ([a-f0-9]{32})", contents)):
        check(ref.startswith("0000000000000000") or ref in guids, f"Missing GUID {ref} in {path.relative_to(ROOT)}")

for id in IDS + EXTRA_IDS:
    definition = (OUT / f"Definitions/WD_{id}.asset").read_text(encoding="utf-8-sig")
    for asset in [ROOT / f"Assets/Art/Weapons/Prefabs/W_{id}.prefab", ROOT / f"Assets/Art/Weapons/Profiles/WP_{id}.asset"]:
        check(guid(asset) in definition, f"Definition binding mismatch: {id}")
    if id in IDS:
        check((OUT / f"Preview/{id}_Held.png").exists(), f"Missing held preview: {id}")

for folder in [OUT, ROOT / "Assets/Art/Weapons"]:
    for pattern in ["*.mat", "*.shader", "*.shadergraph"]:
        check(not list(folder.rglob(pattern)), f"Unexpected surface resource {pattern}: {folder.name}")
    for path in folder.rglob("*"):
        if path.suffix.lower() in {".png", ".jpg", ".tga", ".exr"}:
            check("Preview" in path.parts, f"Unexpected surface texture: {path}")

result = {"status": "PASS" if not errors else "FAIL", "weapons": len(IDS), "unityTests": int(TESTS.get("total")),
          "testsPassed": int(TESTS.get("passed")), "maximumHoldErrorMetres": REPORT["maximumHandError"],
          "maximumPoseErrorMetres": REPORT["maximumPoseError"], "missingReferences": errors}
(ROOT / "Tools/Weapons/GameVerification.json").write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

rows = {r["id"]: r for r in csv.DictReader((OUT / "IntegrationCatalog.csv").read_text().splitlines())}
cards = []
prefix = "../../Assets/Game/Weapons/Preview/"
for weapon in REPORT["weapons"]:
    id = weapon["id"]
    values = rows[id]
    cards.append(f'<article><img loading="lazy" src="{prefix}{id}_Held.png" alt="{id} 持枪"><h2>{html.escape(id)}</h2>'
                 f'<p>容量 {values["capacity"]} · 备弹 {values["reserve"]} · {values["mode"]}<br>'
                 f'握持误差 {weapon["handError"]*1000:.2f} mm · 全动作最大 {max(p["error"] for p in weapon["poses"])*1000:.2f} mm</p></article>')
reloads = "".join(f'<figure><img loading="lazy" src="{prefix}{p.name}" alt="{p.stem}"><figcaption>{p.stem}</figcaption></figure>'
                  for p in sorted((OUT / "Preview").glob("*.png")) if not p.stem.endswith("_Held") and p.stem != "Gameplay")
page = f'''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>KOCP 武器游戏接入审阅</title><style>
body{{margin:0;background:#172028;color:#e9eef2;font:16px/1.6 system-ui,sans-serif}}main{{max-width:1280px;margin:auto;padding:32px}}
a{{color:#9ed1ef}}h1{{font-size:30px}}h2{{font-size:20px}}.grid{{display:grid;grid-template-columns:repeat(auto-fit,minmax(280px,1fr));gap:18px}}
article,figure{{background:#25333d;border-radius:10px;overflow:hidden;margin:0}}article p,article h2,figcaption{{margin:12px 18px}}img{{display:block;width:100%}}.scene{{max-width:800px;border-radius:10px}}
</style><main><h1>12 件武器 · 游戏接入</h1>
<p>打开 <code>Assets/Scenes/CharacterDemo.unity</code> 后 Play。WASD 移动，右键瞄准，左键射击，R 换弹，滚轮/Q 切枪，E 使用展台，Tab 收枪；F 备弹补给，T 重置靶。</p>
<p><a href="../../Docs/standards/weapon-game-integration-standard.md">接入规范</a> · <a href="GameVerification.json">独立验收</a> · <a href="GameTestResults.xml">Unity 测试</a> · <a href="review.html">美术资产审阅</a></p>
<p>验收 {result["status"]} · 测试 {result["testsPassed"]}/{result["unityTests"]} · 全动作最大腕部误差 {REPORT["maximumPoseError"]*1000:.2f} mm。玩法数值用于游戏试用。全套表面继续复用既有材质。</p>
<img class="scene" src="{prefix}Gameplay.png" alt="75 度俯视武器试用场景">
<h2>持枪预览</h2><div class="grid">{"".join(cards)}</div><h2>装填与机构动作</h2><div class="grid">{reloads}</div></main></html>'''
(ROOT / "Tools/Weapons/game-review.html").write_text(page, encoding="utf-8")
print(json.dumps(result, ensure_ascii=False, indent=2))
if errors:
    raise SystemExit(1)
