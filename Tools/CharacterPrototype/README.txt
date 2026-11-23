KOCP 人物素体试制 01

资产入口
  Assets/Art/Characters/Prototype01/Prototype01.prefab
  Assets/Art/Characters/Prototype01/Preview/Prototype01_Preview.unity
  Assets/Art/Characters/Prototype01/Prototype01.obj

预览
  Preview/Prototype01_Review.png：正面、侧面、俯视、线框、背面及弯曲检查。
  Preview/Prototype01_Viewer.html：用浏览器直接打开，拖动旋转，滚轮缩放。
  预览从实际网格和蒙皮计算生成，不是概念图。

规格
  956 个三角面，480 个焊接后的几何顶点。
  Unity 渲染网格因逐面法线和 UV 接缝展开为 2868 个渲染顶点。
  约 5.3 头身，身高 1.80 米，T Pose；+Y 向上、+Z 朝前，角色左侧为 +X。
  单一封闭连通网格，左右对称；22 个骨架节点（含 Root），最多 3 骨权重。
  Unity 原生网格、Humanoid Avatar、蒙皮预制体、URP 灰蓝色哑光材质。
  手、背、左右腰部有独立挂点；挂点不计入 22 个骨架节点。

使用
  将 Prototype01.prefab 拖进 Unity 场景即可；预制体保留 T Pose。
  打开 Prototype01_Preview.unity 可比较 T Pose、自然站姿和肘膝弯曲。
  检查场景里的 Animator 被禁用以保留检查姿势；原始预制体 Animator 启用。
  本次未制作 Animator Controller 或动作库。
  OBJ 包含可编辑的连续几何，不包含骨架；Unity 预制体包含骨架和蒙皮。

范围与限制
  此版用于确认俯视比例和低面数轮廓，采用无精细五官的素体。
  手部为带拇指外轮廓的简化手型，没有独立手指、服装或面部骨骼。
  Unity UV0 是带间隔的逐三角形小岛，适合当前纯色材质；正式贴图需重新展开。
  逐面法线强调低多边形切面；正式动作和肩部极端姿态还需人工细调权重。
  报告不声称已自动排除所有姿势下的自相交。

重建
  python Tools/CharacterPrototype/build_prototype.py
  然后在 Unity 菜单选择 Tools > KOCP > Characters > Rebuild Prototype 01。
  或运行 powershell -NoProfile -ExecutionPolicy Bypass -File Tools/CharacterPrototype/build_unity.ps1
  批处理在 .build/UnityProject 独立工程内工作，不关闭当前 Unity 编辑器。
  Python 依赖 numpy 和 Pillow；Unity 版本为 6000.3.29f1，URP 17.3.0。

校验
  GeometryReport.json：几何数量、连通性、流形性、退化三角形、左右对称性。
  UnityValidation.json：Unity 实际创建 Avatar、检查绑定姿势及 BakeMesh 结果。
