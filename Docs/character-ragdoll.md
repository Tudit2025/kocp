# 角色失能与 Ragdoll 接入

## 已接入的行为

- `DamageableTarget` 生命归零触发 `Incapacitated`，`RagdollDamageAdapter` 将其转换为物理接管。非致命受击仍使用原有程序化受击动画。
- 战斗状态位于 `Combat/Runtime`，布娃娃伤害适配器位于 `Combat/ProceduralAnimation`；生命复位不再修改角色根节点朝向，出生点与朝向由重生或场景流程设置。练习靶的旋转倒地使用显式 `TargetFallPresentation`。
- `HumanoidRagdoll` 从现有语义骨架创建 15 个刚体、14 个受限关节和简化碰撞体；不增加骨骼，不改变网格。初始化一次，活着时刚体为 kinematic 且关闭碰撞。
- 接管保留当前姿态，继承角色速度，并在受击部位施加方向性冲量。站立、奔跑、半跪和换弹共用同一入口。
- `ProceduralAnimator.PhysicsOwnsPose` 阻止自动和手动 IK 写入；暂停状态输入源、武器姿态驱动、移动组件和角色根碰撞体。失能期间不能射击、换弹、切枪。
- 武器跟随强手，保持失能瞬间的持握偏移；当前没有独立掉枪物理。
- `ResetTarget()` 同步恢复动画、碰撞和失能前各组件的启用状态。停用角色用于对象池回收时也清理物理状态。恢复是重生/演示复位，不是起身动画。

## 游戏总线接口

核心组件不依赖生命系统、输入系统或总线实现，游戏状态层可直接调用：

```csharp
// 全部使用世界空间；速度 m/s，冲量 N*s。
ragdoll.Activate(currentVelocity, hitDirection.normalized * 28f, hitWorldPoint);
// 重复失能通知返回 false，不重复建刚体或叠加冲量。

// 重生前先复位物理，再由游戏移动系统设置出生位置。
ragdoll.ResetToAnimation();
// 若同时使用 DamageableTarget，调用它的 ResetTarget() 即可同时恢复生命和动画。
```

`StateChanged(bool)` 供 UI、音效、网络或状态机订阅。单独调用 `Activate` 不修改生命值，适合眩晕、击倒等非死亡失能。

`SuspendBehaviours` 添加自定义 motor、NavMeshAgent、AI 或其他改写角色根 Transform 的组件。动画状态源和姿态修改器会自动加入；不要把 ragdoll 自身或伤害适配器加入暂停列表。外部直接改写根节点的系统也必须遵守失能状态。

## 资产与演示

已接入 `Player_Weapons.prefab`、`Player_Appearance.prefab` 和统一 `CharacterDemo.unity` 的角色；构建器通过 `CharacterRagdollSetup.Configure` 保留配置。

- 运行 `CharacterDemo.unity`，按 **F6** 使当前观察角色失能倒地，按 **F7** 复位所有角色。
- 当前启动场景 `ParkVisualReview.unity` 通过同一角色预制体接入；按 **F6** 倒地，按 **Home** 复位。
- 真实交火耗尽生命同样触发 ragdoll；原有目标重置入口同样有效。
- Inspector 可调整 `TotalMass`（默认 72 kg）、`MaximumImpulse`、`MaximumInheritedSpeed`、`PhysicsLayer`；伤害适配器上的 `ImpactImpulse` 控制击倒冲量。

## 物理约定与边界

- 使用均匀正缩放和已捕获的骨架 rest pose；在初始化物理之前设置角色缩放，不在模拟中改变缩放。关节参考姿态由 bind pose 建立，初始化后恢复当前显示姿态。
- 地面/掩体需要真实 Collider，并允许与 `PhysicsLayer` 碰撞。单个角色内部碰撞忽略；不同角色和环境仍正常碰撞。
- 每个刚体使用 12 次位置、4 次速度求解和 speculative CCD，关节开启有限投影防止分离，限制解穿透速度，允许物理自然休眠。
- 失能时打开蒙皮 `updateWhenOffscreen`，防止尸体离开原根节点包围盒后被错误裁切；复位恢复原设置。
- 此版本是失能后完全物理接管，不含主动平衡、联网物理同步、尸体回收调度或起身动作。少量角色可直接使用，多角色战场应由上层管理尸体数量和生命周期。

参考：[Unity 6.3 关节与 Ragdoll 稳定性](https://docs.unity.com/en-us/engine/6000.3/manual/physics-section/physics-overview/ragdoll/ragdoll-stability)、[CharacterJoint API](https://docs.unity.cn/6000.0/Documentation/ScriptReference/CharacterJoint.html)。

## 验证与预览

`RagdollTests` 使用独立物理场景实际步进，覆盖姿态接管、非致命/致命区分、站立/半跪/奔跑倒地、缩放、关节分离、地面碰撞、重复通知、组件状态恢复和换弹中断。`RagdollLifecycleTests` 进入真实 Play Mode，验证死亡、动画组件开关及对象池复用。

本次动画、武器、外观回归 **194/194 通过**，其中 ragdoll 专项 **10/10 通过**。报告：[RagdollValidation.json](../Tools/TacticalAnimation/RagdollValidation.json)；效果：[站立、半跪、奔跑倒地 GIF](../Tools/TacticalAnimation/RagdollReview.gif)。

预览导出入口：`Kocp.Weapons.Editor.RagdollReview.ExportBatch`。仅在隔离 Unity 项目运行；迁移入口为 `Kocp.Weapons.Editor.CharacterRagdollSetup.UpgradeBatch`。
