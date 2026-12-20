"""Download unmodified public reference images and build an offline review sheet."""
from pathlib import Path
from urllib.request import Request, urlopen
from concurrent.futures import ThreadPoolExecutor
import csv
import hashlib
import html
import io
import json
import ssl
from PIL import Image

ROOT = Path(__file__).resolve().parent
data = json.loads((ROOT / 'catalog.json').read_text(encoding='utf-8'))
items = data['items']
(ROOT / 'images').mkdir(exist_ok=True)
previous_sources = ROOT / 'sources.json'
previous = {x['id']: x for x in json.loads(previous_sources.read_text(encoding='utf-8'))['items']} if previous_sources.exists() else {}

# Use Windows certificate stores as well as Python's default trust roots.
context = ssl.create_default_context()
for store_name in ('ROOT', 'CA'):
    for cert, encoding, trust in ssl.enum_certificates(store_name):
        if encoding == 'x509_asn':
            try:
                context.load_verify_locations(cadata=ssl.DER_cert_to_PEM_cert(cert))
            except ssl.SSLError:
                pass


def download(item):
    existing = list((ROOT / 'images').glob(item['id'] + '.*'))
    cached = previous.get(item['id'], {})
    if existing and cached.get('imageUrl') == item['imageUrl'] and hashlib.sha256(existing[0].read_bytes()).hexdigest() == cached.get('sha256'):
        raw = existing[0].read_bytes()
    else:
        req = Request(item['imageUrl'], headers={'User-Agent': 'Mozilla/5.0', 'Referer': item['imagePage']})
        with urlopen(req, timeout=35, context=context) as response:
            raw = response.read()
    im = Image.open(io.BytesIO(raw))
    im.verify()
    im = Image.open(io.BytesIO(raw))
    ext = {'JPEG': 'jpg', 'PNG': 'png', 'WEBP': 'webp', 'GIF': 'gif'}.get(im.format)
    if ext is None:
        raise ValueError('Unexpected format: ' + str(im.format))
    local = 'images/' + item['id'] + '.' + ext
    (ROOT / local).write_bytes(raw)
    return {**item, 'localImage': local, 'imageWidth': im.width, 'imageHeight': im.height,
            'sha256': hashlib.sha256(raw).hexdigest()}


results = []
failures = []
with ThreadPoolExecutor(max_workers=6) as pool:
    futures = [(item, pool.submit(download, item)) for item in items]
    for item, future in futures:
        try:
            result = future.result()
            results.append(result)
            print(item['id'], result['imageWidth'], result['imageHeight'])
        except Exception as exc:
            print('DOWNLOAD FAILED:', item['id'], type(exc).__name__, str(exc))
            failures.append(item['id'])

if failures:
    raise RuntimeError('Reference downloads incomplete: ' + ', '.join(failures))

(ROOT / 'sources.json').write_text(json.dumps({**data, 'items': results}, ensure_ascii=False, indent=2), encoding='utf-8')
with (ROOT / 'reference-list.csv').open('w', encoding='utf-8-sig', newline='') as f:
    fields = ['id','slot','class','category','stage','model','origin','originSource','shape','adaptation','source','imagePage','localImage']
    writer = csv.DictWriter(f, fieldnames=fields, extrasaction='ignore')
    writer.writeheader()
    writer.writerows(results)

e = html.escape


def card(x):
    return f'''<article class="card" id="{e(x['id'])}">
    <div class="meta"><span>{e(x['class'])} · {e(x['category'])}</span><b>{e(x['stage'])}</b></div>
    <h3>{e(x['model'])}</h3>
    <p class="origin">{e(x['origin'])}</p>
    <a class="photo" href="{e(x['localImage'])}"><img src="{e(x['localImage'])}" alt="{e(x['model'])} 实物参考图"></a>
    <p class="shape">{e(x['shape'])}</p>
    <p class="adapt"><strong>制作备注</strong> {e(x['adaptation'])}</p>
    <div class="source"><a href="{e(x['imagePage'])}">{e(x['sourceLabel'])}</a><a href="{e(x['source'])}">型号资料 ↗</a></div>
    </article>'''


def sheet(slot):
    group = [x for x in results if x['slot'] == slot]
    # Columns = classes, rows = preferred/alternative or standard/enhanced.
    group = [group[i] for i in [0,2,4,1,3,5]]
    title = '二号位 · 腰间副武器' if slot == 2 else '三号位 · 背部重武器'
    desc = '每类 2 款候选 · 上排当前选型，下排备选 · 每个基础型号保留自己的三阶配置' if slot == 2 else '上排普通型，下排首领强化型 · 同列构成游戏升级对 · 强化保留弹种'
    return f'''<section class="sheet s{slot}" id="slot{slot}">
    <header><div><div class="eyebrow">ARMOREDWALK / WEAPON REFERENCES / V0.6 · REV.03</div><h2>{title}</h2><p>{desc}</p></div><div class="count">06<span>外形参照</span></div></header>
    <div class="classhead"><span>重甲 / HEAVY</span><span>中甲 / MEDIUM</span><span>轻甲 / LIGHT</span></div>
    <div class="grid">{''.join(card(x) for x in group)}</div>
    <footer>图片为公开实物 / 产品参考，按卡片适配显示，非统一比例尺。点击可查看原图与来源。<span>2026.12.08 · 当前选型与备选</span></footer>
    </section>'''


css = '''
*{box-sizing:border-box}body{margin:0;background:#e7e9ed;color:#18222e;font-family:"Microsoft YaHei","Segoe UI",sans-serif}a{color:inherit}nav{max-width:1500px;margin:22px auto;display:flex;gap:20px;padding:0 30px;font-size:14px}nav a{text-decoration:none;border-bottom:1px solid #98a5b2}.sheet{width:1500px;max-width:100%;margin:22px auto;background:#f7f8fa;padding:32px 34px 24px;--accent:#27637c}header{display:flex;justify-content:space-between;align-items:center;border-bottom:2px solid var(--accent);padding-bottom:22px}.eyebrow{font-size:12px;font-weight:700;letter-spacing:2.2px;color:var(--accent)}h2{font-size:34px;letter-spacing:1px;margin:9px 0}header p{font-size:15px;color:#596777;margin:0}.count{font-size:54px;font-weight:300;line-height:1;text-align:right;color:var(--accent)}.count span{font-size:12px;display:block;margin-top:9px}.classhead{display:grid;grid-template-columns:repeat(3,1fr);gap:18px;margin:20px 0 10px;color:var(--accent);font-size:13px;letter-spacing:1px;font-weight:bold}.grid{display:grid;grid-template-columns:repeat(3,1fr);gap:18px}.card{background:#fff;border:1px solid #dce2e8;padding:18px 20px;display:flex;flex-direction:column;min-width:0}.meta{display:flex;justify-content:space-between;align-items:center;color:#6b7784;font-size:12px}.meta b{font-size:11px;background:#edf3f6;color:var(--accent);padding:4px 9px;border-radius:3px}h3{font-size:23px;line-height:1.3;margin:10px 0 12px}.photo{display:block;background:white;height:198px}.photo img{width:100%;height:100%;object-fit:contain;display:block}.shape{font-size:14px;line-height:1.7;margin:16px 0 8px;min-height:48px}.adapt{font-size:12px;line-height:1.75;color:#647180;margin:0;min-height:64px}.adapt strong{font-weight:600;color:#465566}.source{margin-top:auto;padding-top:14px;display:flex;justify-content:space-between;gap:10px;font-size:10px;color:#657a88}.source a{text-decoration:none}.source a:hover{text-decoration:underline}footer{font-size:11px;color:#70808b;margin-top:20px;display:flex;justify-content:space-between}.s3{--accent:#8a5a28}.s3 .meta b{background:#f6f0e9}.notes{width:1500px;max-width:100%;margin:22px auto 40px;background:#fff;padding:32px 36px;font-size:14px;line-height:1.9}.notes h2{font-size:24px}.notes li{margin:8px 0}.notes code{background:#edf1f4;padding:2px 5px}body.single nav,body.single .notes{display:none}body.single .sheet{margin:0 auto}body.single{background:#f7f8fa}@media(max-width:850px){.grid{grid-template-columns:1fr}.classhead{display:none}.sheet{padding:24px 18px}header p{font-size:12px}h2{font-size:25px}.count{display:none}.card{padding:18px}.photo{height:240px}footer{display:block;line-height:1.8}footer span{display:block}nav{flex-wrap:wrap}.notes{padding:24px}}@media print{nav{display:none}.sheet{break-after:page;margin:0;width:100%}.notes{margin:0}.card{break-inside:avoid}body{background:white}}
'''
notes = '''<section class="notes"><h2>与现有武器系统衔接</h2>
<p>依据项目 <strong>2026-12-06 的 v0.6 策划</strong>：副武器维持一至三阶；三号位仅普通 / 首领强化两型。轻甲三号位已经改为复合弩 → 连射弩。本页是外形选型清单，型号均为制作建议。</p>
<p><strong>来源规则与最新例外：</strong>按北约成员国的型号或品牌来源筛选，成员名单依据 <a href="https://www.nato.int/en/about-us/organization/nato-member-countries">NATO 官方列表</a>。Glock 18 按用户最新指定采用，为奥地利来源例外；RPG-7 → M72 LAW，GM-94 → China Lake，RX Adder → Barnett Demun Tri-Strike。奥地利不属于北约；瑞典已于 2024 年加入。M32A1 保留美国 Milkor USA / 美军型号，同时注明 MGL 家族的南非源流。</p>
<p><strong>弩类口径：</strong><a href="https://ravincrossbows.com/about-new">Ravin</a> 与 <a href="https://barnettcrossbows.com/pages/legacy">Barnett</a> 是本轮采用的美系商业品牌参考，不声称北约军队制式列装，也不声明整条供应链均来自成员国。连射弩采用 R10 的长枪身与滑轮轮廓，结合 Tri-Strike 的箭匣外形，形成原创游戏强化型；图中商业小型弩不代表最终重武器成品。</p>
<ul>
<li><strong>当前已制作 9 件：</strong>Glock 18、M9A3、S&W 686，加六款重武器。<a href="../Slot23/review.html">查看实际资产、动作与试听</a>。MAC-11、USP、Rhino 仅保留为历史备选。</li>
<li><strong>美术交付沿用：</strong>米制，根节点 scale = 1，+Z 发射方向、+Y 向上；真实厚度与开口；复用 Assets/Art/PixelMaterials，10 / 20 px/m。每件规划 Mesh、W_&lt;id&gt; Prefab、WP_&lt;id&gt; Profile、WD_&lt;id&gt; Definition 与多视角预览。参考图片不作为模型表面贴图。</li>
<li><strong>握姿与动作：</strong>项目当前右手为扳机手、左手支撑。二号位需无枪托握姿和腰间挂点，持盾还需单手姿态；三号位需背部挂点。现有 StockContact 强制约束需要对无枪托武器适配，不能用虚假肩托点遮掩。</li>
<li><strong>玩法接入：</strong>弹匣手枪可沿用现有射击与换弹框架；Glock 18 全自动、左轮转轮、弩箭装填已接入原型流程。火箭和榴弹使用落点制实体飞行；两种弩按 v0.6 即时辅助瞄准。重武器 14 种弹种分别配置效果，不等于要做 14 把武器。</li>
<li><strong>需要保留的差异：</strong>M32A1 单管多膛转轮、M72 / NLAW 一次性使用、NLAW 实物制导与 Tri-Strike 小型反曲弩均不应误写成游戏规则或另一种实物结构。China Lake 是美国历史泵动榴弹原型，名称来自美国海军基地；保留该型号是为对应策划泵动类别，不标成现代普遍列装型号。</li>
<li><strong>进入建模前补齐：</strong>固定具体版本与整体尺寸来源，再补另一侧、顶视、持握与可动件外观图；本页图片仅用于轮廓选型，不声称具备精确复刻所需的全部视图。</li>
</ul>
<p>本地交付：12 张未修改的参考原图、<a href="reference-list.csv">CSV 清单</a>、<a href="sources.json">来源 / 分辨率 / SHA-256</a>。外部图片版权归原作者，归档用于设计参照。</p></section>'''

# Frame photographs with generous source margins more tightly in the contact sheet;
# the archived image files remain byte-for-byte unchanged.
css += '''.origin{font-size:11px;color:#647180;line-height:1.6;margin:-6px 0 12px;min-height:18px}.photo{overflow:hidden}#s2_usp .photo img,#s2_m9a3 .photo img{transform:scale(1.22)}#s3_nlaw .photo img{transform:scale(1.65)}#s3_m72 .photo img{transform:scale(2)}#s3_tristrike .photo img{transform:scale(1.65)}'''


def document(body, single=False):
    return '<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>ArmoredWalk · 二三号位武器原型参照</title><style>' + css + '</style><body' + (' class="single"' if single else '') + '>' + body + '</body></html>'


nav = '<nav><a href="#slot2">二号位 · 6 款</a><a href="#slot3">三号位 · 3 组升级对</a><a href="reference-list.csv">下载 CSV 清单</a><a href="sources.json">图片来源</a></nav>'
(ROOT / 'review.html').write_text(document(nav + sheet(2) + sheet(3) + notes), encoding='utf-8')
for slot in [2,3]:
    (ROOT / f'slot{slot}.html').write_text(document(sheet(slot), True), encoding='utf-8')
print('Reference review built:', ROOT / 'review.html')
