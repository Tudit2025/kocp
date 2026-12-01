Prototype03 公园演示

入口
Assets/Scenes/ParkPrototype03.unity
或 Unity 菜单 Tools > KOCP > Play Prototype03 Park。
直接 Play：一名玩家、三名巡逻 AI，沿用公园地图、掩体、导航、草叶交互和黄昏光照。

操作
WASD 移动；Shift 奔跑；Ctrl / C 蹲伏；鼠标右键瞄准，左键射击；R 换弹。
Q / 滚轮切换武器；Tab 收枪。
右上角可更换套装、上衣配色、切换人物近景、显示/隐藏视野提示以及重置交战；F2 快速换装。
近景临时收起标记和视野线条，返回公园视角后恢复；AI 感知参数不因显示开关而变化。
1 返回跟随镜头；2 入口；3 广场；M 战术标记；H 操作提示。
F6 测试玩家倒地；Home 重置玩家；F8 重置整场交战；F9 AI 状态。
点击右上角按钮会阻止同次点击触发射击。近景仍可移动和射击。

新版标准
四名角色均使用 1.80 米 Prototype03 素体、Appearance03 服装目录和 v2 搭配。
保留 22 骨骼接口，复制新绑定姿势后重新捕获语义骨架；头部命中球适配新下巴枢轴。
服装分区遮挡、共享材质、单 SkinnedMeshRenderer 和握持形变沿用新版衣柜。
现有移动、武器、AI、受击和布娃娃组件保留；四个角色均保存为独立新版预制体。
编辑状态显示新版持枪姿态预览，Play 自动隐藏预览并启用真实蒙皮角色。
换装仅改变外观，护甲数值继续由原有战斗组件管理。

文件
角色预制体：Assets/Game/ParkPrototype03/Characters
场景专用搭配和编辑预览：Assets/Game/ParkPrototype03/Meshes
运行截图：Assets/Game/ParkPrototype03/Preview
生成报告：Assets/Game/ParkPrototype03/BuildReport.json
测试结果：Tools/ParkPrototype03/TestResults.xml
本场景为 Build Settings 的首个入口。旧公园与旧素体已淘汰，场景总数限制为三个。

重建与验证
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/ParkPrototype03/build.ps1 -CopyBack -CaptureRuntimePreview
在 Temp 内隔离构建，验证新版骨架/命中区域、换装、玩家移动、AI 寻路/交战/掩体、
射击过滤、死亡重置与旧版回归，通过后仅写回新版场景、新版资源及新增脚本元数据。
