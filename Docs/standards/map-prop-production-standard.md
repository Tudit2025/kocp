# Map prop production standard

Applies to static map-building assets in `Assets/Art/MapProps`. The authoritative recipe, categories, variants and budgets are in `Tools/MapProps/catalog.json`; modeling and export code is under `Assets/Editor/MapProps`.

The target visual profile is defined in [map visual production](map-visual-quality.md). Existing prop prefabs still use the PixelMaterials palette; the separate path-wall batch uses MapSurfaces. The existence of shared PBR materials does not establish that the props have been upgraded. Verify the saved prefab GUIDs and the prop build report before claiming migration.

## Geometry and scale

Define the reference, intended use, silhouette and game dimensions before adding detail. Unscaled photographs do not establish measured dimensions. Model thickness, recesses, openings, supports and connections as geometry. Use visible bevels and real inner walls for pipe ends, horns and shades. Attach brackets, hinges, bolts and cables convincingly; do not spend triangles on hidden subdivisions or overlapping surfaces.

Major close-view circular openings generally use 24–32 exported segments; small fasteners may use 8–12. Check the generated count: the current Cylinder helper doubles its input segment count. Validate finite positions/UVs, indices, nonzero triangle area, unit normals/tangents, winding, cracks and coplanar flicker.

Use metres, Y up, identity root rotation and scale `(1,1,1)`. A complete prop's origin is its ground contact centre. Assembly components may retain common assembly coordinates; document that convention and the forward direction. Resize geometry in the generator and regenerate metric UVs.

## Budgets

Count every visible mesh instance in a prefab, excluding colliders, gallery floors and unreferenced old subassets. Existing entries in `detail-baseline-v1.json` must retain at least twice their original triangle count and their established structural detail. This baseline remains an active regression constraint; subsequent revisions do not need to double again.

New entries declare `minTriangles` and `maxTriangles` in the catalog. They have no historical count: use zero in machine reports and blank historical CSV cells. ModernTwin has a 3,500–8,000 triangle budget. Numeric budgets supplement silhouette and construction review, not replace it.

## Materials and prefab structure

Use metric UV0 and the shared `Assets/Art/MapSurfaces` PBR library. Keep canonical palette IDs from [shared materials](materials-plan.md); resolve current density and texture period through `MapSurfaces/Library.json`. Do not modify the original PixelMaterials library or create private per-prop materials. No vertex recoloring or MaterialPropertyBlock color overrides. Record any substitution when the palette lacks the reference color.

The base palette is the `materialIds` inventory in `Assets/Art/PixelMaterials/BuildReport.json`. `MapSurfaceLibrary.LoadPixelPalette` loads exactly those identities; generated character surface variants are outside this input. `Load` applies available shared map overrides to that palette. A prop report describes the palette selected for that build, not the total number of PBR materials used by unrelated systems. Run `verify_surfaces.py` only for a deliberately upgraded PBR prop library; the ordinary asset validator also accepts the maintained pixel-bound library.

Merge meshes by material within a component. Separate roofs, doors, lids and other editable components with useful connection pivots. Enterable shelters need real door openings, interior clearance and double-sided thickness; open variants must not retain a blocking collider across the doorway. Independently hideable roofs are an art capability, not an automatic occlusion system.

Use simplified static non-convex MeshColliders for major obstructions; do not turn this library directly into dynamic rigidbodies. Small debris has no colliders or gameplay scripts and uses Ignore Raycast. Thin residue has thickness, receives shadows and does not cast them. Static light fixtures do not imply audio, flashing, illumination or gameplay interaction. Gallery labels, floors, cameras and lights stay outside production prefabs.

## Files and incremental work

Use `Prefabs/<Category>/P_<id>_<Variant>.prefab` and `Meshes/SM_<id>_<Variant>.asset`. Append new catalog entries to preserve existing numbering. Keep `AssetCatalog.csv`, current build manifests and their metadata because incremental builders and verifiers consume them. Preserve prefab GUIDs and mesh subasset identities; save manual variants outside generator-owned paths.

Generate and validate in an isolated Unity project. Compare shared material and unrelated-asset hashes before copy-back. Run `python Tools/MapProps/verify_assets.py` and `python Tools/PixelMaterials/verify_library.py`. Add `--with-previews` only after rendering fresh inspection images. Review silhouette, cavities, underside connections, material scale and actual camera readability. Screenshots are temporary evidence and are removed after review.

See [map tools](../../Tools/MapProps/README.md) for targeted rebuilds and object-specific limits. LOD, lightmap UVs, collision tuning and target-device performance require separate validation when introduced.
