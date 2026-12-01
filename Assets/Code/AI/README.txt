公园 AI 原型
============

打开 Assets/Scenes/ParkPrototype03.unity 后 Play。
沿用 WASD、鼠标瞄准射击、R 换弹。F8 重置交战，F9 查看 AI 状态。
场景包含三名使用现有 Player_Appearance 预制体的巡逻敌人，以及折角墙、
错位路障、堆叠箱体和双侧掩体点。敌人会巡逻、听枪声、发现并射击、
换弹、受压制后寻找掩体、丢失目标后搜索和返回，死亡接入现有布娃娃。

给现有角色添加 AI
----------------
也可选中现有角色，使用 GameObject > KOCP > Attach AI to Existing Character 一键挂载。
1. 在现有持枪角色上添加 CharacterAiAdapter，设置 Faction。
   武器、CharacterMotor、受击点、胶囊和动画组件会按类型自动发现；
   不添加任何骨架、服装、生命或武器定义。
2. 添加 AiBrain（自动附带 AiNavigation 和 AiPerception）。
   ActorSource 可留空，由同物体上的适配器自动提供。
3. 场景需要已烘焙的 NavMesh，可选设置 PatrolPoints 和 AiCoverPoint。
4. 玩家也加 CharacterAiAdapter 并使用不同 Faction，但不加 AiBrain。
   此时适配器仅提供可感知身份、枪声和阵营过滤，保留玩家输入。

依赖边界
--------
Runtime/Kocp.AI 只依赖 Unity 和独立的 Kocp.Vision 几何/遮挡模块，使用 IAiActor 能力接口，不引用具体角色模块。
Characters/Kocp.AI.Characters 负责翻译现有角色组件的读数和命令。
ParkDemo 负责公园试玩的重置、提示及同步玩家视野参数，不包含角色定义。
AI 不查询骨骼名称或资源路径，眼部与瞄准点实时读取现有 DamageableTarget，
导航尺寸与速度读取现有胶囊和 CharacterMotor，动作通过 IAnimationStateSource。
更换外观、现有绑定内的骨架或武器不需要修改 AI；若替换底层移动/武器 API，
只更改适配器。改变角色通行尺寸后仍需按新尺寸重烘焙场景导航。

武器提供可选策略回调（TargetFilter、TargetPointFilter、FireAuthorization）和 ClearCommand。
未挂适配器时保持原有行为。AI 不自行结算伤害，也不改写共享武器配置。
受击动画、换弹阶段提交、后坐力和布娃娃继续由原模块管理。

视锥与开火
----------
AI 与玩家共用水平视锥几何和物理遮挡规则，默认视角 120°、眼高 1.6 米，随角色朝向旋转。
公园运行时从玩家 ScreenSpaceVisionHint 同步角度、眼高、距离和遮挡层；玩家距离为 0 时，
沿用覆盖相机视口的距离计算。独立挂载时可在 AiPerception 调整参数，默认距离 22 米。
玩家 UI 用密集采样绘制轮廓；AI 对候选点直接射线检测，并额外检查实际眼睛到目标的遮挡。
实际武器开火前再次检查当前视锥、目标可见性、含后坐力的最终瞄准点和枪口射线。
自动选靶及身体部位采样也受视野限制；背后、视锥外、遮挡后的目标不能被自动命中。
失去视线或只听见枪声时仅调查线索；记忆不能授权开火。眼睛位于实体障碍内时视线关闭。
Scene 视图选中 AI 可查看随障碍裁剪的黄色视锥轮廓，开启 Gizmos 显示。

场景工具
--------
Tools > KOCP > Scene Review > Apply Park AI Encounter 增量装配或重建本原型。
仅替换 09 AI Encounter 分组和其导航数据；不重建整个公园或角色资源。
导航使用现有角色胶囊半径、身高、stepOffset 和场景碰撞几何烘焙。
测试脚本：Tools/AI/build-and-test.ps1 -CopyBack。

首版范围
--------
视觉和枪声调查、有限弹药、压制掩体反应；未实现脚步听觉、草丛隐蔽、
团队包抄、跨 NavMeshLink 动作和无弹时主动补给。无弹角色会撤离威胁。
感知记忆只保存最后可见位置；遮挡后不会读取目标实时位置来追踪。
同阵营互不伤害；此规则沿用当前武器忽略角色挡弹的行为。
