# 系统边界与接入约定

## 场景用途与角色标准

项目保存以下四个 `.unity` 场景，Build Settings 与此清单保持一致。分块地图新增独立运行用例，以验证完整地图范围与边界交互。

| 入口 | 用途 | 覆盖功能 |
| --- | --- | --- |
| `Assets/Scenes/ParkPrototype03.unity` | 公园实战 | 玩家移动、三名巡逻 AI、掩体与导航、视野提示、动态草、受击和布娃娃、快速换装 |
| `Assets/Scenes/CharacterDemo.unity` | 角色与武器训练 | 12 件武器、四个换弹演示台、命中与护甲、对射、动作和换装；F4 切换投掷训练，保留轨迹、引信、遮挡和复位演示 |
| `Assets/Scenes/AppearanceWardrobe.unity` | 外观审查 | Prototype03 服装、配色、头饰、护具、背包、存档与多种动作预览 |
| `Assets/Scenes/WorldMapDemo.unity` | 有界分块地图验证 | 200 单位地块拼装、四边和角落越界、复制体表现与交互转发、去重、移动物体与相机连续性 |

Prototype03 是唯一导入的角色素体，Appearance03 是唯一服装目录。基础动画预制体、武器玩家、训练场角色和投掷玩家均使用新版骨架绑定；旧 Prototype01、Prototype02、旧外观网格与目录已淘汰。共享的角色移动、战斗、动画和外观代码继续由同一套模块提供。

原 `ParkVisualReview` 被新版公园取代；`WeaponsGameplay`、`WeaponInteractionDemo`、独立投掷场及旧战术演示合入训练用途；模板 `SampleScene` 删除。材质、武器、地图物件、素体及视觉主题的展示场景不再持久化为 `.unity`，生成工具保留 PNG/HTML 审阅输出，需要时创建未保存的临时预览。选中预制体可用 `Assets > KOCP > Preview Selected Prefab (Unsaved)` 查看。

角色构建直接读取 Prototype03；服装款式与配色由 `AppearanceCatalogDefaults` 定义，不再加载旧衣柜获取默认值。公园布局、AI 装配和新版角色表现按当前入口构建，不以已退休场景为前置输入。新增演示优先进入现有入口；地图系统按需求增加专用验证场景。静态检查和 Unity 回归约束以上四个场景，并拒绝旧素体重新进入 Assets。

各核心系统只有一个状态所有者。角色、输入、AI、场景通过显式适配层组合核心功能；运行模块不引用 Samples、Editor 或 Tests。移动脚本和程序集时保留 `.meta` GUID，并用 `MovedFrom` 标记旧类型身份。

| 模块 | 唯一职责和状态 | 项目内依赖 |
| --- | --- | --- |
| `WorldMap/Runtime` | 环绕几何、地块实例、权威实体身份、复制体表现和交互转发 | 无 |
| `WorldMap/Combat` | 地图交互转交既有战斗生命状态 | WorldMap、Combat |
| `Combat/Runtime` | `DamageableTarget` 管理生命、护甲、压制与伤害事件，`CombatMath` 统一计算伤害拆分 | 无 |
| `Combat/Presentation` | 靶子的倒地旋转及自身表现复位 | Combat |
| `Combat/ProceduralAnimation` | 将死亡、复位事件转交布娃娃 | Combat、ProceduralAnimation |
| `CharacterMotion/Runtime` | `CharacterMotor` 负责真实位移、转向、重力和站立空间检查 | 无 |
| `ProceduralAnimation/Runtime` | 状态到姿态；`TransformPoseWriter` 统一写骨骼，布娃娃通过所有权交接接管物理 | 无 |
| `Throwables/Runtime` | 库存和冷却、成功生成后的提交、弹体物理、引信、效果分发 | 无 |
| `Throwables/Animation` | 动画脱手事件转交同一个发射事务，不维护另一份库存或动作时钟 | Throwables、ProceduralAnimation |
| `Throwables/Combat` | 爆炸伤害进入既有战斗状态 | Throwables、Combat |
| `PlayerVisualHints/Runtime` | 每帧读取一份显示快照，分发给独立提示组件 | 无 |
| `Vision` | 共用视锥几何与物理遮挡查询，不保存 AI 或 UI 状态 | 无 |
| `PlayerVisualHints/Vision` | 视野采样、投影和屏幕遮罩 | Vision、PlayerVisualHints、Unity UI |
| `PlayerVisualHints/Combat` | 只读生命和护甲，提供显示快照 | PlayerVisualHints、Combat |
| `PlayerVisualHints/Throwables` | 投掷轨迹与落点提示，只读取投掷意图和发射配置 | PlayerVisualHints、Throwables |
| `WeaponAssets` | 武器资产标记与共享动作数据 | 无 |
| `WeaponGameplay` | 武器定义、弹药、换弹会话、概率命中与射击结果；不依赖角色动画 | WeaponAssets、Combat |
| `WeaponGameplay/Characters` | 装备实例、角色持枪、射击执行顺序和武器反馈 | WeaponGameplay、WeaponAssets、Combat、ProceduralAnimation |
| `PlayerControl/Runtime` | 现有玩家的键鼠命令和角色接入 | CharacterMotion、WeaponGameplay 及角色层、WeaponAssets、Combat、ProceduralAnimation、Input System |
| `AI/Runtime` | 通过 `IAiActor` 决策、感知和导航 | Vision |
| `AI/Characters` | 接管现有角色，向同一移动和武器入口提交命令 | AI、角色相关运行模块 |
| `Appearance/Runtime` | 外观网格、材质和轮廓；不写骨骼姿态 | URP |
| `Vegetation` | 交互体和风的数据、GPU 上传 | 无 |

`SceneReview` 是组合场景的入口，可以依赖运行模块；Samples 只用于演示行为和场景。`PlayerControl` 和 `WeaponGameplay/Characters` 是角色集成模块，不应被基础系统反向引用。

## 伤害与表现

`ApplyHit` 和 `ResetTarget` 只修改战斗数据。事件有没有订阅者不会影响结算，也不会改变角色位置和朝向。

练习靶需要倒地时显式添加 `TargetFallPresentation`。它在倒地时记录当前旋转，只恢复自己造成的旋转；普通生命复位不改变站立靶的朝向。角色死亡使用 `RagdollDamageAdapter`，不要同时启用靶子倒地组件。出生点、朝向、镜头和移动速度复位由场景或重生流程负责。

## 武器配置的来源

`WeaponLibraryBuilder` 根据资产目录生成几何、握点和活动件；动作 Profile 仅在首次创建时填入默认值，重建保留后续调参。`WeaponGameBuilder` 读取既有武器资产，创建玩法定义和装配，不再修补握点或覆盖共享动作参数。

正式姿态为 `Aim`、`Sprint`、`Reload`。`Aim` 表示当前战术控制器的默认抵肩姿态，未按瞄准键也保持抵肩。移除了没有运行消费者的 `LowReady` 和 `maximumStockDistance`。枪托通过 `StockContact` 求抵肩位置，再将整个武器约束到双臂可达范围。

手动循环的操作手与目标读取 `CycleAction` 阶段的 `hand`、`targetMarker`；运行时不根据具体武器 ID 选择动作。换弹事件只在 `WeaponReloadSession` 提交，动画不扣弹或补弹。准星后坐属于玩法精度，骨骼后坐属于表现，两者职责不同。

## 新功能接入

- 新输入、AI 或联网控制先提交命令，不另写角色移动或弹药结算。
- 新投掷效果实现 `IThrowableEffect`，自有伤害系统实现 `IThrowableHitReceiver`；不必引入枪械或角色动画。
- 新提示实现 `IPlayerVisualHint` 并注册，快照由 `IPlayerVisualStateSource` 提供；不在提示中复制生命状态。
- 新动作进入程序化动画的姿态组合流程；不要新增另一个每帧写骨骼的组件。
- 枪械、爆炸、玩家视野、AI 的遮挡规则各有语义，不为了减少射线代码而统一其判定规则。

## 验证

```powershell
python Tools/Architecture/verify_boundaries.py
powershell -ExecutionPolicy Bypass -File Tools/Architecture/test-staging.ps1
powershell -ExecutionPolicy Bypass -File Tools/Architecture/test.ps1
powershell -ExecutionPolicy Bypass -File Tools/Architecture/verify-builds.ps1
```

静态检查约束叶子模块依赖、程序集循环、运行模块对 Samples 的依赖、核心类型的单一实现、资产 GUID 和有效武器姿态。Unity 测试在 `Temp/SystemRefactorValidation` 的完整副本运行，包含边界回归、资源脚本引用以及既有动画、武器、投掷、视觉、外观、植被和 AI 测试。日志写入 `Logs/Architecture`，不回写场景或生成资源。

隔离构建统一使用 `Tools/Unity/StageProject.ps1`，只允许同步到工作区 `Temp` 下的专用目录，并清除副本中已移动或删除的旧脚本。生成器检查会在副本里主动调整姿态、换弹、后坐参数及握点，然后分别执行玩法和武器库生成：玩法生成不得改写武器几何和动作配置，武器库重建须保留动作调参。两个 Unity 检查共用验证目录，应顺序执行。

2026-11-30 整理验证：Unity 6000.3.29f1 的完整 EditMode 回归 300/300 通过；39 个程序集边界检查通过；两套武器生成流程对 12 份配置的参数保留检查通过，玩法生成保留 12 个武器预制体。隔离目录同步回归及 13 个 PowerShell 入口语法检查通过。

2026-12-01 场景整理：Assets 内场景由 37 个收敛到 3 个；Prototype03 是唯一导入素体。完整 Unity 回归 390/390 通过，资源迁回后另跑场景边界和训练模式切换 9/9 通过。衣柜、训练场、公园和武器预览的隔离重建成功，仍只保留三个场景；43 个程序集静态边界检查通过，全部序列化资产无退休 GUID 引用。地图物件 468 个预制体及 19 张预览、材质库 73 个变体和当前素体几何检查通过。完整报告位于本地 `Logs/SceneConsolidation`，迁回验证位于 `Logs/Architecture`。
