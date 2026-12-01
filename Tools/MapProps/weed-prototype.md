# 程序化草叶试制

按[地面立体杂草标准](../../Docs/ground-weed-production-standard.md)制作的静态几何试件。单叶使用四个薄三角截面与一个尖端，沿三次贝塞尔曲线弯曲，截面逐渐收窄并轻微扭转。全部表面闭合，使用现有 `M_Foliage_Green`，没有新增材质、贴图或顶点改色。

## 实际输出

| 资产 | 三角面 | 导出顶点 | 网格包围盒宽 × 高 × 深 | 用途 |
| --- | --- | --- | --- | --- |
| `P_weedblade_Single` | 22 | 66 | 0.037 × 0.324 × 0.181 m | 单叶形状、折脊与厚度检查 |
| `P_weedshort_A` | 220 | 660 | 0.339 × 0.313 × 0.431 m | 10 片长短不同的草叶组成的小草丛 |

包围盒包含埋入地表约 8 mm 的根部。根节点单位缩放，每个 Prefab 一个渲染器，不带碰撞体；接收阴影，关闭投射阴影。UV0 使用共享米制映射，保持漫射 10 px/m、法线 20 px/m。导出顶点数包含 UV 和面法线拆分。

![单叶与草丛 Unity 实际渲染](../../Assets/Art/MapProps/Preview/WeedPrototype.png)

[单叶近景](../../Assets/Art/MapProps/Preview/Detail/weedblade_Single_Close.png) · [单叶背面](../../Assets/Art/MapProps/Preview/Detail/weedblade_Single_Rear.png) · [草丛近景](../../Assets/Art/MapProps/Preview/Detail/weedshort_A_Close.png) · [75° 俯视](../../Assets/Art/MapProps/Preview/Detail/weedshort_A_Top75.png) · [90° 俯视](../../Assets/Art/MapProps/Preview/Detail/weedshort_A_Top90.png)

![草斑与人物比例参照](../../Assets/Art/MapProps/Preview/WeedPatch.png)

草斑预览使用相同草丛、单位缩放和随机朝向，带最小间距、局部密度变化和留白；人物为现有 1.8 m 素体。预览地面、人物、相机和灯光均只存在于预览场景，不进入草叶 Prefab。

## 使用和重建

- 单叶：`Assets/Art/MapProps/Prefabs/Nature/P_weedblade_Single.prefab`。
- 草丛：`Assets/Art/MapProps/Prefabs/Nature/P_weedshort_A.prefab`。
- 展示图片：`Assets/Art/MapProps/Preview/WeedPrototype.png`（场景按需生成）。
- 草斑图片：`Assets/Art/MapProps/Preview/WeedPatch.png`（场景按需生成）。
- 重建菜单：`Tools > KOCP > Map Props > Rebuild Weed Prototype`。

`Assets/Editor/MapProps/ScenePropWeeds.cs` 负责生成几何。`Blade` 参数包含高度、宽度、厚度、弯曲距离、叶尖下垂、扭转、截面数、根部位置和朝向。`Sample` 定义单叶参数，`ShortBlades` 定义 10 片叶子的组合，固定种子为 2719，不修改 Unity 全局随机状态。

`ScenePropWeedBuilder.cs` 负责现有材质绑定、Prefab 导出、预览和报告。重建仅更新两个试制资产及其预览、索引，已有网格和 Prefab 标识保持可引用。完整地图物件重建也包含这两个条目。

## 验证与功能边界

生成阶段检查闭合边、相邻面绕序、正体积、退化三角形，并使用既有校验检查法线、切线、材质白名单与米制 UV。实际统计见 `Assets/Art/MapProps/WeedPrototypeReport.json`，UV 最大边长误差约为 `2.98e-8 m`。

这是编辑期程序化生成的静态网格，尚未接入运行时风动、角色压草和 LOD。单叶生成参数与场景散布、渲染、角色动画相互独立，可以继续扩展。
