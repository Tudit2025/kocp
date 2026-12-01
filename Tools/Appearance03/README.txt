Prototype03 换装演示

使用
1. 在 Unity 打开 Assets/Scenes/AppearanceWardrobe.unity。
   也可用菜单 Tools > KOCP > Appearance > Open Prototype03 Wardrobe。
2. 点击 Play，在左侧切换上衣、下装、鞋子配色、头饰、护具和背包。
3. 支持三套预设、肤色/发色、独立保存/读取搭配，以及站立、行走、奔跑、半跪预览。
   转左/转右查看背面，“俯视”检查游戏视角。

资源入口
独立角色：Assets/Game/Appearance03/Character03_Appearance.prefab
目录：Assets/Game/Appearance03/AppearanceCatalog03.asset
体型契约：Assets/Game/Appearance03/BodyProfile03.asset
生成网格：Assets/Art/Characters/Appearance03/Meshes
静态预览及验证报告：Assets/Game/Appearance03/Preview、BuildReport.json

本版实现
- 沿用 13 个稳定单品 ID、四个槽位和已有材质库；216 种款式组合。
- 基础衣服由 Prototype03 的身体分区外扩生成，继承顶点蒙皮，并封闭衣领/袖口等边缘。
- 裤鞋和上衣覆盖对应身体面；护具和背包按占用位置互斥/共存。
- 所有部件保持新素体 22 根骨骼的顺序和绑定矩阵，导入时检查实际矩阵。
- 运行时按材质合并到一个 SkinnedMeshRenderer；相同搭配共享缓存，最后一个使用者释放网格。
- 保留新素体两组握持形变及其全部帧；外层衣物不继承手部变形。
- 新存档 version=2，bodyId=Prototype03。CharacterAppearance.TryLoadJson 可迁移旧 v1
  的款式和配色，未知 ID、错误体型或配色越界会拒绝，当前搭配保持原状。
- 演示保存键为 KOCP.Appearance.Prototype03.v2，独立于旧衣柜。

接入
使用新 Character03_Appearance 预制体，调用 CharacterAppearance.Apply(selection)
切换整套搭配；通过 Selection 获取独立副本，SaveJson/TryLoadJson 保存或恢复。
基础动作复用程序动画；独立衣柜专注外观审查，完整移动、枪械和战斗接入位于公园与训练场。
目前只适配固定的 Prototype03 体型。新模型需在编辑器生成并验证蒙皮和遮挡分区。
本版不是通用外部服装自动适配器，宽松衣裙等款式仍需单独制作。

重建
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Appearance03/build.ps1 -CopyBack
在 Temp/Appearance03Bake 隔离工程中构建和运行 Kocp.Appearance.Tests，成功后仅复制
Appearance03 的资源及新脚本元数据。服装定义直接由当前默认配置生成，不依赖旧衣柜；重建保留共享材质。
编辑器内也可用 Tools > KOCP > Appearance > Build Prototype03 Wardrobe 重建。
