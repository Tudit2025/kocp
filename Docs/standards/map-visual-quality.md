# Map prop visual production

## Purpose

MapProps keeps a stylized art direction: the canonical palette and readable broad color masses, refined with articulated foliage, weighted hard-surface normals and modeled construction detail. PBR describes the lighting response, not a switch to photographic art. Visual acceptance uses real Unity renders at both inspection distance and a 75-degree gameplay camera. File counts and polygon budgets do not establish visual quality.

The earlier pixel-only map constraint is superseded as the production target for this library. The upgrade tooling is implemented, but the maintained prop prefabs still use PixelMaterials; see [current migration status](map-prop-production-standard.md). Shared PBR assets used by path walls are not proof of a completed prop conversion. Characters, weapons, dynamic grass and the original 73-material PixelMaterials library retain their own contracts. The map profile is shared across props; do not create a separate material per object.

## Authoritative inputs

- `Assets/Editor/MapProps`: geometry recipes, surface authoring and inspection rendering.
- `Tools/MapProps/catalog.json`: stable asset IDs, variants and declared budgets.
- `Tools/PixelMaterials/materials.json`: canonical palette IDs.
- `Tools/PixelMaterials/sources.json` and its `.cache` inputs: licensed source albedo and OpenGL normals. Map source copies preserve the original bytes and attribution.
- `Assets/Art/MapSurfaces/Library.json`: current material paths, texture periods and actual per-material texture densities.

## Visual contracts

Natural surfaces use the existing 1K source textures with trilinear mip filtering and anisotropy. Their photographic hue is discarded: source luminance is remapped to restrained value bands around the canonical palette color. Fine normals are capped to protect large forms. UV0 remains metric. Metal, paint, polymer, fabric and stone use different reflectance and small-scale variation. Fine procedural normal variation fades with screen footprint to reduce distant shimmer. Weathering is restrained and must not obscure construction or identification colors.

Trees and bushes use connected tapered branches and individual folded, double-sided leaf geometry. Canopy gaps and asymmetric branching replace solid spherical foliage. Metal, polymer and bark use area-weighted normals to keep broad panels stable and rounded highlights continuous. Slate roofs have overlapping courses and ridge pieces. Vehicles use contoured side panels, open wheel arches, a crowned roof, window seals and visible interior volume.

Keep production roots at unit scale. Doors and removable roofs retain their component pivots. Keep decorative detail out of collision meshes. Preserve existing prefab GUIDs and mesh subasset IDs when regenerating. Refer to [asset maintenance](asset-maintenance.md) for concurrent-edit protection and output hygiene.

## Workflow and verification

`python Tools/MapProps/build_visuals.py --phase before` captures the current library in `Temp/MapPropsVisualValidation`. `--phase build` rebuilds the library in that same isolated project and captures the candidate. Both passes use the saved baseline cameras and the same lights, floor, exposure and render pipeline. Outputs are under `output/MapPropsVisual`; they are review evidence, not game assets.

Review wood grain direction, surface scale, material separation, silhouettes, cavity depth, roof overlaps, glass/interior visibility and foliage density. Compare the top-down images as well as close views. Re-run the map and material verifiers before publishing. Do not copy the isolated pipeline or scene back into the live project.

## Qualification limits

The custom surface shader supports dynamic URP lighting, shadows, probes, fog, depth and depth-normal passes. Lightmap baking is not qualified; these assets have no authored lightmap UVs. Target-device performance, scene-specific LOD, wind animation and final game lighting require their own acceptance. The visual profile is an implemented upgrade, not a claim that every one of the 581 objects has received bespoke hero-asset modeling or that an entire game meets an external quality certification.
