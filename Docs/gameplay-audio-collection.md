# 游戏氛围音乐与互动音效收集

本批对应黄昏公园、打野发育、KOTH 据点争夺，以及支援箱和复活节点。以低存在感铺底为目标：背景音乐不承担警报功能，提示短促、限频，脚步与枪声保留辨识空间。

已交付 **67 个音频文件、48 类事件，约 11.3 MB**：4 首音乐（包含 KOTH 备选）、1 条风鸟环境循环，以及 62 个效果音样本（包括直升机经过声和多变体脚步/命中）。原件来自 10 个来源，另行归档在 Tools 下。

试听入口：[本地试听页](../Tools/GameplayAudio/review.html)。直接用浏览器打开；不需要联网或启动 Unity。可切换阶段、叠加风与鸟鸣，并点选音效。45 秒对照包含菜单 → 打野 → KOTH 的切换，以及现有步枪声音。

交付为**素材收集与离线制备**，尚未向游戏场景、菜单或 KOTH 状态机绑定事件。以下触发、淡化、压低 BGM 和声源数量是接入要求；试听页仅实现其中的阶段淡化、音效限频与简单并发限制。文件检查不能替代耳机、扬声器和实际对战下的听感复核。

## 三个阶段

| 环节 | 文件 / 原作 | 选择依据及处理 | 目标 / 实测响度 |
| --- | --- | --- | --- |
| 主菜单 | `Music/music_menu_01.ogg` / [Forest Ambience](https://opengameart.org/content/forest-ambience)，TinyWorlds | 作者提供的平静林地环境音乐；作为黄昏公园的柔和音乐底层。短接缝交叠，削减高频 | −30 / −35.04 LUFS |
| 打野发育 | `Music/music_roam_01.ogg` / [Exploration Theme](https://opengameart.org/content/exploration-theme)，Cleyton Kauffman | 作者描述为渐进合成器、钢琴氛围；降低电平和高频以减少旋律存在感 | −31 / −33.51 LUFS |
| KOTH | `Music/music_koth_01.ogg` / [Infiltration](https://opengameart.org/content/infiltration)，Adiutorium | 潜入、战斗主题候选，提供紧张背景；不通过大幅提高响度制造紧迫感 | −29 / −32.33 LUFS |
| KOTH 备选 | `Music/music_koth_alt_01.ogg` / [Pressure](https://opengameart.org/content/pressure)，yd | 暗色背景与动作段落备选；与主选二选一，不同时播放 | −30 / −31.47 LUFS |
| 菜单 / 公园环境层 | `Ambience/ambient_park_01.ogg` / [Birds and Wind - Ambient](https://opengameart.org/content/birds-and-wind-ambient-birds-wind-and-synth)，Spring Spring 等 | 风与鸟鸣环境底层；可独立用于菜单，也可低电平叠加音乐 | −35 / −35.03 LUFS |

真峰值余量优先于平均响度目标，因此部分文件的实测 LUFS 更低；没有为了追到目标而压平动态。

以上是根据作者描述、游戏设定和信号处理形成的选材方案，不是已经通过主观试听的终版。所有长音频保留原始来源，可撤销处理。KOTH 两首原曲未标明无缝循环，因此去除首尾静音并交叠首尾；这解决波形突变，**不代表已保证小节、和声或节奏衔接自然**。循环审听时尤其检查该处。主菜单和探索原作标明可循环，仍进行了很短的接缝处理。

主菜单允许“仅风与鸟鸣”模式。局内环境层建议比菜单再低 3–6 dB；打野与 KOTH 的音乐总量接近，用配器与节奏变化区分阶段。默认只保留一条音乐和一条环境层。

## 效果音效与触发

完整逐事件文件对应、来源、变体、冷却和空间属性见 [EventMap.csv](../Tools/GameplayAudio/EventMap.csv)，程序可读版本为 [AudioCatalog.json](../Assets/Audio/Gameplay/AudioCatalog.json)。每个条目都指向实际交付的音频。

| 类别 | 已选事件 | 播放要求 |
| --- | --- | --- |
| 菜单与 UI | 焦点切换、确认、返回、面板打开/关闭、设置开关、无效操作、列表滚动 | 焦点变化才触发；悬停与滚动可关闭；滑杆不逐帧发声 |
| 通用互动 | 可交互目标、开始、完成、中断 | 长按进度保持安静，成功和取消使用不同提示 |
| 支援箱与发育 | 解锁锁扣、箱盖、武器/弹药拾取、资源拾取、护甲装备、包扎、升级 | 物件声按动画接触帧播放；连续资源拾取合并 |
| 导航与状态 | 目标标记、新目标、低血量 | 低血量只在越过阈值时提示一次；恢复后才允许重新触发 |
| KOTH 与 Boss | 阶段开始、占领、失守、进入争夺、最后倒计时、Boss 区解封 | 归属/阶段真正改变才提示；占点计分不发声；倒计时仅最后 3 秒 |
| 复活与支援 | 节点启动、队友复活成功、直升机经过 | 直升机是一次性接近后远离声，不是悬停循环；只随真实支援事件出现 |
| 结算 | 胜利、失败 | 短提示；不接长庆祝段落 |
| 世界动作 | 开门、关门、落地、草地/硬质步道/木地板脚步 | 脚步每材质三变体，不连续重复，保留方向信息 |
| 命中 | 身体、金属、木材、硬质表面 | 每类三变体，按真正命中播放，同一帧限量 |

短音效来自 [Kenney Interface Sounds](https://kenney.nl/assets/interface-sounds)、[RPG Audio](https://kenney.nl/assets/rpg-audio)、[Impact Sounds](https://kenney.nl/assets/impact-sounds) 和 [Digital Audio](https://kenney.nl/assets/digital-audio)。直升机来自 WuxiaScrub 的 [Helicopter SFX](https://opengameart.org/content/helicopter-sfx)。数字提示进行了低通处理，减少明亮、尖锐的电子音存在感。

箱盖、包扎、拾取、落地和命中按类别近似选材，并非对应游戏物件的专门实录。换弹的完整机构序列、碎石与金属脚步、隧道通风、无线电语音和动物鸣叫本次没有另行配制；已有枪声音效继续使用 `Assets/Audio/Weapons`。

## 电平与后续接入要求

- 长音频采用 48 kHz OGG Vorbis；音乐/环境立体声，直升机为单声道。Unity 元数据设为 Streaming、后台加载、关闭预载与 Normalize。
- 短音效采用 48 kHz、单声道 PCM16 WAV，Decompress On Load、预载，关闭 Normalize。UI 活跃段 RMS 目标 −32 dBFS，其他短音效 −27 dBFS，同时受真峰值上限约束；这与长音乐 LUFS 是不同指标。
- 离线真峰值目标：UI 不高于 −20 dBTP；普通互动/通知不高于 −16 dBTP；脚步与命中不高于 −14 dBTP。长音频不高于 −16 dBTP。编码后复测，校验允许 0.3 dB 容差，不硬削波追求响度。
- 电平已经写入文件。开始接入时 `AudioSource.volume=1`、额外增益 0 dB，再统一调整总线；不要重复按表再衰减一次。
- 建议总线：Music、Ambience、UI、WorldSFX、CriticalCue。音乐/环境总线留给玩家独立调整；UI 与关键提示采用 2D，物件、脚步、命中和直升机采用 3D。导入器的 `3D` 字段不等于已配置 AudioSource 的 spatialBlend。
- 阶段切换建议交叉淡化 3 秒，阶段稳定约 2 秒后才切换，防止据点边界抖动频繁重启。KOTH 以比赛阶段或据点激活状态决定，不能由玩家每次进出区域直接重播。
- 交火期间 Music 再压低 6 dB，约 80 ms 下压、1.2 秒恢复；重要目标提示时压低 3 dB、约 0.6 秒恢复。这些动态处理尚未实现，45 秒对照仅示范静态电平关系。
- 一般 UI 同事件最多 1 声源，物件、脚步与命中每事件最多 3 声源；总声源预算由未来音频管理器统筹。多个关键通知排队或合并，不同时叠播。每角色的脚步限频要按角色维护，不能全局冷却导致其他角色脚步消失。
- 位置提示优先级高于装饰反馈。敌方脚步不能因为“低存在感”被错误静音；环境铺底应给其让位。

## 来源、重建和验收

原件与作者页面快照位于 `Tools/GameplayAudio/Sources`，全部下载来源在作者页面标记为 **CC0-1.0**。完整作者、网址、哈希和许可见 [CREDITS.txt](../Assets/Audio/Gameplay/CREDITS.txt)、[Sources.json](../Assets/Audio/Gameplay/Sources.json) 及同目录 `CC0-1.0.txt`。本批保留作者信息，便于后续替换、追溯和自愿署名。

在项目根目录运行，依赖 Python 3、numpy、FFmpeg / FFprobe：

```powershell
python Tools/GameplayAudio/download_sources.py
python Tools/GameplayAudio/prepare_audio.py
python Tools/GameplayAudio/verify_audio.py
```

下载器优先复用并校验已归档原件；文件哈希不符会停止。制备脚本会覆盖本批制备输出，不覆盖原件，也不修改既有枪声、场景或玩法代码。手调前备份制备文件，或者修改 `SPECS` 后重建。

检查结果在 [Verification.json](../Tools/GameplayAudio/Verification.json)，逐文件响度、真峰值、来源成员和处理信息在 [ClipMetrics.csv](../Tools/GameplayAudio/ClipMetrics.csv)。检查涵盖完整解码、采样率/声道、静音/削波、哈希、波形循环边界、导入元数据和离线对照混音。未执行 Unity 场景运行、最终设备听感或节拍衔接验收。

本次 67 个文件检查通过，最高真峰值 −14.69 dBTP；45 秒离线对照最高真峰值 −13.73 dBTP。Edge 无头浏览器已验证 BGM、环境和直升机实际加载并推进播放、停止全部、脚步筛选，以及对照音频播放，见 [BrowserVerification.json](../Tools/GameplayAudio/BrowserVerification.json)。
