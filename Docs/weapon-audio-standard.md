# 枪声音频制作与接入规范

本规范适用于当前 12 件枪械的射击声音。运行入口为 `Assets/Scenes/WeaponInteractionDemo.unity` 与 `Assets/Scenes/WeaponsGameplay.unity`。本批只接入枪声，换弹机构、弹壳、命中、脚步及环境音应分别制作，不能拿射击录音代替其他事件。

## 1. 来源和授权

采用 [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library)，作者为 Ben Jaszczak、Brian Nelson、Kevin Heras、Matthew Nanney，资源页标注 CC0。下载来自其[公开镜像](https://github.com/buddingmonkey/FreeFirearmsSFXLibrary)，固定提交 `beb2f4041f3d6740fa0aeaf0e71159bd65a78c1b`。CC0 的使用条件见 [Creative Commons 原文](https://creativecommons.org/publicdomain/zero/1.0/)。

`Tools/WeaponAudio/Sources` 保存作者索引、许可文本、来源页面、原始 WAV 与逐文件 SHA-256；`Assets/Audio/Weapons` 同时保留 `Sources.json` 和 `CC0-1.0.txt`。不要从商业游戏、视频或来源不清的拼包提取枪声，也不要把免费试听当成可再分发授权。

本批为**按类别近似配音**，不宣称每件武器使用了同型号实录。原始录音与映射必须同时保留；后续有同型号素材时替换对应声音组即可。

| 游戏武器 | 声音组 | 原始录音 | 独立单发数 |
| --- | --- | --- | --- |
| MCX / 300ss | Carbine300 | Savage Model 10，.300 AAC Blackout | 2 |
| HK416 / hka、SARB-15 / sbar | Rifle556 | AR-15，5.56×45 | 2 |
| Galil / gali | Rifle762 | AK-47，7.62×39 | 4 |
| MP5 / hks | SMG9 | Carl Gustav M45，9 mm | 3 |
| MP7 / hkt | PDW | PPSh，7.62×25；作为紧凑自动武器的近似音色 | 5 |
| Benelli M4 / bm4 | ShotgunSemi | Benelli Nova，12 gauge | 2 |
| Mossberg 500 / m500 | ShotgunPump | Winchester Model 12，12 gauge | 2 |
| SCAR / bcar、M60 / rambo、SR-25、CROSS | HeavyRifle | Tikka T3，.30-06；按角色调整基础音高和增益 | 2 |

## 2. 文件与电平标准

这些是本项目的数字音频制作基准，不是现实枪声声压标准，也不代表最终混音已经定案。

| 项目 | 当前标准 |
| --- | --- |
| 引擎输入 | WAV、PCM 16 bit、48 kHz、单声道 |
| 原录音 | 保留 96 kHz 双声道原件，不覆盖 |
| 立体声转单声道 | 左右各 0.5，相加后处理，避免等功率下混导致电平上升 |
| 滤波 | 70 Hz 高通，14 kHz 低通，清理低频杂音及过强高频 |
| 单发裁切 | 以瞬态起点定位，保留约 2 ms 前沿；0.5 ms 入端淡入，100 ms 余尾淡出 |
| 时长 | 0.65～1.10 秒，按类别保留适量尾音 |
| 电平匹配 | 前 120 ms 的 RMS 目标 −24 dBFS；峰值余量优先，允许稍低，不强行拉平所有动态 |
| 真峰值 | 4 倍过采样检查，输出不超过 −6 dBTP；制作时使用 −6.2 dBTP 余量 |
| 首尾与失真 | 不削波、结尾回到零，不加无关长静音，不用整段连射录音冒充单发 |
| 变体 | 每组至少 2 个不同实录单发；本批共 22 个。连续两发不选同一个样本 |

短促瞬态不以整段 LUFS 为唯一归一化目标，否则尾音长短会影响增益并使枪口瞬态过大。实际指标记录在 `PreparationReport.json` 和 `Tools/WeaponAudio/ClipMetrics.csv`。处理脚本只使用 FFmpeg 与 NumPy，可重复生成。

Unity 导入采用 PCM、Decompress On Load、预载、48 kHz、单声道；关闭导入器的 Normalize，保留离线处理后的电平。本批音频总量约 1.73 MB，使用 PCM 避免短音效播放时解码开销。相关导入选项见 [Unity Audio Clip 文档](https://docs.unity3d.com/6000.3/Documentation/Manual/class-AudioClip.html)。

## 3. 播放、混音与空间

- `WeaponDefinition.shotAudio` 引用共享 `WeaponAudioProfile`，`shotPitch` / `shotGainDb` 为该型号的轻量音色配置；运行时不修改共享资产。
- `WeaponEffects` 仅响应被接受的 `ShotFired`。自动枪按实际射击节奏逐发播放；一发霰弹只播放一次。空枪、冷却、收枪、奔跑、换弹等拒绝状态不播放枪声。
- 音频随机序列与命中判定分开；样本选择排除上一变体，音高只做 ±1.5% 的小幅随机变化。不得用音频随机数影响命中。
- 全场共用 24 个池化声源，复用空闲声源；满载时回收最接近结束的声源。弹尾停留在开火位置，切枪、收枪和移动不会把旧枪声拖着走。
- 声源使用全 3D、Doppler=0、2 米近距、70 米远距及逐渐归零的自定义衰减。未添加额外混响，保留录音中的短尾；现阶段不模拟声传播延迟或掩体低通。
- 所有枪声进入 `Gunshots.mixer`。声音组基础增益 −3 dB，总线 −3 dB；总线 Compressor 使用阈值 −6 dB、Attack 10 ms、Release 120 ms、无补偿增益。它用于控制叠加动态，不能把有攻击时间的压缩器视为严格的真峰值砖墙限幅器。
- 演示默认枪声音量 85%，顶部滑杆调节，M 静音；仅影响枪声。慢动作改变射击间隔，不把声音直接降到 0.35 倍音高。
- `WeaponAudioFocus` 把唯一有效监听器放在当前观察角色上方 1.4 米，朝向随镜头水平朝向；避免 75° 高空镜头造成近身枪声被错误衰减。0 / 1～4 切换时同步观察对象。

压缩器参数含义见 [Unity Audio Compressor](https://docs.unity3d.com/6000.0/Documentation/Manual/class-AudioCompressor.html)。新增独立场景应在相机配置 `WeaponAudioFocus` 的 Target 与 ViewCamera，并确保只有一个有效 AudioListener。

## 4. 生成与验收

```powershell
python Tools/WeaponAudio/download_sources.py
python Tools/WeaponAudio/prepare_audio.py
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Weapons/build-interaction-demo.ps1 -Stage Temp/MapPropsBroadcastBake -CopyBack
python Tools/WeaponAudio/verify_audio.py
```

原件已在本地时第一步只校验，不访问网络。构建器导入声音、生成 8 个声音组及专用混音器、绑定 12 件定义，并更新两处场景监听器与演示音量控件；重复构建保留声音组和型号已调好的增益、距离及音高。编辑器内部混音器创建接口仅存在于构建工具，游戏运行使用 Unity 正常 AudioMixer。

验收必须覆盖：所有枪械有合法声音引用、22 个 WAV 的格式/峰值/哈希、样本不连续重复、实际射击一次一声、拒绝射击静音、单一监听器及观察对象切换、声源池上限与静音控制。Play Mode 使用 Unity `AudioRenderer` 捕获真实混音，确认非静音、有余量，并输出 `Assets/Audio/Weapons/Preview/RuntimeMix.wav` / `.json`。

试听入口：[枪声审阅页](../Tools/WeaponAudio/review.html)。页内提供各组样本、单发/连发对照和 Unity 场景实际混音。波形与数值检查不能替代目标设备上的最终听感调校；后续调整先改声音组和总线，不破坏原始录音或用硬削波追求更响。

本次验收记录：111 项 Unity 测试通过，其中 7 项为音频验收；22 个单发的最高真峰值 −6.20 dBTP，演示场 100% 枪声音量的实际混音真峰值 −12.02 dBTP。该数值来自当前展示角色与玩家连续射击的约 4 秒捕获，不代表任意密度场景的峰值上限。完整结果见 [Verification.json](../Tools/WeaponAudio/Verification.json)。
