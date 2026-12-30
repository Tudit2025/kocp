# Layered ground surfaces

## Purpose and visual direction

The park uses coarse shared albedo with higher-density normals, low dry specular response,
irregular grass/soil boundaries and root shading. The rural
[Thunder Tier One reference](https://www.indiedb.com/games/thunder-tier-one/images/image-2)
informs the separation of low grass, worn soil, taller vegetation and readable paths.
Its screenshots are visual references only; no game textures are copied.

## Ownership and reusable assets

`Assets/Code/GroundSurfaces` owns the URP shader and `GroundSurfaceBinding`. It has no
gameplay, WorldMap or scene dependencies. Materials under `Assets/Art/GroundSurfaces`
are a shared library for authored ground and map tiles, not per-prop instances.
The park composition lives in `ParkGroundSurfaceBuilder.cs` and reuses the existing
park path distance function, tree placements, palette, meshes and map registration.

| Input | Contract |
| --- | --- |
| Base albedo | Existing shared 32 x 32 pixel textures; no replacement or reimport |
| Surface normal | 512 x 512 linear OpenGL normal, from the archived Poly Haven CC0 source; resampled and renormalized independently of albedo |
| Fine normal | RNM-composed second scale; fades with camera distance and texture mipmaps |
| Macro variation | Deterministic periodic grayscale, independent of normal data |
| Control RGB | R bare soil, G dry grass, B root/crevice occlusion; linear, Repeat |
| Coordinates | Metres in a shared horizontal XZ authoring frame |

Six surface presets cover park grass, rough paving, light paving, paving joints, earth
and gravel. Grass, mud and gravel use distinct archived source normals. Earth and gravel
are reusable library presets; the current park uses the grass/soil blend and paving.
The material exposes normal strengths, texture periods, fine-normal fade, variation,
soil coverage, dry tint, smoothness and occlusion. No runtime texture generation is needed.
The shader supplies ForwardLit, ShadowCaster, DepthOnly and matching DepthNormalsOnly
passes. It receives URP main/additional light shadows, fog and SSAO when enabled by the
renderer. It does not displace geometry or change collision/navigation.

Paving adds procedural running-bond relief to the two normal scales: rounded edge slopes,
dark recessed joints, subtle per-brick variation and sparse irregular hairline cracks.
The park's 0.59 x 0.39 m pitch, half-row offset and 12/16 mm margins match its existing brick
top meshes. `_TileSize`, `_TileMargins`, `_BevelWidth`, `_BevelDepth` and `_CrackAmount`
make the structure reusable. Align the grid origin to the authoring frame when reusing it;
it does not infer a mesh's brick layout. Actual gaps still belong to the existing geometry.
Forward lighting and DepthNormals use the same structural normal.

## Authoring a tile

1. Assign a shared `KOCP/Ground/Layered` material to a horizontal mesh renderer.
2. Add `GroundSurfaceBinding` to that renderer. Assign the tile's coordinate root and
   its lower-left XZ and dimensions in `Bounds` (a standard map tile is 200 x 200 m).
3. Assign a linear repeating control map, or leave it empty for neutral coverage.
   Adjacent different tiles must have matching control values at their shared borders.
4. Use **Apply Surface Coordinates** after moving children relative to the authoring
   frame. Ordinary translation/rotation of the complete tile preserves its local mapping.
5. Register the authored static root using the existing `MapEntity` / `MapScene` workflow.
   After changing a static presentation at runtime, call `InvalidatePresentation` on its
   owning MapEntity; the ground module intentionally does not depend on WorldMap.

The binding writes object-to-authoring matrices through a property block, preserving
unrelated properties. The existing map replica snapshot copies those blocks and materials
without copying gameplay scripts. Visible images therefore keep the same texels instead
of sliding across a world-space texture when the map wraps. Normal and macro repeats round
to whole counts across the bounds (76 x 64 m in the park); UVs remain unwrapped in the shader
so mip gradients stay continuous. There are no material instances per tile. A renderer
property block may exclude that renderer from SRP batching; measure target-device cost.

The binding is for horizontal surfaces and terrain-like slopes. Use the ordinary metric-UV
materials for vertical walls, arbitrary overhangs and skinned meshes. It does not supply a
triplanar wall shader, lightmap baking/Meta pass or Terrain splat-map integration.

## Grass integration

ParkGrassField supplies its own control map to the existing grass controller's runtime material;
the shared grass template remains map-neutral. The shader reads this map at each leaf root.
Dry coloration is consistent with the ground and the lower leaf receives subtle shading.
Wind, character bending, periodic root coordinates, instanced submission and culling remain
owned by Vegetation and ParkGrassField. The extra mask fetch is in the vertex stage;
UV4.w adds a species dry-color bias, with zero preserving existing specimens.

`ParkLayeredGrassBuilder` combines eight real mesh species. Existing FineLawn, Short A,
BroadLeaf, WildTuft and TallEdge meshes are reused. Three new variants use the existing
`ScenePropWeeds.CreateBlade` generator, closed leaf thickness, metric UVs and unit scale:

| Variant | Leaf heights | Leaves | Triangles / exported vertices | Role |
| --- | --- | --- | --- | --- |
| Grass_LowMat | 0.055–0.12 m | 10 | 100 / 300 | Bent ground cover |
| Grass_ReedClump | 0.48–0.78 m | 9 | 144 / 432 | Narrow upright accents |
| Grass_SeedHeads | 0.44–0.68 m | 7 | 196 / 588 | Dry seed heads; includes closed head geometry |

These are instanced mesh assets under `Assets/Game/ParkVisualReview/Meshes`, registered in
`Tools/MapProps/catalog.json:sceneGrassVariants`; they do not add standalone library prefabs.
The scatter seed is 1204831. Jittered candidates are weighted by meadow patches, path distance
and tree proximity: low cover dominates maintained lawns; taller species gather along verges
and under trees. The complete leaf footprint stays off paving, steps, furniture and obstacles.
The old rod-shaped ShortGrass instances are inactive in this park only; their shared source
prefab remains intact. Six-metre spatial buckets retain instanced submission, expanded bounds
and periodic images. Grass receives shadows, does not cast shadows and has no colliders,
concealment logic or automatic LOD. The authored budget is 6,500–24,000 tufts and under four
million triangles, with at most 1,023 instances per bucket.

## Existing random debris integration

`Assets/Editor/MapProps/DebrisSurfaceScatter.cs` consumes the existing
`DebrisScatterCatalog.json` assets, weighted pools, surface rules, slope limits, footprints
and presets. Other map composers can supply regions and a support-probe callback; successful
placements return stable keys, prefab references and transforms. No alternate prop library
or runtime randomizer is introduced.

`ParkDebrisBuilder` supplies fixed-seed regions beside benches, bins, lamps, walls, storage
and path verges. Tree regions select the existing residue family. Paper, bags/wrappers,
bottles/cans, wood scraps, metal and residue all appear. The support probe checks the centre
and eight footprint points, rejects curb crossings, stairs, court, solid props, trunks and
spawn/interaction clearances, prevents footprint overlap and applies the catalog's 2 mm
surface offset. It assumes this park's flat grass and brick-top support heights.

The owned root is `11 Surface dressing`. Source meshes are merged by six-metre cell and
shadow policy, retaining shared materials and metric UVs. These native mesh chunks have no
colliders or gameplay scripts, and each registers once in `MapScene.StaticContent` through
`MapEntity`. Thus visual replicas reuse the established periodic map presentation system.
`Assets/Game/ParkVisualReview/Dressing/ParkDressing.json` preserves the actual regions,
placement recipe and counts. A rebuild replaces this owned root; edit the region recipe,
not generated chunks. Extra material submeshes still incur draws; chunks are not one draw
each. The catalog's original 24 prefabs remain untouched.

## Build and validation

```powershell
powershell -ExecutionPolicy Bypass -File Tools/GroundSurfaces/build.ps1 -CopyBack
powershell -ExecutionPolicy Bypass -File Tools/GroundSurfaces/profile.ps1
python Tools/Architecture/verify_boundaries.py
```

The isolated build under `Temp/GroundSurfacesBake` generates the library and park mask,
updates the existing ground/paving renderers, grass field and debris composition, and captures
gameplay, detail, paving, dressing, meadow and ground-only views with matching before/after
camera settings. Use `-KeepBefore` when iterating to preserve the earlier comparison baseline.
Unity tests cover
period closure, translated/rotated/scaled tile bindings, replica property preservation,
independent maps, park integration and control-map edges, alongside existing WorldMap and
Vegetation and park movement tests. Additional checks cover paving alignment, grass height
layers/budgets, supported non-overlapping debris and unique periodic-map registration.
Shader errors after actual rendering fail the build. Logs and NUnit XML
go to `Logs/GroundSurfaces`; disposable captures go to `output/GroundSurfaces`.
Open `output/GroundSurfaces/review.html` for the local before/after slider.

Copy-back checks source hashes for concurrent changes and publishes only the shared surface
library, park control map, grass material, three new grass meshes, generated dressing and
park scene. Existing source meshes, navigation, actors and the pixel library remain inputs.
Scene publishing merges ground material slots/bindings, grass patches/control data,
legacy ShortGrass activation and the owned dressing root/static registration by stable YAML
IDs, preserving unrelated serialized fields. Tests run against this exact merged scene.
**Rebuild Complete Park** reapplies the ground system;
the narrow editor entry is **Tools > KOCP > Ground Surfaces > Apply to Playable Park**.
Regeneration owns the generated material values; edit `GroundMaterial` for preset defaults,
or author an independent shared preset for custom tuning.

`profile.ps1` runs an isolated Editor Play-mode workload at a fixed 1280 x 720 camera target:
0/500/2,000 tufts, seed 91218, 60 warmup and 300 measured frames per workload. The report
records CPU median/P95, raw FrameTimingManager GPU samples, grass submissions, geometry and
allocated memory; a final rendered capture checks the workload is visible. The workload
uses a weighted seven-species mix over a 24 m square, not the complete park or periodic
replicas. Main Thread includes Editor overhead, memory is Editor-wide and raw Editor GPU
timings are diagnostic rather than a validated standalone Player budget. Zero GPU samples
mean unavailable. Measure target-device gameplay separately before setting a shipping budget.

Source identities, hashes and CC0 attribution remain in `Tools/PixelMaterials/sources.json`.
The build reads its archived `.cache/*_normal.png` files, not albedo-derived height maps.
This system is an explicit ground-only exception to the older 64 x 64 point-normal standard:
normals use 512 x 512, trilinear, mipmaps and anisotropy 4. Coarse albedo remains unchanged.
