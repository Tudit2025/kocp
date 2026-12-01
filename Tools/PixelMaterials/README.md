# 像素材质库

材质库覆盖 `Docs/materials-plan.md` 中的 24 类材质和 73 个已明确的表面变体。服装与普通场景表面使用 URP Lit，三种皮肤复用原材质并使用 `KOCP/Character Flat Skin`，两种发光表面使用 `KOCP/Pixel Emissive`。另有一个共享角色描边效果材质，存放于 `Effects`，不计入表面变体。支援箱等级色、消耗品识别色保留待定。

## 使用

- 材质：`Assets/Art/PixelMaterials/Materials`，按 Scene、Character、Props 分类。
- 贴图：`Assets/Art/PixelMaterials/Textures`，漫射与法线分开存储；同结构的变体共享法线。
- 预览图片：`Assets/Art/PixelMaterials/Preview/MaterialGallery.png`；陈列场景按需生成，不保存 `.unity`。
- 全部材质预览：`Assets/Art/PixelMaterials/Preview/MaterialGallery.png`。
- 近景预览：`Assets/Art/PixelMaterials/Preview/MaterialCloseup.png`。
- Unity 菜单：`Tools > KOCP > Pixel Materials > Open Gallery`，临时生成陈列并更新预览图片。

## 像素密度

| 项目 | 规格 |
| --- | --- |
| 实际单位 | 1 Unity 单位 = 1 米 |
| 平铺周期 | 3.2 × 3.2 米 |
| 漫射 | 32 × 32，10 px/m，单格 10 cm |
| 法线 | 64 × 64，20 px/m，单格 5 cm |
| UV0 | 沿表面每 1 米对应 1 个 UV 单位，可超出 0–1 |
| 材质 Tiling | X、Y 均为 0.3125 |
| 采样 | Point、Repeat、开启 Mipmap、关闭各向异性、无压缩 |
| 颜色空间 | 漫射 sRGB；法线线性数据并按 Normal Map 导入 |

贴图分辨率和 UV 尺度共同决定密度。普通模型的 0–1 UV 不一定代表一米；直接把材质赋给任意缩放的模型不能自动保证密度。

静态模型可以选中物体后执行 `Tools > KOCP > Pixel Materials > Create Metre UVs for Selected Static Meshes`。工具按当前世界尺度创建新的网格资产并替换所选物体的网格引用，保留原模型资产，通过每个三角面的投影让 UV 边长等于表面米数。共面三角形保持连续，转折面可能出现纹理接缝；修改物体缩放后需要重新生成。该工具适用于这批材质的静态低多边形模型，不处理蒙皮模型；角色应在建模阶段按静止姿态制作具有相同密度的 UV，并为服装纹理安排合适方向。

预览中的 2.4 米平台、0.8 米方块与 1 米低多边形球已设置米制 UV。远处 Mipmap 会合并细节，10／20 px/m 指最高细节层密度。白色球场标线的细窄形状应由模型几何决定。

## 生成方式

自然表面使用 Poly Haven 的 12 套漫射与配套 OpenGL 法线源文件，原图保持不变。漫射先在线性空间做区域平均，再按变体底色映射为少量明暗色阶；法线单独缩至 64 × 64，并重新归一化向量。源素材的图案统一映射到 3.2 米周期，属于本项目的风格化处理，并未逐一保留扫描素材原始物理尺寸。

格纹、运动服拼色与条纹、树叶色块、屋瓦、毛发、织带以及简单涂层使用确定性的规则图案。规则材质的法线来自独立的周期高度函数，未从漫射亮度直接推导。皮肤、细布、金属与塑料的凹凸强度保持较弱；玻璃和发光表面使用平法线。

金属使用金属度参数；喷漆表面按非金属漆层处理。玻璃提供基础透明和反光，尚未实现折射。自发光材质直接输出表面颜色与发光颜色，不接收光照，也不投射阴影；照亮其他物体需要另外配置灯光，Bloom 也需在场景中另外启用。预览场景使用 Neutral 色调映射显示 HDR 高亮。

皮肤直接输出配置中的单一肤色，不采样颜色纹理或法线，不接收光照、阴影及雾；几何仍参与深度遮挡。三种皮肤的原贴图引用与导入标准保留，作为库内数据来源，不影响纯色结果。重建库时保留现有材质 GUID，并恢复纯色 Shader 与配置色。

`Effects/M_CharacterOutline.mat` 使用 `KOCP/Character Outline`，默认淡红色 `(1, 0.58, 0.62, 0.8)`、宽度 2 屏幕像素。它是一个共享屏幕效果，无表面纹理和米制 UV 要求，不能为每件衣服另建副本。PC/Mobile Renderer 上的 `CharacterOutlineFeature` 读取角色可选标记，关闭时不提交效果 Pass；启用时共享一个可见角色遮罩并绘制外轮廓。

## 重新生成

1. 修改 `Tools/PixelMaterials/materials.json` 中的颜色、光滑度、法线强度等参数。
2. 首次制作或缓存缺失时，在项目根目录执行 `python Tools/PixelMaterials/fetch_sources.py`。
3. 保存当前未命名场景，再执行 Unity 菜单 `Tools > KOCP > Pixel Materials > Rebuild Library and Gallery`。
4. 执行 `python Tools/PixelMaterials/verify_library.py` 检查输出尺寸、导入设置、材质引用和预览文件。

生成器仅更新本材质库的命名资产，保留现有资产 GUID；在这些生成资产上手工修改的设置会在重建时被覆盖。手工调整版本请另存副本。

生成时还会检查网格的 UV 边长、法线向量长度、Shader 错误和材质像素密度，并写入 `Assets/Art/PixelMaterials/BuildReport.json`。

## 素材来源

Powered by [Poly Haven](https://polyhaven.com/)。下载的表面素材采用 [CC0 授权](https://polyhaven.com/license)。具体素材页面、下载 URL 和 SHA-256 校验值记录在 [sources.json](sources.json)。下载器只使用公开 API 获取指定的素材，并校验提供方的 MD5。

原始文件保存在 `Tools/PixelMaterials/.cache`，不导入 Unity，也不进入 Git；可用下载脚本重新取得。项目中的低分辨率 PNG、材质、预览图片及其 `.meta` 文件均应保留在版本控制中。
