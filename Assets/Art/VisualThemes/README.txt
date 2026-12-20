Fractured glass and mirror materials
====================================

Apply Materials/M_FracturedGlass.mat or M_FracturedMirror.mat to a MeshRenderer
or SkinnedMeshRenderer. KOCP/Visual Themes/Fractured Glass defaults to a shared
world-space 3D shard field; meshes require valid normals, not UV/tangents in
this mode. Adjacent meshes sample the same pattern despite scale/UV changes.

Rendering contract
------------------
URP Opaque Texture is required for refraction; Depth Guard also needs Depth
Texture. PC is configured; verify Mobile explicitly. Reflection uses the
mesh's reflection probe/skybox, including configured blending/box projection.
The reusable editor preview uses a baked environment cubemap; it is an editor
asset rather than a disposable screenshot. No full-screen feature or extra
reflection camera is created by this material.

World Shard Volume is a baked 128-cubed linear RGBA texture with 64 irregular
shards, repeating on all axes. Approximate Shard Size defaults to .65 world
units, minimum .05; period is four times size. Shared volume/size/world origin
must match for continuous seams. Moving geometry travels through the fixed
world pattern; translate the shared origin to move the pattern itself.

Facet Tilt, Refraction, Mirror Fraction/Strength, Motion/Speed and Edge Glint
control shape response. Crack/Boundary/Bevel widths are world-space; default
blue boundary width is .03. Boundary strength zero disables the line. Glass
Tint/Strength controls absorption. Parameters do not create extra surface
textures or passes. Preserve tuned material values when rebuilding previews.

Runtime takes one shard volume sample plus scene color/environment reflection,
and depth when enabled; probe blend settings affect reflection work. Mips
smooth distant shard detail. Base sample spacing is Shard Size/32, so much
thinner lines may disappear with filtering. The shared volume uses about
9.14 MiB including mips. Measure device cost by covered pixels/layers.

Limits and production
---------------------
Refraction sees opaque scene color, not recursive transparent layers. Probe
quality limits reflections. Shards do not split geometry or change silhouette.
Legacy Mesh UV Mapping remains supported and requires UV0/normals/tangents;
its pattern scales with the mesh. Retain those assets while that mode exists.

python Tools/FracturedSpace/generate-shards.py
powershell -File Tools/FracturedSpace/build-mesh-preview.ps1 -WorldSpace -CopyBack

-CaptureOnly verifies existing material data; -IsolatedVisuals limits build
dependencies, with -Stage selecting the supported isolated directory.
Open Mesh Material Preview / Open World Space Preview create unsaved scenes.
Fresh stitched/single/scaled comparisons check shared-pattern continuity.
verify-world-preview.py consumes those fresh captures; obsolete screenshots,
comparison GIFs and run summaries are disposable. Keep shaders, baked data,
shared materials and reusable editor preview resources.
