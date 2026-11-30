玩家视觉提示系统
================

Runtime/Kocp.PlayerVisualHints 只依赖 Unity，不引用武器、输入、动画或场景模块。
PlayerVisualHintSystem 在 LateUpdate（顺序 1200，位于射击结算之后）读取一次 IPlayerVisualStateSource，
将同一份 PlayerVisualState 分发给注册的 IPlayerVisualHint。
快照中的 Forward 为玩家世界朝向；省略时默认为世界前方，已有调用保持兼容。

PlayerSelectionRingHint：复用现有脚下圈对象及材质，以世界空间偏移跟随脚底位置。
不继承玩家朝向和缩放。Marker 应是独立的显示对象，不能指向系统或数据源的宿主。
外层 Markers 开关仍然生效；取消选中只隐藏圈，不隐藏生命 UI。

PlayerHealthHint：显示生命、头甲和躯干甲，保留现有中文格式。
可自行绘制，或关闭 AutomaticDraw，由现有 OnGUI 调用 Draw(rect, style) 嵌入原布局。
无生命数据时隐藏，生命为零时继续显示。比例会处理零上限及非法数值。

ScreenSpaceVisionHint（独立 Vision 程序集）：屏幕空间的视野遮罩。
默认前方 120 度，离脚底 1.6 米处发射水平视线；低于该高度的碰撞箱不遮挡。
前方无遮挡区域完全透明；视锥外、障碍物后方覆盖浅灰底色及 / 方向斜线。
使用 Screen Space Overlay Canvas 和不接收射线的 RawImage，不修改场景材质、
光照、地面或世界网格，也不截获鼠标输入。生命 UI 等现有 IMGUI 位于遮罩上方。

视野配置
--------
ViewCamera：投影视野的相机，支持正交和透视，也支持相机 viewport。
IgnoreRoot：忽略该根节点及子节点的碰撞体，接入时设为玩家，防止自身遮挡。
OccluderLayers：参与遮挡的物理层；默认 Physics.DefaultRaycastLayers，忽略 Trigger。
ViewAngle / EyeHeight：默认 120 度 / 1.6 米，可按角色视线高度调整。
ViewDistance：默认 0，自动覆盖当前画面；设为正数才启用额外距离限制。
RayCount：默认 1025 条视线，可在 65～4097 间调整角度采样精度及开销。
StripeSpacing / StripeWidth：斜线间距 12 像素、宽 2 像素，不随相机移动或缩放改变。
HatchColor / WashOpacity：浅灰斜线颜色、透明度与背景覆盖强度。
SortingOrder：默认 -100，其他 Screen Space Overlay UI 可以排在其上方。

PlayerVisionModel 只计算视野数据，通过 IPlayerVisionOcclusion 替换遮挡查询。
默认 PhysicsVisionOcclusion 读取碰撞体，在每次采样前同步移动碰撞体；
处理自身排除、触发器排除、查询缓冲区扩容及视线起点在外部碰撞箱内部的情况。
可见区域投影使用玩家脚底所在水平面，遮挡检测单独使用 EyeHeight；
斜线只在 UI 像素坐标中生成，不会随世界地形或物体表面弯曲。
相邻角度采样取较近的遮挡距离，避免在墙边插值漏出可见区域。
这是离散射线视野：非常远处或非常细的遮挡物可增加 RayCount 提高精度。
隐藏时复用显示资源；禁用或销毁视野组件会释放其 Canvas、材质及距离纹理。

接入方式
--------
1. 实现 IPlayerVisualStateSource.TryGetVisualState；无当前玩家返回 false。
   提供世界空间脚底位置，生命数据可省略。数据源既可为组件，也可为普通 C# 对象。
2. 用 PlayerVisualHintSystem.Bind(source) 绑定；Register(hint) 注册显示组件。
   Inspector 也可指定 SourceComponent 和 HintComponents，运行时 Bind 优先。
3. 切换玩家调用 Bind(newSource)，解绑调用 Bind(null)；旧数据会立即清空。
   自动更新默认开启。需要外部控制顺序时关闭 AutomaticUpdate 并调用 Tick()。
4. 新增提示仅需实现 IPlayerVisualHint 并注册；不修改控制器或伤害逻辑。
   Unregister 会隐藏对应提示。系统禁用、目标失效时隐藏全部，再次启用后恢复读取。

投掷曲线与落点（唯一实现）
------------------------
Trajectory/Kocp.PlayerVisualHints.Trajectory 仅依赖视觉快照与 Unity，
不引用投掷玩法、输入、角色动画或示例程序集。
ThrowPreviewModel 是唯一预览预测器；PlayerThrowPreviewHint 是唯一曲线/落点绘制器。
曲线沿用世界空间 LineRenderer，落点环沿首次碰撞面的法线贴合地面、斜坡或墙面；
这与视野的屏幕空间斜线遮罩是两个独立提示。

PlayerVisualState.ThrowPreview 是可选 PlayerThrowPreviewState，包含起点、初速度、
重力、弹体半径、引信期限、释放检查起点和物理层。为空时立即隐藏曲线与落点。
预测采用 Time.fixedDeltaTime 的重力优先积分，与现有零阻尼 Rigidbody 约定一致；
按弹体半径 SphereCast 截断到首次碰撞，忽略自身和触发器，不生成或移动真实弹体。
释放点重叠或身体到手部穿墙时不显示可投掷预览；缓冲区饱和会扩容，避免漏掉墙体。
达到引信时间或 MaxSteps 上限仍未撞击时只保留已预测曲线，不伪造落点。
这是基于当前手部位置、当前速度与当前障碍物的预测；不预测未来手部动画、
移动障碍物、反弹、滚动后的静止位置，也不表示最终爆炸中心。

Throwables/Kocp.PlayerVisualHints.Throwables 是独立适配层，只读取 ThrowableLauncher、
IThrowableAimSource 和弹体配置，不含预测或绘制逻辑，也不扣库存、不启动引信。
ThrowablePlayerVisualSource.PlayerSource 可包装已有 IPlayerVisualStateSource，
在保留血量、选中和朝向快照的基础上追加投掷信息；为空时直接读取 Launcher.Owner。
RigidbodyThrowableSpawner 的 Prefab 决定球体半径/缩放/引信和碰撞层，
ObstructionMask 用于释放许可检查；自定义 spawner 可配置 FallbackRadius/Lifetime。

接入：将 ThrowablePlayerVisualSource 设为系统的 SourceComponent，绑定 Launcher、
AimProvider；将 PlayerThrowPreviewHint 注册到系统，指定 SharedMaterial 和 IgnoreRoot。
CurveWidth、LandingRadius、LandingWidth、SurfaceOffset、LandingSegments 可调。
隐藏时复用两条线；禁用/销毁组件会释放生成对象，不销毁共享材质。
不在输入脚本、动画适配器或场景脚本中另行创建 LineRenderer 或计算投掷曲线。

Combat/ 是单独程序集的适配层，读取 DamageableTarget，不写回玩法状态，
无需引用枪械、角色动画或 Samples。
按帧采样同时覆盖受伤、护甲变化、复位、禁用及销毁，无需修改伤害事件接口。

现有场景
--------
ParkVisualReview 启动时装配系统，转交原 SelectionMarker，并显示玩家生命/护甲。
同时启用视野遮罩，相机和自身碰撞排除自动绑定；M 只控制场景标记，不影响视野。
圈沿用原网格中烘焙的位置，通过初始世界偏移保持现有外观。M 继续控制场景标记。
GunplayDemoOverlay 启动时装配生命提示，将绘制委托给 PlayerHealthHint；
切换演示视角后显示当前观察角色的数据，沿用原位置、缩放、样式和 ShowInterface。
战斗演示仅自由试玩视角启用视野遮罩，观察展示位和总览时隐藏。
这些接入在运行时创建子对象，旧场景无需重新生成或手动补挂组件。
ThrowableSample 的 Prefab/场景通过 ThrowableSampleBuilder 装配新的系统与适配层；
旧 ThrowableSampleInput.DrawTrajectory、Trajectory 字段及旧预览子对象已移除。
更新此样例资源可运行 Tools/Throwables/build-and-test.ps1 -CopyBack。

验证
----
Tests/Editor 覆盖模块依赖、单次采样、多提示注册、切换/解绑、启停恢复、
目标销毁、非法值、移动/传送/复位、父级显隐、伤害/护甲/死亡/复位。
视野测试另外覆盖角度、转向、视线高度、墙后遮挡、排除碰撞体、移动障碍物、
正交/透视投影、UI 生命周期及实际 Shader 像素读回（清晰区不变、屏幕斜线固定）。
投掷测试覆盖速度/重力、弹体半径、薄墙、查询溢出、自身/触发器排除、释放阻挡、
首次碰撞/引信期限、曲线与落点生命周期、发射数据只读、动画/冷却后的恢复和旧资源清理。
项目根目录运行 Tools/PlayerVisualHints/test.ps1，可在隔离项目中编译并运行回归。
