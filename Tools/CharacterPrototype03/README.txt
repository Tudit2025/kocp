KOCP 人物素体 03 · 成人比例独立新版

直接查看
  Preview/Prototype03_Viewer.html：双击打开，离线旋转、缩放、切换姿态、线框和纯色皮肤。
  Preview/Prototype03_Review.png：实际网格的正面、侧面、背面、三分之四、拓扑和弯曲检查。
  Preview/Prototype03_Comparison.png：与 Prototype02 同身高、同机位对照。
  Preview/Prototype03_Details.png：头部和五指近景。
  Preview/Prototype03_UnityReview.png：Unity URP 实际渲染。
    上排：T Pose、自然站姿、侧面；下排：肘膝弯曲、项目纯色皮肤、左手 GripCurl_L=100。
  References/ReferenceBoard.html：原作者公开预览图、参考用途和来源。

Unity 资产
  Assets/Art/Characters/Prototype03/Prototype03.prefab
  Unity 菜单 Rebuild Prototype 03 按需生成的临时预览
  Assets/Art/Characters/Prototype03/Prototype03.obj
  将 Prefab 拖入场景使用；预览场景前排为正式共享皮肤，后排为有光照的诊断灰模。
  场景中的 Animator 禁用以保留检查姿势；原 Prefab 的 Animator 启用，没有 Animator Controller。
  OBJ 是连续静态几何，含自定义法线；骨架、权重、Avatar 和握持 BlendShape 在 Unity 原生资产中。

规格和改进
  1.80 m、7.5 头身（头高 0.24 m）、T Pose 臂展 1.858 m。
  3,284 三角面、1,644 几何顶点；米制逐面 UV/法线接缝展开后为 9,852 渲染顶点。
  预算 3,600 面。相对旧素体 986 面增加约 3.33 倍，用于轮廓和关节结构。
  胸廓、腰部和骨盆分开塑形；改善颈肩过渡、前臂收束、膝踝和足弓。
  头部包含下颌、鼻梁、眉弓、眼窝和连接耳廓；这是低模素体，不是精雕面部。
  单个封闭连通流形网格，五指、拇指和耳廓均连接到身体；左右对称。
  保留 22 个骨架节点的名称、顺序、父子关系和 Humanoid 映射，绑定位置按新体型调整。
  单个 SkinnedMeshRenderer、单个共享材质、每顶点最多 3 骨权重。
  GripCurl_L / GripCurl_R 各 4 帧；不是独立的手指骨骼链。
  +Y 向上、+Z 向前、角色左侧 +X，单位为米。

遵循现有项目规范
  正式 Prefab 直接引用 Assets/Art/PixelMaterials/Materials/Character/M_Skin_Medium.mat。
  使用 KOCP/Character Flat Skin：纯色、不受光照，不新增皮肤贴图或材质副本。
  UV0 按静止几何作逐面米制投影，每条 UV 边与模型边等长；与共享平铺材质的尺度约定一致。
  Preview/M_DiagnosticClay.mat 只用于审阅结构，正式 Prefab 不引用它。
  本版是独立素体提案，不属于旧外观 v1 的 2,304 面完整着装预算。
  已取代 Prototype01/02；动画、武器、投掷玩家和三个演示场景使用本版绑定。

兼容范围
  可供现有 HumanoidRigBinding 重新 MapAndCapture；骨架协议一致不代表绑定矩阵完全相同。
  现有持枪、布娃娃、衣柜、AI 与投掷玩家均使用本版骨架。
  旧服装、头饰和装备按旧素体制作，迁移时需重贴合、重新转移权重并检查挂点。
  未制作独立脚趾、眼球、牙齿、面部表情或单指动画。
  UV 适用于项目的共享平铺材质，不是可独立绘制皮肤的无重叠 UV 图集。
  静止网格相交检查排除共享顶点和共面接触；不保证所有动作组合均无穿插。

重建
  python Tools/CharacterPrototype03/collect_references.py       （仅重新获取参考图时需要联网）
  python Tools/CharacterPrototype03/build_prototype.py
  python Tools/CharacterPrototype03/verify_asset.py
  powershell -NoProfile -ExecutionPolicy Bypass -File Tools/CharacterPrototype03/build_unity.ps1 -Capture
  Unity 菜单：Tools > KOCP > Characters > Rebuild Prototype 03
  浏览器检查："C:\Program Files\nodejs\node.exe" Tools/CharacterPrototype03/verify_viewer.mjs
  Python 依赖 numpy、Pillow；Unity 6000.3.29f1 / URP 17.3.0；浏览器检查使用本机 Edge 和 Node 24。
  构建在 Temp/CharacterAuthoring 隔离工程运行，不关闭已打开的 Unity。

验证记录
  Assets/Art/Characters/Prototype03/GeometryReport.json：几何、流形、对称性、预算。
  Assets/Art/Characters/Prototype03/UnityValidation.json：Avatar、绑定姿态、蒙皮、握持和米制 UV。
  Verification.json：独立读取导出数据，验证协议和静止姿态非相邻三角形穿越。
  ViewerValidation.json：实际 WebGL 像素和交互检查。
  Preview/UnityRenderValidation.json：Unity 六个视图非空且无紫色错误材质像素。

来源
  比例：Proko / Stan Prokopenko，Human Proportions – Average Figure。
    https://www.proko.com/course-lesson/human-proportions-average-figure/
    7.5 头身是绘画构造参考，不是所有成人的固定比例。
  结构观察：vukhiemton 的 Realistic Male and Female Base Mesh，Kyle DeGroot Art 的 Male Anatomy Base Mesh。
    完整原始页面和图片地址见 References/sources.json。
  参考图版权归原作者，仅用于本地研究；未下载、转换或复制其三维模型。
  成品网格、骨架布置和建模参数由本项目脚本独立生成。
