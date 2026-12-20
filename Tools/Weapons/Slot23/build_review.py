"""Build the review from actual Unity renders; validate native HUD assets without editing photos."""
from pathlib import Path
import hashlib, html, json
from PIL import Image

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
ART=ROOT/'Assets/Art/Weapons'
ROWS=[('glock18','Glock 18','2 号位 · 重型副武器','全自动 / 独立套筒 / 33 发加长弹匣','Pistol9'),
      ('m9a3','Beretta M9A3','2 号位 · 中型副武器','半自动 / 弹匣换弹 / 无枪托双手持握','Pistol9'),
      ('sw686','S&W 686','2 号位 · 轻型副武器','转轮索引 / 摆出弹巢 / 装填动作','Revolver357'),
      ('m72','M72 LAW','3 号位 · 重型普通','无制导弹道 / 更换发射单元的游戏化动作','Launcher'),
      ('nlaw','NLAW','3 号位 · 重型增强','随光标落点引导 / 独立瞄具','Launcher'),
      ('chinalake','China Lake','3 号位 · 中型普通','泵动榴弹 / 逐发装填 / 泵驱动支持手','GrenadeLauncher'),
      ('m32a1','M32A1','3 号位 · 中型增强','单枪管转轮榴弹 / 弹巢摆出与索引','GrenadeLauncher'),
      ('r10','Ravin R10','3 号位 · 轻型普通','单发复合弩 / 上弦与上箭 / 即时命中','Crossbow'),
      ('repeater','Repeating Compound','3 号位 · 轻型增强','原创连发复合弩 / 弹匣与杠杆 / 即时命中','Crossbow')]
CSS='''*{box-sizing:border-box}body{margin:0;background:#10191f;color:#eef3f4;font:15px/1.65 "Microsoft YaHei",sans-serif}a{color:#9ed9d3}main{max-width:1440px;margin:auto;padding:32px 38px}h1{font-size:32px;margin:6px 0 8px}h2{margin:20px 0 12px}p{color:#b6c5cb;margin:4px 0 16px}.eyebrow{letter-spacing:3px;color:#83d5c7;font-size:13px}.grid{display:grid;grid-template-columns:repeat(3,1fr);gap:16px}.card{background:#202a32;border:1px solid #34434b;border-radius:10px;overflow:hidden}.mesh{width:100%;display:block;aspect-ratio:2;object-fit:contain}.text{padding:12px 16px}.slot{color:#80cfc0;font-size:12px}.name{font-size:20px;font-weight:bold}.detail{color:#bcc8ce;font-size:13px;margin:4px 0}.hud{width:100px;height:50px;object-fit:contain;float:right;background:#131b21;border-radius:6px}.links{font-size:12px}.links a{margin-right:12px}.chips{display:flex;gap:12px;flex-wrap:wrap;margin:16px 0 22px}.chips span{padding:5px 14px;border:1px solid #40565e;border-radius:20px}.footer{margin-top:18px;padding-top:14px;border-top:1px solid #34434b;color:#9aaeb8;font-size:13px}.viewer{display:grid;grid-template-columns:1fr 1fr;gap:22px;margin-top:24px}.viewer img{width:100%;background:#202a32;border-radius:10px}.controls{display:flex;gap:10px;flex-wrap:wrap}select,button{padding:9px 13px;background:#263942;color:#fff;border:1px solid #56717b;border-radius:6px;cursor:pointer}.audio{display:grid;grid-template-columns:repeat(5,1fr);gap:12px}.audio article{padding:12px;background:#202a32;border-radius:8px}.audio audio{width:100%;margin-top:10px}.backs{display:grid;grid-template-columns:repeat(4,1fr);gap:16px}.backs img{width:100%;display:block}.backs .text{font-size:17px} @media(max-width:900px){.grid{grid-template-columns:repeat(2,1fr)}.audio{grid-template-columns:1fr 1fr}.backs{grid-template-columns:1fr 1fr}}'''

def page(title,content):
    return f'<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>{title}</title><style>{CSS}</style><main>{content}</main></html>'

def main():
    report=json.loads((ART/'Slot23BuildReport.json').read_text())
    source=json.loads((ROOT/'Assets/Audio/Weapons/Slot23/SourceManifest.json').read_text())
    entries={e['id']:e for e in report['entries']};checks=[];cards=[]
    for wid,name,slot,detail,bank in ROWS:
        path=ROOT/f'Assets/Resources/CombatHud/Weapons/{wid}.png';im=Image.open(path).convert('RGBA');alpha=im.getchannel('A');box=alpha.getbbox()
        assert im.size==(512,256) and alpha.getextrema()==(0,255) and box and box[0]>0 and box[1]>0 and box[2]<512 and box[3]<256
        assert im.getextrema()[:3]==((255,255),)*3,wid
        checks.append(dict(id=wid,size=im.size,alphaBounds=box,sha256=hashlib.sha256(path.read_bytes()).hexdigest()))
        e=entries[wid]
        cards.append(f'''<article class="card"><img class="mesh" src="../../../Assets/Art/Weapons/Preview/Slot23/{wid}.png" alt="{html.escape(name)} 网格"><div class="text"><img class="hud" src="../../../Assets/Resources/CombatHud/Weapons/{wid}.png" alt="{html.escape(name)} HUD"><div class="slot">{slot}</div><div class="name">{html.escape(name)}</div><div class="detail">{detail}</div><div class="detail">{e['triangles']:,} 三角面 · {e['targetLength']:.3f} m · {e['meshCount']} 子网格</div><div class="links"><a href="../../../Assets/Art/Weapons/Prefabs/W_{wid}.prefab">Prefab</a><a href="../../../Assets/Game/Weapons/Definitions/WD_{wid}.asset">定义</a><a href="{e['source']}">原型来源</a></div></div></article>''')
    heading=f'''<div class="eyebrow">ARMORED WALK / WEAPON ASSETS / 2026.12.08</div><h1>二号位与三号位武器资产</h1><p>项目原生网格与共享材质 · 以下均为 Unity 实际渲染</p><div class="chips"><span>9 件武器</span><span>9 张透明 HUD</span><span>5 音色组 / {len(source['clips'])} 个变体</span><span>双背负挂载</span><span>{report['totalTriangles']:,} 三角面</span></div>'''
    foot='''<div class="footer">Glock 18 为用户指定的奥地利来源例外。原型资产：M72 / NLAW 装填采用替换发射单元的游戏化演示。连发复合弩是 R10 机身与复合弓结构 + TriStrike 供箭概念的原创组合，并非 TriStrike 等比例复刻。弩属于北约成员国品牌的商业外形参考。数值与高爆弹道用于接入测试，未覆盖策划案全部特殊弹种。</div>'''
    overview=heading+'<div class="grid">'+''.join(cards)+'</div>'+foot
    (HERE/'overview.html').write_text(page('武器资产总览',overview),encoding='utf-8')
    backs='<div class="eyebrow">SLOT 1 + SLOT 3 / BACK CARRY</div><h1>一号位与三号位背负</h1><p>收紧离背间距，保留少量分离；枪身与躯干平行，弹匣、握把朝后。每组左图为背面，右图为重甲侧面，点击可查看原图。</p><div class="grid">'
    for wid,name in [('m72','主武器 + M72'),('nlaw','主武器 + NLAW'),('chinalake','主武器 + China Lake'),('m32a1','主武器 + M32A1'),('r10','主武器 + R10'),('repeater','主武器 + 连发复合弩')]:
        backs+=f'<article class="card"><div style="display:flex"><a style="width:50%" href="Actions/{wid}_back.png"><img style="width:100%;display:block" src="Actions/{wid}_back.png" alt="{name} 背面"></a><a style="width:50%" href="Actions/{wid}_back-heavy.png"><img style="width:100%;display:block" src="Actions/{wid}_back-heavy.png" alt="{name} 重甲侧面"></a></div><div class="text">{name}<div class="links"><a href="Actions/{wid}_back-light.png">轻甲</a><a href="Actions/{wid}_back-medium.png">中甲</a><a href="Actions/{wid}_back-side.png">无护甲</a></div></div></article>'
    backs+='</div><div class="footer">所有着装共用固定挂点：两槽统一使用胸部坐标 Z = −11 cm，左右各 18 cm；相较上一版分别收近 7 / 9 cm。默认侧倾 0°，随胸部姿态旋转；换装不改变挂点。</div>'
    (HERE/'back-carry.html').write_text(page('背负系统审阅',backs),encoding='utf-8')
    options=''.join(f'<option value="{wid}">{html.escape(name)}</option>' for wid,name,*_ in ROWS)
    controls=f'''<h2>骨骼动作审阅</h2><div class="controls"><select id="weapon">{options}</select><select id="pose"><option value="aim">持枪瞄准</option><option value="sprint">冲刺</option><option value="kneel">蹲姿</option><option value="reload">换弹 / 装填</option></select></div><div class="viewer"><img id="action" src="Actions/glock18_aim.png" alt="武器动作"><div><h2 id="action-title">Glock 18</h2><p>沿用现有程序化动画和 IK 流程；动作 Profile 中提供 Aim、Sprint、Reload 以及各阶段的手部路径。转轮、套筒、泵、上弦杆、双侧凸轮、弓弦和箭体由同一个动作驱动器消费。</p><p><a href="back-carry.html">查看双背负</a> · <a href="Actions/PoseMetrics.json">握点测量</a> · <a href="../../../Assets/Art/Weapons/Slot23BuildReport.json">资产构建报告</a></p><p>公园：1 / 2 / 3 选槽，Z 循环 21 件武器并更新所属槽位，R 换弹。训练场保留 Z 循环。</p><p>默认副武器 M9A3，默认重武器 China Lake。可在 GameWeaponController 中配置 SecondaryWeaponId / HeavyWeaponId。</p></div></div>'''
    audios='<h2>音效试听</h2><p>前两组是同类 CC0 实录替代：Walther PPQ 9mm、S&W 642 .38 Special；后三组为项目原创合成音。并非全部为原型号实录。48 kHz / mono / PCM16，真实峰值不高于 −6 dBTP。</p><div class="audio">'
    for bank,label in [('Pistol9','手枪'),('Revolver357','转轮'),('Launcher','发射器'),('GrenadeLauncher','榴弹发射器'),('Crossbow','复合弩')]:
        clip=next(c for c in source['clips'] if c['bank']==bank)
        audios+=f'<article>{label}<audio controls preload="none" src="../../../Assets/Audio/Weapons/Slot23/{clip["file"]}"></audio></article>'
    audios+='</div><p>Glock 18：同类 9mm 采样，音高 1.08、增益 -1 dB，逐发调度。<audio controls preload="none" src="Glock18Audition.wav"></audio>连射节奏试听（预混演示，游戏逐发播放）。</p><p><a href="../../../Assets/Audio/Weapons/Slot23/SourceManifest.json">逐条来源、授权与峰值</a></p>'
    script='''<script>const weapon=document.querySelector('#weapon'),pose=document.querySelector('#pose');function update(){document.querySelector('#action').src=`Actions/${weapon.value}_${pose.value}.png`;document.querySelector('#action-title').textContent=weapon.selectedOptions[0].textContent}weapon.onchange=pose.onchange=update;</script>'''
    gameplay='''<h2>公园实际 HUD</h2><p>Glock 18 与 NLAW 的运行截图；槽位、当前弹药和武器图标均读取现有武器状态。</p><div class="viewer"><a href="Gameplay/combat-hud-1440.png"><img src="Gameplay/combat-hud-1440.png" alt="Glock 18 公园 HUD"></a><a href="Gameplay/combat-hud-1024.png"><img src="Gameplay/combat-hud-1024.png" alt="NLAW 公园 HUD"></a></div>'''
    (HERE/'review.html').write_text(page('武器资产 · 模型 / HUD / 音效 / 动作',overview+controls+audios+gameplay+script),encoding='utf-8')
    (HERE/'HudValidation.json').write_text(json.dumps({'status':'PASS','items':checks},indent=2)+'\n',encoding='utf-8')
    print(json.dumps({'weapons':len(ROWS),'triangles':report['totalTriangles'],'hudValidated':len(checks),'audioClips':len(source['clips'])}))

if __name__=='__main__':main()
