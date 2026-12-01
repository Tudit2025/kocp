程序化战术动画 / Prototype 02
============================

开始使用
1. 打开 Unity 菜单 Tools > KOCP > Animation > Build Tactical Animation Demo 生成的临时场景，按 Play。
2. WASD 移动，Shift 奔跑，Ctrl 或 C 蹲伏；鼠标定位，右键瞄准，左键射击表现。
   Tab 收起/拿出武器，E 与橙色按钮互动，需要进入手臂可达范围。
3. 后排六个角色自动展示行走、奔跑、射击、蹲伏、蹲伏移动和伸手互动。
   左前方低顶区域用于检查蹲伏通行和阻止站起，右前方斜坡用于地面适配。
4. 步行、横移和静止时始终朝向鼠标；只有实际奔跑时朝向移动方向，停跑后恢复鼠标朝向。
   按住 L 可指定独立注视；B 切换装饰性动作细节，射击后坐力和受击仍然生效。
   行走示例展示自由摆臂；奔跑示例每五秒切换空手与携枪；蹲伏示例展示独立观察。

抵肩静息 / 瞄准
---------------
AnimationSettings.ReadyPitch 默认 45°，现有 TacticalProfile 同步为 45°。
持枪且未瞄准时，保留朝向目标的水平转向，以水平线为基准下压枪口，枪托保持肩部接触，双手保持握点。
该角度不叠加鼠标目标的俯仰；Aim 从 0 到 1 时平滑切换到真实目标方向。
实际武器的 WeaponPoseDriver 复用骨骼系统 ReadyPitch；射击意图同样抬枪，
冲刺、换弹、投掷和收枪继续使用原状态覆盖。动画核心仍不依赖枪械或玩家输入。

蹲伏静息 / 半跪
  静止蹲伏默认进入右膝着地、左脚向前支撑的半跪；后脚收回，脚趾支撑，躯干保持较直。
  进入时先调整前脚，再收后脚并落膝；重新移动或转身时抬膝，将当前脚位交回步态规划器。
  蹲伏移动继续使用低姿步态；半跪属于基础姿态，不受 B 键细节开关影响。
  TacticalProfile -> Settings -> Kneeling 可调整 LeftKneeDown、进入/退出时间、站距和膝部离地间隙。
  KneeClearance 是膝关节中心到地面的距离，用于给网格厚度留空间，不是膝盖皮肤悬空高度。
  单独的 KneelingPoseModel 只生成姿态；它使用 IGroundProbe 检查膝盖、前脚和后脚的地面。
  目标不可达时保持原来的低姿，离地或传送时清除旧接触，根节点移动仍由外部移动器负责。
  CurrentPose.KneelWeight / KneeContactWeight / KneeContact 提供姿态及接触状态。

本轮加入的动作细节
  左右脚实际支撑阶段驱动骨盆横移、胸髋反向扭转和落脚压缩。
  起步、刹停和转弯根据滤波后的实际加速度/转向速度产生身体惯性。
  头部先于胸腔转向，颈部分担注视角度；蹲伏和射击时补偿胸腔倾斜。
  肩带参与摆臂、抬枪和伸手；手臂采用弧形轨迹、不同肘部弯曲和腕部滞后。
  停步后摆臂弹簧继续收敛，行走/奔跑和持枪姿态之间平滑过渡。
  常规上半身基准前倾 30°，骨盆下压至腿长的 15%，双膝明显屈曲、前后错脚。
  当前骨架相较上一版再降低骨盆约 7 cm；站立、步行和半跪持枪均使用抵肩准备姿态。
  StandingLean 表示合成后的基准前倾，胸腔不再抵消其中一部分；瞄准、呼吸、受击仍可叠加。
  实际奔跑时降低武器，换弹按阶段释放握点；无需按住瞄准键才能抵肩。
  持枪时进一步减小胸髋扭转、骨盆横移和侧倾，头部保持观察目标。
  一个步态相位统一决定支撑、摆动与腾空；基础步频由速度/步长决定，再乘 GaitSpeedMultiplier（当前 1.5）。
  步行、跑步、蹲行和停步收脚均加快至原来的 1.5 倍；基础上限 3.2 步/秒对应当前实际上限 4.8 步/秒。
  当前 2.8 m/s 跑步约 4.5 步/秒，支撑占周期 36%，双脚离地比例保持约 28%；脚道、骨长约束与移动速度不变。
  步行/跑步脚道分别为腿长的 14%/10%，沿运动方向定义，保留脚部净空；不复用肩宽或静息脚位。
  静息前后错步为腿长的 42%，横向距离为 20%；停步后逐脚恢复，保留 30° 前倾与低骨盆。
  跑步身体升降来自同一支撑/腾空相位；这是视觉腾空，不改变移动器的 Grounded 或重力。
  抬脚同时受实际骨骼可达性约束：绑定器测量左右大腿/小腿长度，步态根据合成髋位与短时位移预测释放支撑脚。
  MinimumKneeBend 保留膝部弯曲余量（默认 30°），MaximumFootTrail 限制脚相对自身髋部的后拖（默认腿长 43%）。
  FootReleaseLookAhead 最多预判 0.1 秒，且不超过原定抬脚时刻；转身超过 MaximumPlantedTurn（默认 55°）也会释放脚锁。
  提前释放只改变当前脚的支撑/摆动状态，不重置全局步态相位；稳态跑步仍保持原有步频和腾空。
  支撑脚锁定世界位置；离地后的起点和落点偏移随根节点平移，避免身体前进而空中脚仍拖在原地。
  落点沿运动方向按单腿可达范围缩短，保留窄脚道；接触时沿当前轨迹落地，不突然换成新的速度预测点。
  LandingRetargetSpeed 限制落点重定向速度（默认每秒 2 倍腿长），收脚最后三分之一逐渐固定落点。
  半跪交接保留当前脚位，在收脚前段渐进恢复正常后拖范围；腾空脚不再通过额外压低骨盆掩盖不可达目标。
  上半身侧倾结合实际下半身姿态：双脚中点相对骨盆偏右时，躯干适度左倾，反之亦然。
  Details.FootBalanceWeight 控制反馈权重（默认 0.65，0 关闭）；MaximumFootBalanceLean 为反馈上限（默认 8°）。
  FootBalanceDeadZone 忽略腿长 2.5% 以内的中点偏移；双脚对称时，支撑脚交替不会额外制造左右摇摆。
  持枪准备时反馈乘以 0.75，瞄准再乘 FootBalanceAimWeight（默认 0.4）；跑步腾空时减弱，真正离地时平滑消退。
  BodyPoseModel.ApplyBalance 在半跪/步态确定最终脚位后，将脚位反馈与原有转向/加速惯性合入同一个侧倾弹簧。
  倾斜分配给脊柱和胸腔，随后再计算头部稳定、抵肩和手部目标；不会改变骨盆、脚位或已有的腿部可达约束。
  开火冲量统一传到武器、双手和肩胸；方向性受击叠加到躯干，头部命中另有局部反应。
  互动增加准备、注视、移重心、肩带前伸、弧形伸手以及接触后的局部运动。
  呼吸随运动强度变化，停下后缓慢恢复；精确瞄准/互动时减小幅度。
  VariationSeed 控制每个角色可复现的呼吸相位和待机观察差异。
  摆动脚加入脚掌转动和脚趾弯曲；支撑脚继续保持原有世界位置锁定。
  没有增加网格面数，Prototype03 仍是 3,284 三角面。

可复用资产
  Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab
    仅骨架、程序化动画和示例武器，不绑定输入或移动方式。
  Assets/Game/ProceduralAnimation/Profiles/TacticalProfile.asset
    步幅、抬脚、蹲伏、瞄准、持枪位置和后坐力参数。
    设置在控制器初始化时复制，各角色的模拟状态互不共享。
    修改配置后重新启用 ProceduralAnimator，让新参数生效。

整体握曲
  LimbTarget.Curl 为 0..1：0 张开，1 最大整体握曲；它与腕部朝向、肘部 IK 分开。
  WeaponRig.LeftCurl/RightCurl 控制示例武器；游戏武器使用 WeaponAssetProfile.supportHandCurl/primaryHandCurl。
  换弹阶段使用 ReloadStageSetting.handCurl；InteractionRequest.Curl / InteractionProfile.Curl 指定互动手型。
  武器/互动先确定最终手目标，再由 UpperBodyModel.FinalizeHands 统一平滑，TransformPoseWriter 统一输出。
  Prototype03 使用 GripCurl_L/R 四级渐进 BlendShape，保持 22 根骨骼、3,284 三角面；支持左右手独立变化。
  Tools / KOCP / Animation / Build Prototype03 Hand Shapes 可重建形变；重建角色时也会调用同一作者工具。
  运行时只设置各 Renderer 的权重，不修改共享 Mesh；更换 sharedMesh 时重新识别通道。
  其他模型可采用相同通道约定；合并或裁切换装网格时必须同时保留并重映射 BlendShape 顶点增量。
  没有这些通道的模型仍可运行手腕 IK，但不会产生整体握曲。

步态参考
  Arellano & Kram (2011), The effects of step width and arm swing on energetic cost and lateral balance during running:
  https://pubmed.ncbi.nlm.nih.gov/21316058/
  采用狭窄但非零的移动脚道；本项目参数是动画调校值，并非所有人的生理定值。

职责与依赖方向
  玩家 / AI / 网络 / 回放
       -> AnimationInput（实际世界速度、着地、蹲伏、奔跑、瞄准、持枪、世界目标点）
       -> ProceduralAnimationController
            GaitPlanner         骨骼可达性预判、世界空间脚锁、随身体收脚、单一相位和停步归位
            LegReach            实测大腿/小腿的可达范围、膝部弯曲余量与落点约束；不写骨骼
            MotionContext       实际速度、加速度、转向速度、运动强度的过滤
            BodyPoseModel       蹲伏、重心、腿部可达性、脊柱瞄准
            KneelingPoseModel    静止半跪、接地规划、进入/退出和步态脚位交接
            LookPoseModel       独立注视、头颈分配、视线稳定和转身建议
            SecondaryMotionModel  独立呼吸、待机观察、重心细微变化
            UpperBodyModel      手部控制权的组合：互动 > 握持 > 自由摆臂
            ArmPoseModel        肩带、肘部、腕部和自由摆臂
            WeaponPoseModel     三种持枪姿态及武器惯性
            RecoilModel         武器与肩胸共用的视觉后坐力状态，使用 PoseSpring
            HitReactionModel    方向性受击与头部反应，不接管脚步或角色位移
            InteractionModel    准备 / 伸手 / 保持 / 收回状态和事件
            PoseComposer        统一参考姿态和坐标空间的组合数学
       -> CharacterPose
       -> ICharacterPoseSink / TransformPoseWriter
       -> ITwoBoneSolver / TwoBoneIKSolver
       -> 骨骼 Transform

  IGroundProbe：只负责查询地面；默认实现 PhysicsGroundProbe。
  HumanoidRigBinding：编辑时绑定语义骨骼并保存参考姿态，运行时读取尺寸。
  ProceduralAnimator：Unity 生命周期与上述模块的连接，不移动角色，不读键鼠。
  Samples/CharacterMotor：独立 CharacterController 示例，只处理移动、碰撞、胶囊和朝向。
  Samples/TacticalDemoInput：Input System 示例，将移动结果转为 AnimationInput。
  Runtime 程序集不引用 Samples、Input System 或 Animation Rigging。

  调度顺序固定为：运动上下文 -> 动作阶段/步态 -> 呼吸和注视意图 -> 躯干及腿部可达性
  -> 半跪姿态及脚位 -> 受击与武器躯干准备 -> 头颈补偿 -> 肩臂 -> 武器目标 -> 互动手覆盖
  -> TransformPoseWriter 一次性还原参考姿态、执行四肢 IK 并输出骨骼。
  IWeaponPoseModifier 标识外部武器所有者：接入 GameWeaponController 后跳过内置武器求解。
  PrepareBody 在头颈/肩臂求解前准备持枪转体；ModifyPose 只生成武器与握持/换弹目标。
  两个阶段均接收核心已过滤的同一份输入和时间步；互动手最后覆盖，避免被持枪层抢回。
  动画核心不写骨骼 Transform；武器层可操作武器零件，不能另写角色骨骼。
  肩骨变化后的上臂位置通过 PoseComposer.ArmPoint 计算，与实际骨架输出保持一致。

接入已有控制器（最少用法）
  将 Tactical Prefab 放入场景，移动它的根节点。
  ProceduralAnimator.StateSource 留空；在自己的 Update 中提供状态：

    procedural.SetInput(new AnimationInput {
        Velocity = measuredWorldVelocity,  // 使用实际位移速度，碰墙时不会原地迈步
        Grounded = isGrounded,
        Crouch = crouchAmount,              // 0..1，来自实际姿态/胶囊状态
        Sprint = isRunning ? 1 : 0,
        Aim = isAiming ? 1 : 0,
        Weapon = weaponEquipped ? 1 : 0,
        AimPoint = worldAimPoint
    });

  或让自己的 MonoBehaviour 实现 IAnimationStateSource，并拖到 StateSource 字段。
  ProceduralAnimator 在 LateUpdate 中读取最新状态、计算姿态并写骨骼。
  玩家、AI、回放可以各自实现状态源，不需要修改动作核心。
  瞄准超过躯干的角度限制时，由移动/朝向控制器旋转角色根节点。
  可选输入 LookPoint / LookWeight 指定独立注视目标；不提供时仍兼容原来的调用代码。
  CurrentPose.SuggestedTurnDegrees 提供超限时的转身建议，动画核心不移动根节点。
  SuppressDetails 可用于 A/B 对比，保持脚步、蹲伏、持枪和互动的基础功能。
  Details 设置中的 Weight 可按角色风格调整整体细节幅度。

射击与互动
  procedural.Fire(); 只触发视觉后坐力和 Fired 事件；命中、弹药、音效由玩法层处理。
  武器系统通过 Fire(RecoilImpulse) 提供本枪的局部位移/角度峰值、恢复频率、累计上限及肩胸比例。
  VisualRecoilMultiplier（当前 1.5）在 RecoilModel 中统一放大位移、角度、累计上限和肩胸反应。
  脊柱/胸腔沿同一后坐冲量后仰与恢复，瞄准或关闭装饰细节时仍响应；不另加反应控制器，也不改变射速和弹道后坐力。
  GameWeaponController 每次接受射击只调用一次；WeaponPoseDriver 消费 CharacterPose 的后坐力结果，
  不再维护另一套视觉后坐力。WeaponState 中的准星偏移属于射击判定，不驱动骨骼弹簧。
  procedural.Hit(worldTravelDirection, strength, HitRegion.Torso / Head / LowerBody) 触发受击。
  方向是冲击传播方向；强度限制在 0..2。可从任意伤害、AI 或回放系统调用，动画核心不依赖伤害系统。
  当前 GameWeaponController 适配 Combatant.Damaged，将命中方向和护甲/生命伤害转为受击输入；
  禁用时解绑，重新启用或更换 Combatant 时重绑。ResetSimulation 同时清理后坐力和受击。
  procedural.BeginInteraction(new InteractionRequest(HandSide.Left,
      new Pose(target.position, target.rotation), .3f, .35f, .3f));
  返回 false 表示正在互动或目标超出手臂初始可达范围。
  InteractionContact 在首次到达保持阶段时触发；玩法层在这里确认开门/拾取等行为。
  InteractionCompleted 在收回完成时触发。CancelInteraction 会平滑收回。
  UpdateInteractionTarget 更新移动目标；玩法层应持续检查可达性，必要时取消或重新定位角色。
  事件表达动画阶段，不自动保证游戏对象可用或物理接触成立。
  手部目标使用腕关节位置和世界空间握持坐标：+Z 从腕部指向手指，+Y 为掌面法线。
  TransformPoseWriter 从参考姿态校准骨骼轴，限制腕部弯折，并将旋前/旋后分配给前臂。
  不再把握点旋转直接当作 T 姿势手骨的旋转偏移。脚部目标仍使用角色参考轴。
  InteractionRequest.PrepareTime 默认为 0.1 秒；接触仍在 Reach 完成时触发一次。
  ApproachOffset 和 ContactOffset 是相对于目标旋转的向量，分别定义接近弧线和保持阶段位移。
  已提供 Interaction_Press / Pull / Pickup 三个 InteractionProfile 资产，可由 InteractionTarget 引用。
  这些配置描述动画，按钮、门和物品本身仍由玩法层在事件中处理。
  CancelInteraction 在准备/伸手/保持期间都能平滑收回，不会补发未发生的接触事件。

替换实现与手动模拟
  核心可直接 new ProceduralAnimationController(metrics, settings, ground, grips)，
  然后 Evaluate(frame, input, deltaTime)。它不接触 GameObject、输入设备或物理引擎。
  每次返回同一份 CharacterPose 对象以避免逐帧分配；需要保留历史时自行复制数值。
  ProceduralAnimator.Initialize(groundOverride, sinkOverride, solverOverride)
  可替换地面服务、整套姿态输出或双骨 IK。
  这些覆盖项须在首次初始化之前注入，例如在禁用对象上配置并调用 Initialize 后再激活。
  自动模式关闭时，由调用者执行 Evaluate(input, dt)，不要同时执行两套更新。
  传送/重生后调用 ResetSimulation；大距离位移也会自动重建落脚点。

迁移到另一副骨架
  角色根节点位于地面，+Y 向上、+Z 向前；根节点及祖先只允许正的等比缩放。
  使用单位缩放的骨骼和 T 姿势。四肢每条链须是直接父子的上段、下段、末端三关节。
  HumanoidRigBinding 的菜单 Map Humanoid and Capture Bind Pose 可通过 Avatar 自动映射。
  没有 Humanoid Avatar 时也能手动配置 Bones，再执行 Capture Manually Bound Rest Pose。
  必需：Hips、Spine、Chest、Head、双侧 Upper/Lower Arm、Hand、Upper/Lower Leg、Foot。
  可选：Neck、左右 Shoulder、左右 Toes。缺少颈骨时注视全部交给 Head；缺少肩骨/脚趾时省略对应细节。
  BoneId 原有前 16 个编号保持不变；旧 16 槽绑定自动补齐空的可选槽，不在运行时重新抓取参考姿态。
  要启用已有骨架上的可选骨骼，在参考姿态下重新执行 Map Humanoid and Capture Bind Pose。
  核心不依赖节点名称，不假定骨骼局部旋转轴；绑定会保存局部/模型参考姿态。
  武器根节点必须直接挂在角色根节点下，不能挂在手上，否则会形成求解依赖环。
  双手通过武器的 RightGrip / LeftGrip 跟随；StockContact 定义枪托接触点。
  基础原型的默认枪托位置兼容旧资产；米制武器从 WeaponAssetBinding 传入真实标记。
  MatchCharacterSize 启用时按腿长适配，否则保留米制尺寸。
  默认武器偏移为当前 Prototype03 配置；另一骨架的左右朝向、比例和武器可能需要调整。
  若要接入 Animation Rigging，可实现另一个 ICharacterPoseSink，将目标传入约束；
  当前版本无需安装该包，使用解析双骨 IK，不会新增包依赖。

姿态所有权
  当前版本完全程序化，不依赖动画片段。
  ProceduralAnimator 启用时暂停绑定的 Animator，禁用时恢复参考姿态和 Animator 原启用状态。
  不要让其它 LateUpdate 脚本同时写同一套骨骼。
  若要叠加现有 Animator 动画，需要另写混合输出适配层，而不是同时启用两个骨骼写入者。

范围与调试
  已实现本需求的六种动作和基础斜坡落脚；这是可扩展的原型动作系统。
  IK 不负责角色导航、完整物理动力学、碰撞避障或自动弯腰够取地面物品。
  互动目标应处于当前姿态的手臂可达范围，靠近/蹲下由玩法层发起。
  当前支持整体握曲，尚无逐指独立动画、布娃娃、跳跃/攀爬或移动平台的脚部跟随。
  未着地时释放脚部锁定；外部系统仍负责重力、着地和根节点运动。
  原型采用 Transform 和主线程射线，未做 Jobs/Burst 或大量人群性能优化。
  速度应与配置步幅匹配；异常高速度/大跨度地形会受到 IK 长度限制。
  deltaTime 最大按 0.1 秒处理，长时间挂起后建议重置模拟。
  Samples 的胶囊高度对应这副 1.8m 骨架；迁移尺寸时同时调整移动器胶囊参数。

验证与重建
  Unity 菜单：Tools / KOCP / Animation / Build Tactical Animation Demo
  菜单会生成/覆盖上述演示资产，但保留已有 TacticalProfile 设置；修改演示前请另存副本。
  Window / General / Test Runner 可运行 Kocp.ProceduralAnimation.Tests。
  Tools/TacticalAnimation/build_and_test.ps1 在隔离项目中构建并验证，保留主编辑器会话。
  Tools/TacticalAnimation/RegressionTestResults.xml 是本次动画与武器回归报告。
  本次 152 项测试覆盖 12 种武器抵肩与握点、后坐力/受击、30/60/120 FPS 步频与腾空、腕部弯折、
  运动中线脚道、停步错脚、握曲蒙皮、互动手型恢复、半跪、脚部锁定、弹药守恒、换弹和切枪；未做大量角色性能测试。
  LegReachRegressionTests 逐帧检查实际骨骼长度、目标可达性、后拖距离、脚锁和脚位连续性，包含横移、后退、突然反向、
  转弯、原地转身、鼠标转向、起停、蹲站切换、斜坡及 0.65/1/1.5 倍角色缩放；非后拖方向的超限也会提前抬脚。
  修复前后的测量见 Tools/TacticalAnimation/LegReachValidation.json。
  FootBalanceTests 检查反向倾斜、对称脚位下的稳定性、平滑回正、重置、瞄准/腾空衰减及旋转/缩放一致性。
  Tools/TacticalAnimation/FootBalanceComparison.png 对比同一横移动作关闭和开启脚位反馈的实际蒙皮结果。
  AnimationIntensityTests 验证三种移动的实际落脚频率、连发累计上限以及瞄准时真实胸腔反应均按 1.5 倍变化。
  Tools/TacticalAnimation/RecoilComparison.gif 对比当前角色在相同射击序列下的 1 倍 / 1.5 倍视觉后坐力。
  Tools/TacticalAnimation/TacticalFixesReview.gif / .png 是本次十二组实际动作预览，数据见 TacticalFixesValidation.json。
  Unity 菜单 Tools / KOCP / Animation / Review Tactical Fixes 使用游戏角色并逐帧 BakeMesh 渲染；
  再运行 python Tools/TacticalAnimation/render_tactical_fixes.py 合成 GIF 与对照图。
  Tools/TacticalAnimation/PoseReview.png 由 Unity BakeMesh 真实导出生成，用于检查六种蒙皮姿态。
  Tools/TacticalAnimation/MotionReview.gif 是八组真实蒙皮的动态预览，覆盖自由摆臂、起停、观察和互动。
  重建脚本同时导出压缩的 MotionReview.json.gz；执行 python Tools/TacticalAnimation/render_motion.py 更新 GIF。
  动态预览菜单：Tools / KOCP / Animation / Export Dynamic Pose Review。
  Python 预览工具需要 numpy 和 Pillow；运行游戏本身不需要 Python。

Ragdoll handoff
---------------
HumanoidRagdoll owns a single animation-to-physics handoff through ProceduralAnimator.PhysicsOwnsPose. It creates 15 rigidbodies once from semantic bind-pose data and suspends root movement/input/weapon writers during incapacitation. RagdollDamageAdapter bridges DamageableTarget events; game buses can call Activate and ResetToAnimation directly. CharacterDemo: F6 knock down observed actor, F7 reset actors. Setup and limitations: Docs/character-ragdoll.md.

Procedural throwing
-------------------
ThrowMotionModel is the single owner of throw phases and skeletal trajectories. BeginThrow composes torso/arms with existing locomotion, kneeling and weapon poses; ThrowReleased is emitted after the single TransformPoseWriter applies IK. ProceduralThrowAdapter only forwards that event to the existing throwable spawn/stock transaction. No coroutines, duplicate animation clocks or secondary bone writers are used. Throwing blocks reload/fire/equip/interaction conflicts and is cancelled by ragdoll, disable or reset. Settings: AnimationProfile.Settings.Throwing. Full setup: Docs/procedural-throw-animation.md. Playable scene: Assets/Scenes/CharacterDemo.unity（F4 切换投掷训练）.
