程序化战术动画 / Prototype 02
============================

开始使用
1. 打开 Assets/ProceduralAnimation/TacticalAnimation_Demo.unity，按 Play。
2. WASD 移动，Shift 奔跑，Ctrl 或 C 蹲伏；鼠标定位，右键瞄准，左键射击表现。
   Tab 收起/拿出武器，E 与橙色按钮互动，需要进入手臂可达范围。
3. 后排六个角色自动展示行走、奔跑、射击、蹲伏、蹲伏移动和伸手互动。
   左前方低顶区域用于检查蹲伏通行和阻止站起，右前方斜坡用于地面适配。

可复用资产
  Assets/ProceduralAnimation/Prototype02_Tactical.prefab
    仅骨架、程序化动画和示例武器，不绑定输入或移动方式。
  Assets/ProceduralAnimation/TacticalProfile.asset
    步幅、抬脚、蹲伏、瞄准、持枪位置和后坐力参数。
    设置在控制器初始化时复制，各角色的模拟状态互不共享。
    修改配置后重新启用 ProceduralAnimator，让新参数生效。

职责与依赖方向
  玩家 / AI / 网络 / 回放
       -> AnimationInput（实际世界速度、着地、蹲伏、奔跑、瞄准、持枪、世界目标点）
       -> ProceduralAnimationController
            GaitPlanner         世界空间落脚、交替迈步、落地和停步归位
            BodyPoseModel       蹲伏、重心、腿部可达性、脊柱瞄准
            UpperBodyModel      摆臂、双手握持、互动手部覆盖
            RecoilModel         解析阻尼弹簧
            InteractionModel    伸手 / 保持 / 收回状态和事件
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

射击与互动
  procedural.Fire(); 只触发视觉后坐力和 Fired 事件；命中、弹药、音效由玩法层处理。
  procedural.BeginInteraction(new InteractionRequest(HandSide.Left,
      new Pose(target.position, target.rotation), .3f, .35f, .3f));
  返回 false 表示正在互动或目标超出手臂初始可达范围。
  InteractionContact 在首次到达保持阶段时触发；玩法层在这里确认开门/拾取等行为。
  InteractionCompleted 在收回完成时触发。CancelInteraction 会平滑收回。
  UpdateInteractionTarget 更新移动目标；玩法层应持续检查可达性，必要时取消或重新定位角色。
  事件表达动画阶段，不自动保证游戏对象可用或物理接触成立。
  手部目标使用腕关节位置、角色标准轴向旋转；武器握点也是腕关节目标。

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
  核心不依赖节点名称，不假定骨骼局部旋转轴；绑定会保存局部/模型参考姿态。
  武器根节点必须直接挂在角色根节点下，不能挂在手上，否则会形成求解依赖环。
  双手通过武器的 RightGrip / LeftGrip 跟随。武器尺寸按腿长比例适配。
  默认武器偏移为当前 Prototype02 配置；另一骨架的左右朝向、比例和武器可能需要调整。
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
  当前没有手指动画、布娃娃、跳跃/攀爬或移动平台的脚部跟随。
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
  Tools/TacticalAnimation/TestResults.xml 是本次测试报告。
  Tools/TacticalAnimation/PoseReview.png 由 Unity BakeMesh 真实导出生成，用于检查六种蒙皮姿态。
