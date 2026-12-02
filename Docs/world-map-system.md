# 有界分块地图

地图平面使用 XZ，单块固定为 **200 × 200** 单位。`MapLayout` 按 `x + z * width` 保存地块定义，运行时只生成一份本体地图。两个方向均首尾相接，支持负坐标、非零地图原点、角落和一次跨越多圈。

## 运行用例

打开 `Assets/Scenes/WorldMapDemo.unity`，或菜单 `Tools > KOCP > Scenes > 04 World Map Lab`，按 Play。地图在 Start 时根据 `Assets/Game/WorldMap/DemoLayout.asset` 拼装：3 × 2 块、600 × 400 单位、三种地块；道路在四边与对侧衔接。

| 操作 | 验证内容 |
| --- | --- |
| WASD / Shift | 移动 / 加速；越界保留朝向与移动速度，相机连续跟随 |
| 1 | 东边界：对侧靶子的拷贝位于右侧；向右走返回西侧 |
| 2 | 北边界：向前走回南侧 |
| 3 | 东北角：同时按 W、D，两个方向同时折回 |
| 4 | 西边界：观察移动靶子穿越边界及其同步拷贝 |
| 鼠标左键 | 点击靶子扣除本体 25 点生命，显示命中本体还是拷贝；受击粒子同步 |
| E | 半径 32 的范围攻击；同一物体的多个碰撞体只结算一次 |
| R | 重置靶子生命；拷贝的颜色与碰撞状态随本体恢复 |

青色细线标记地块接缝。HUD 显示本体坐标、越界次数、拷贝数和最近一次交互。玩家拖尾用于检查越界是否产生长条拉伸。靶子转动只在本体执行。靶子死亡后关闭碰撞并变暗，R 可以恢复。

重建入口：`Tools > KOCP > World Map > Build Test Scene`。重建会覆盖本用例的布局、地块、材料和测试场景；正式地图应另建 Layout 与 Tile 资产。

## 职责与依赖

| 模块 / 类型 | 职责 |
| --- | --- |
| `Kocp.WorldMap` / `MapTopology` | 纯几何：折回、地块坐标、最近拷贝位置、观察窗口覆盖的平移编号 |
| `MapLayout` / `MapTileDefinition` | 布局与地块预制体配置；地块局部原点在左下角 |
| `MapWorld` / `IMapChunkProvider` | 本体地块生成与回收、显式实体注册；加载失败保留已有地图 |
| `MapEntity` | 本体身份、越界、交互分发、表现版本；不拥有生命或输入 |
| `MapReplicaSystem` / `IMapReplicaFactory` | 按观察窗口创建和回收拷贝；覆盖四边、角落及超过一圈的视野 |
| `MapReplica` / `MapVisualSnapshot` | 本体表现快照与代理碰撞体，不运行本体的游戏脚本 |
| `MapInteraction` / `IMapEffectReceiver` | 单次交互去重与权威结算入口 |
| `MapCameraAnchor` | 订阅越界事件并平移外部相机；自定义相机可订阅同一事件重置平滑历史 |
| `Kocp.WorldMap.Combat` | 将 `damage` 交互交给既有 `DamageableTarget`，复用原有生命与伤害事件 |
| `Kocp.WorldMap.Samples` | 测试输入、相机、靶子表现；玩家运动使用既有 `CharacterMotor` |
| `Kocp.WorldMap.Editor` | 创建用例资产与场景 |

核心程序集不引用战斗、角色、AI、Input System 或 Samples。没有全局地图单例。`Bind(world)` 让多个独立地图可共存；复制体不是额外的实体注册项。

## 接入地块和物体

1. 创建占地 `[0,200] × [0,200]` 的地块预制体，保持地块根节点单位缩放与零旋转。地形、道路接缝由地块内容约定保证。
2. 创建 Tile 资产并绑定预制体。创建 Layout，填写尺寸和每格的 Tile；地图必须是完整矩形，缺失引用会在构建前报错。
3. 场景放置 `MapWorld` 并指定 Layout。World 只支持平移，运行中不要移动其原点；默认全部本体地块常驻，当前没有异步流式卸载。
4. 动态物体添加 `MapEntity`，生成后显式 `Bind(world)`。默认自动越界。静态地块根节点由 World 添加身份并关闭越界。嵌套实体独立产生拷贝，不会重复出现在父实体的拷贝里；独立移动物体建议放在地块根节点之外。
5. 放置 `MapReplicaSystem`，绑定 World、Observer，并设置 `ViewRadius`。它是观察点周围的 XZ 半宽，需覆盖相机可见范围、阴影和最大交互距离；系统不会从任意自定义镜头自动推导范围。小地图及远视野可以生成多圈，单实体超过 4096 张拷贝会拒绝配置。
6. 加减子物体、替换骨架、添加或删除组件后，调用 `MapEntity.InvalidatePresentation()`；普通位移、骨骼姿态、材质属性和显隐每帧同步。

## 交互标准

```csharp
// 每次攻击/爆炸创建一个事务，同一次攻击的所有碰撞结果共享它。
var interaction = new MapInteraction();
foreach (var hit in Physics.RaycastAll(ray, distance))
{
    var endpoint = MapInteractions.Find(hit.collider);
    endpoint?.Apply(new MapEffect("damage", 25, hit.point, attackOrigin,
        impulse, attacker), interaction);
}
```

本体根节点上的 `IMapEffectReceiver` 负责执行具体效果。复制体只把世界命中点和效果起点减去自己的平移偏移，再交给同一个本体；方向、冲量、发起者不变。`MapInteraction` 按本体引用去重，不使用跨攻击的永久缓存。散弹的每颗弹丸若应独立结算，需各用一个事务。范围攻击先选同一本体最近的命中，再计算衰减，范例见 `MapDemoControls.Blast`。

拾取、开关、治疗、推力等可用新的 Kind 与接收器接入。地块根节点作为一个身份时，其所有子碰撞体共享一次结算；独立可交互对象应拥有自己的 MapEntity。

现有枪械的概率命中使用 `DamageableTarget.Active` 与本体坐标；旧投掷物也有自己的查询接口。它们**不会自动接入新地图**。本用例通过统一地图入口调用既有伤害系统。后续接入枪械、爆炸或 AI 时，需要在各自适配层处理拷贝身份与邻近位置；`MapTopology.NearestImage` 可提供目标的最近映像。不要将复制体注册为另一个 DamageableTarget。

默认拷贝有静态代理碰撞体，供射线、范围检测及角色阻挡使用；物理碰撞回调、自动推箱子和两侧刚体之间的连续求解不自动转发。需要这些行为时，在适配层将碰撞转换为 MapEffect，并在本体上施力。核心不冒充一个跨边界的第二物理世界。

## 表现与生命周期

默认同步 Transform 层级、Mesh / SkinnedMesh / BlendShape、Renderer 材质与 PropertyBlock、渲染层、显隐、Sprite、LineRenderer、TrailRenderer、Light、Collider、ParticleSystem 粒子。动画在本体求值，复制体直接取结果。骨骼、LOD 和粒子设置由克隆时的 Unity 引用重映射保留。

拷贝在未激活的临时父节点下生成，移除 MonoBehaviour、Animator、Rigidbody、Joint、AudioSource、Camera 等，然后启用。临时副本上的组件会立即移除，避免延迟销毁期间触发生命周期；不会在原对象上删组件。此流程依赖 Unity 对[未激活克隆生命周期](https://docs.unity.cn/6000.3/Documentation/ScriptReference/Object.Instantiate.html)的约定，并有 Awake/OnEnable 计数回归。

粒子按本体的播放状态和粒子数据同步，不重新发射独立的一份。原生粒子拖尾通过 `BakeTrailsMesh` 快照展示，使用主相机；多相机、VFX Graph、特殊后处理、布料、音频空间环绕或脚本驱动的其他原生状态需要实现 `IMapReplicaPresentation` / 自定义 Factory。修改粒子模块配置后应使表现失效重建。

越界会平移世界空间 LineRenderer、TrailRenderer 与粒子位置。Unity 公共 API 不提供原生粒子拖尾历史的平移：世界空间粒子拖尾在本体越界时清空历史，避免长条；要求拖尾完全连续时使用局部粒子拖尾或 TrailRenderer。地形原生数据若更换，也应重建表现。

停用、销毁、切换地图或重建地块会立即停用相关拷贝并释放资源。交互状态始终只在本体执行。当前实现优先正确性与可接入性，未加入对象池；大规模动画实体应按需求替换拷贝工厂并做性能预算。

## 验证

```powershell
powershell -ExecutionPolicy Bypass -File Tools/WorldMap/build-and-test.ps1 -CopyBack
python Tools/Architecture/verify_boundaries.py
```

脚本在 `Temp/SystemRefactorValidation` 隔离副本中生成场景、运行地图与架构/移动/战斗回归；成功才回写本功能资产与 Build Settings。Unity Test Runner 中筛选 `Kocp.WorldMap.Tests` 可运行本模块；包含进入真实 Play Mode 的场景用例。日志和 XML 位于 `Logs/WorldMap`。
