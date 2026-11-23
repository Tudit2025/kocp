# 地图场景物件原型库

按 [场景物件清单](../../Docs/map-scene-objects.md) 制作的低多边形静态资产，覆盖 120 个条目，展开为 465 个组合体、组件和形状变体。当前为第二版几何细化，全部预制体的实际可见网格面数均达到第一版的 2 倍以上。

## 第二版精细度

总三角面从 106,286 增至 674,708，约为第一版的 6.35 倍，单个预制体最多 16,504 个三角面。面数统计按每个预制体各计一次，只统计可见网格，不计碰撞体或重复保留的网格子资源；不代表某张地图实际摆放后的总面数。

- 硬表面加入真实倒角和转角面，圆柱端部加入收边；圆弧、球体、树冠增加轮廓分段。
- 家具增加扶手、横撑、板缝、脚垫、螺栓；箱柜增加边框、铰链和连接件。
- 建筑增加前立面窗洞、门板与把手、窗框和窗台、墙脚和转角压边、檐口、屋脊、落水管及烟囱帽。
- 车辆改为倾斜风挡和收窄车顶，增加轮眉、轮胎轮廓、轮毂辐条、胎面块、格栅、雨刷与门把手。
- 植被增加根部与分枝、树冠分簇；雕像增加局部轮廓，部分设施增加固定件。

[同机位近景对比](detail-review.html) 包含 12 组实际 Unity 渲染，升级前后相机、光照和材质保持一致。全部 465 项面数变化见 `Assets/Art/MapProps/DetailComparison.csv`，第一版基线为 `detail-baseline-v1.json`。

## 使用

- 预制体：`Assets/Art/MapProps/Prefabs`，按原清单的 15 个场景分类。
- 公园拼装示例：`Assets/Art/MapProps/Preview/ParkAssembly.unity`。
- 分类陈列场景：`Assets/Art/MapProps/Preview/*Gallery.unity`，每个物件前的三位编号对应资产索引。
- 中文条目、变体、预制体路径、尺寸、面数及材质对应：`Assets/Art/MapProps/AssetCatalog.csv`。
- 检查报告：`Assets/Art/MapProps/BuildReport.json`。
- 精细度对照：`Assets/Art/MapProps/DetailComparison.csv`；近景原图位于 `Preview/Detail`。
- 图片预览：同一 `Preview` 目录中的 PNG；`ParkTopDown.png` 为 75° 俯视，`MaterialDetail.png` 用于检查像素密度。
- Unity 菜单：`Tools > KOCP > Map Props > Open Park Assembly`，附加打开示例。

直接将 Prefab 拖入场景。1 Unity 单位为 1 米；根缩放保持 `(1,1,1)`。地表模块的铺设面为 Y=0；组合体以落地位置为原点。屋顶、篮板、栏杆等单独组件保留装配时的高度，方便与同组组件按共同原点对齐。CSV 尺寸包含可见几何，不代表占地网格。

## 材质和密度

所有表面直接引用 `Assets/Art/PixelMaterials/Materials` 中已有的配套材质，不创建材质、不修改材质参数、不通过脚本另行改色。UV0 以米计量，沿每个三角面的 UV 边长与模型表面边长一致；沿用配套材质的 3.2 米平铺周期，漫射 10 px/m、法线 20 px/m。缩放模型后需重新生成米制 UV。

水面暂用现有 `Glass_BlueGrey`，没有水体着色器。花朵、球场线、导视文字和装饰色复用现有植被、涂层、布料、喷漆材质；文字使用简单几何像素字形。支援箱采用已有橄榄绿喷漆，未擅自定义等级色。

## 可编辑结构和限制

- 同一物件按材质合并网格，门扇、屋顶、顶板、箱盖、旋翼等必要组件单独分组，保留编辑轴心。房屋门口和窗洞使用实际几何开口。
- 实体部分使用静态 MeshCollider；植被细叶、细绳网、路面标线和标牌文字通常只显示。栅栏使用简化阻挡面。不可直接作为非运动学 Rigidbody 使用。
- 车辆、门、无线电、发光棒、计时牌等是静态美术模型；开门和开箱状态为独立预制体，未包含驾驶、开合逻辑、拾取、复活或 Boss 机制。
- 灯罩/荧光棒复用发光材质，只显示表面自发光；地图作者自行布置照明。水面无波浪、流动或折射，帐篷和简易洞穴只用于布景。
- 这批用于地图搭建和风格验证，尚未制作 LOD、遮挡烘焙、光照贴图专用 UV、角色碰撞专项调优或平台性能分级。细网格、文字和组合体会增加三角面与渲染批次数。
- 预览地板、编号、灯光属于陈列场景；不会放进单个物件的 Prefab。

## 重建和验证

`catalog.json` 保存清单与变体定义；`Assets/Editor/MapProps` 保存确定性的建模及导出代码，不依赖额外建模插件。

1. 保存未命名场景后执行 `Tools > KOCP > Map Props > Rebuild Library and Previews`。
2. 执行 `python Tools/MapProps/verify_assets.py`，检查清单覆盖、材质白名单、网格引用、索引、预览场景和 UV 校验报告，并从实际保存的网格索引缓冲核对每项面数至少为第一版的 2 倍。
3. 如果要复核本次制作前的材质文件，可执行 `python Tools/MapProps/verify_assets.py --baseline Temp/MapPropsMaterialBaseline.json`。该临时基线不作为版本库依赖。
4. 执行 `python Tools/MapProps/make_detail_review.py`，更新本地对比页面。首次升级保留的 `*_Before.png` 与 `*_Camera.json` 不应覆盖，它们用于以后与第一版按相同视角比较。

重建只更新该生成库的命名资产，保留已有 GUID。第二版保留了第一版全部 1,001 份已有资产元数据；原地图中的引用无需替换。手工编辑过的 Prefab 或网格应另存到生成目录外，以免重建覆盖。重建不自动删除移出清单的旧资产；验证器会指出清单和输出数量不一致，供人工处理。

首次制作在 `Temp/PixelMaterialBake` 的隔离 Unity 项目中生成和渲染，再同步 `Assets/Art/MapProps` 回主项目，未操作正在编辑的地图。
