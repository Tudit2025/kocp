"""Prepare restrained CC0 gameplay audio and an offline review page (numpy + FFmpeg)."""
from pathlib import Path
import csv
import hashlib
import json
import math
import subprocess
import uuid
import wave
import zipfile

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
OUT = ROOT / 'Assets/Audio/Gameplay'
RATE = 48000


def entry(key, label, group, source, members, note, cooldown=.15, spatial=False, loop=False, lufs=None, crossfade=0, lowpass=6500):
    return dict(id=key, label=label, group=group, source=source, members=members.split('|'), note=note,
                cooldownSeconds=cooldown, spatial=spatial, loop=loop, targetLufs=lufs,
                seamCrossfadeSeconds=crossfade, lowpassHz=lowpass)


SPECS = [
    entry('music_menu', '主菜单 · 林间暮色', 'Music', 'forest', '@', '柔和环境音乐；主菜单默认底层。', loop=True, lufs=-30, crossfade=.12, lowpass=5500),
    entry('music_roam', '打野发育 · 探索', 'Music', 'exploration', 'Exploration Theme/Exploration Theme.wav', '探索用合成器与钢琴氛围；战斗时建议再压低 6 dB。', loop=True, lufs=-31, crossfade=.08, lowpass=5000),
    entry('music_koth', 'KOTH · 潜入压力', 'Music', 'infiltration', '@', '紧张阶段候选；整曲去静音后交叠循环，需复核节拍衔接。', loop=True, lufs=-29, crossfade=3, lowpass=4200),
    entry('music_koth_alt', 'KOTH 备选 · Pressure', 'Music', 'pressure', '@', '较暗的动作背景备选；与 KOTH 主选二选一，不能叠放。', loop=True, lufs=-30, crossfade=2, lowpass=4000),
    entry('ambient_park', '公园 · 风与鸟鸣', 'Ambience', 'birds', '@', '主菜单可叠加；局内保持更低电平，不能掩盖脚步。', loop=True, lufs=-35, crossfade=1.5, lowpass=6000),
    entry('support_helicopter', '支援 · 直升机经过', 'Support', 'helicopter', '@', '复活支援抵达的一次性经过声；只由实际支援事件触发，不循环。', cooldown=15, spatial=True, lufs=-29, lowpass=4200),
    entry('ui_focus', '界面 · 焦点切换', 'UI', 'interface', 'Audio/select_001.ogg', '只在焦点改变时播放；悬停可关闭。', .12),
    entry('ui_confirm', '界面 · 点击确认', 'UI', 'interface', 'Audio/click_003.ogg', '普通按钮成功点击。'),
    entry('ui_back', '界面 · 返回', 'UI', 'interface', 'Audio/back_001.ogg', '返回上一级菜单。'),
    entry('ui_open', '界面 · 面板打开', 'UI', 'interface', 'Audio/open_001.ogg', '背包、地图等面板打开。'),
    entry('ui_close', '界面 · 面板关闭', 'UI', 'interface', 'Audio/close_001.ogg', '关闭面板。'),
    entry('ui_toggle', '界面 · 开关', 'UI', 'interface', 'Audio/toggle_001.ogg', '设置项开关；拖动滑杆不逐帧发声。', .1),
    entry('ui_error', '界面 · 操作无效', 'UI', 'interface', 'Audio/error_003.ogg', '资源不足或当前操作不可用；只响应主动操作。', .6, lowpass=3500),
    entry('ui_scroll', '界面 · 列表滚动', 'UI', 'interface', 'Audio/scroll_001.ogg', '低电平，可默认关闭；限速。', .12),
    entry('interact_focus', '互动 · 可交互目标', 'Interaction', 'interface', 'Audio/tick_001.ogg', '进入可交互范围时一次；不要跟随每帧瞄准重复。', .8),
    entry('interact_start', '互动 · 开始', 'Interaction', 'interface', 'Audio/click_001.ogg', '开始长按互动；进度条不逐秒响。', .3),
    entry('interact_complete', '互动 · 完成', 'Interaction', 'interface', 'Audio/confirmation_001.ogg', '互动成功，和取消音区别。', .5),
    entry('interact_cancel', '互动 · 中断', 'Interaction', 'interface', 'Audio/back_002.ogg', '玩家取消或离开范围。', .5),
    entry('crate_unlock', '支援箱 · 解锁锁扣', 'Foley', 'rpg', 'Audio/metalLatch.ogg', '锁解除瞬间；按真实动画接触帧播放。', .5, True),
    entry('crate_open', '支援箱 · 开盖', 'Foley', 'rpg', 'Audio/creak1.ogg', '箱盖转轴近似素材，需随箱体材质复核。', .5, True),
    entry('loot_weapon', '拾取 · 武器和弹药', 'Foley', 'rpg', 'Audio/metalClick.ogg', '拾取确认的金属机构近似；不是换弹整段录音。', .2, True),
    entry('loot_resource', '拾取 · 资源', 'Foley', 'rpg', 'Audio/handleCoins.ogg|Audio/handleCoins2.ogg', '小物件收纳；连续拾取合并，避免每单位一声。', .2, True),
    entry('equip_armor', '装备 · 护甲与弹挂', 'Foley', 'rpg', 'Audio/clothBelt.ogg|Audio/clothBelt2.ogg', '织物、带扣拟音。', .3, True),
    entry('use_medkit', '消耗品 · 包扎', 'Foley', 'rpg', 'Audio/cloth1.ogg|Audio/cloth2.ogg', '布料拟音，作为包扎占位；按实际使用时刻触发。', .5, True),
    entry('door_open', '场景 · 开门', 'Foley', 'rpg', 'Audio/doorOpen_1.ogg|Audio/doorOpen_2.ogg', '按门轴动作触发，随机不连续重复。', .5, True),
    entry('door_close', '场景 · 关门', 'Foley', 'rpg', 'Audio/doorClose_1.ogg|Audio/doorClose_2.ogg', '附近可听的世界事件。', .5, True),
    entry('upgrade_complete', '发育 · 升级完成', 'Notification', 'digital', 'Audio/powerUp7.ogg', '压低高频的短升级提示；只给本地玩家。', 1, lowpass=2800),
    entry('navigation_ping', '导航 · 标记目标', 'Notification', 'interface', 'Audio/pluck_001.ogg', '主动导航标记，避免地图每次刷新都播。', .5, lowpass=3500),
    entry('objective_available', '目标 · 新目标开启', 'Notification', 'interface', 'Audio/question_001.ogg', '新支援箱或任务可用；同时出现合并一次。', 3, lowpass=3500),
    entry('koth_begin', 'KOTH · 阶段开始', 'Objective', 'digital', 'Audio/lowThreeTone.ogg', '阶段状态真正变化时一次，随后切换 BGM。', 4, lowpass=3200),
    entry('koth_captured', 'KOTH · 我方占领', 'Objective', 'interface', 'Audio/confirmation_002.ogg', '归属变为我方时一次；占领进度不连续鸣响。', 2, lowpass=4000),
    entry('koth_lost', 'KOTH · 据点失守', 'Objective', 'digital', 'Audio/lowDown.ogg', '失去控制权时一次，配合视觉颜色变化。', 2, lowpass=3200),
    entry('koth_contested', 'KOTH · 进入争夺', 'Objective', 'digital', 'Audio/twoTone1.ogg', '仅首次进入争夺状态；不要按占点计分 tick 播。', 5, lowpass=2800),
    entry('koth_countdown', 'KOTH · 最后倒计时', 'Objective', 'digital', 'Audio/tone1.ogg', '仅最后 3 秒；不能整局每秒响。', .8, lowpass=2600),
    entry('low_health', '状态 · 低血量', 'Notification', 'interface', 'Audio/question_003.ogg', '跨过低血量阈值一次；恢复后才重新武装，不循环警报。', 10, lowpass=3000),
    entry('revive_start', '复活 · 节点启动', 'Notification', 'interface', 'Audio/switch_003.ogg', '启动复活无线电节点的按钮反馈。', 1, lowpass=3500),
    entry('revive_complete', '复活 · 队友归来', 'Notification', 'interface', 'Audio/confirmation_004.ogg', '复活成功，发送给相关队友。', 3, lowpass=4000),
    entry('boss_unlock', 'Boss 区 · 解封', 'Objective', 'digital', 'Audio/threeTone2.ogg', '计时结束解封时一次；避免持续警笛。', 10, lowpass=2800),
    entry('round_win', '结算 · 胜利', 'Result', 'digital', 'Audio/highUp.ogg', '短上行提示，不使用长庆祝旋律。', 5, lowpass=3500),
    entry('round_loss', '结算 · 失败', 'Result', 'interface', 'Audio/error_008.ogg', '短收束提示；结算界面出现时一次。', 5, lowpass=3000),
    *[entry('step_' + surface, '脚步 · ' + label, 'Footsteps', 'impact', '|'.join(f'Audio/footstep_{surface}_{i:03}.ogg' for i in range(3)), '三种采样随机且不连续重复；由落脚触发，保留定位信息。', .1, True) for surface, label in [('grass', '草地'), ('concrete', '硬质步道'), ('wood', '木地板')]],
    entry('landing', '动作 · 落地', 'Foley', 'impact', 'Audio/impactSoft_heavy_000.ogg', '软质撞击作落地占位，按落地速度缩放增益。', .3, True),
    *[entry('hit_' + key, '命中 · ' + label, 'Impacts', 'impact', '|'.join(f'Audio/{stem}_{i:03}.ogg' for i in range(3)), '材质撞击近似音；按命中事件播放并限制同帧数量。', .06, True) for key, label, stem in [('body', '身体', 'impactPunch_medium'), ('metal', '金属', 'impactMetal_light'), ('wood', '木材', 'impactWood_light'), ('hard', '硬质表面', 'impactGeneric_light')]],
]


def sha(data):
    return hashlib.sha256(data).hexdigest()


def run(args, data=None):
    p = subprocess.run(['ffmpeg', '-hide_banner', '-loglevel', 'error', *args], input=data, capture_output=True)
    if p.returncode:
        raise RuntimeError(p.stderr.decode('utf-8', 'replace'))
    return p.stdout


def db(value):
    return 20 * math.log10(max(float(value), 1e-12))


def decode(data, channels, lowpass):
    raw = run(['-i', 'pipe:0', '-vn', '-ac', str(channels), '-ar', str(RATE), '-af',
               f'highpass=f=65,lowpass=f={lowpass}', '-f', 'f32le', 'pipe:1'], data)
    return np.frombuffer(raw, '<f4').reshape(-1, channels).copy()


def pcm_args(channels):
    return ['-f', 'f32le', '-ar', str(RATE), '-ac', str(channels), '-i', 'pipe:0']


def loudness(x):
    p = subprocess.run(['ffmpeg', '-hide_banner', *pcm_args(x.shape[1]), '-af',
                        'loudnorm=I=-30:TP=-6:LRA=11:print_format=json', '-f', 'null', '-'],
                       input=x.astype('<f4').tobytes(), capture_output=True)
    if p.returncode:
        raise RuntimeError(p.stderr.decode('utf-8', 'replace'))
    s = p.stderr.decode('utf-8')
    return json.loads(s[s.rfind('{'):s.rfind('}') + 1])


def true_peak(x):
    raw = run([*pcm_args(x.shape[1]), '-ar', str(RATE * 4), '-f', 'f32le', 'pipe:1'], x.astype('<f4').tobytes())
    return db(np.max(np.abs(np.frombuffer(raw, '<f4'))))


def trim(x):
    env = np.max(np.abs(x), axis=1)
    indices = np.flatnonzero(env > max(np.max(env) * .001, 1e-6))
    if not len(indices):
        raise ValueError('Silent source')
    first, last = max(0, int(indices[0]) - 240), min(len(x), int(indices[-1]) + 960)
    return x[first:last].copy(), first / RATE


def make_loop(x, seconds):
    n = min(int(seconds * RATE), len(x) // 4)
    t = np.linspace(0, 1, n, endpoint=False, dtype=np.float32)[:, None]
    # Start at the end of the head overlap; the final sample then precedes the first.
    # Linear overlap avoids the +3 dB correlated-signal bump of an equal-power seam.
    return np.concatenate([x[n:-n], x[-n:] * (1 - t) + x[:n] * t])


def write_wav(path, x):
    pcm = np.round(x * 32767).astype('<i2')
    with wave.open(str(path), 'wb') as w:
        w.setnchannels(x.shape[1]); w.setsampwidth(2); w.setframerate(RATE); w.writeframes(pcm.tobytes())


def meta(path, long_clip=False):
    target = Path(str(path) + '.meta')
    if target.exists():
        return
    guid = uuid.uuid5(uuid.NAMESPACE_URL, 'kocp/' + path.relative_to(ROOT).as_posix()).hex
    if path.is_dir():
        text = f'fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    elif path.suffix in ('.ogg', '.wav'):
        text = f'''fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {2 if long_clip else 0}
    sampleRateSetting: 2
    sampleRateOverride: 48000
    compressionFormat: {1 if long_clip else 0}
    quality: {0.75 if long_clip else 1}
    conversionMode: 0
    preloadAudioData: {0 if long_clip else 1}
  platformSettingOverrides: {{}}
  forceToMono: {0 if long_clip else 1}
  normalize: 0
  loadInBackground: {1 if long_clip else 0}
  ambisonic: 0
  3D: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'''
    else:
        text = f'fileFormatVersion: 2\nguid: {guid}\nTextScriptImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    target.write_text(text, 'utf-8')


def main():
    manifest = json.loads((HERE / 'Sources/manifest.json').read_text('utf-8'))
    sources = {x['id']: x for x in manifest['sources']}
    for s in sources.values():
        assert sha((HERE / 'Sources' / s['id'] / s['filename']).read_bytes()) == s['sha256']
    events, metrics = [], []
    for spec in SPECS:
        source = sources[spec['source']]
        archive = HERE / 'Sources' / source['id'] / source['filename']
        group_path = OUT / spec['group']
        group_path.mkdir(parents=True, exist_ok=True)
        long_clip = spec['targetLufs'] is not None
        channels = 2 if spec['loop'] else 1
        event = {k: v for k, v in spec.items() if k not in ('members', 'targetLufs')}
        event.update(clips=[], maxVoices=1 if spec['group'] in ('Music', 'Ambience', 'UI', 'Objective', 'Notification', 'Result', 'Support') else 3,
                     recommendedGainDb=0, sourcePage=source['page'], license='CC0-1.0',
                     status='collected_and_prepared_not_runtime_wired')
        for variant, member in enumerate(spec['members'], 1):
            if member == '@':
                data = archive.read_bytes()
                original = source['filename']
            else:
                with zipfile.ZipFile(archive) as z:
                    data = z.read(member)
                original = member
            x = decode(data, channels, spec['lowpassHz'])
            if spec['id'] == 'music_roam':
                start = 0  # Publisher provides a loop; retain the musical grid.
            else:
                x, start = trim(x)
            if spec['loop']:
                x = make_loop(x, spec['seamCrossfadeSeconds'])
            else:
                attack, release = min(144, len(x) // 8), min(960, len(x) // 8)
                x[:attack] *= np.linspace(0, 1, attack)[:, None]
                x[-release:] *= np.linspace(1, 0, release)[:, None]
            if long_clip:
                before = loudness(x)
                gain_db = min(spec['targetLufs'] - float(before['input_i']), -16.5 - float(before['input_tp']))
                ceiling = -16
            else:
                group = spec['group']
                target = -32 if group == 'UI' else -27
                ceiling = -20 if group == 'UI' else (-14 if group in ('Footsteps', 'Impacts') else -16)
                env = np.max(np.abs(x), axis=1)
                active = x[env > np.max(env) * .05]
                rms = np.sqrt(np.mean(active.astype(np.float64) ** 2))
                gain_db = min(target - db(rms), ceiling - .5 - true_peak(x))
            x *= 10 ** (gain_db / 20)
            assert np.max(np.abs(x)) < 1
            filename = f"{spec['id']}_{variant:02}." + ('ogg' if long_clip else 'wav')
            path = group_path / filename
            if long_clip:
                run([*pcm_args(channels), '-c:a', 'libvorbis', '-q:a', '5', '-map_metadata', '-1', '-y', str(path)], x.astype('<f4').tobytes())
            else:
                write_wav(path, x)
            # Measure the delivered encoded file, without applying filters again.
            raw = run(['-i', str(path), '-ac', str(channels), '-ar', str(RATE), '-f', 'f32le', 'pipe:1'])
            final = np.frombuffer(raw, '<f4').reshape(-1, channels)
            tp = true_peak(final)
            assert tp <= ceiling + .3, (filename, tp, ceiling)
            measured_lufs = float(loudness(final)['input_i']) if long_clip else None
            metric = dict(id=spec['id'], variant=variant, path=path.relative_to(ROOT).as_posix(),
                          sourceId=source['id'], sourceMember=original, sourceMemberSha256=sha(data),
                          sourceTrimStartSeconds=round(start, 6), seconds=round(len(final) / RATE, 6),
                          channels=channels, sampleRate=RATE, truePeakDbTP=round(tp, 2),
                          integratedLufs=measured_lufs, targetLufs=spec['targetLufs'], appliedGainDb=round(gain_db, 2),
                          loop=spec['loop'], seamDeltaDbFS=round(db(np.max(np.abs(final[-1] - final[0]))), 2) if spec['loop'] else None,
                          peakCeilingDbTP=ceiling, bytes=path.stat().st_size, sha256=sha(path.read_bytes()))
            metrics.append(metric)
            event['clips'].append(metric['path'])
            meta(path, long_clip)
        events.append(event)
        print(spec['id'], len(event['clips']), 'prepared', flush=True)
    catalog = dict(version=1, status='asset_collection_not_runtime_integration', sampleRate=RATE,
                   musicTransitionSeconds=3, combatMusicDuckDb=-6, noticeMusicDuckDb=-3,
                   phaseMusic={'menu': 'music_menu', 'roam': 'music_roam', 'koth': 'music_koth'},
                   optionalMusic={'koth': 'music_koth_alt'}, events=events)
    (OUT / 'AudioCatalog.json').write_text(json.dumps(catalog, ensure_ascii=False, indent=2) + '\n', 'utf-8')
    (OUT / 'Sources.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', 'utf-8')
    (OUT / 'PreparationReport.json').write_text(json.dumps(dict(events=len(events), clips=len(metrics), files=metrics), ensure_ascii=False, indent=2) + '\n', 'utf-8')
    with (HERE / 'ClipMetrics.csv').open('w', newline='', encoding='utf-8-sig') as f:
        w = csv.DictWriter(f, fieldnames=metrics[0].keys()); w.writeheader(); w.writerows(metrics)
    with (HERE / 'EventMap.csv').open('w', newline='', encoding='utf-8-sig') as f:
        fields = ['id', 'label', 'group', 'clips', 'note', 'cooldownSeconds', 'maxVoices', 'spatial', 'loop', 'sourcePage']
        w = csv.DictWriter(f, fieldnames=fields); w.writeheader()
        w.writerows({k: '|'.join(e[k]) if k == 'clips' else e[k] for k in fields} for e in events)
    credit = ['KOCP gameplay audio / collected 2026-11-28', '', 'All downloaded audio sources in this collection are labeled CC0-1.0 by their publishers.',
              'https://creativecommons.org/publicdomain/zero/1.0/', '', 'Edits: trim, high/low-pass EQ, static gain, short fades, loop head/tail overlap, format conversion.',
              'These are curated source recordings, not recordings of the exact in-game objects.', '']
    for s in sources.values():
        credit.extend([f"{s['title']} — {s['author']}", s['page'], f"CC0-1.0; source SHA256 {s['sha256']}", ''])
    (OUT / 'CREDITS.txt').write_text('\n'.join(credit), 'utf-8')
    (OUT / 'CC0-1.0.txt').write_bytes((ROOT / 'Assets/Audio/Weapons/CC0-1.0.txt').read_bytes())
    for p in [OUT, *OUT.rglob('*')]:
        if p.suffix != '.meta':
            meta(p, p.suffix == '.ogg')
    build_review(catalog, metrics)
    print(json.dumps(dict(events=len(events), clips=len(metrics), megabytes=round(sum(m['bytes'] for m in metrics) / 1e6, 2))))


def build_review(catalog, metrics):
    template = (HERE / 'review.template.html').read_text('utf-8')
    payload = json.dumps({'catalog': catalog, 'metrics': metrics}, ensure_ascii=False).replace('</', '<\\/')
    (HERE / 'review.html').write_text(template.replace('/*__DATA__*/', payload), 'utf-8')


if __name__ == '__main__':
    main()
