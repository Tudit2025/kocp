时空裂镜：世界空间网格材质 / URP 17

把 Materials/M_FracturedGlass.mat 或 M_FracturedMirror.mat 拖到 MeshRenderer
或 SkinnedMeshRenderer 的材质槽。Shader 为 KOCP/Visual Themes/Fractured Glass。
默认使用世界空间三维碎片场，模型只需要正确的法线，不依赖 UV 或切线。
相同世界位置采样同一份碎片数据，独立模型、非均匀缩放、曲面都保持世界尺度。
只在模型覆盖的像素内计算效果；碎片与淡蓝边线共用同一边界。

材质预览：由下列菜单创建未保存的临时场景。
菜单：Tools > KOCP > Visual Themes > Open Mesh Material Preview。
左侧玻璃平面验证背景折射与前景遮挡；右侧球体验证曲面环境反射。
菜单 Apply Glass/Mirror Material to Selected Meshes 可应用到选中的网格。
世界空间预览：由下列菜单创建未保存的临时场景。
菜单：Tools > KOCP > Visual Themes > Open World Space Preview。
三块相邻玻璃分别使用缩放 Primitive、无 UV 的烘焙网格、旋转且非均匀缩放
父节点下的补偿网格。下方青色标记指出接缝位置，纹样应跨过接缝连续。

URP / 相机需开启 Opaque Texture。Depth Guard 开启时还需 Depth Texture。
当前 PC 管线已经开启这两项；Mobile 管线需要显式开启，或使用镜面为主
的配置。预览只在自己的相机上开启纹理，不改写项目的全局管线资产。
反射使用网格自身收到的 Reflection Probe / Skybox；建议烘焙探针。
预览包含一次烘焙的环境 Cubemap，不在运行时更新反射探针。

Facet Tilt：碎片的法线倾角。Refraction：背景折射偏移。
Mirror Fraction / Strength：镜面碎片占比和反射权重。
Approximate Shard Size：平均碎片尺度，单位为世界单位，默认 0.65；最小值为 0.05。
Shared World Pattern Origin：共用的世界原点偏移。要接缝连续，材质需使用
同一份 World Shard Volume、Shard Size 和 World Pattern Origin。
Dark Crack / Blue Boundary / Bevel Width：世界空间线宽，均独立于模型缩放。
蓝线默认完整宽度 0.03 世界单位（1 单位按 1 米使用时约 3 厘米）。
纹样固定在世界中；移动物体会穿过纹样，模型旋转也不会带着纹样旋转。
若要整体平移这一片空间的纹样，统一调整共用 World Pattern Origin。
Motion / Speed：片间缓慢的不同步偏转。Edge Glint：断面反光。
Refraction Boundary Color / Strength：淡蓝细线颜色和强度，Strength=0 可关闭。
边线使用已有碎片距离场并做导数抗锯齿。
边线不依赖主光照方向，不额外采样纹理，也不绘制背景物体的边缘。
Glass Tint / Tint Strength：淡蓝吸收色与强度；设为 0 可恢复无染色。
当前预设加强了碎片倾角、折射错位与镜面反差，蓝色仅轻微影响片面和亮边。
颜色处理不增加纹理采样或渲染 Pass。重建预览保留现有材质调参。

每次绘制只渲染网格，无相机后处理、Renderer Feature 或全屏扭曲 Pass。
分片数据在编辑时烘焙为 128³ 线性 RGBA 三维纹理，运行时一次体积采样，
不计算 Voronoi，不做三平面混合，因此没有投影轴切换造成的接缝。
三维纹理包含 64 个不规则碎片，沿 X/Y/Z 均可循环；每轴重复周期为
4 × Shard Size（默认 2.6 世界单位）。可连续延伸，但不是无限不重复纹样。
体积数据 GPU 显存约 9.14 MiB（含 mip），所有材质共享。单次三维采样的
过滤开销高于原二维采样，但不增加渲染 Pass 或反射相机。
基础采样：碎片数据、场景颜色、环境反射；Depth Guard 额外一次深度。
反射支持 URP Forward+ 的探针图集，采样数量由管线的探针混合设置决定。
环境反射粗糙度使用 Cubemap mip；探针 Box Projection 遵循 URP 设置。
数据纹理 mip 在远处会逐渐平滑细碎片，以减少闪烁。体积基础采样间距为
Shard Size / 32；线宽显著小于这一间距时，可能因过滤减弱或消失。

限制：屏幕空间折射只能看到 Opaque Texture 中的物体，不含透明粒子
和其他玻璃；多层玻璃不会递归折射。反射精度取决于探针的位置与内容。
裂缝和倾斜是材质表现，不拆分网格，也不会改变轮廓或产生真实缺口。
世界模式不受 UV 接缝影响；几何法线不连续时仍会产生符合曲面的反射差异。
镜面网格建议 Cull Back，避免透明曲面重复叠加。
Use Legacy Mesh UV Mapping 可切回原二维版本，此时需要 UV0、法线和切线，
Legacy UV Tiling / Crack Width / Boundary Width 才生效；纹样会随模型缩放。
GPU 耗时尚需在目标设备实测；成本随网格屏幕覆盖面积和层数增加。

重建：python Tools/FracturedSpace/generate-shards.py
隔离编译、烘焙和截图：powershell -File Tools/FracturedSpace/build-mesh-preview.ps1 -CopyBack
仅验证现有材质并临时生成预览：添加 -CaptureOnly；无需重烘焙碎片纹理和环境反射。
重建世界体积并验证：powershell -File Tools/FracturedSpace/build-mesh-preview.ps1 -WorldSpace -CopyBack
若其他模块正在改动，可追加 -IsolatedVisuals -Stage Temp/FracturedWorldValidation，
只编译视觉预览及其渲染依赖。世界模式的 -CaptureOnly 会复用已烘焙的体积原始数据。
世界模式在回写资产前自动比较三块网格与单块网格、放大前后的重叠区域，检查接缝连续性。
独立复查已有截图：python Tools/FracturedSpace/verify-world-preview.py。
WorldMeshMaterial.png 为世界模式玻璃/球体，WorldStitched.png 为相邻网格，
WorldSingle.png / WorldScaled.png 用来验证拼接与缩放不改变重叠区域的纹样。
此前 Comparison.png 等文件属于已弃用的相机原型。
