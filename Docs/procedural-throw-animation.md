# 程序化投掷动画

## 唯一实现及职责

| 模块 | 职责 |
| --- | --- |
| `ProceduralAnimation/Runtime/Core/ThrowMotionModel.cs` | 唯一投掷阶段时钟、躯干姿态、左右手轨迹及恢复曲线 |
| `ProceduralAnimationController` | 与行走、跑步、半跪、头部观察及武器持握合成同一个 `CharacterPose` |
| `TransformPoseWriter` | 唯一动画骨骼写入；共用既有两段 IK、手腕限幅及手掌握持形变 |
| `ProceduralAnimator` | 写完 IK 后发出一次 `ThrowReleased`，提供实际手掌释放位置、方向与角色速度 |
| `Throwables/Animation/ProceduralThrowAdapter` | 将释放事件转发给既有 `ThrowableLauncher`；更新手中物品显示，无动作计时或骨骼写入 |
| `ThrowableLauncher` / `ThrowSession` | 弹体生成、库存、冷却和成功提交，继续使用同一发射事务 |
| 示例输入 / 轨迹提示 | 提交动作请求、读取动画与弹道数据；不实现另一套挥臂动作 |

项目原有 Throwables 模板只包含即时发射和物理效果，没有骨骼投掷实现。模板现在使用本动画入口，并复用 `CharacterMotor`；已移除样例中单独实现的角色移动。

## 动作与时序

1. 蓄势：肩胸向投掷手一侧转动，肘部后收，手臂抬至头侧。
2. 挥臂：躯干前倾、反向转动，手臂沿头顶弧线伸出，手掌逐渐张开。
3. 脱手：在完整 IK 写入后获取实际手掌位置；生成弹体成功才扣库存并启动冷却，引信仍由弹体启动。
4. 随动：手臂向前下方、身体中线另一侧继续运动。
5. 收手：平滑回到持枪或空手姿态。

默认时长分别为蓄势 `0.24 s`、挥臂 `0.18 s`、随动 `0.16 s`、收手 `0.30 s`，脱手位于约 `0.42 s`。配置入口是 `AnimationProfile.Settings.Throwing`。所有手臂位移按实际骨骼长度缩放；支持左、右手。

跨帧越过脱手点时，会先输出脱手姿态并消费唯一释放事件，再推进随动，避免从下一阶段的手部位置生成弹体。时间推进遵守现有动画系统的单帧 delta 上限。

下半身继续由现有步态、腿长约束和半跪系统控制。持枪时另一只手保持持握，枪械随动作略微降低；头部继续使用现有观察合成。

## 接入角色或游戏总线

已有投掷物系统的角色添加 `ProceduralThrowAdapter`，指定 `Animation`、`Launcher`、`Hand`，以及可选的无碰撞 `HeldVisual`。

```csharp
// 输入、AI 或游戏总线在按下/下达指令时调用一次。
bool accepted = throwAdapter.TryThrow(worldDirection);

// 没有使用 Throwables 模块时，可直接请求纯动画并订阅脱手事件。
animator.BeginThrow(new ThrowRequest(worldDirection, HandSide.Right));
animator.ThrowReleased += release =>
{
    // release.Pose.position 是实际手部 IK 写入后的世界释放点。
    // release.Direction 是本次锁定方向；release.Velocity 是脱手帧角色速度。
};
```

每个角色选择一个释放事件消费者。使用 `ProceduralThrowAdapter` 时，由它调用 `TryThrowFrom`，输入层只发起动画请求。

`CancelThrow()` 平滑收手；`CancelThrow(true)` 立即取消，用于失能、禁用和重置。取消发生在脱手前不会生成弹体或扣库存；脱手后取消不会撤回已生成的弹体。

交互或换弹占用上身时拒绝新投掷；投掷期间拒绝射击、换弹、切枪与收枪。使用可选的 `IUpperBodyActionGate` 让游戏层提供许可条件，动画核心不引用枪械或投掷物程序集。

## 试玩与验证

打开 `Assets/Game/Throwables/Preview/ThrowableSample.unity`：WASD 移动、Shift 奔跑、Ctrl 半跪、左键开始投掷、R 补充投掷物。按住和松开左键都不会再次投掷。

`ThrowMotionTests` 检查左右手、帧率、阶段顺序、释放唯一性、取消与真实骨长约束。`ProceduralThrowTests` 检查真实 IK 释放点、移动速度继承、库存提交、武器仲裁、各武器的另一只手持握以及 ragdoll 中断；Play Mode 测试检查禁用和复用后的事件清理。

2026-11-30 在 Unity 6000.3.29f1 隔离项目中验证：动画、武器、外观、投掷物与玩家提示共 269 项回归通过；合入最新提示模块变更后，投掷与提示来源的 41 项专项复验通过（两者有重叠，不相加）。报告为 `Tools/TacticalAnimation/ThrowRegressionTests.xml` 和 `ThrowAnimationTests.xml`。

工作区最终版角色 Prefab 与场景另通过 4 项复验，覆盖组件引用、鼠标按下唯一发射、真实弹体飞行与引信结算、禁用后复用。报告为 `Tools/TacticalAnimation/ThrowSampleTests.xml`。

真实蒙皮与物理弹体预览：`Tools/TacticalAnimation/ThrowAnimationReview.gif`，包含站立、半跪、移动与持枪四组。导出入口为 `Kocp.Throwables.Editor.ThrowAnimationReview.ExportBatch`，再运行 `python Tools/TacticalAnimation/render_throw_animation.py` 合成预览；请在隔离项目运行批处理导出。
