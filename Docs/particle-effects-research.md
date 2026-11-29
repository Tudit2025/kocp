# ArmoredWalk 粒子特效包调研

调研日期：2026-11-29。结论：有合用的现成包。免费原型优先试 **Simple FX + Cartoon FX Remaster Free**；如果只购买一个覆盖战斗与交互的主包，优先评估 **Polygon Arsenal**。**Synty POLYGON - Particle FX Pack** 是价格较低的当前促销备选。最终风格应采用短促、克制的低多边形效果，保留黄昏公园和战术射击的辨识度。

本次完成策划、项目代码与作者/官方商店资料核对，未购买、下载或导入资源包，未做 Unity 运行或性能测试。下文“适合”是选型判断；“支持”指作者声明，不代表已在本项目验收。

## 1. 策划与项目依据

- 主依据：[完整战斗系统策划案 v0.2](</C:/Users/11447/Desktop/wkp/ArmoredWalk_完整战斗系统策划案_v0.2.docx>)，文内日期 2026-11-23。核对了对局规则、烟幕与空中功能、特殊投射物、护甲及界面美术部分。
- 项目依据：[枪械策划摘录](ArmoredWalk-gunplay-v0.2.md)、[武器进入游戏规范](weapon-game-integration-standard.md)、[地图物件规范](map-prop-production-standard.md)和[材质清单](materials-plan.md)。
- 环境：[ProjectVersion.txt](../ProjectSettings/ProjectVersion.txt) 为 **6000.3.29f1**；[manifest.json](../Packages/manifest.json) 的 URP 为 **17.3.0**，当前没有声明 Visual Effect Graph 依赖。
- 美术：约 75° 俯视，黄昏公园、便装与战术装备；现有模型为低多边形，表面采用像素材质。模型表面的像素密度规范不能直接当作粒子贴图的统一分辨率要求。
- 规模：每局 16～24 人。需要检查连续交火时烟尘的透明叠加、灯光数量和角色轮廓可读性，不能仅凭单个效果的演示判断。

### 必要效果与优先级

下表是依据玩法推导的制作清单，不代表策划已经指定这些视觉样式。

| 优先级 | 需求 | 对资源包的要求 |
| --- | --- | --- |
| P0：现有枪械 | 枪口火光、短枪烟、曳光 | 在俯视角看得见；短持续时间；自动枪连续射击时不遮住目标；保留现有曳光也可 |
| P0：现有受击 | 身体受击、护甲火星、破甲强调 | 生命/护甲/破甲有不同反馈；血量和表现强度可调；不默认采用夸张血浆 |
| P0：场景受击 | 泥土、草地、混凝土、木材、金属 | 不同碎屑与火花；表面法线对齐；弹孔贴花属于额外能力 |
| P1：特殊武器 | 手雷/榴弹/火箭爆炸、火箭尾烟 | 区分直击、爆炸、地面扬尘；包内投射物演示不接管伤害逻辑 |
| P1：烟幕 | 扩散、维持、消散 | 要能调半径和时长；视觉烟雾之外仍需定义遮挡、标记和 AA 候选规则 |
| P1：空中支援 | 落点预告、补给落地扬尘、扫描波、诱饵信标 | 低矮地面提示优先；不得用扫描粒子直接揭示隐藏敌人 |
| P1：阶段与交互 | 安全区边界、Boss 激活、计分区、医疗/拾取提示 | 清晰的区域轮廓与短反馈；这些机制的边界和状态需要项目自己驱动 |
| P2：装饰与待定项 | 环境尘埃、小飞虫、隐秘/职业技能效果 | 环境层低存在感；职业技能、隐身可见性与战争迷雾未定，不据此购买大型魔法包 |

两条必须遵循的策划语义：

1. **终局区域允许多队同时按人数得分。** 敌人进入不会暂停本队计分，因此区域特效不应表达“单队占有/争夺暂停”。可以使用中性边界加本队贡献提示。
2. **死亡后是后备队员空降补员。** 首选落点标记、落地尘土等表现；不能仅因资源包有传送门，就把补员改成魔法复活。队友扶起、短时落地保护仍是可选设计。

## 2. 候选包比较

价格为调研时官方页面显示的美元税前价格，促销和地区显示可能变化；不采用第三方转载价。数量按作者口径，换色预制体不等于独立效果数量。

| 候选与官方链接 | 页面价格 | 可用于本项目的内容 | 兼容性依据与接入判断 | 建议 |
| --- | --- | --- | --- | --- |
| [Polygon Arsenal — Archanor VFX](https://assetstore.unity.com/packages/vfx/particles/polygon-arsenal-109286?locale=zh-CN) | **$40** | 枪口、导弹、爆炸、表面受击、血液、烟尘、治疗、掉落和区域等；250+ 独立效果、1383 个预制体 | 官方列出 Unity 6000.0.23f1 的 URP 支持；附 URP 升级包。接入成本中等，需控制发光和裁剪魔法元素 | **付费综合首选**；一套覆盖多种战斗与交互需求 |
| [POLYGON - Particle FX Pack — Synty](https://assetstore.unity.com/packages/vfx/particles/polygon-particle-fx-pack-art-by-synty-168372) | **$24.99 促销 / $49.99 标价** | 低多边形武器、受击、爆炸、烟雾、尘土、拾取等；作者标注 120+ 效果 | 作者官网声明 Unity 2022.3+、URP；未找到针对本项目 6000.3/17.3 的独立验证。接入成本中等 | **促销备选**；偏重环境与基础战斗的统一风格 |
| [Simple FX - Cartoon Particles — Synty](https://assetstore.unity.com/packages/vfx/particles/simple-fx-cartoon-particles-67834) | **免费** | 血液、泥土、灰尘、带碎石的爆炸、火、烟、蒸汽、水花 | 官方说明支持 URP；当前版本基于 Unity 2021.3.17。接入成本低至中，需检查材质转换 | **免费起步首选**；公布清单未列完整枪口、弹道和战术提示 |
| [Cartoon FX Remaster Free — Jean Moreno](https://assetstore.unity.com/packages/vfx/particles/cartoon-fx-remaster-free-109565) | **免费** | 四套付费包中选取的风格化粒子样本 | 作者补充说明明确提及 Unity 6 与 URP，支持 3D。接入成本低至中，需调整自定义材质与附带反馈 | **免费对照样本**；用实际样本检查爆炸/命中风格，不视为完整武器库 |
| [Cartoon FX Remaster — Jean Moreno](https://assetstore.unity.com/packages/vfx/particles/cartoon-fx-remaster-4010) | **$30** | 50+ 独立通用效果及变体，重点是爆炸、烟、火、水和电等 | 作者声明 Unity 6 + URP，提供调色、缩放和速度编辑工具 | **第二阶段再考虑**；通用反馈方便，但枪械专项覆盖不如 Arsenal 清单明确 |
| [Epic Toon FX — Archanor VFX](https://assetstore.unity.com/packages/vfx/particles/epic-toon-fx-57772) | **$40** | 枪口、爆炸、烟雾、命中、治疗、掉落、区域等；390 个独立效果、1323 个预制体 | 官方列 Unity 6000.0.11f1 + URP，使用 Shuriken，附 URP 升级包；作者注明无需 Bloom | **偏卡通风格的替代品**；与 Arsenal 大量重叠，先选一套 |
| [Particle Pack — Kenney](https://kenney.nl/assets/particle-pack) | **免费，CC0** | 80 张、512×512 的粒子图形素材，可供自建火花、烟点和标记 | 素材是 2D 图形，不是已经设置好的 Unity 粒子预制体；需要自建材质和发射器 | **零采购成本补充**；适合简单效果，不是完整包的直接替代 |

补充来源：[Synty 付费包官网内容与更新记录](https://syntystore.com/products/polygon-particle-fx-pack)、[Simple FX 官方商店完整说明](https://assetstore-fallback.unity.com/packages/vfx/particles/simple-fx-cartoon-particles-67834?locale=ja-JP)、[Cartoon FX 作者介绍及在线演示](https://www.jeanmoreno.com/unity/cartoonfx/)、[Arsenal 作者技术说明](https://discussions.unity.com/t/released-polygon-arsenal/814008)。

### 维护状态与采购信息

| 包 | 查询到的版本 / 更新日期 | 备注 |
| --- | --- | --- |
| Polygon Arsenal | 2.07 / 2025-05-15 | 商品页面兼容表包含 Unity 6，原始制作版本较老不等于只支持老版本 |
| Synty POLYGON Particle FX | 1.4.1 / 2026-08-18（英文商品页） | 官网记录 1.4.0 转用 Shader Graph，1.4.1 修复 Shader 警告；商品选择器标注 Restricted Single Entity |
| Simple FX | 1.2.0 / 2023-09-24 | 基础免费包，当前管线仍需实际导入检查 |
| Cartoon FX Remaster / Free | R 1.5.1 / 2025-12-18 | 补充兼容说明包含 Unity 6，不能只看表格中的 2021.3 |
| Epic Toon FX | 1.82 / 2024-07-22 | 同为综合库，不建议与 Arsenal 同时首购 |

Unity 商店包按各自商品列出的许可取得；Kenney 页面明确标注 CC0。Synty 官网与 Unity 商店属于不同购买渠道，本表报价采用 Unity 商店，不把官网席位说明混用于商店商品。此处仅记录页面信息。

### 未列为首选的枪械写实包

[PRO Effects: FPS Muzzle flashes & Impacts](https://assetstore.unity.com/packages/vfx/particles/pro-effects-fps-muzzle-flashes-impacts-169018) 页面价 **$29.99**，覆盖枪口、15 类表面受击及烟幕/手雷等，功能很贴近射击玩法。但作者说明以 FPS 为主，使用 4K 效果图和 2K 弹孔图集，演示场景依赖 Post Processing Stack v2；本次未确认 Unity 6.3 + URP 17.3 的明确支持。当前项目优先级低于上述风格化包。以后若希望强化写实弹孔与枪烟，可单独验证。下载体积或贴图分辨率本身不等于实测运行开销。

## 3. 选择方案

### 方案 A：先做免费效果样板，推荐作为下一步

用 Simple FX 的烟、尘、碎石和身体受击素材搭建基础反馈；用 Cartoon FX Remaster Free 的实际样本作风格对照；保留现有曳光，枪口采用选定样本或少量自制粒子。免费样本不保证覆盖每一种需求。

样板先选枪口、身体受击、护甲受击、泥土命中、硬面命中、爆炸、持续烟幕和落地扬尘八类，在现有游戏镜头与黄昏场景里比较。缺口优先由简单自制补足，再决定是否采购主包。

### 方案 B：购买一个主库，优先 Polygon Arsenal

选择依据是枪口、特殊投射物、受击以及互动区域覆盖较完整，低多边形定位也接近现有模型。先筛选普通武器与环境效果，压低发光、缩短残留；不直接沿用默认的大面积魔法光圈。1383 个预制体中包含大量变体，不能按数量估算本项目实际可用率。

如果主要希望以当前促销价补齐低多边形基础效果，可以先比较 Synty POLYGON Particle FX。两者都应以同场景样板决定，当前尚没有实拍证据证明哪套在本项目中更协调。

Cartoon FX 付费版、Epic Toon FX 暂不与主包叠加购买；只有在主包缺少具体效果，或最终明确选择更卡通的表现时再补充。

## 4. 现有代码的接入位置与缺口

当前 [WeaponEffects.cs](../Assets/Code/WeaponGameplay/WeaponEffects.cs) 只有枪声、48 条可复用 LineRenderer 曳光和短时枪口点光，没有完整的命中/爆炸粒子库。

| 接入点 | 可以怎样使用 | 需要补充或保留的约束 |
| --- | --- | --- |
| `GameWeaponController.ShotFired` | 每次成功开火触发枪口与枪烟 | 霰弹整发一次，不能按弹丸数量重复播放枪口爆发 |
| `GunplayResolved` / `LastShot.Pellets` | 逐弹丸读取结果和视觉终点，播放命中反馈 | 普通枪械由 AA 结果确定命中，资源包的射线/碰撞脚本不能重做角色命中判定 |
| `DamageableTarget` / `TargetHit` | 区分生命损伤、护甲损伤、破甲与死亡 | 已有 `HealthDamage`、`ArmorDamage`、`ArmorBroken`、`Killed`；表现等级和同帧合并策略仍需配置 |
| 环境命中 | 按木、土、金属、混凝土选择碎屑与贴花 | 当前弹丸结果没有保存环境 Collider、表面法线和材质类别；控制器的环境查询目前只保存终点，需扩展反馈数据 |
| 火箭、榴弹、手雷 | 飞行事件驱动尾烟，权威爆炸事件驱动粒子 | 这些实体投射物系统尚未接入，购买效果不等于获得符合策划的武器系统 |
| 烟幕、扫描、落点和计分区 | 由道具/阶段状态驱动效果开始、持续和结束 | 独立维护范围、持续时间、信息可见性和结算；区域视觉不能反向决定玩法 |

优先选现有 Particle System 预制体，当前阶段没有为这些基础效果引入 VFX Graph 的必要。这个判断基于项目依赖和接入简便性，不代表 VFX Graph 不支持当前 URP。

第三方原包与项目调参后的特效变体应分别归档；特效可有专用透明材质，但不能为接入而替换武器、角色和地图原有的共享像素材质。具体目录与特效材质规范在实际接入时制定。

## 5. 导入后的验收重点

- **实际版本**：在 6000.3.29f1 / URP 17.3 下检查导入、Shader 编译、透明排序、打包运行和回收再播放。作者的“Unity 6 支持”不能替代本项目验证。
- **深度纹理**：Arsenal 作者明确说明 Soft Particles 需要 Depth Texture。项目默认引用的 `PC_RPAsset` 已开启深度纹理，`Mobile_RPAsset` 关闭；若使用移动质量档，要选择开启深度纹理或关闭材质软粒子的适配方式并实测成本。
- **俯视轮廓**：主测 75°，辅助检查 60°/90°。枪口不能只在侧视好看，地面圈不能被草地/坡面遮没；烟幕顶面应有稳定体积感，不能轻易从上方看穿。
- **色彩与遮挡**：在草地、深色道路、浅色地面和阴影处检查；缩小火花、降低持续辉光，保证四部位角色轮廓和目标提示可读。主动关闭不需要的漫画文字、全局相机震动和多余灯光。
- **并发性能**：构造 24 个角色连续射击、霰弹多命中和多个烟幕/爆炸同时存在的压力场景；记录目标机器上的 CPU/GPU 帧时间、透明叠加、活跃粒子和灯光数量。目前没有基准数据，不承诺帧率。
- **生命周期**：使用池化复用，验证拖尾、子发射器和延迟发射在回收时清干净；限制高频命中装饰数量，关键烟幕和范围预警保持可读。
- **规则一致**：烟幕视觉、实际有效范围与持续时间一致；区域特效支持多队同时得分；扫描和诱饵不绕过可见性及伤害规则。

本次只新增调研文档。后续最有价值的验证是上述八类小样的同场景比较，而不是继续扩大候选包数量。
