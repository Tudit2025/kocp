# 动态草演示

[打开演示页面](index.html) · [MP4 视频](DynamicGrassDemo.mp4) · [GIF 动画](DynamicGrassDemo.gif) · [控制器与总线接入说明](../../Docs/dynamic-grass-controller.md)

演示由 Unity 实际渲染，包含 57 丛草、一个通过事件源发布位置和速度的行走人物。8 秒循环依次展示微风、角色经过和影响消退。每丛 220 个三角面；当前控制器最多同时处理 64 个角色，不为单丛添加更新脚本。视频与图像对比保留原四槽位版本的一角色录制，未重新录制为 64 角色场景。

后续按区块限制交互的要求已标记为 `TODO(GRASS_BLOCK_INTERACTION)`。本次尚未实施空间筛选，当前每个草顶点仍遍历控制组的 64 个槽位。

在 Unity 打开 `Assets/Scenes/ParkPrototype03.unity` 并进入 Play 观察草地交互。单项演示按需生成，不保存额外场景。使用菜单 `Tools > KOCP > Vegetation > Build Dynamic Grass Demo` 重建，实际帧默认输出到 `Temp/DynamicGrassFrames`；项目根目录执行 `python Tools/Vegetation/export_demo.py` 可重新编码视频和 GIF，需要 PATH 中存在 ffmpeg。

验证记录见 [Validation.json](Validation.json) 与 [TestResults.xml](TestResults.xml)：64 槽位版本的 8 项专项测试通过，覆盖第 65 个实体拒绝、末尾槽位上传和清理，以及 D3D11 Forward Shader 编译；组件启停在 Play 模式验证。`capacityUpdate` 记录本次结果，`build`、GPU 图像与资产哈希记录保留原四槽位演示的验证结果。原固定机位 GPU 截图中压草改变 9,570 个像素；移除后的恢复图与无影响图逐像素一致，高出 3 m 的影响体也与无影响图一致。

原像素材质库 372 个文件、静态地图资产 2,134 个文件通过 SHA-256 未变检查。动态材质继续引用既有贴图与表面参数。当前不含长期草痕、运动矢量或平台性能保证。
