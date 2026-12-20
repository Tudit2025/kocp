"""Compare the preserved baseline with a new Unity capture at original speed."""
import json
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2] / 'output'
BEFORE, AFTER = ROOT / 'armed-run-review', ROOT / 'armed-run-improved'
old = json.loads((BEFORE / 'measurements.json').read_text(encoding='utf-8'))
new = json.loads((AFTER / 'measurements.json').read_text(encoding='utf-8'))
old_samples = json.loads((BEFORE / 'capture-data.json').read_text(encoding='utf-8'))['samples']
new_samples = json.loads((AFTER / 'capture-data.json').read_text(encoding='utf-8'))['samples']
font = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 25)
small = ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', 18)
proc = subprocess.Popen(['ffmpeg', '-y', '-v', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24',
    '-s', '1120x780', '-r', '30', '-i', '-', '-an', '-c:v', 'libx264', '-crf', '19',
    '-pix_fmt', 'yuv420p', '-movflags', '+faststart', str(AFTER / 'comparison.mp4')], stdin=subprocess.PIPE)
for i in range(120):
    im = Image.new('RGB', (1120, 780), '#101923')
    draw = ImageDraw.Draw(im)
    for col, (folder, measurement, samples, name, color) in enumerate([
        (BEFORE, old, old_samples, '调整前', '#d6a4a0'),
        (AFTER, new, new_samples, '调整后', '#81d9b0')]):
        x = col * 560
        draw.text((x + 20, 12), f'{name} · HK416 持械奔跑', font=font, fill=color)
        draw.text((x + 20, 49), f'原速 4.2 m/s · {measurement["stepsPerSecond"]:.2f} 步/秒', font=small, fill='white')
        im.paste(Image.open(folder / 'frames/side' / f'{60+i:04}.png'), (x, 82))
        s = samples[(60+i)*2]
        draw.text((x + 20, 736), f'前倾 {s["torsoPitch"]:.1f}° · 握点误差 {s["gripError"]*100:.2f} cm', font=small, fill=color)
    proc.stdin.write(im.tobytes())
    if i == 36:
        im.save(AFTER / 'comparison.png')
proc.stdin.close()
if proc.wait():
    raise RuntimeError('Before/after video encoding failed')

cases = {}
for filename in ('final-tests.xml',):
    for case in ET.parse(AFTER / filename).getroot().iter('test-case'):
        cases[case.get('fullname')] = dict(result=case.get('result'), source=filename)
tests = dict(total=len(cases), passed=sum(c['result']=='Passed' for c in cases.values()),
    failed=sum(c['result']=='Failed' for c in cases.values()))
(AFTER / 'test-summary.json').write_text(json.dumps(dict(summary=tests, cases=cases), indent=2), encoding='utf-8')
rows = [
    ('稳态速度', f'{old["speed"]:.1f} m/s', f'{new["speed"]:.1f} m/s'),
    ('步频', f'{old["stepsPerSecond"]:.2f} 步/秒', f'{new["stepsPerSecond"]:.2f} 步/秒'),
    ('完整步态周期', f'{old["fullStrideSeconds"]:.3f} s', f'{new["fullStrideSeconds"]:.3f} s'),
    ('平均躯干前倾', f'{old["torsoPitch"]["mean"]:.1f}°', f'{new["torsoPitch"]["mean"]:.1f}°'),
    ('平均骨盆高度', f'{old["hipsY"]["mean"]*100:.1f} cm', f'{new["hipsY"]["mean"]*100:.1f} cm'),
    ('双腕握点最大误差', f'{old["gripErrorMeters"]["max"]*100:.2f} cm',
     '&lt;0.1 mm' if new['gripErrorMeters']['max'] < .0001 else f'{new["gripErrorMeters"]["max"]*1000:.2f} mm'),
    ('枪口俯仰变化范围', f'{old["weaponPitch"]["range"]:.3f}°', f'{new["weaponPitch"]["range"]:.2f}°'),
    ('双脚非支撑占比', f'{old["flightFraction"]*100:.1f}%', f'{new["flightFraction"]*100:.1f}%'),
    ('支撑脚最大帧间位移', f'{max(old[s+"PlantedFrameDriftMeters"]["max"] for s in ["left","right"])*1000:.4f} mm',
     f'{max(new[s+"PlantedFrameDriftMeters"]["max"] for s in ["left","right"])*1000:.4f} mm')]
table = ''.join(f'<tr><td>{a}</td><td>{b}</td><td>{c}</td></tr>' for a,b,c in rows)
html = f'''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>KOCP 持械奔跑 · 调整前后验证</title>
<style>body{{margin:0;background:#101923;color:#e6eeef;font:16px/1.65 system-ui,"Microsoft YaHei",sans-serif}}main{{max-width:1120px;margin:auto;padding:30px 20px 65px}}h1{{font-size:30px}}h2{{margin-top:35px}}p{{color:#becbd3}}a{{color:#8ddbd3}}video,img{{display:block;width:100%;background:#060b10;border-radius:8px}}button{{background:#253b47;color:#e6eeef;border:1px solid #45616f;border-radius:6px;padding:9px 15px;margin:12px 6px 0 0;cursor:pointer}}table{{border-collapse:collapse;width:100%}}th,td{{border-bottom:1px solid #35444e;text-align:left;padding:11px}}th{{color:#81d9b0}}.tag{{color:#81d9b0}}.note{{border-left:3px solid #e2b363;padding-left:15px}}</style>
<main><p class="tag">KOCP / 程序骨骼动画 / 2026-12-08</p><h1>持械奔跑：调整前后验证</h1>
<p>减少过度前倾和碎步，恢复双手贴合，同时让枪械随脚步和转向产生小幅惯性。下方为同一角色、武器、速度与镜头的真实 Unity 动画求解录制。</p>
<video id="compare" controls loop muted playsinline preload="auto" poster="comparison.png" src="comparison.mp4"></video>
<button data-rate="1">原速</button><button data-rate="0.5">半速</button><button id="next">下一帧</button>
<p>左：调整前；右：调整后。均从第 2 秒起播放，保留各自原始步频，不拉伸时间或强行对齐脚步相位。</p>
<h2>实测变化</h2><table><tr><th>指标</th><th>调整前</th><th>调整后</th></tr>{table}</table>
<p>统计窗口：2–6 秒稳态直跑，60 Hz 采样。握点误差为两只实际腕骨到各自武器握点的最大距离；支撑脚漂移只统计连续支撑帧。双脚非支撑包括可达性导致的提前释放，不等同于真实物理腾空。</p>
<h2>已实施的修改</h2><ul>
<li>RunLean 改为独立绝对角 25°；RunDrop 为腿长 12.5%，骨盆目标上抬约 2.1 cm，按奔跑权重从准备姿态平滑过渡。</li>
<li>RunGaitSpeedMultiplier 为 1.25，奔跑上限 4.0 步/秒。步行、蹲行和停步收脚继续使用 1.5；角色移动速度不变。</li>
<li>奔跑时脚部可达性预判混合到下一模拟帧，避免固定 0.1 秒预判过早释放支撑脚。仍保留膝部弯曲余量、后拖限制及世界空间脚锁。</li>
<li>12 把原有长枪的 Sprint 支撑手权重从 0.85 改为 1；资源生成器同步修正。保留换弹、手动循环和互动的手部接管。</li>
<li>统一携行角由步态相位、加速度和转向速度驱动，俯仰限制 ±5°、偏航 ±3°。先更新枪械姿态和可达约束，再从握点求解双手；瞄准和换弹时淡出。</li>
</ul><h2>起跑、转弯和停步</h2>
<video controls muted playsinline preload="metadata" poster="project-three-views.png" src="project-armed-run.mp4"></video>
<p>10 秒、30 fps、侧面/正面/斜前方。0–1 秒待机，1 秒起跑，6–7 秒转向 90°，8 秒松开冲刺并减速，最终恢复待机。</p>
<h2>回归结果与适用范围</h2>
<p>相关回归：{tests.get('passed')}/{tests.get('total')} 通过，失败 {tests.get('failed')}。覆盖程序动画、移动、武器、投掷和脚步；新增 30/60/120 FPS 全武器起跑/转弯/停步握点检查，以及步频隔离、奔跑姿态、支撑脚锁定和携行抑制验证。</p>
<p class="note">本次录制在隔离工程中调用实际 ProceduralAnimator 和 GameWeaponController，由脚本给定平地根节点轨迹；并非键盘操作的完整游戏录像。全量 Kocp 首次运行因 Unity 内存分配失败中断；扩展测试另一次被会话中断，均不计为通过。首轮录制暴露了高速时提前抬脚造成的浮空问题，已修正并新增实际 4.2 m/s、30/60/120 FPS 支撑时长断言。两项脚步音效旧断言也已改为验证独立跑步步频、正确音效组及声音与落脚事件一一对应。上方统计仅使用最终代码的集中回归结果。网络参考为不同骨架与速度，仅用于节奏和动作观感，不视为逐骨精确目标。</p>
<p>参考：<a href="https://mocaponline.com/products/rifle">MoCap Online Rifle</a> 的 <a href="https://mocaponline.com/pages/animviewer/rifle-pro">W2_Run_F_Loop</a>（0.600 秒/周期）。本项目调整后仍略快，以配合 4.2 m/s 及现有腿长/可达范围；未导入参考动画资产。</p>
<h2>查看证据</h2><p><a href="../armed-run-review/review.html">原始网络调研</a> · <a href="project-keyframes.png">调整后关键帧</a> · <a href="measurements.json">实测数据</a> · <a href="capture-data.json">骨骼逐帧采样</a> · <a href="test-summary.json">测试汇总</a> · <a href="final-tests.xml">最终集中回归</a> · <a href="source-verification.json">源文件核对</a> · <a href="unity-capture.log">录制日志</a></p></main>
<script>const v=document.querySelector('#compare');document.querySelectorAll('[data-rate]').forEach(b=>b.onclick=()=>v.playbackRate=Number(b.dataset.rate));document.querySelector('#next').onclick=()=>{{v.pause();v.currentTime=(v.currentTime+1/30)%v.duration}};</script></html>'''
(AFTER / 'review.html').write_text(html, encoding='utf-8')
print(json.dumps({'before':old, 'after':new, 'tests':tests}, ensure_ascii=False))
