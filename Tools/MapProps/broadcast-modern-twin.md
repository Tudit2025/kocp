# ModernTwin 高杆公园广播喇叭

按用户选定的第 3 组参考制作：深色细长杆身、两只背向浅色圆号角，以及顶部带护笼的警示灯。直接拖入场景即可作为公园步道、广场或水岸的静态广播设施使用。

| 项目 | 数据 |
| --- | --- |
| 资产编号 | 466 |
| Prefab | `Assets/Art/MapProps/Prefabs/Park/P_broadcast_ModernTwin.prefab` |
| 网格 | `Assets/Art/MapProps/Meshes/SM_broadcast_ModernTwin.asset` |
| 外包尺寸 | 宽 0.716 m × 高 4.800 m × 深 1.246 m |
| 地脚底座 | 0.5 m × 0.5 m，占地中心为根原点；底面 Y=0 |
| 可见三角面 | 7,948，预算 3,500–8,000 |
| 渲染组件 | 17 个，按组件和配套材质合并 |
| 碰撞体 | 4 个简化静态 MeshCollider，分别用于杆体底座、两只号角和警示灯 |
| 贴图密度 | 漫射 10 px/m；法线 20 px/m |

游戏内尺寸根据高挑广播设施的比例设定，并非从参考照片测量。两只号角口径约 0.716 米、口沿 32 段；内壁和卷边具有实际厚度，包含中央驱动筒、安装支架、转轴紧固件及短导线。杆身保留法兰、四角地脚、检修盖和顶部接线。

## 组件与摆放

| 子组件 | 轴心和朝向 |
| --- | --- |
| `Body` | 落地原点，杆体与基础 |
| `SpeakerFront` | `(0, 3.79, -0.13)`，朝本地 -Z、向下 10° |
| `SpeakerRear` | `(0, 3.55, 0.13)`，朝本地 +Z、向下 10° |
| `Beacon` | `(0, 4.33, 0)`，警示灯安装处 |

根缩放保持 `(1,1,1)`；调整整体朝向时绕 Y 轴旋转。需要不同杆高时修改生成器尺寸并重新生成，避免非均匀缩放影响米制像素密度。组件轴心用于编辑和后续接入，当前未配置动画。

## 材质对应

| 部位 | 既有材质 |
| --- | --- |
| 杆身、灯座和护笼 | `PaintedMetal_Charcoal` |
| 号角壳体、内壁与支架侧板 | `Polymer_Ivory` |
| 支撑连接与螺栓 | `Metal_Gunmetal`、`Metal_Silver` |
| 导线与检修盖密封边 | `Rubber_HardBlack` |
| 地脚基础 | `Concrete_Light` |
| 警示罩和发光带 | `PaintedMetal_Yellow`、`Emissive_WarmWhite` |

全部直接引用配套材质，没有新增或改色。参考照片中的橙色透明灯罩改用库内黄色表面与暖白发光带表达；当前没有橙色透明玻璃效果。声音、警示灯闪烁、实际照明及联动触发不包含在静态物件内。

## 预览和重建

- [整杆预览](../../Assets/Art/MapProps/Preview/BroadcastModernTwin.png)
- [顶部近景](../../Assets/Art/MapProps/Preview/Detail/broadcast_ModernTwin_Head.png)
- [背面近景](../../Assets/Art/MapProps/Preview/Detail/broadcast_ModernTwin_Rear.png)
- [地脚与检修盖](../../Assets/Art/MapProps/Preview/Detail/broadcast_ModernTwin_Base.png)

预览图片为 `Assets/Art/MapProps/Preview/BroadcastModernTwin.png`，陈列场景按需生成，物件同时加入 ParkGallery 和 ParkAssembly。独立预览中的底板与灯光不在 Prefab 内。

Unity 菜单 `Tools > KOCP > Map Props > Rebuild Modern Broadcast Pole` 可单独重建。建模代码为 `ScenePropBroadcast.cs`，生成与预览代码为 `ScenePropBroadcastBuilder.cs`；两者位于 `Assets/Editor/MapProps`。完整库重建也覆盖该物件。验证命令和通用要求见 [制作标准](../../Docs/map-prop-production-standard.md)。

## 参考来源

造型参考 [Mothership 关于 Bidadari 公园 Alkaff Lake 的报道](https://mothership.sg/2024/09/alkaff-lake/) 中的警示系统照片，页面署名 Photo from PUB；[原图](https://static.mothership.sg/1/2024/08/Warning-System.jpg)。照片仅用于观察形态，未作为贴图或打包进 Unity 资产。
