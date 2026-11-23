KOCP 人物素体试制 02：先取得网络参考，再独立重建

参考图
  References/ReferenceBoard.html：本地参考板，图片均来自作者公开页面。
  References/sources.json：作者、原始页面、图片 URL、三角面数、采用的具体特征。
  主参考为 vukhiemton 的 Low Poly Male Character Base，公开元数据为 674 三角面。
  辅助参考为 Huge_Man 的 530 三角面素体，以及 vukhiemton 的 188 三角面大形。
  参考图用于结构和低面数处理；根据后续要求，本模型已调整为更接近成人的 7.2 头身。

成品入口
  Assets/Art/Characters/Prototype02/Prototype02.prefab
  Assets/Art/Characters/Prototype02/Preview/Prototype02_Preview.unity
  Assets/Art/Characters/Prototype02/Prototype02.obj
  Preview/Prototype02_Viewer.html：离线 WebGL 预览，可旋转、缩放、切换姿势和线框。
  Preview/Prototype02_Review.png：六视图与关节弯曲检查。
  Preview/Prototype02_ProportionComparison.png：相同身高、相同镜头的调整前后比例对照。

规格
  986 个三角面，495 个焊接几何顶点。
  因法线和 UV 接缝展开，Unity 渲染顶点为 2958 个；三角面数不变。
  1.80 米，7.2 头身，头高 0.25 米；T Pose；+Y 向上、+Z 朝前、角色左侧为 +X。
  臂展 1.82 米；抬高肩线，调整胸腹与腿长，减小头部及手脚的宽厚夸张。
  22 个骨架节点位置、蒙皮与手部/背部/腰部挂点已按新形体调整。
  一个连通封闭的身体网格；耳廓和拇指分支均接入身体拓扑。
  22 个骨架节点（含 Root），最多 3 骨权重；Unity Humanoid Avatar 已验证。
  角度加权法线与 38 度折角阈值，保留轮廓切面、减轻细小三角形的明暗割裂。
  双手、背部和左右腰部配有挂点；挂点不计入 22 个骨架节点。

使用和范围
  将 Prototype02.prefab 拖入场景；打开检查场景可比较 T Pose、站姿和肘膝弯曲。
  检查场景里的 Animator 禁用，以保留姿势；原预制体的 Animator 启用。
  没有制作 Animator Controller、正式动作库、服装、独立手指链或面部表情。
  OBJ 保留连续几何与自定义法线，不含骨架；Unity 预制体包含骨架和蒙皮。
  Unity UV0 采用带间隔的逐三角形小岛，仅适合当前纯色试制材质。
  正式贴图需重新展开 UV；正式动画还需针对具体动作调整权重。

重建
  python Tools/CharacterPrototype02/collect_references.py
  python Tools/CharacterPrototype02/build_prototype.py
  Unity 菜单：Tools > KOCP > Characters > Rebuild Prototype 02
  或 powershell -NoProfile -ExecutionPolicy Bypass -File Tools/CharacterPrototype/build_unity.ps1 -SourceDirectory Tools/CharacterPrototype02

校验记录
  GeometryReport.json：三角面预算、连通性、封闭性、流形边、退化面、左右对称性。
  UnityValidation.json：实际创建 Avatar、绑定姿势一致性、变形后顶点有效性。
  Prototype02_ViewerCheck.png：本地浏览器实际打开 WebGL 预览的截图。
  预览图由真实网格和蒙皮计算生成，不是概念插画。
