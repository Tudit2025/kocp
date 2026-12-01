Assets 文件分类
===============

按用途分一级目录，每类内部继续按功能模块组织。

Art/             美术资源：角色、地图物件、武器、像素材质、贴图和着色器。
Audio/           音频资源：游戏音效、环境音、音乐、枪声及混音/音频配置。
Code/            功能代码：战斗状态、角色移动、玩家控制、程序化动画、投掷物、视觉提示、AI、外观、植被和武器。
Editor/          项目编辑器工具：资源生成、场景搭建、预览与检查。
Game/            游戏装配资源：角色/武器预制体、玩法配置、动画配置及演示资源。
Maps/            地图源文件：MSFR 地图及其配套贴图。
Scenes/          仅三个入口：ParkPrototype03 公园实战、CharacterDemo 训练、AppearanceWardrobe 换装。
Settings/        项目配置：渲染管线、Volume 配置；Input/ 放输入动作配置。
Documentation/   Unity 模板说明资源：Readme.asset、TutorialInfo/。

模块内常见分类
---------------
Meshes/          网格数据。
Prefabs/         可复用预制体。
Materials/       材质。
Textures/        贴图。
Shaders/         着色器。
Profiles/        模块参数配置。
Definitions/     游戏对象定义。
Preview/         资源预览图、展示场景及展示场景专用数据。

程序化动画资源位于 Game/ProceduralAnimation/，按 Materials、Prefabs、
Profiles、Preview 分类；对应代码仍在 Code/ProceduralAnimation/。
Preview/ 保留 PNG、HTML 和展示所需数据；资源展示通过工具按需生成未保存的场景，不再保存独立 .unity。
CharacterDemo 按 F4 切换枪械与投掷训练。角色统一使用 Prototype03 和 Appearance03，旧 01/02 素体已淘汰。
模块内的 Editor、Tests 和 asmdef 保持原有程序集边界。

常见文件类型
---------------
.cs / .asmdef                  C# 脚本 / 程序集定义。
.unity / .prefab               场景 / 预制体。
.asset                        Unity 数据资源，可能是网格、配置或资源目录。
.mat / .shader / .png          材质 / 着色器 / 图片（贴图或预览图）。
.wav / .ogg / .mixer           音频 / 混音器。
.inputactions                 输入动作配置。
.obj / .mtl / .msfr1           模型及材质描述 / MSFR 地图源文件。
.json / .csv / .txt            资源清单、生成报告、来源授权或说明。
.meta                         Unity 资源标识和导入设置，始终与对应资源一起移动。

资源移动或重命名后，应同步更新代码、生成工具和说明中的显式路径。
项目制作规范见根目录 Docs/，离线生成和验证工具见根目录 Tools/。
