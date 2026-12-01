# 武器图片资产批次

12 个可直接放入 Unity 场景的武器 Prefab，按图片名保留稳定 ID。

- [打开审阅页](review.html)：四个角度、共用材质、面数、尺寸来源。
- [制作规范与接入说明](../../Docs/weapon-asset-production-standard.md)。
- [原始制作目录](catalog.json)：采用尺寸、型号不确定性、预算。
- [构建报告](../../Assets/Art/Weapons/BuildReport.json)。
- [独立校验结果](Verification.json)。

在项目根目录重建：

```powershell
powershell -File Tools/Weapons/build.ps1 -CopyBack
python Tools/Weapons/verify_assets.py
```

默认使用 `Temp/WeaponBake` 隔离项目。脚本只回写 `Assets/Art/Weapons`，以及本批新增代码的 `.meta`；不回写现有程序化动画代码。编辑器菜单也可使用 `Tools/KOCP/Weapons/Rebuild Shared Material Weapon Batch`。

所有表面直接引用 `Assets/Art/PixelMaterials` 的既有材质及配套贴图，米制 UV 保持漫射 10 px/m、法线 20 px/m。禁止新增武器材质、贴图、着色器及材质属性覆盖。结构明暗使用倒角、浅浮雕的网格法线，微表面使用已有法线贴图。

用户提供的 `texs_normalized` 仅作造型参考，源 PNG 保留在外部目录，不导入本批资产。外网资料只用于确认外观尺寸。`ReferenceHashes.json` 保存原始参考图片校验值；重建不依赖图片文件，独立校验会读取原文件确认其未变。

尺寸与轮廓以游戏美术使用为目标，单侧照片未提供的形状按参考补全。美术 Prefab 提供数据，游戏控制器负责弹药、事件消费、IK 校准与换弹状态机。

## 游戏接入

打开 `Assets/Scenes/CharacterDemo.unity` 后 Play，可试用全部 12 件武器。WASD 移动，右键瞄准，左键射击，R 换弹，滚轮/Q 切枪，Tab 收枪，E 使用展台；F 补充试用备弹、T 复位靶。F2 进入换装与动作预览，F3 开关淡红描边。所有展示角色均默认着装，裸露皮肤为纯色无光照表现。

- [武器进入游戏规范](../../Docs/weapon-game-integration-standard.md)：组件职责、射击与换弹事件、姿态、状态保留、新武器接入和验收。
- [持枪与场景审阅](game-review.html)。
- [姿态误差报告](../../Assets/Game/Weapons/IntegrationReport.json)、[游戏参数](../../Assets/Game/Weapons/IntegrationCatalog.csv)、[测试结果](GameTestResults.xml)。

```powershell
powershell -ExecutionPolicy Bypass -File Tools/Weapons/build-game.ps1 -CopyBack
```

默认在 `Temp/WeaponGameBake` 构建并测试，通过后回写游戏资产、统一入口场景和当前武器 Prefab/Profile 的校准。此命令委托统一人物构建流程，保留原肤色材质 GUID 并配置纯色 Shader、共享描边效果及着装角色。现有 `WD_*.asset` 的游戏平衡参数在重建时保留。美术重建后再执行此命令更新游戏接入。

## 枪械互动演示场

枪械交互已合入 `Assets/Scenes/CharacterDemo.unity`，开场直接进入 Gunplay 自由试玩。前方是无甲、装甲和局部掩体三类靶；左侧角色可开启真实对射。四名着装展示角色继续自动循环射击、换弹、收枪与再持枪，分别使用 MCX、M500、M60 和 CROSS。弹匣展示位每隔一轮在拆下弹匣后切换备用枪，再切回继续装填；各展示位每三轮展示空仓换弹。

- `1 / 2 / 3 / 4`：切到弹匣、管式、弹链和栓动展示位；`5`：总览。
- `0 / Esc`：自由试玩；`V`：玩家近景/75°俯视；空格：正常速度/0.35 倍慢动作。
- `G`：显示四部位 AA 中心、范围和霰弹采样点；`B`：开关对射压制（会造成真实伤害）；`U`：复位所有角色与靶的生命、护甲、压制，并关闭对射。
- `M`：枪声静音/恢复；顶部滑杆调整枪声音量，默认 85%。现有 12 件武器已接入 8 组、22 个 CC0 单发样本，包含随机变体、3D 衰减和混音动态控制。[试听与来源](../WeaponAudio/review.html) · [音频规范](../../Docs/weapon-audio-standard.md)。
- 当前接入点型 AA、准确度与距离衰减、每发扩散、有效准星后坐、全候选压制、霰弹整发结算及头/躯干护甲。面板显示真实结算数据。鼠标点与有效准星分开显示，停火可观察恢复。
- 自由试玩沿用 WASD、左右键、R、滚轮/Q、Tab、E、F、T；中文面板实时显示弹药、装填阶段、机构状态和命中次数。下方按钮可直接选择全部 12 件武器。
- 自动角色使用现有武器控制器的射击、换弹和切枪接口，命中统计来自实际练习靶。备弹补给只在演示循环之间进行，不修改共享玩法定义。
- 场景复用原武器、公园长椅、树木、广播喇叭和材质库。场景生成器会覆盖该生成场景，手工修改前请另存副本。

[场景预览](interaction-demo.html) · [自动演示测试结果](InteractionDemoTestResults.xml)

```powershell
powershell -ExecutionPolicy Bypass -File Tools/Weapons/build-interaction-demo.ps1 -CopyBack
```

训练场统一为 `CharacterDemo`，F4 切换投掷训练；旧 `WeaponsGameplay`、`WeaponInteractionDemo` 已删除。独立衣柜使用 `AppearanceWardrobe`，公园 `ParkPrototype03` 为默认构建入口。构建器生成总览、自由试玩和四个近景预览，输出 `GunplayCatalog.csv`；测试覆盖角色纯色/描边、换装切换、AA、压制、护甲与霰弹规则、实际对射、四站连续动作、中断换弹、镜头切换及慢动作恢复。原型参数与尚未实现的策划条目见接入规范第 5 节。

脚本还会启动独立的隐藏 Unity 编辑器会话，保存包含实际运行界面的 `GunplayRuntime.png`；`-SkipRuntimePreview` 仅用于无需图形预览的迭代。共享玩家 Prefab 同步增加骨骼受击中心、生命、护甲与压制，保留原 GUID。回写后执行 `python Tools/Weapons/verify_gunplay.py --stage Temp/MapPropsBroadcastBake` 可核验场景引用、12 件武器参数、材质库和运行测试结果；`--stage` 应与构建目录一致。
