# 动态草控制器

适用于 Unity 6000.3 / URP 17.3 的草地交互。GPU 负责风动和局部弯折；CPU 管理最多 64 个角色影响体，统一向每组草地的共享运行时材质上传参数。每丛仍为 220 三角面、660 个导出顶点。

## 资源与演示

- 演示场景：`Assets/Game/Vegetation/Preview/DynamicGrassDemo.unity`，进入 Play 后循环播放微风、行走压草和恢复。
- 动态 Prefab：`Assets/Game/Vegetation/Prefabs/P_WeedShortDynamic.prefab`。
- 材质：`Assets/Game/Vegetation/Materials/M_GrassDynamic.mat`。
- 运行时代码：`Assets/Code/Vegetation`。
- 重建菜单：`Tools > KOCP > Vegetation > Build Dynamic Grass Demo`。
- 动画与说明：`Tools/Vegetation`。动画由 Unity 实际渲染帧编码。

动态网格保留原草丛的形状、米制 UV0、配色和贴图，增加 UV3 的叶长、柔度、相位、高度，以及 UV4 的单叶根部坐标。UV2 留空。包围盒向每侧增加 0.5 m，以容纳当前限制下的摆动。

## 职责划分

| 部分 | 职责 |
| --- | --- |
| `GrassInteractionModel` | 固定槽位、角色 ID、输入校验、更新超时和权重恢复；不访问场景与渲染器 |
| `DynamicGrassController` | Unity 生命周期、风场参数、材质绑定和 GPU 数据上传 |
| `IGrassEventSource` / `GrassBusConnection` | 总线适配接口与订阅管理；不依赖特定事件库 |
| `DynamicGrass.shader` | 世界空间风场、按叶长弯曲、局部径向推开、移动方向偏移和高度过滤 |
| `GrassInteractionDemo` | 独立示例事件源与人物行走；位于 Samples 程序集，核心控制器不依赖人物动画 |

## 接入游戏总线

在现有总线外包一层实现 `IGrassEventSource` 的适配器，转发三类事件：

| 事件 | 数据与约定 |
| --- | --- |
| `InteractorUpdated` | `GrassInteractorState`：稳定角色 ID、世界脚下位置、世界速度、影响半径、强度、垂直容差 |
| `InteractorRemoved` | 角色 ID；用于离开范围、死亡、销毁或解除交互 |
| `WindChanged` | `GrassWindState`：水平风向、摆幅、频率和阵风强度 |

所有回调在 Unity 主线程执行。位置数据建议每帧或至少 10 Hz 更新，静止角色也发送心跳；超过 0.5 秒没有更新会开始退出，避免失效角色留下永久弯折。高度使用脚下位置，不传胶囊体中心或骨盆位置。

```csharp
// 初始化时绑定：busAdapter 由项目自己的游戏总线适配器实现。
grassController.Bind(busAdapter);

// 没有总线时，也可以直接调用同一组输入接口。
bool accepted = grassController.UpsertInteractor(new GrassInteractorState(
    actorId, feetWorldPosition, worldVelocity,
    radius: 0.65f, strength: 1f, heightTolerance: 0.55f));

// 角色离开时，开始平滑恢复。
grassController.RemoveInteractor(actorId);

// 更换或解除事件源。
grassController.Bind(null);
```

64 个槽位包含正在恢复的角色。第 65 个实体更新返回 `false`，不会抢占已有角色；经总线转发的失败次数可读取 `RejectedUpdates`。每次更新复用同一角色 ID。64 是每个控制器的容量设置，不是经过性能测试确定的上限。

同 ID 的大幅位置跳跃会从新位置重新建立影响，避免跨地图扫过。多个影响体可以同时作用，最终弯折角度有上限。垂直距离超过指定容差的角色不影响该草叶。

## 待实现：按区块限制交互

用户指定后续应按草地区块限制交互，以减少逐顶点的影响体检查。目前保留 64 个实体容量，Shader 遍历至最后一个占用槽位，跳过末尾空槽；尚未按空间区块筛选角色。公园场景的 ParkGrassField 另行提供区块视锥剔除及 GPU 实例绘制。

后续修改搜索 `TODO(GRASS_BLOCK_INTERACTION)`，对应模型容量、控制器上传和 Shader 遍历位置。上传前按影响半径及高度容差筛选与区块相交的实体，为每区块生成紧凑列表及有效数量；Shader 按该数量遍历。跨边界实体应覆盖相交的相邻区块，并保留离区后的淡出。当前 `targets` 数组仅表示渲染器分组，不代表已经实现区块筛选。

## 配置草地

在一个对象上添加 `DynamicGrassController`，指定动态材质及本组草丛的 MeshRenderer 数组。代码初始化也可调用：

```csharp
grassController.Configure(dynamicGrassMaterial, grassRenderers);
```

控制器首次更新时创建一份组内共享的运行时材质，固定复用两个长度为 64 的参数数组。禁用时解除事件订阅、清空角色影响、恢复渲染器原材质并释放运行时材质；再次启用后重新连接保留的事件源。不同控制组使用各自的运行时材质，不竞争全局 Shader 参数。

默认在 `LateUpdate` 上传数据，位于角色位置更新之后。需要确定性回放或自行安排总线顺序时，设置 `AutomaticUpdate = false`，在发布角色状态后调用 `Tick(deltaTime)`。没有自动和手动同时驱动的需要。

编辑器离线录制可以显式调用 `Tick`；完成后调用 `ReleaseResources()`，因为非 Play 状态的普通 MonoBehaviour 不会替代录制器执行完整启停回调。

风场默认摆幅 0.025 m，频率参数 1.6 rad/s，阵风强度 0.35。根部权重为零，叶尖响应最大；单叶相位差叠加于连贯的世界风场。当前恢复是影响权重平滑消退，没有长期压痕记录。

## 动态材质扩展

这是[地面立体杂草标准](ground-weed-production-standard.md)的动态接入实现。新增资源限定在 `Assets/Game/Vegetation` 和 `Assets/Code/Vegetation`，由专用 Shader 提供变形能力。新动态材质从现有 `M_Foliage_Green` 继承贴图、平铺、颜色、法线强度与表面参数，不添加新贴图，不采用顶点改色；原 73 个像素材质及静态地图资产保持原样。

光照、深度、深度法线和投影通道调用相同的顶点变形。草叶法线和切线随弯折旋转，是低成本近似；不是物理弹性求解。短草仍默认关闭投射阴影、开启接收阴影。

当前为不透明几何草，支持当前演示的 URP 渲染。未实现运动矢量通道、烘焙光照贴图采样或目标移动平台专项验证；接入 TAA、动态模糊或其他渲染配置时需补充验证。单丛不挂更新脚本、刚体或碰撞体，不在 CPU 每帧修改网格。

## 验证

EditMode 测试位于 `Assets/Code/Vegetation/Tests/Editor`，覆盖 64 个实体及第 65 个拒绝、末尾槽位上传与清理、同 ID 更新、平滑移除、超时、大帧间隔、传送、非法输入、帧率一致性、总线解绑重连及运行时材质恢复。

编辑器构建器输出四张固定机位、关闭风动和人物显示的实际 GPU 截图：`InteractionBefore`、`InteractionPressed`、`InteractionRecovered`、`InteractionOtherFloor`。比较这些图像可检查局部压草、恢复及高度过滤；结果与网格、材质和原资产哈希验证写入演示说明。
