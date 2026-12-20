"""Summarize an actual standalone capture without interpreting missing counters as zero."""
from pathlib import Path
import argparse
import html
import json

p = argparse.ArgumentParser()
p.add_argument('run', type=Path)
p.add_argument('--exclude', default='', help='Comma-separated cases excluded from presentation; raw JSON stays intact.')
p.add_argument('--note', default='', help='Capture limitations shown prominently in both reports.')
a = p.parse_args()
root = a.run.resolve()
report = json.loads((root / 'GameplayPerformance.json').read_text(encoding='utf-8'))
excluded = set(a.exclude.split(',')) - {''}
report['cases'] = [case for case in report['cases'] if case['id'] not in excluded]
build = 'Development' if report.get('developmentBuild', True) else 'Release'
if build == 'Release':
    # This counter can return an all-zero series when allocation recording is unavailable.
    # Preserve the raw capture, but do not present it as proof of allocation-free gameplay.
    for case in report['cases']:
        for value in case['metrics']:
            if value['name'] == 'GC Allocated In Frame' and value['max'] == 0:
                value['samples'] = 0
labels = {
    'spawn_1080_full': '正常游玩 · 1080p', 'spawn_1080_repeat': '正常游玩 · 重复验证',
    'spawn_1080_no_grass': '关闭实体草', 'spawn_1080_simple_ground': '原始地表材质',
    'spawn_1080_no_debris': '关闭随机杂物', 'spawn_1080_no_replicas': '关闭循环地图副本',
    'spawn_1080_no_vision': '关闭视野遮挡', 'spawn_1080_no_ai': '关闭 AI 决策',
    'grass_1080_full': '草地区域 · 1080p', 'grass_1080_no_grass': '草地区域 · 关闭草',
    'close_1080_full': '近距离镜头 · 1080p', 'edge_1080_walk': '移动穿越地图边界',
    'combat_1080': '持续射击', 'spawn_720_full': '720p · 原画质',
    'spawn_720_low': '720p · 实验低画质', 'panorama_1080_stress': '全景压力测试（非正常镜头）',
}
def metric(case, name):
    return next((x for x in case['metrics'] if x['name'] == name and x['samples']), None)
def number(case, name, field='p50', factor=1):
    m = metric(case, name)
    return '—' if m is None else f'{m[field] * factor:.2f}'

rows = []
for case in report['cases']:
    row = [labels.get(case['id'], case['id']), f"{case['width']}×{case['height']}", number(case, 'frame'),
           number(case, 'frame', 'p95'), number(case, 'frame', 'p99'), number(case, 'gpu'),
           number(case, 'cpuActive'), number(case, 'Draw Calls Count'), number(case, 'grassDraws'),
           number(case, 'GC Allocated In Frame', factor=1 / 1024), f"{case['over33msPercent']:.2f}%"]
    rows.append(row)
headers = ['场景', '分辨率', '帧中位 ms', 'P95 ms', 'P99 ms', 'GPU 中位 ms', 'CPU 活跃中位 ms',
           '绘制调用中位', '草提交中位', 'GC 分配 KiB/帧', '>33.3ms 帧']
markdown = ['# Park standalone performance', '',
            f"Hardware: {report['cpu']} / {report['gpu']} / {report['ramMB']} MB RAM.", '',
            f'Build: {build}. Offscreen camera workload; display presentation excluded.', '', a.note, '',
            '| ' + ' | '.join(headers) + ' |', '| ' + ' | '.join(['---'] * len(headers)) + ' |']
markdown += ['| ' + ' | '.join(row) + ' |' for row in rows]
markdown += ['', report['method'], '', 'Empty counters are unavailable. P95 is the 95th percentile of frame time, not average FPS.']
(root / 'summary.md').write_text('\n'.join(markdown), encoding='utf-8')
table = '<tr>' + ''.join(f'<th>{html.escape(s)}</th>' for s in headers) + '</tr>'
for case, row in zip(report['cases'], rows):
    table += '<tr>' + ''.join(f'<td>{html.escape(s)}</td>' for s in row) + '</tr>'
details = ''
for case in report['cases']:
    metrics = ''.join('<tr><td>' + html.escape(m['name']) + '</td>' + ''.join(
        f'<td>{m[k]:.3f}</td>' for k in ['p50', 'p95', 'p99', 'max']) + f"<td>{m['unit']}</td><td>{m['samples']}</td></tr>"
        for m in case['metrics'] if m['samples'])
    notes = f"{case['frames']} 帧 / {case['seconds']:.1f} 秒；玩家存活 {case['aliveFrames']}/{case['frames']} 帧；AI 存活 {case['guardsAliveStart']} → {case['guardsAliveEnd']}；射击 {case['shots']} 次；跨边界 {case['wraps']} 次；副本 {case['replicasStart']} → {case['replicasEnd']}；Unity 已分配内存 {case['allocatedBytes']/1048576:.1f} MiB。"
    image = f'<img loading="lazy" src="{case["id"]}.png" alt="实际游戏渲染">' if (root / (case['id'] + '.png')).exists() else '<p>该运行未生成屏幕截图。</p>'
    if 'contactObservers' in case:
        notes += f" 接触观察者 {case['contactObservers']}；显示副本 {case['presentationReplicas']}；纯碰撞代理 {case['contactOnlyReplicas']}。"
    details += f'<details><summary>{html.escape(labels.get(case["id"],case["id"]))}</summary><p>{notes}</p>{image}<div class="scroll"><table><tr><th>指标</th><th>P50</th><th>P95</th><th>P99</th><th>最大</th><th>单位</th><th>样本</th></tr>{metrics}</table></div></details>'
page = '''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>公园游玩性能评测</title><style>body{background:#101714;color:#e2e9df;font:15px/1.6 system-ui,sans-serif;margin:0}main{max-width:1500px;margin:auto;padding:28px}h1{font-size:26px}.sub{color:#aebdab}.scroll{overflow:auto}table{width:100%;border-collapse:collapse;white-space:nowrap}td,th{text-align:right;padding:9px;border-bottom:1px solid #344438}td:first-child,th:first-child{text-align:left}th{color:#b7d7a2}details{margin:14px 0;padding:12px;background:#19251e;border-radius:8px}summary{cursor:pointer}img{max-width:100%;border-radius:6px}button{background:#b7d7a2;border:0;border-radius:4px;padding:8px;margin:0 8px 12px 0;cursor:pointer}.barrow{display:flex;gap:12px;align-items:center;margin:7px 0}.barlabel{width:250px;flex-shrink:0}.track{height:24px;flex:1;background:#24342a;position:relative}.bar{height:100%;background:#a8cd8c}.budget{position:absolute;top:0;bottom:0;border-left:2px dashed #efbb65}.value{width:90px}small{color:#aebdab}</style>
<main><h1>公园游玩性能评测</h1><p class="sub">__HARDWARE__</p>
<p>独立 Windows Development Player；未锁帧、关闭垂直同步。P95 表示 95% 的采样帧耗时不超过该值。虚线为 60 FPS 的 16.67 ms 预算。低画质是临时实验配置，不代表低端显卡实机。</p>
<button onclick="draw('frame','p50')">帧耗时中位</button><button onclick="draw('frame','p95')">帧耗时 P95</button><button onclick="draw('gpu','p50')">GPU 中位</button><div id="bars"></div>
<div class="scroll"><table>__TABLE__</table></div><p>各项 CPU 计时可能互相包含，不能相加；未返回的计数器显示为“—”。不同场景中的 AI 行为和射击结果可能变化，展开查看实际存活与射击记录。</p>
__DETAILS__<small>__METHOD__</small><script>const cases=__DATA__,labels=__LABELS__;function draw(name,field){const values=cases.map(c=>({id:c.id,m:c.metrics.find(m=>m.name===name&&m.samples)}));const max=Math.max(20,...values.map(x=>x.m?x.m[field]:0))*1.05;document.querySelector('#bars').innerHTML=values.map(x=>`<div class="barrow"><span class="barlabel">${labels[x.id]||x.id}</span><div class="track"><span class="budget" style="left:${16.667/max*100}%"></span><div class="bar" style="width:${x.m?x.m[field]/max*100:0}%"></div></div><span class="value">${x.m?x.m[field].toFixed(2)+' ms':'无样本'}</span></div>`).join('');}draw('frame','p95');</script></main></html>'''
page = page.replace('Windows Development Player', f'Windows {build} Player')
page = page.replace('<div id="bars"></div>', '<div id="bars"></div><p>' + html.escape(a.note) + '</p>')
page = page.replace('__HARDWARE__', html.escape(f"{report['cpu']} · {report['gpu']} · {report['ramMB']/1024:.0f} GB RAM · Unity {report['unity']} · {report['quality']}"))
page = page.replace('__TABLE__', table).replace('__DETAILS__', details).replace('__METHOD__', html.escape(report['method']))
page = page.replace('__DATA__', json.dumps(report['cases'])).replace('__LABELS__', json.dumps(labels))
(root / 'report.html').write_text(page, encoding='utf-8')
print('\n'.join(markdown[:5] + markdown[5:]))
