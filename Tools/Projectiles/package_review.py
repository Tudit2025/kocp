"""Package real Unity captures, source provenance, and the latest complete test run."""
from pathlib import Path
import hashlib
import json
import html
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
TOOLS = Path(__file__).resolve().parent
ASSETS = ROOT / 'Assets/Art/ThirdParty/KenneyParticlePack'
PREVIEW = ROOT / 'Assets/Game/Projectiles/Preview'
source = {
    'name': 'Kenney Particle Pack', 'version_in_license': '1.1', 'author': 'Kenney Vleugels',
    'license': 'CC0', 'page': 'https://kenney.nl/assets/particle-pack', 'retrieved': '2026-12-08',
    'archive': 'Sources/kenney_particle-pack.zip',
    'archive_sha256': hashlib.sha256((TOOLS / 'Sources/kenney_particle-pack.zip').read_bytes()).hexdigest(),
    'textures': {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(ASSETS.glob('*.png'))},
    'visual_reference': 'https://www.jeanmoreno.com/unity/cartoonfxremaster_gallery/',
    'reference_examples': ['CFXR Explosion', 'CFXR Explosion Smoke', 'CFXR Fire Ring', 'CFXR Smoke Source 3D', 'CFXR Electric Explosion', 'CFXR Hit Sparks', 'CFXR Impact Glowing Cross'],
    'implementation': 'Original Kenney textures; project-authored Unity Particle System emitters, geometry and code-native HUD symbols. No Cartoon FX source assets copied.'
}
(TOOLS / 'Sources/source-manifest.json').write_text(json.dumps(source, indent=2, ensure_ascii=False)+'\n', encoding='utf-8')
reports = list((ROOT/'Logs/Projectiles').glob('*.xml'))
report = max(reports, key=lambda p: p.stat().st_mtime)
test = ET.parse(report).getroot()
validation = {'method':'All cases from the latest complete Unity test run; no earlier observations merged.',
              'report':report.relative_to(ROOT).as_posix(), 'result':test.attrib['result'],
              'total':int(test.attrib['testcasecount']), 'passed':int(test.attrib['passed']),
              'cases':{c.attrib['fullname']:c.attrib['result'] for c in test.iter('test-case')}}
(TOOLS/'validation-summary.json').write_text(json.dumps(validation,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
families = {
 'grenade': [('he','高爆','Blast'),('frag','破片','Fragmentation'),('incendiary','燃烧','Burning'),('concussion','震撼','Concussion'),('gas','毒气','Poison'),('emp','EMP','Emp'),('pulse','扫描脉冲','Revealed'),('smoke','烟雾','Smoke')],
 'rocket': [('he','高爆火箭','Blast'),('cluster','集束火箭','Cluster'),('incendiary','燃烧火箭','Burning'),('emp','EMP 火箭','Emp')],
 'round': [('he','高爆榴弹','Blast'),('frag','弹跳破片榴弹','Fragmentation'),('smoke','烟雾榴弹','Smoke'),('concussion','震撼榴弹','Concussion'),('healing','治疗榴弹','Healing')],
 'bolt': [('ap','穿甲弩箭','Direct'),('explosive','爆炸弩箭','Blast'),('recon','侦察弩箭','Revealed'),('gas','毒气弩箭','Poison'),('thermite','铝热弩箭','Burning')],
 'skill': [('trapdart','陷阱蜂巢箭弹','Direct'),('turretgrenade','炮塔榴弹','Blast'),('dronebomb','无人机炸弹','Blast')],
 'chain': [('submunition','独立定时子弹药','Fragmentation'),('fragment','独立接触破片','Direct')]
}
names={'grenade':'手雷 · 八种轮廓','rocket':'火箭 · 四种载荷','round':'榴弹 · 五种弹头','bolt':'弩箭 · 即时命中','skill':'技能弹体 · 通用接入','chain':'集束链 · 真实子实例'}
page='''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
<title>ArmoredWalk v0.6 · 投射物审阅</title><style>
:root{color-scheme:dark}body{background:#0b1118;color:#edf4fa;font:15px/1.65 system-ui;margin:0}main{max-width:1440px;margin:auto;padding:44px 28px}
h1{font-size:40px;margin:8px 0}h2{margin-top:46px;font-size:25px}p{color:#adbdca;max-width:1000px}a{color:#80dcff}code{color:#e6bb72}
.k{color:#6cdbdc;letter-spacing:.18em}nav{position:sticky;top:0;background:#101a25f5;padding:14px;display:flex;gap:10px;flex-wrap:wrap;z-index:2;border:1px solid #293b4d}
button{background:#172a39;border:1px solid #365265;border-radius:4px;padding:8px 15px;color:#eaf4fa;cursor:pointer}
.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(250px,1fr));gap:16px}figure{margin:0;background:#101b26;border:1px solid #263b4e;border-radius:8px;overflow:hidden}
figure img{width:100%;display:block}figcaption{padding:12px 16px}figcaption img{display:inline-block;width:28px;vertical-align:middle;margin-right:10px;filter:none}
.mono .grid img{filter:grayscale(1)}small{color:#93a6b8;display:block;margin-top:4px}.wide{margin:20px 0}.wide img{max-height:780px;object-fit:contain}
.badge{display:inline-block;color:#6ce0b0;border:1px solid #295943;border-radius:20px;padding:6px 14px;margin:10px 0}
table{width:100%;border-collapse:collapse}td,th{text-align:left;padding:12px;border-bottom:1px solid #293948}
.hidden{display:none}footer{margin-top:50px;border-top:1px solid #293948;padding-top:20px}
</style><main><div class="k">ARMOREDWALK / PROJECTILE LIBRARY / v0.6</div><h1>投射物 · 从实例到辨识</h1>
<p>依据 Docs v0.6：8 种手雷、4 种火箭、5 种榴弹、5 种即时弩箭效果、3 种技能弹体，以及子弹药和破片。以下模型、粒子和 HUD 均为 Unity 实际输出。</p>
<p>触发方式属于每个实例；运动、效果结算、粒子表现与 HUD 分离。集束火箭按主弹、子弹药、破片三级实际碰撞结算。</p>'''
page += f'<span class="badge">最新完整 Unity 验证：{validation["passed"]} / {validation["total"]} 通过</span> <a href="validation-summary.json">报告索引</a>'
page += '''<nav><button onclick="filter('all')">全部</button>'''
for key in families: page+=f'<button onclick="filter(\'{key}\')">{names[key].split(" · ")[0]}</button>'
page+='''<button onclick="document.body.classList.toggle('mono')">灰度检查轮廓 / 图标</button></nav>
<section class="intro"><h2>训练场 HUD 与弹种选择</h2><p>CharacterDemo：F4 切换投掷／武器训练，F6 选弹种。投掷训练 V 只修改下一实例引信。
下图排列八种手雷，并关闭范围圈便于比较；EMP 示例使用同种外观的接触引信。正常游玩默认显示范围圈。</p>'''
for file,caption in [('Warning-GameView.png','八种实例的真实 HUD · 类型图标、名称、效果、引信'),('Armory-GameView.png','F6 弹种库 · 选择后沿用动画投掷与发射入口')]:
    if (PREVIEW/file).exists():page+=f'<figure class="wide"><img src="../../Assets/Game/Projectiles/Preview/{file}"><figcaption>{caption}</figcaption></figure>'
page+='</section>'
for family,items in families.items():
    page+=f'<section data-family="{family}"><h2>{names[family]}</h2><div class="grid">'
    for suffix,title,effect in items:
        identity=suffix if family=='chain' else family+'_'+suffix
        page+=f'<figure><img loading="lazy" src="../../Assets/Game/Projectiles/Preview/Body-{identity}.png"><figcaption><img src="../../Assets/Game/Projectiles/Preview/Icon-{effect}.png">{title}<small>{identity} · {effect}</small></figcaption></figure>'
    page+='</div></section>'
page+='<section class="intro"><h2>效果分层 · 同源纹理，不同行为</h2><div class="grid">'
effects={'Blast':'短闪光 → 火团 → 烟尘 → 火花','Fragmentation':'短爆闪 + 放射破片；破片有实际碰撞','Cluster':'主弹开裂；子弹药再分裂为破片','Burning':'贴地火舌与持续烟柱','Smoke':'密集灰色烟幕，参与光学遮蔽','Concussion':'短白闪与快速压力环','Poison':'低矮绿色毒气与悬浮微粒','Emp':'青色双波与电光；只伤装置','Revealed':'紫色分时扫描环；施加暴露','Healing':'绿色恢复波与上升光点','Direct':'短金属撞击火花'}
for effect,caption in effects.items():
    page+=f'<figure><img loading="lazy" src="../../Assets/Game/Projectiles/Preview/Effect-{effect}.png"><figcaption>{effect}<small>{caption}</small></figcaption></figure>'
page+='''</div><h2>规则与接入边界</h2><table><tr><th>项目</th><th>本次实现</th></tr>
<tr><td>手雷弹跳</td><td>高爆／破片／震撼／烟雾连续衰减弹跳；其他四种不反弹、不黏墙；碰撞不重置引信。</td></tr>
<tr><td>效果</td><td>范围与遮挡、流血、燃烧、中毒、震撼、暴露、友军治疗、装置 EMP；沿用现有生命系统。</td></tr>
<tr><td>烟幕</td><td>进入玩家、AI 与辅助瞄准的视野查询；不产生阻弹碰撞体。</td></tr>
<tr><td>弩箭</td><td>即时辅助瞄准确认命中；附加区域只在有效撞击点触发。</td></tr>
<tr><td>配置</td><td>伤害、半径、持续时间等未定项为原型初值；弹种面板为训练入口。未扩展完整格子背包或技能部署控制器。</td></tr>
</table></section><footer><p>原始贴图来自 <a href="https://kenney.nl/assets/particle-pack">Kenney Particle Pack（CC0）</a>。
分层参考 <a href="https://www.jeanmoreno.com/unity/cartoonfxremaster_gallery/">Cartoon FX 官方展示</a>；没有导入付费资源。
<a href="Sources/source-manifest.json">来源与 SHA256</a> · <a href="Sources/License.txt">许可证</a> ·
<a href="../../Assets/Code/Projectiles/README.txt">接口、配方与策划映射</a>。</p></footer></main>
<script>function filter(value){document.querySelectorAll('[data-family]').forEach(e=>e.classList.toggle('hidden',value!=='all'&&e.dataset.family!==value));document.querySelectorAll('.intro').forEach(e=>e.classList.toggle('hidden',value!=='all'));}</script></html>'''
(TOOLS/'review.html').write_text(page,encoding='utf-8')
print(f'Packaged v0.6 review. Latest run: {validation["passed"]}/{validation["total"]} ({validation["report"]})')
