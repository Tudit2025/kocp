# 人物外观标准 v1 · 细节修订 4

基于 Prototype02：1.80 m、7.2 头身、986 三角面、22 个骨架节点。只设上半身贴身、下半身、头饰、躯干追加内容四类。原素体、动画骨架和武器玩家 Prefab 作为只读来源；皮肤沿用原有三种共享材质的 GUID，改用纯色着色。

## 四类资源

| 分类 | 实例 | 表现方式 |
| --- | --- | --- |
| 上半身贴身 | 背心、短袖、长袖 | 素体表面分区，补充领口、袖口、衣摆收边、胸袋及长袖门襟；衣身仍贴身 |
| 下半身 | 长裤与低帮鞋、短裤与低帮鞋、工装裤与短靴 | 补充腰头、门襟、裤耳、前后口袋、裤脚；工装侧袋有倒角、袋盖与膝部补强；鞋有鞋底、鞋头、后跟、鞋口及鞋带 |
| 头饰 | 无、棒球帽、头盔 | 相对修订 2 整体等比放大至 1.25 倍，包含帽檐、包边、侧轨和下颌带；仍为 Head 单骨权重 |
| 躯干追加 | 轻型护具、中型护具、重型护具、背包 | 三种护具通过覆盖范围和轮廓区分；背包保持倒角包体、外袋、侧袋、顶盖、提手、完整肩带及调节扣 |

一套上身、一套下身、一套头饰；躯干追加按 Front、Back、Waist 的占用位互斥。皮肤、发色是基础参数。下装主体仍复用素体轮廓，鞋随下装组合；保留已有款式 ID、配色顺序和 v1 存档兼容性。

| 护具 | 稳定 ID | 外观 |
| --- | --- | --- |
| 轻型 | `torso_vest_light` | 窄肩带、薄胸背板、侧连接带，手臂和腹部露出更多 |
| 中型 | `torso_vest` | 保留修订 2 的原背心网格，包括弹匣袋、袋盖、肩带和识别片 |
| 重型 | `torso_vest_heavy` | 加宽壳体、厚胸背板、护领、弧形护肩、侧板及两段腹甲 |

三种护具均占用 Front，同一角色只穿一件；Back 背包可独立组合。衣柜添加另一种护具会替换当前护具，直接提交冲突存档或接口参数则原子拒绝。旧 `torso_vest` 存档继续对应中型。

头饰缩放以各自佩戴边沿中心为基点：帽子 `(0, 1.724, -0.008)`、头盔 `(0, 1.675, -0.008)`，只缩放网格，不改变头骨或人物比例。UV0 同步乘以 1.25，保持原像素密度，不增加面数。

本次修订按原完整着装上限 1,152 三角面，设定 2,304 三角面的整体上限。新增预算用于可见的服装结构，不细分原素体。每个款式的附加面数与最终组合上限写入构建报告。角色外观仍为一个蒙皮 Renderer、最多七个材质组。

修订 3 实测轻型护具 78 面、中型 194 面、重型 212 面，完整着装最大 2,298 面；三种护具共用原战术尼龙材质集合。

## 材质与 UV

- 所有身体和服装表面直接引用 `Assets/Art/PixelMaterials/Materials` 既有 `.mat`，换装不克隆或修改共享材质，不使用 MaterialPropertyBlock，不增加表面贴图。
- 裸露皮肤使用 `KOCP/Character Flat Skin`，只输出原配置肤色的 `_BaseColor`；不采样纹理、法线、光照、阴影或雾。保留深度遮挡与轮廓几何。原漫射/法线引用作为库内来源保留，但不参与皮肤着色；材质库重建也会保持此规则。
- `CharacterOutline` 提供每角色开关；默认关闭。启用时，URP 通过复用场景深度的 R8 遮罩及一次全屏边缘绘制生成 2 px 淡红外轮廓，不描绘衣物子网格接缝，不透过完全遮挡的墙体显示角色。全部关闭时不提交描边 Pass。
- 描边复用一个库内效果材质 `Assets/Art/PixelMaterials/Effects/M_CharacterOutline.mat`，不为每个角色或每种服装建材质。该材质属于屏幕效果，不适用表面米制贴图规则。新增两个 Shader：纯色皮肤和轮廓效果；衣物继续使用原 URP Lit 材质。
- 肤色、毛发、棉布、格纹、牛仔、战术尼龙、皮革和橡胶均复用现有库；同一件物品只暴露其允许的材质集合。首版上衣整体一种面料，下装主体与鞋袜分别一种面料，追加件各一种面料。
- 静止姿态下生成米制 UV0，每个三角形的 UV 边长等于模型边长；维持材质 Tiling 0.3125、漫射 10 px/m、法线 20 px/m。袖子纹理按手臂方向投影。
- 这是适用于低分辨率平铺材质的逐面米制投影。共面表面连续，转折面可能存在接缝；不承诺格纹跨所有曲面无缝。新图案需按实际镜头审阅。
- 原始身体位置、骨权重和三角面数量保持不变，派生网格重建 UV 和材质分区；不调用仅适用于静态模型的 UV 替换菜单。
- 贴身收边、裤袋和织带在构建时投影到原素体表面，以三角形重心坐标转移蒙皮权重并归一化至最多三骨；运行时直接使用生成网格。
- `AppearanceItem.footwearMesh` 为鞋部细节网格，随下装原有鞋袜材质着色；与原鞋面合并到同一材质组。多个下装共享低帮鞋细节网格，短靴使用自己的鞋筒细节。
- 预览 PNG 仅作验收，不作为模型贴图。未来确需新材质，必须按 [像素材质库规范](../Tools/PixelMaterials/README.md) 和 [材质清单](materials-plan.md) 补充库内资产、共享法线及验证，不能在服装目录自行生成材质副本。

## 运行开销与所有权

`AppearanceCatalog` 保存只读定义、调色板、骨骼顺序、分区身体、附加网格及默认搭配。物品 ID 和 `AppearanceCategory` 是稳定序列化协议，不能复用已有 ID 表示不同物品。

`CharacterAppearance.Apply` 在选择发生变化时，将身体和所有附加件组合到同一个 `SkinnedMeshRenderer`。所有网格在同一个身体绑定空间内，使用同一骨骼顺序、绑定矩阵和米制尺度。附加件的单骨权重代替额外挂件对象。动画继续由现有 `ProceduralAnimator` 写入原骨架。

- 按共享 Material 对象合并子网格；空分区和隐藏顶点不写入合成网格。
- 派生身体和合成外观保留原素体 BlendShape 名称、关键帧及顶点形变，通过顶点映射继续支持左右手握持；新增服装顶点形变为零。仅生成或首次组合时复制，不增加运行时逐帧处理。
- 一个角色外观只有一个蒙皮 Renderer，但每种可见材质仍有自己的子网格提交；阴影等额外 Pass 另计，不能将一个 Renderer 等同于一个 Draw Call。
- 相同目录、相同物品和配色的存活角色共享合成 Mesh。引用数归零立即从缓存移除并释放网格；缓存不永久积累历史试装。
- 外观组件无 Update/LateUpdate，不逐帧重建、不逐帧分配材质。换装时允许一次性构建和内存分配；重复提交同一选择直接返回。
- 外观使用保守蒙皮包围盒，离屏蒙皮沿用原设置。正式多人规模的 GPU/CPU 数值需要在目标设备与实际场景测量。
- 禁用、销毁外观组件时恢复原 Renderer 网格、材质和包围盒，并释放缓存引用。

## 数据接口

```csharp
var next = appearance.Selection; // 返回个人选择的副本
next.upper.id = "upper_long";
next.upper.color = 2;
appearance.Apply(next);

string json = appearance.SaveJson();
bool restored = appearance.TryLoadJson(json, out string error);
```

存档 version=1，保存稳定物品 ID、目录内配色索引、肤色发色和追加件。v1 目录的配色数组顺序必须保持稳定；如需重排，先新增存档迁移。非法分类、未知 ID、越界配色、重复或冲突追加件、未知版本会被拒绝并保留原外观。Demo 将一套个人预设保存在独立 PlayerPrefs key `KOCP.Appearance.Demo.v1`。

外观不修改护甲、受击体积、武器、弹药、角色比例或现有 `AmmunitionSource`。胸挂/背包在 v1 是视觉追加件，取弹点继续由现有武器玩家提供；后续功能装备需独立接入取弹点和实际防护规则。

## 使用与构建

- 统一场景：`Assets/Scenes/CharacterDemo.unity`，打开后 Play；默认自由试玩，F2 切换换装/动作预览，F3 切换全部着装角色的淡红描边。
- 玩家变体：`Assets/Game/Appearance/Player_Appearance.prefab`，继承现有武器玩家并配置外观组件，可接入其他场景。
- 注册表：`Assets/Game/Appearance/AppearanceCatalog.asset`。
- Unity 菜单：`Tools > KOCP > Character Demo > Build Unified Demo` / `Open Unified Demo`；原外观构建入口也生成同一个演示。
- 隔离构建与测试：`powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Appearance/build.ps1 -CopyBack`。

衣柜可切换四类外观、配色、肤色和发色，保存/读取搭配，查看站立、行走、奔跑、半跪、前后视角和 75° 俯视，并进入原有持枪试玩。中文字体由本机系统字体提供，部署到缺少中文字库的平台时需接入项目字体资源。

统一场景包含换装、动作预览、自由射击、四种自动换弹展示和交火对手，六个人物在编辑态与运行态均有完整上衣和下装。构建将它设为首个启用场景；三个旧演示文件（衣柜、武器试玩、枪械交互）保留作兼容入口，停用其 Build Settings 项，并在 Play 时进入统一演示。旧动作演示和草地演示中的人物也改为着装显示。模板 `SampleScene` 保持独立。

`Tools/Appearance/build.ps1` 在隔离工程构建并验证，再按明确清单回写派生外观、演示场景、三种肤色材质、一个共享描边效果材质、PC/Mobile Renderer 的描边 Feature 和场景入口设置。原武器玩家与原始素体资产不被覆盖。

## 验收

构建报告：`Assets/Game/Appearance/BuildReport.json`，记录 216 个款式组合（3 上衣 × 3 下装 × 3 头饰 × 4 护具状态 × 2 背包状态）、648 次配色抽样的面数与材质组上限、原材质库哈希、原身体与玩家资源哈希。

图像：`Assets/Game/Appearance/Preview/Appearance_Review.png`。从左到右、从上到下依次为便装、野外、战术、半跪、背面和 75° 俯视；来自实际网格、实际程序骨架和 Unity 渲染。

`Appearance_BeforeDetail.png` 保留细化前的同机位图；`Appearance_BeforeAfter.png` 左侧为修改前、右侧为修改后。`Detail_Casual.png`、`Detail_Tactical.png` 为收枪状态，`Detail_Footwear.png` 为鞋部近景。`BuildReport_BeforeDetail.json` 保留原始开销基线。

`Armor_LightMediumHeavy.png` 从左至右为轻型、中型、重型，上排正面、下排背面；`Armor_MotionReview.png` 按相同列顺序展示各护具与背包、头盔组合的持枪站姿和半跪姿势；`Headwear_125.png` 为放大后的帽子和头盔近景。`Appearance_BeforeArmorVariants.png` 保留修订 2 全景；`Tools/Appearance/HeadwearArmorBaseline.json` 记录缩放前尺寸与中型网格哈希。

测试：`Assets/Code/Appearance/Tests/Editor`，结果 `Tools/Appearance/TestResults.xml`。覆盖头饰 1.25 倍尺寸、三种护具互斥与背包组合、米制 UV、骨权重和绑定空间、216 个组合、鞋部材质共享、共享网格释放、人物配色隔离、原素体握持形变帧保留及换装后角色形变权重隔离、重复选择不重建、无效数据原子拒绝、存档恢复、组件禁用恢复以及三种护具在站立/步行/奔跑/半跪时与现有武器状态兼容。

渲染测试直接读取 GPU 图像，检查皮肤对曲面法线、强彩色灯光和雾的独立性，以及描边关闭/开启、墙体遮挡。`CharacterRender_OffOn.png` 左为关闭描边，右为开启。统一演示测试验证六个人物均着装，以及进入换装、保存搭配、返回试玩后的输入与动画归属；构建同时运行枪械模块回归测试。
