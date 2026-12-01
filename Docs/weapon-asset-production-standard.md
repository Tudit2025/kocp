# 武器网格与材质制作规范

本批以 `C:/Users/11447/Desktop/wkp/texs_normalized` 的 12 张侧视 PNG 为造型参考。它们不导入为武器表面贴图。所有武器直接复用先前生产的 `Assets/Art/PixelMaterials` 材质及配套法线贴图，不新建材质、贴图或着色器。

## 交付与使用

- 拖入 `Assets/Art/Weapons/Prefabs/W_<图片名>.prefab` 使用；根节点米制、缩放为 1，+Z 朝枪口、+Y 向上。
- `Assets/Art/Weapons/Preview/WeaponGallery.png` 为总览图片，陈列场景按需生成；每件提供斜视、侧面、反面及枪口近景。`Tools/Weapons/review.html` 汇总配套材质、预览和尺寸来源。
- `Visual` 下按机匣、枪托、枪管、护木、弹匣、枪机等分组。弹匣、泵柄及供弹盖等活动件具有独立枢轴；简化 BoxCollider 跟随对应分件。Prefab 默认没有 Rigidbody、射击或补弹逻辑。
- `WeaponAssetBinding` 保存语义定位点；现有 `WeaponRig` 同时绑定左右腕目标、枪口与 Visual，默认右手为强手。更换人物骨架或惯用手时，仍需在骨架适配层校准手腕旋转和肩部贴合。
- 每件 `Profiles/WP_*.asset` 包含四种姿态、视觉后坐力与分阶段换弹数据。它们是资产数据，不会自动执行换弹事件、改变弹药、切换弹匣归属或恢复开火权限。

## 几何质量

沿用[地图物件网格规范](map-prop-production-standard.md)的厚度、倒角、真实开口、有效细节与网格验收要求。武器按各自尺寸制作，不能把统一显示宽度的 464 像素当成相同实物长度。

1. 轮廓来自图片；枪管、扳机护圈、枪托框架、护木开孔、导轨齿和枪口内壁必须为真实网格。不得用正反两张平面代替整枪。
2. 主要圆管采用 24 边截面，细小销钉采用 12 边，轮廓边缘保留约毫米级倒角。面数用于可见结构，不能靠无意义细分凑数。
3. 各件预算在 `Tools/Weapons/catalog.json` 中分别声明，统计渲染三角面，不计碰撞体。此次预算下限为 2,500～4,000，上限为 12,000～16,000；实际面数见 `BuildReport.json`。
4. 网格必须有有效索引、单位法线、单位切线和有限 UV，不能有零面积三角形。成品枪托至枪口长度与采用的参考长度误差不超过 3 mm。
5. 只依据单侧照片能确定外观轮廓；反面、横截面及部分操作件属于游戏美术补形。不得把这类补形描述为精确实物复刻。

## 材质复用与法线表现

严格复用原有库，所有 Renderer 的 `sharedMaterial` 必须直接引用已有 `.mat`。不创建材质副本、材质变体、专用法线贴图或着色器，不使用 MaterialPropertyBlock 或顶点颜色绘制细节阴影；原材质库的颜色、法线强度、贴图和导入设置保持不变。

| 已有材质 | 用途 |
| --- | --- |
| `M_PaintedMetal_Charcoal` | 黑色涂层机匣、金属枪托框架和护木 |
| `M_PaintedMetal_Sand` | SCAR、SARB-15 和 CROSS 对应的沙色外壳部件 |
| `M_Metal_Gunmetal` | 枪管、操作件、金属弹匣、瞄具和紧固件 |
| `M_Polymer_Black` | 握把、聚合物枪托/弹匣、部分护木及内壁 |

- UV0 以米计量，每条三角形边的 UV 长度与实际米制长度一致。沿用原库平铺值，漫射密度为 **10 px/m**，法线密度为 **20 px/m**。
- 倒角、导轨、槽口、握把筋条和机匣浅浮雕通过几何表面的法线变化产生结构光影；材质微表面使用已有的 20 px/m 法线贴图。明暗随光照变化，不把照片的阴影与高光印入漫射贴图。
- 新增浅浮雕面板与所属机匣使用相同材质。材料划分依据部件材质，不以深浅色块代替凹凸细节。
- 保留低多边形轮廓与真实开口，网格必须有完整单位法线和切线。细节表达不能以新增贴图或提高材质密度绕过复用约束。
- 参考原图仍保留在外部目录，校验值见 `Tools/Weapons/ReferenceHashes.json`。原来的武器专用 `Materials`、`Textures`、`Shaders` 目录已取消。`Preview` 下 PNG 仅为审阅截图，不参与任何表面材质。

## 动画定位与数据

遵循[武器动画标准](weapon-animation-standard.md)。`AimFrame` 与 `Muzzle` 分开，握点以手腕为目标而非握把中心。弹匣式提供 `MagazineSocket`、附着弹匣的 `MagazineGrip`、拔出方向与距离；管式提供 `LoadingPort`；供弹带式提供 `FeedTray` 和供弹盖操作点。

`SupportGrip` 在 M500 上跟随泵柄，在 MP7 上跟随前握把。操作点跟随所属活动件，`movingParts` 指定轴、视觉行程和角运动类型。这里的行程用于游戏动画，不是实物内部结构参数。

姿态使用 Aim / Sprint / Reload，Aim 同时表示默认抵肩准备姿态。换弹阶段含手角色、目标、靠近路径、双手权重、武器倾转、持续时间、事件时刻和中断标志。新弹匣、单发弹药或供弹带来源通过 `Character.Equipment.AmmunitionSource` 交给角色装备系统提供。资产生成器只为新 Profile 写入动作默认值，重建保留已调参数；玩法生成器只读取握点与动作资产。

运行时已由 `GameWeaponController`、`WeaponReloadSession` 和 `WeaponPoseDriver` 接入弹匣普通/空仓分支、管式逐发循环、弹链盖、事件去重与中断恢复。静态美术 Prefab 本身仍只提供资产数据；必须配套 `WeaponDefinition` 和角色装备节点使用。场景入口、持枪校准、玩法参数与验收见[武器进入游戏规范](weapon-game-integration-standard.md)。

## 型号与尺寸依据

| 图片 ID | 外观对应 | 采用全长 | 依据及不确定性 |
| --- | --- | --- | --- |
| 300ss | MCX Rattler LT | 0.645 m | [SIG 官方产品页](https://www.sigsauer.com/mcx-rattler-lt.html)，采用 PCB 版本；枪托外观按图片 |
| bcar | SCAR 17S | 0.978 m | [FN 产品手册](https://s3.amazonaws.com/files.ammunitiondepot.com/fn-firearms/carbines-current/fn-scar-16s-17s-nrch-owners-manual-2021.pdf)，采用伸展枪托长度 |
| bm4 | Benelli M4 | 1.016 m | [Benelli 官方产品页](https://www.benelliusa.com/shotguns/m4-tactical-semi-auto-shotguns)，40 英寸；枪托形态按图片 |
| gali | Galil AR | 0.979 m | [INDUMIL 产品目录](https://www.indumil.gov.co/wp-content/uploads/2020/02/Catalogo-de-Armas-Productos-y-Servicios-Indumil-2023.pdf)，保留图片中的短直弹匣 |
| hka | HK416 D10 | 0.797 m | [HK 官方规格表](https://hk-usa.com/wp-content/uploads/2023/09/HK416_HK416-A5-Info-Sheet.pdf)，按短枪管外观采用伸展长度 |
| hks | MP5 A3 | 0.660 m | [HK 旧型产品资料](https://s3.amazonaws.com/hk-manuals/files/Military/MP5/MP5_Presentation.pdf)，采用其中伸缩托 A5 的 660 mm 作为参考；照片类似 A3，具体版本仍待核实 |
| hkt | MP7 A1 | 0.638 m | [德国联邦国防军装备页](https://www.bundeswehr.de/de/ausruestung-technik-bundeswehr/ausruestung-bewaffnung/mp7)，伸展长度 |
| m500 | Mossberg 500 | 1.035 m | [USAF 装备年鉴](https://www.af.mil/Portals/1/documents/airman_archive/The%20Book%202011.pdf)，同类霰弹枪 40.75 英寸近似值；不视为已确认 SKU |
| rambo | M60 | 1.105 m | [USAF 装备年鉴](https://www.af.mil/Portals/1/documents/airman_archive/The%20Book%202011.pdf)，43.5 英寸；末端细小背带线不计入定尺 |
| sbar | SARB-15 外观无托步枪 | 0.700 m | [SRU 官方页面](https://www.sru-precision.com/sarb-15)，在所列 26～29 英寸范围内选取；具体上机匣未确认 |
| sr25sr93j1 | SR-25 Match | 1.105 m | [制造商旧目录存档](https://pdfcoffee.com/knights-catalog-pdf-free.html)，43.5 英寸；原图没有弹匣，为换弹接入补一个短弹匣 |
| sscm | SIG CROSS Magnum | 1.148 m | [SIG 官方发布资料](https://www.sigsauer.com/blog/sig-sauer-releases-cross-magnum-bolt-action-rifle)，45.2 英寸 |

查阅日期：2026-11-26。各件来源与估算说明也写入对应 Profile。宽度与不可见横截面不能仅由侧视图精确反推；已有官方宽度仅作外形参考，其余为美术估算。

## 重建与验收

在项目根目录执行 `powershell -File Tools/Weapons/build.ps1 -CopyBack`，或在编辑器使用 `Tools > KOCP > Weapons > Rebuild Shared Material Weapon Batch`。脚本使用项目内隔离 Unity 项目构建，不占用正在编辑的项目实例。编辑器菜单会直接重建武器输出。

构建器验证所有网格通道、米制 UV、10/20 px/m 材质密度、配套法线、三角面预算、实际长度、必要标记与活动件从属关系，并逐文件比较构建前后的材质库哈希，输出 `Assets/Art/Weapons/BuildReport.json`。发现新增材质、贴图或着色器时构建失败。

随后执行 `python Tools/Weapons/verify_assets.py`，核对外部参考图 SHA256、资产数、共用材质 GUID、预览与材质库基线，生成 `Verification.json` 和审阅页。存在 `Temp/WeaponIdentityBaseline.json` 时，额外验证 Mesh、Prefab、Profile 的 36 个 `.meta` 保持不变。没有 `Temp/WeaponMaterialBaseline.json` 时仅跳过独立脚本中的旧材质库逐文件比较；构建器仍比较当前构建前后哈希。

重建应保留 `.meta`、现有 Mesh 子资产和 Profile 身份。只回写本批武器资产及新增脚本的元数据，不覆盖地图物件、角色动画或演示场景。
