"""Download public preview images and preserve attribution; no third-party mesh files."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from urllib.request import Request, urlopen
import json
import html

DEST = Path(__file__).parent / 'References'
DEST.mkdir(parents=True, exist_ok=True)


def get(url):
    with urlopen(Request(url, headers={'User-Agent': 'Mozilla/5.0'}), timeout=30) as response:
        return response.read()


def sketchfab(item):
    uid, filename = item
    data = json.loads(get('https://api.sketchfab.com/v3/models/' + uid))
    thumb = max(data['thumbnails']['images'], key=lambda t: t['width'])
    (DEST / filename).write_bytes(get(thumb['url']))
    return {'id': uid, 'title': data['name'], 'author': data['user']['displayName'],
            'source': data['viewerUrl'], 'imageUrl': thumb['url'], 'file': filename,
            'triangles': data['faceCount'], 'vertices': data['vertexCount'],
            'license': data.get('license', {}).get('label', 'Preview reference only; no mesh licence granted'),
            'use': 'Visual reference only. Mesh not downloaded or copied.'}


items = [('138ca18c246a4b13b3e108bd88df95a2', '01_HugeMan_530tri.jpg'),
         ('89725ae92cae4691863b4f9373c722b9', '02_Vukhiemton_188tri.jpg'),
         ('2b3175c81e2549bebd3ec39e9df616d1', '03_Vukhiemton_MaleBase.jpg')]
with ThreadPoolExecutor(max_workers=3) as pool:
    refs = list(pool.map(sketchfab, items))
url = 'https://static.poly.pizza/1afc0f24-7e75-434d-baf0-f3b12a84dc9b.jpg'
(DEST / '04_Aronia_BaseCharacter.jpg').write_bytes(get(url))
refs.append({'title': 'Base Character', 'author': 'AroniaStudios',
             'source': 'https://poly.pizza/m/BMs52Y9rL5', 'imageUrl': url,
             'file': '04_Aronia_BaseCharacter.jpg', 'triangles': None,
             'license': 'CC Attribution (model listing)',
             'use': 'Visual reference only. Numeric counters on page have not been verified as triangle count.'})
roles = {
    '2b3175c81e2549bebd3ec39e9df616d1': (0, '主要结构参考：肩胸连接、手掌与拇指、脚部轮廓。成品按项目要求重新设定身体比例。'),
    '138ca18c246a4b13b3e108bd88df95a2': (1, '面数与四肢简化参考：观察有限几何如何表达肘膝和手脚。原图比例偏修长，不直接采用。'),
    '89725ae92cae4691863b4f9373c722b9': (2, '体块简化对照：观察大形识别。原图更偏 Q 版，省略的手部和颈部不作为制作标准。')
}
for ref in refs:
    order, role = roles.get(ref.get('id'), (3, 'T Pose 体块对照；三角面数未核实，未作为面数预算依据。'))
    ref['priority'], ref['referenceRole'] = order, role
refs.sort(key=lambda r: r['priority'])
(DEST / 'sources.json').write_text(json.dumps(refs, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
cards = []
for r in refs:
    count = str(r['triangles']) + ' triangles' if r['triangles'] is not None else 'Triangle count unverified'
    cards.append('<article><img src="' + r['file'] + '"><h2>' + html.escape(r['title']) +
                 '</h2><p>' + html.escape(r['author']) + ' / ' + count + '</p><p>' + html.escape(r['referenceRole']) + '</p><p><a href="' +
                 html.escape(r['source']) + '">Original author page</a></p></article>')
(DEST / 'ReferenceBoard.html').write_text('''<!doctype html><html lang="zh-CN"><meta charset="utf-8">
<title>人物素体 02 · 网络参考</title><style>body{font:16px system-ui;background:#161c22;color:#dce4e8;margin:32px}h1{font-size:26px}main{display:grid;grid-template-columns:1fr 1fr;gap:24px}article{background:#242d35;padding:18px;border-radius:10px}img{width:100%;height:360px;object-fit:contain;background:#111}h2{font-size:19px}a{color:#91cbd1}p{color:#bbc8cf}@media(max-width:800px){main{grid-template-columns:1fr}}</style>
<h1>人物素体 02 · 网络参考</h1><p>以下为作者发布的模型预览图。已标注的三角面数来自 Sketchfab 公开模型元数据；参考图不代表最终模型。</p><main>''' +
    ''.join(cards) + '</main></html>', encoding='utf-8')
print(json.dumps([{k: r.get(k) for k in ['title', 'author', 'triangles', 'file', 'source']} for r in refs], ensure_ascii=True, indent=2))
