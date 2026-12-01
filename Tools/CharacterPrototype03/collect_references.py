"""Download author-published preview images only; no third-party mesh data."""
from pathlib import Path
from urllib.request import Request, urlopen
import json
import html

HERE = Path(__file__).resolve().parent / 'References'

def get(url):
    with urlopen(Request(url, headers={'User-Agent': 'Mozilla/5.0'}), timeout=45) as r:
        return r.read()

def main():
    HERE.mkdir(parents=True, exist_ok=True)
    sources = []
    for uid, filename, role in [
        ('fc3edc7c03114ccb8659a30dbd07fefc', 'Realistic_Base.jpg', '观察颈肩、胸廓与骨盆的体块关系；不采用夸张的肌肉分离度。'),
        ('bdced6a3faff4554a3d178d44aa906a8', 'Male_Anatomy.jpg', '观察肘膝、前臂、胫骨和足部的结构转折。')]:
        data = json.loads(get('https://api.sketchfab.com/v3/models/' + uid))
        thumb = max(data['thumbnails']['images'], key=lambda t:t['width'])
        (HERE / filename).write_bytes(get(thumb['url']))
        sources.append(dict(title=data['name'], author=data['user']['displayName'],
                            source=data['viewerUrl'], imageUrl=thumb['url'], file=filename,
                            referenceRole=role, use='Author preview image for reference only. No model downloaded or copied. Image rights remain with original author.'))
    sources.append(dict(title='Human Proportions – Average Figure', author='Stan Prokopenko / Proko',
                        source='https://www.proko.com/course-lesson/human-proportions-average-figure/',
                        referenceRole='7.5 头身的绘画比例基准，结合项目 1.80 m 尺度；不是人体统计或强制标准。'))
    (HERE/'sources.json').write_text(json.dumps(sources,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    cards=[]
    for r in sources:
        img='<img src="'+r['file']+'">' if 'file' in r else ''
        cards.append('<article>'+img+'<h2>'+html.escape(r['title'])+'</h2><p>'+html.escape(r['author'])+'</p><p>'+r['referenceRole']+'</p><a href="'+r['source']+'">作者原始页面</a></article>')
    (HERE/'ReferenceBoard.html').write_text('<!doctype html><html lang="zh-CN"><meta charset="utf-8"><title>Prototype03 参考</title><style>body{background:#e8edeb;color:#223a3b;font:16px system-ui;margin:32px}main{display:grid;grid-template-columns:1fr 1fr;gap:24px}article{padding:20px;background:white}img{width:100%;height:440px;object-fit:contain}a{color:#285b66}</style><h1>人物素体 03 · 比例与结构参考</h1><p>原作者公开预览图，仅用于观察。成品为独立生成的原创网格，参考图不是成品截图。</p><main>'+''.join(cards)+'</main></html>',encoding='utf-8')
    print(json.dumps(sources,ensure_ascii=True,indent=2))

if __name__=='__main__': main()
