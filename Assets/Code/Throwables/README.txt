玩家投掷物模板
==============

试玩
----
打开 Assets/Game/Throwables/Preview/ThrowableSample.unity，进入 Play。
WASD 移动，Shift 奔跑，Ctrl/C 下蹲；鼠标指向投掷方向；左键启动投掷动画，
由动画脱手事件生成固定力度的投掷物，按住或松开都不重复投掷；
R 补充 6 个（仅靶场）；T 重置靶子。引信从脱手开始，不支持握持预煮。
可投掷时，PlayerVisualHints 显示白色轨迹曲线及首次碰撞落点环。
本模块只提供瞄准和发射数据；不再计算、采样或绘制预览，也不保留旧 Trajectory 子对象。
预览考虑弹体半径、重力、玩家速度和引信期限，不预测反弹后的最终静止位置。
三个靶子展示距离衰减、多个碰撞体仅结算一次，以及墙体遮挡。

程序集边界
----------
Runtime / Kocp.Throwables：仅依赖 Unity，不引用输入、枪械、角色动画或样例。
  ThrowSession：普通 C# 状态对象；数量、冷却、即时投掷、成功生成后提交。
  ThrowableDefinition：共享配置；每名玩家拥有独立 Session，不修改配置库存。
  ThrowableLauncher：命令入口及组装；TryThrow。
  IThrowableSpawner：生成端口；RigidbodyThrowableSpawner 为 Instantiate 样例。
  ThrowableProjectile：刚体飞行、忽略投掷者碰撞、引信/碰撞触发及一次性结算。
  IThrowableEffect：Prefab 根节点上可组合多个效果（伤害、烟雾、音效、表现）。
  IThrowableHitReceiver：伤害接收端口，不依赖具体血量/阵营系统。
  RadialDamageEffect：范围查询、线性衰减、遮挡、按接收组件去重。
Combat：可选 ThrowableDamageAdapter -> DamageableTarget.ApplyHit，不依赖枪械或角色动画。
  复用既有护甲、受击和死亡事件；每个实体根节点挂一个适配器。
Animation：ProceduralThrowAdapter 连接既有程序动画的脱手事件和 Launcher，
  动作时钟和骨骼姿态仍由 ProceduralAnimation 唯一负责。
Samples：Input System 键鼠、移动命令、IThrowableAimSource 瞄准意图、靶子、爆炸环。
  生产项目可整体移除 Samples，同时移除样例 Prefab 和编辑器生成器。

接入现有玩家
------------
1. 添加 ThrowableLauncher、RigidbodyThrowableSpawner；指定 TD_Grenade、
   Grenade Prefab，SpawnProvider 指向 spawner，Owner 指向玩家根节点。
2. 添加 ProceduralThrowAdapter，指定 ProceduralAnimator、Launcher 和投掷手；
   可指定无碰撞的 HeldVisual 显示手中物品。实体弹体不挂角色层级。
3. 输入按下调用 throwAdapter.TryThrow(aimDirection)，无需等待松开。
   每次指令只尝试投掷一次；按住、松开均不再次触发，冷却期间点击不排队。
   动画系统统一处理上身动作占用与 ragdoll；额外的阵营/游戏规则由调用方处理。
   禁用 Launcher 拒绝投掷。使用自定义 Tick 时关闭 AutomaticTick。
4. 对既有 DamageableTarget 根节点添加 ThrowableDamageAdapter，并确保其下有
   可参与查询的 Collider；仅有枪械 AA 虚拟球、没有 Collider 的对象不会受爆炸伤害。
5. 适配器在唯一脱手事件调用 TryThrowFrom，使用 IK 写入后的真实手掌位置；
   输入层不额外调用 Launcher 生成弹体。Released 仅在成功生成并扣量后通知。
   若需要 UI 状态，读取 Session.CanThrow / Remaining / CooldownRemaining。
   动画阶段、取消和独立总线接入详见 Docs/procedural-throw-animation.md。
6. 预览统一由 Assets/Code/PlayerVisualHints 提供：输入实现 IThrowableAimSource，
   返回当前手部位置、方向及继承速度；ThrowablePlayerVisualSource 读取 Launcher 和
   弹体 Prefab 参数，作为 PlayerVisualHintSystem 的数据源；注册 PlayerThrowPreviewHint。
   Hint.IgnoreRoot 指向 Owner，SharedMaterial 使用现有白线材质。可选 PlayerSource
   包装原有玩家数据源，保留生命、选中状态及朝向。动画忙碌、冷却、空库存、
   鼠标位于 HUD、失焦或控制禁用时不提供预览。完整接口见 PlayerVisualHints/README.txt。

替换与扩展
----------
自定义输入/AI/网络复用相同命令。BindSpawner(IThrowableSpawner) 可注入实现。
自定义池在 TrySpawn 中租用弹体，调用 projectile.Launch(launch, recycleCallback)；
回收回调负责停用并归还。每次 Launch 重置速度、所有者、引信；禁用时恢复临时
碰撞忽略。生成失败必须返回 false 且不遗留弹体；异常不扣数量。
脚本化定义的 ThrowSpeed 决定固定投掷速度（样例为 10 m/s），UpwardSpeed 决定
额外向上速度；Prefab 决定引信和效果，支持复用同一投掷控制器。
烟雾/闪光只需替换 IThrowableEffect 组件；自有伤害系统实现 IThrowableHitReceiver。
默认不伤投掷者，可通过 DamageOwner 开启。友军过滤应在接收器/适配器中处理。

物理约定和模板边界
------------------
弹体使用居中的非 Trigger SphereCollider、Rigidbody、零线性阻尼和全局重力。
默认连续碰撞检测；释放点重叠、或手部与身体间有墙时拒绝投掷且保留数量。
整个飞行期间忽略 Owner 的碰撞体。启用 DetonateOnImpact 可触碰引爆；引信仍作兜底。
查询使用动态结果，避免固定缓冲区溢出漏伤；大量投掷物时可替换查询和生成实现。
每个接收组件按最近的可见 Collider 表面计算衰减；LOS 是到该表面的直线检测，
不模拟破片绕射。触发器可作受击区，但不作遮挡物。效果默认在本地执行。
模板未实现联网权威校验、持久化背包、烟雾模拟或池容量策略。

重建和验证
----------
编辑器菜单：Tools/KOCP/Throwables/Build Playable Sample。
菜单会重建本模块角色样例和场景，保留已有投掷定义、弹体/爆炸 Prefab 参数及资源 GUID。
命令行：powershell -ExecutionPolicy Bypass -File Tools/Throwables/build-and-test.ps1 -CopyBack
在 Temp/ThrowablesValidation 隔离项目运行构建、EditMode 测试及既有 Gunplay 回归。
仅回写本模块资源和新增 .meta；不修改 CharacterDemo、已有玩家 Prefab 或构建入口。
报告：Logs/Throwables/Results.xml。
