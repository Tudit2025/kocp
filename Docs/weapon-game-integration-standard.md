# 武器进入游戏的制作与验收规范

适用于现有 12 件武器及后续同类资产。造型、米制网格与材质遵循[武器资产规范](weapon-asset-production-standard.md)，动作标记遵循[武器动画规范](weapon-animation-standard.md)。本规范约束从美术 Prefab 到玩家可装备、射击、换弹的完整交付。

## 1. 当前入口与交付物

`Assets/Scenes/CharacterDemo.unity` 是角色与武器训练入口，位于 Build Settings 第二项；第一项为公园实战。它整合换装、动作预览、12 件武器试用、四个自动枪械展示位与交火对手，所有人物默认着装。F2 切换换装/动作预览，F3 切换可选淡红描边。F4 切换投掷训练。旧枪械和动作场景已删除；独立外观审查使用 `AppearanceWardrobe`。

统一场景开场进入 Gunplay 自由试玩，提供无甲靶、装甲靶、局部掩体靶及可开关的对射角色。G 显示判定中心与采样点，B 开关真实对射，U 复位生命、护甲和压制。四个自动枪械互动展示位继续运行；按 1～4 近距离观察弹匣、管式、弹链与栓动动作，0/Esc 返回玩家，5 总览，V 切换玩家近景，空格切换 0.35 倍慢动作。中文界面显示弹药、换弹、准确度、扩散、后坐、压制和本发伤害。重建方式见 [Tools/Weapons/README](../Tools/Weapons/README.md#枪械互动演示场)。

| 交付物 | 路径与职责 |
| --- | --- |
| 美术 Prefab | `Assets/Art/Weapons/Prefabs/W_<id>.prefab`；网格、共享材质、标记与活动件，不挂射击逻辑 |
| 动画数据 | `Assets/Art/Weapons/Profiles/WP_<id>.asset`；姿态、肩部转角、枪托范围、后坐力、换弹阶段 |
| 玩法定义 | `Assets/Game/Weapons/Definitions/WD_<id>.asset`；Prefab/Profile 引用、容量、射速、弹丸数、伤害、射程、散布、手动循环时间 |
| 注册表 | `Assets/Game/Weapons/WeaponCatalog.asset`；唯一 ID、可选武器、复用的曳光材质 |
| 玩家 Prefab | `Assets/Game/Weapons/Player_Weapons.prefab`；角色、移动、IK、武器控制、输入、装备来源点和反馈 |
| 运行报告 | `Assets/Game/Weapons/IntegrationReport.json` 与 `IntegrationCatalog.csv` |
| 可视验收 | `Assets/Game/Weapons/Preview`；12 件握持图、典型装填阶段、场景图 |
| 自动测试 | `Assets/Code/WeaponGameplay/Tests/Editor`；结果 `Tools/Weapons/GameTestResults.xml` |

试用操作：WASD 移动，Shift 奔跑，Ctrl/C 下蹲，右键瞄准，左键射击，R 换弹，滚轮/Q 切枪，Tab 收枪，E 使用附近展台。右下角可直接选择武器。F 补充备弹、T 重置靶是试用场功能。展台反复选择同一武器不重置弹药；它代表试用装备选择，不消耗世界拾取物。

## 2. 数据与组件边界

- `WeaponDefinition`、`WeaponAssetProfile`、`WeaponGameCatalog` 是共享数据，运行期间只读。`id` 必须在三者之间一致且在注册表内唯一。
- `WeaponSystem` 是可直接创建的普通 C# 对象，为每个持有者、每件武器持有独立 `WeaponState`，负责扳机模式、射速、弹药、换弹、机构循环、切枪、收枪、扩散与后坐恢复。它位于 `Kocp.WeaponGameplay`，不引用角色动画、玩家输入、AI 或演示程序集；不能把剩余弹药写回 ScriptableObject。
- `GameWeaponController` 是角色适配层：实例化武器外观、连接 `WeaponPoseDriver`，将投掷、布娃娃、交互、存活状态转换为动作限制，并转发成功射击事件。现有场景和 Prefab 继续使用该组件，运行态通过 `Runtime` 读取。
- `IWeaponShotWorld` 接收一次射击的输入快照；默认 `PhysicsWeaponShotWorld` 负责枪口遮挡、部位可见性、目标过滤和未命中轨迹的环境截断，随后调用 `GunplayResolver`。自定义使用者可以替换此接口，不必创建 `ProceduralAnimator` 或角色骨架。
- `WeaponReloadSession` 决定装填事件是否生效；`WeaponPoseDriver` 负责持枪、IK 目标、活动件与弹匣显示。动画看起来插入弹匣不等于逻辑已装填。
- `WeaponGameInput` 只提交意图。`CharacterMotor` 负责真实位移，`ProceduralAnimator` 负责骨架最终写入；武器不得直接修改角色移动速度或另起一个 IK 写入器。
- `GunplayMath` 实现 v0.2 数学规则；`GunplayResolver` 快照所有弹丸的候选与随机结果，随后统一提交伤害和压制。`DamageableTarget` 提供四部位、头/躯干护甲、生命、压制与复位。角色部位中心可绑定骨骼，靶标使用局部坐标。
- `WeaponEffects` 每颗弹丸显示一条反馈轨迹，但每次成功射击只产生一次 `ShotFired`。轨迹与点光继续复用既有材质。

独立接入示例（`definition` 是已有武器定义）：

```csharp
var weapons = new WeaponSystem(new[] { definition });
var world = new PhysicsWeaponShotWorld { ShooterRoot = ownerRoot, Shooter = combatant };
weapons.ShotFired += PlayShotFeedback;
// Update：先提交本帧输入，再推进武器时钟。
Vector3 aimPoint = WeaponAimRaycast.Resolve(camera.ScreenPointToRay(screenReticle),
    camera.farClipPlane, hitMask, ownerRoot);
weapons.SetCommand(fireHeld, firePressed, sprinting, aimPoint, aiming: aimHeld, moving: moving);
weapons.Tick(deltaTime);
// 获得本帧最终枪口位置之后结算，例如角色的 LateUpdate。
weapons.ProcessFire(world, muzzlePosition, aimFramePosition, combatant ? combatant.Suppression : 1);
```

宿主需要动作恢复等待时，设置 `ActionReady`；需要死亡、交互等禁止射击条件时，传入 `ProcessFire` 的 `permitted`。独立使用者也须自行提供瞄准点、枪口位置、时间和目标过滤策略。`RequestReload`、`RequestEquip`、`ToggleHolster` 提交武器操作；`Suspend` 清除开火输入、结束换弹会话并保留已提交的弹药与机构状态。被拒绝的开火不调用射击世界，也不触发射击事件。独立测试程序集 `Kocp.WeaponGameplay.Standalone.Tests` 只引用枪械、武器数据与伤害模块，用于约束这一边界。

枪声遵循[枪声音频制作与接入规范](weapon-audio-standard.md)：12 件定义引用 8 组共享声音，成功射击一次播放一次，霰弹不按弹丸数叠加枪声。使用独立随机采样、24 声源池、3D 衰减和专用混音器；训练场通过 `WeaponAudioFocus` 把监听器放在观察角色附近。互动演示顶部提供枪声音量，M 切换静音。

当前是本地单人武器试用接入；联网、背包持久化、敌人 AI、掉落经济尚未接入。换弹、弹壳、命中等独立音效也尚未配制。后续系统应接管对应接口，不绕过弹药和事件约束。

## 3. 导入、尺度和材质

1. 根节点为米制、缩放 `1,1,1`，`+Z` 朝枪口、`+Y` 向上。装备实例直接挂在角色 Rig 根下，`WeaponRig.MatchCharacterSize=false`；不能随人物身高再次缩放武器。
2. 禁止新建武器材质、贴图、Shader、材质副本或属性覆盖。所有武器 Renderer 继续引用既有 `PixelMaterials`，漫射 10 px/m、法线 20 px/m；细节明暗通过网格及既有法线表现。
3. 握持校准调整腕部标记、姿态和上身，不拉伸模型或改变现实尺寸。`catalog.json` 是支撑腕定位的可重建来源；M500 操作腕与泵柄支撑腕一致。
4. 装备实例关闭自身所有 Collider，放在 Ignore Raycast 层，命中查询再次排除角色根下的碰撞体。展台展示件也关闭美术 Collider；展台实体使用环境碰撞体。
5. 保留既有 `.meta`、Mesh 子资产及 Profile GUID。预览 PNG 只供审阅，不参与表面材质。角色和试用场地同样引用已有材质。

## 4. 持枪和动画的执行顺序

输入与移动先更新，换弹时钟在 Update 更新。LateUpdate 中先更新跟随相机，再由 `WeaponGameInput` 刷新相机准星射线落点；`ProceduralAnimator` 随后生成身体姿态，调用 `ICharacterPoseModifier`，最后由同一个 `TransformPoseWriter` 写入骨架和武器。`GameWeaponController` 在该姿态写入后提交本帧射击，保证射线使用当前相机与枪口。

`ProceduralAnimator.SetWeapon` 只更换握点与输出武器，不重置步态。旧动画原型默认维持原有随骨架缩放行为，新米制武器明确关闭它。

- `PrimaryGrip` / `SupportGrip` 是腕部目标，含旋转；目前右手为强手、左手为支撑手。左利手必须另做骨架与动作映射并重新验收，不能只交换引用。
- 武器资源保留 Aim / Sprint / Reload 三种配置。未瞄准且未请求射击时，骨骼动画核心的 `ReadyPitch`（默认 45°）控制抵肩低持姿态：保留朝向目标的水平转向，枪口相对水平线下偏 45°，不随鼠标目标高度上下摆动；继续使用原握点、肩部接触和 IK。瞄准或射击意图会平滑抬枪朝实际瞄准点，Sprint / Reload 和投掷动作仍按各自状态接管。`WeaponPoseModel` 与实际武器的 `WeaponPoseDriver` 使用相同静息角度配置，不额外生成 LowReady 资源姿态。
- `aimingTorsoYaw` 调整上身持枪转角；`StockContact` 求抵肩位置。可达性约束移动整个武器，使原始握点进入双臂工作范围，不通过夹住手腕目标掩盖悬空。已移除未被运行逻辑使用的 `maximumStockDistance`。
- 泵柄、枪机、供弹盖按 `movingParts` 的轴与行程移动，对应标记必须随部件运动。CROSS 操作枪机使用强手，支撑手继续托枪；M500 泵动时支撑手随泵柄。
- 每次被武器逻辑接受的射击才产生一次武器后坐力及肩胸传递，冲量有累计上限和衰减；不能按“按着鼠标”播放后坐力。
- 禁用组件要取消当前会话、还原部件归属、清除输入、撤销姿态修改器并隐藏装备；重新启用保留弹药与机构状态。

## 5. 射击、伤害与弹药

射击必须同时满足：已持枪、非奔跑、非换弹/恢复/切枪、非交互占手、供弹机构就绪、存在弹药、射速冷却结束。半自动需要一次新的按下沿；自动在持续按住时按冷却射击。被拒绝的射击不得扣弹、伤害、触发反馈或后坐力。

瞄准使用 `Camera.ScreenPointToRay` 从当前视口穿过屏幕准星发射射线，`WeaponAimRaycast` 选取最近的人物或物体 Collider 命中点，排除自身及子物体、忽略 Trigger；没有命中则使用同一射线的远端点。正交和透视相机、俯仰、高低差均遵循真实三维碰撞位置。已移除 `AimPlaneNormal` 和对应场景配置，不再使用角色高度平面或固定角度平面。人物/物体需要启用 Collider 并包含在 `HitMask` 中才能成为相机瞄准表面。

普通枪械保留[ArmoredWalk v0.2 Gunplay](ArmoredWalk-gunplay-v0.2.md) 的 AA 权重与独立概率判定规则，几何距离改为部位中心到“枪口 → 有效准星落点”三维射线的最短距离，枪口后方的部位不参与判定。r₀ 可为负；H、最终权重 F 保留大于 1 的值，只有实际概率 q 截断到 1。四部位 F 之和决定敌人排序，之后按头、胸、腹、下身独立判定，失败才进入下一目标。每颗子弹最多伤害一个部位，反馈轨迹保持在对应射击射线上。

墙体按部位球体的中心及四个轮廓采样点检查遮挡，任一采样点可见则保留该部位；这是局部暴露的原型近似。`AimFrame` 到 `Muzzle` 的近墙检查继续有效。相机射线决定瞄准表面；枪口射线决定射击方向、命中轨迹的表面终点及未命中轨迹的环境截断；伤害目标仍由 AA 概率结算，尚未改为角色 Collider 的首次碰撞伤害。目标按权重、距离、稳定 ID 排序；正式地图应为受击者配置唯一 `StableId`。本地兜底使用实例 ID，尚不构成联网确定性保证。

射程 r 内准确度不衰减，1.5r 为一半，2r 及以外为零。每件武器独立持有状态损失 `StanceLoss`、连射扩散 `Bloom` 与后坐偏移；切枪保留连射扩散，随时间恢复。扩散只降低准确度，不扩大霰弹扇形。后坐沿垂直于射击方向的局部上方向抬升准星，恢复仅移除该偏移，不覆盖新的鼠标输入。玩家输入层通过 `AimPointResolver` 将偏移后的准星重新投射到最近表面，确保后坐后的有效瞄准点同样来自相机射线；独立宿主可按需提供自己的解析回调。

一次射击依次执行：检查许可 → 快照准星、准确度及射手旧压制 → 遮挡与候选 → 权重及独立判定 → 部位伤害与护甲 → 全候选压制 → 扣弹和新增扩散、后坐。压制系数最低 0.3，以加法恢复；未命中的有效候选同样受压制。`LastShot` 保存随机种子、采样点、候选 F/q、伤害与压制前后值，供诊断和演示读取。

霰弹按 `(k-(N-1)/2)×角间距` 绕射击方向的局部上轴对称采样，俯仰射击同样保持真实角间距，奇数弹丸的中央一丸穿过有效准星点。逐弹丸独立执行完整 AA；整发快照相同，后坐、扩散和扣弹各一次。整发压制威胁取弹丸威胁的概率并集，然后只更新一次。部位倍率采用整数，护甲前伤害保持单丸伤害整数倍；护甲后的生命与耐久损失允许小数。

头甲独立，胸、腹、下身共用躯干甲。穿深 p、防护 g 为 0～5 整数，吸收比例为 `g/(p+g)`，实际吸收不超过剩余耐久；生命伤害等于输入伤害减实际吸收。p、g 同为 0 时全部伤害进入生命。护甲不跨区分摊，霰弹所有弹丸依次消耗同一份耐久。反馈区分生命命中、护甲命中、破甲与击倒。

本版 `Rounds` 表示已安装或被保留的当前供弹容器中的弹数，`Reserve` 表示备弹。没有额外的“膛内 +1”格，不模拟丢弃旧弹匣中的余弹。弹匣移除后保留其弹数，但 `MagazineInstalled=false` 禁止射击。装填遵守 `转移量 = min(剩余容量, 备弹, 本次允许量)`，总弹量只会因成功射击或明确补给改变。

当前初始参数为**游戏试用数值**，不宣称是实物性能。当前 gunplay 参数以 `Assets/Game/WeaponInteractionDemo/GunplayCatalog.csv` 及 `WD_*.asset` 为准。M4/M500 为 7 丸、3°、10 伤害、穿深 1、瞄准准确度 0.65、射程 12 米、每发扩散 0.15、恢复 0.30/秒，最高 2 发/秒；M500 仍受泵动与原射击间隔限制。其余枪型未有最终平衡表，本版补充参数均为原型值。

每次成功射击增加的准确度损失 `bloomPerShot` 保持此前提高 50% 后的数值，本次将精度恢复速度 `bloomRecovery` 提高为此前的两倍；基础枪械准确度、后坐恢复和霰弹角间距不变：

| 武器组 | 原每发扩散 | 当前每发扩散 | 每秒恢复 |
| --- | --- | --- | --- |
| 普通步枪、冲锋枪、机枪 | 0.045 | 0.0675 | 0.44 |
| M4、M500 霰弹 | 0.10 | 0.15 | 0.30 |
| SR-25、CROSS | 0.12 | 0.18 | 0.44 |

精度分为 `Unaimed` 与 `Aimed` 两档：步行和未瞄准共用 `baseAccuracy × unaimedAccuracyMultiplier`，现有 12 枪的倍率暂定为 0.6，可逐枪调整；站定并按住右键才使用正常 `baseAccuracy`。即使按住右键，移动仍采用低档。移动意图或水平实际速度超过 0.05 m/s 都视为移动，松开方向键后的减速阶段不能提前取得静止精度。左键仅负责射击和抬枪动画，不授予瞄准精度；AI 与演示宿主通过 `SetCommand` 的 `aiming`、`moving` 参数提交对应状态。

`AccuracyBaseline` 是当前目标基准，`StanceLoss` 保留尚未恢复的状态损失。进入较差状态时损失立即提高到该状态要求；进入较好状态只改变目标，当前精度不会瞬跳。每帧只分配一份 `bloomRecovery × dt` 恢复量，先消除 `Bloom`，剩余部分消除超出目标的 `StanceLoss`，避免同时恢复两项时速度翻倍。两项损失之和最多等于 `baseAccuracy`，精度不低于零。未装备、收枪或换弹的枪回到未瞄准状态，重新装备后仍须恢复至瞄准精度。

例如普通枪的正常基准 0.80、低档 0.48，无连射扩散时从低档恢复到正常需要约 `(0.80 - 0.48) / 0.44 = 0.73 秒`；反向切换立即回到 0.48。实际显示和射击快照均使用 `max(0, baseAccuracy - StanceLoss - Bloom) × 射手压制系数`，对具体目标再乘射程衰减和被命中倍率。自定义射击世界需将 `WeaponFireContext.StanceLoss` 一起传给 `GunplayResolver`，或使用 `AccuracyLoss` 获取总损失。

动态十字准星由角色视觉提示系统的 `PlayerCrosshairHint` 统一绘制，通过独立 `WeaponPlayerVisualSource` 读取实时武器状态。四条短线和淡色范围环的半径按 `AccuracyLoss / baseAccuracy` 在 6～42 个参考像素间变化，包含状态过渡与连射扩散；进入瞄准后逐渐收拢，开始移动或松开右键立即张开。中心投影当前有效瞄准落点，随实际后坐偏移移动。该范围表达准确度损失，不改变 AA、霰弹角间距或真实命中判定。公园跟随视角和战斗演示自由试玩已接入；收枪、换弹、奔跑、死亡、投掷、鼠标位于 UI 或输入禁用时隐藏，旧固定加号准星已移除。

步枪/冲锋枪为自动，M4、M500、SR-25、CROSS 为半自动；M500 与 CROSS 每次射击后需要完成手动循环。`WeaponGunplaySetup` 对 `gunplayVersion=0` 的旧定义先补齐 v1 参数，将 v1 每发扩散乘 1.5 升级到 v2，再将 v2 恢复速度乘 2、补入低档倍率，升级到 v3。现有 12 件定义已保存为 v3；再次重建不会重复加倍，也不覆盖后续手工调参。不要为重建把版本号清零。`spreadDegrees` 仅保留旧序列化兼容，当前 AA 不读取它。

本批 12 件均为普通枪械（CROSS 为栓动步枪）。弓弩、火箭、榴弹的实体投射物，武器战利品/绑定二选一、九套预设、三阶升级、格子背包及联网权威结算尚未接入；不得把这些策划条目标为已实现。

## 6. 换弹事件、分支与中断

`ReloadStageSetting` 必须提供合法时长、手角色、目标标记、路径、事件时刻与可中断标志。每个会话内按阶段索引提交一次事件；低帧率跨过多个阶段时同样只能各提交一次，不能由每帧动画重复补弹。

| 供弹类型 | 逻辑事件与分支 |
| --- | --- |
| 弹匣 | `DetachMagazine` → `RequestFreshMagazine` → `InsertMagazine`；空仓或待循环时追加 `CycleAction`，普通换弹跳过无须执行的机构操作 |
| 管式 | 按缺弹量与备弹数量展开 `RequestShell` / `InsertShell` 对；每次只装一发，空仓最后执行 `CycleAction` |
| 弹链 | `OpenCover` → `RequestBelt` → `SeatBelt` → `CloseCover`；需要时执行 `CycleAction`，盖未关闭不能射击 |

新弹药来源是角色的 `Equipment/AmmunitionSource`，携带节点是 `AmmunitionCarry`。弹匣从枪上摘下时保留世界姿态再改父节点，装入事件后回到原安装位；本版复用一个弹匣显示对象，弹药所有权始终留在 `WeaponState`。管式弹药与供弹带通过手部路径和机构表现，当前没有额外独立弹壳或弹链模型。

可中断阶段立即结束，不能中断的插入/装填阶段先完成一次提交再退出；切枪、收枪等待安全阶段和回握恢复。中断后不回滚已经提交的弹数、弹匣安装状态或盖状态。再次换弹时跳过已拆下弹匣的重复拆卸、已打开盖的重复开盖和没有必要的补弹阶段。管式在装入至少一发后可按射击中断，必要的循环与回握结束后才允许开火。

`ReloadVisualComplete` 仅是显示阶段结束事件，不负责补弹。禁用对象可强制结束会话，但仍保留已经提交的逻辑状态；不能在禁用/启用、切枪或展台重复选择时重置弹药。

## 7. 新武器的接入步骤

1. 按资产规范完成 Prefab / Profile、共享材质、尺寸与活动件验证，登记稳定 ID。先用四种姿态及全部操作点校准腕部目标。
2. 建立 `WD_<id>`，绑定同 ID 的 Prefab / Profile，设置有限且合法的玩法数值。容量 1～200、单次弹丸 1～16、射击间隔至少 0.04 秒。
3. 加入 `WeaponCatalog`。提供需要的 `MagazineSocket`、`MagazineGrip`、`LoadingPort`、`FeedTray` 和 ActionHandle；确认每个换弹 targetMarker 都能解析。
4. 在角色提供弹药来源点与携带节点，绑定控制器、姿态修改器、输入与反馈。不能向美术 Prefab 塞入角色装备来源或运行态弹药。
5. 在场景放置展台并登记 weaponId，或者通过装备系统调用 `RequestEquip`。自动创建的试用场根据 `Tools/Weapons/catalog.json` 生成当前批次。
6. 扩充测试 ID、展示布局与批次数量验收，运行下一节检查。换骨架、主手或关键握点后必须重做姿态验收。

## 8. 构建和验收

```powershell
powershell -ExecutionPolicy Bypass -File Tools/Weapons/build-game.ps1 -CopyBack
python Tools/Weapons/verify_assets.py
```

默认隔离项目为 `Temp/WeaponGameBake`，可用 `-Stage` 指向项目内另一隔离目录。默认先构建、验收姿态、比较共享材质库哈希，再运行武器和原有程序化动画测试，通过后才回写游戏资产、场景、Build Settings 以及本批武器 Prefab/Profile 的校准。脚本只补齐缺失的代码 `.meta`，不把隔离项目中的其他代码回写。回写后执行 `verify_game.py` 检查引用并生成 `game-review.html`。`-SkipTests` 只供本地迭代，正式交付不使用。命令中的执行策略只对当前 PowerShell 进程生效。

编辑器菜单为 `Tools > KOCP > Weapons > Build Game Integration`，会重建上述试用场景与生成资产；不要把手工地图修改留在该生成场景，另存地图后引用玩家与武器定义。仅改游戏接入无需重建网格；先运行美术 `build.ps1` 后，应再次运行游戏接入构建。

验收条件：

- 注册表完整、无重复 ID/缺失脚本/空引用，场景可直接 Play，Build Settings 入口有效。
- 两手握持误差 ≤ 4 cm；低姿、瞄准、奔跑、蹲姿及完整空仓换弹路径的实际手腕到目标误差均 ≤ 4 cm。报告保存逐武器结果，不能只检查静止截图。
- 每件武器在 Play Mode 实际装备、扣弹、命中、伤害与切枪保留状态；验证半自动、自动、空枪/冷却/收枪/奔跑拒绝射击和枪口近墙遮挡。
- 三类供弹普通/空仓分支、逐发装填、弹匣脱离、供弹盖打开、不可中断事件、安全切枪、禁用恢复和低帧率事件去重通过测试；弹药守恒。
- 原程序化动画回归通过；材质库哈希、原武器 GUID、Mesh 子资产身份保持；没有新增表面材质或贴图。

审阅截图和报告不能代替运行测试。交付必须同时提供场景、玩法定义、可重复构建脚本、测试结果和本文。
