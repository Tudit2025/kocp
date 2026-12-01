# 地图场景物件原型库

按 [场景物件清单](../../Docs/map-scene-objects.md) 制作的低多边形静态资产，覆盖 123 个条目，展开为 468 个组合体、组件和形状变体。原有 465 个预制体已完成第二版几何细化；新增 ModernTwin 高杆广播喇叭、程序化单叶与低草丛试件。新增与重制资产遵循 [地图物件资产制作标准](../../Docs/map-prop-production-standard.md)。

## 第二版精细度

原有 465 项的总三角面从 106,286 增至 674,708，约为第一版的 6.35 倍，单个预制体最多 16,504 个三角面。新增资产单独统计，当前完整总量以 `BuildReport.json` 为准。面数统计按每个预制体各计一次，只统计可见网格，不计碰撞体或重复保留的网格子资源；不代表某张地图实际摆放后的总面数。

- 硬表面加入真实倒角和转角面，圆柱端部加入收边；圆弧、球体、树冠增加轮廓分段。
- 家具增加扶手、横撑、板缝、脚垫、螺栓；箱柜增加边框、铰链和连接件。
- 建筑增加前立面窗洞、门板与把手、窗框和窗台、墙脚和转角压边、檐口、屋脊、落水管及烟囱帽。
- 车辆改为倾斜风挡和收窄车顶，增加轮眉、轮胎轮廓、轮毂辐条、胎面块、格栅、雨刷与门把手。
- 植被增加根部与分枝、树冠分簇；雕像增加局部轮廓，部分设施增加固定件。

[同机位近景对比](detail-review.html) 包含 12 组实际 Unity 渲染，升级前后相机、光照和材质保持一致。原有 465 项面数变化见 `Assets/Art/MapProps/DetailComparison.csv`，第一版基线为 `detail-baseline-v1.json`；新增资产的历史面数与倍率栏留空。

## 新增高杆广播喇叭

`Assets/Art/MapProps/Prefabs/Park/P_broadcast_ModernTwin.prefab` 为约 4.8 米高的完整物件，参考用户选定的现代公园式广播杆。包括两只浅色内凹号角、深色杆身、支架、走线、检修盖、地脚连接和带护笼警示灯。朝前的号角指向本地 -Z，另一只背向并略低；两者略向下倾斜。

使用现有材质，警示灯以已有黄色表面与暖白发光带表达，不含声音、闪烁和实际灯光。该物件的预览按需生成；[整杆预览](../../Assets/Art/MapProps/Preview/BroadcastModernTwin.png)、[顶部近景](../../Assets/Art/MapProps/Preview/Detail/broadcast_ModernTwin_Head.png) 和 [物件参数与参考来源](broadcast-modern-twin.md) 可用于检查造型。

单独重建使用 Unity 菜单 `Tools > KOCP > Map Props > Rebuild Modern Broadcast Pole`，只更新该物件及相关索引、陈列和公园预览，不重建已有 465 个物件。

## 程序化草叶试件

新增 `P_weedblade_Single`（22 三角面）和 `P_weedshort_A`（10 片叶子、220 三角面），复用现有植被材质与米制 UV。通过 `Tools > KOCP > Map Props > Rebuild Weed Prototype` 增量重建；[效果、参数与使用说明](weed-prototype.md)包含单叶近景、俯视图和人物比例参照。当前为静态资产，不带碰撞体和风动。

## 使用

- 预制体：`Assets/Art/MapProps/Prefabs`，按原清单的 15 个场景分类。
- 公园拼装示例：`Assets/Scenes/ParkPrototype03.unity`。
- 分类陈列图片：`Assets/Art/MapProps/Preview/*Gallery.png`，每个物件前的三位编号对应资产索引。
- 中文条目、变体、预制体路径、尺寸、面数及材质对应：`Assets/Art/MapProps/AssetCatalog.csv`。
- 检查报告：`Assets/Art/MapProps/BuildReport.json`。
- 精细度对照：`Assets/Art/MapProps/DetailComparison.csv`；近景原图位于 `Preview/Detail`。
- 图片预览：同一 `Preview` 目录中的 PNG；`ParkTopDown.png` 为 75° 俯视，`MaterialDetail.png` 用于检查像素密度。
- Unity 菜单：`Tools > KOCP > Map Props > Open Park Assembly`，打开当前公园；陈列由重建菜单临时生成，选中物件也可用 `Assets > KOCP > Preview Selected Prefab (Unsaved)`。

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
2. 执行 `python Tools/MapProps/verify_assets.py`，检查清单覆盖、材质白名单、网格引用、索引、预览场景和 UV 校验报告；从实际保存的网格索引缓冲核对原有物件至少为第一版的 2 倍，新增物件符合 `catalog.json` 登记的面数预算。
3. 若保留了生成前的哈希基线，可使用 `--baseline <材质文件基线.json>` 和 `--guid-baseline <资产元数据基线.json>` 复核未变内容；临时基线不作为版本库依赖。本次广播杆任务保存在 `Temp/MapPropsBroadcastMaterialBaseline.json` 与 `Temp/MapPropsBroadcastGuidBaseline.json`。
4. 执行 `python Tools/MapProps/make_detail_review.py`，更新本地对比页面。首次升级保留的 `*_Before.png` 与 `*_Camera.json` 不应覆盖，它们用于以后与第一版按相同视角比较。

重建只更新该生成库的命名资产，保留已有 GUID。第二版保留了第一版全部 1,001 份已有资产元数据；原地图中的引用无需替换。手工编辑过的 Prefab 或网格应另存到生成目录外，以免重建覆盖。重建不自动删除移出清单的旧资产；验证器会指出清单和输出数量不一致，供人工处理。

首次制作在 `Temp/PixelMaterialBake` 的隔离 Unity 项目中生成和渲染，再同步 `Assets/Art/MapProps` 回主项目，未操作正在编辑的地图。
