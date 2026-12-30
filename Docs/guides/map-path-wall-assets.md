# Path wall assets

## Purpose

Two wall families share editable polyline layout data:

- **PivotPier** keeps sharp layout corners. A cylindrical joint shaft, bevelled foot and capital form a dedicated corner asset. Straight walls terminate inside the shaft; each joint exposes `IncomingSocket` and `OutgoingSocket` transforms with local +X pointing toward the neighboring span.
- **Rounded** replaces each layout corner with a tangent circular fillet. Wall body and coping follow the same sampled arc with continuous side normals. There are no corner posts. The layout vertices remain available for editing.

This is a KOCP authoring and baking implementation. The rounded profile deliberately changes the rendered centreline near corners; it does not reinterpret every MSFR polyline as a curve.

## Assets and authoring

The production batch is defined in `Tools/MapPaths/catalog.json`: six families in both corner modes, for twelve path assets. Generated profiles, prefabs, meshes, the measured asset catalog and MSFR bindings live under `Assets/Art/MapPaths/Batch`. The original two examples remain available separately.

| Family | Height / body thickness | Construction |
| --- | --- | --- |
| `ParkRedBrick` | 1.60 / 0.30 m | Existing park red brick, concrete plinth and coping |
| `VillaLightBrick` | 2.80 / 0.24 m | Existing villa light brick, pale stone plinth, belt and cornice |
| `ConcreteLow` | 1.00 / 0.40 m | Existing zoo low-wall proportions, darker base and cap |
| `ConcreteBoundary` | 2.40 / 0.40 m | Tall concrete derivative with broad base, belt and coping |
| `GardenStone` | 0.85 / 0.50 m | Garden low-wall derivative using shared rough stone and pale coping |
| `StoneBoundary` | 1.80 / 0.55 m | Thick rough-stone wall with dark plinth, belt and coping |

The stone variants use the existing stone surface recipe on a new wall construction; they do not represent individually modeled dry-stone blocks. New horizontal trim edges have modeled chamfers. Body and trim layers are combined separately by material within each span, while pivot shafts remain separate components. Each family declares a triangle budget for the supplied demonstration path; arbitrary longer paths require their own budget.

Open `Assets/Scenes/MapPathWallCatalog.unity` to compare all twelve assets. The batch profiles are generated from the catalog, so edit the catalog to retain changes across a batch rebuild. Store manual profile variants outside the batch output directories.

| Purpose | Path |
| --- | --- |
| Corner-column profile | `Assets/Art/MapPaths/Profiles/PivotPier.asset` |
| Smooth-corner profile | `Assets/Art/MapPaths/Profiles/Rounded.asset` |
| Corner-column example prefab | `Assets/Art/MapPaths/Prefabs/P_Wall_PivotPier.prefab` |
| Smooth-corner example prefab | `Assets/Art/MapPaths/Prefabs/P_Wall_Rounded.prefab` |
| Standalone corner shaft with connection sockets | `Assets/Art/MapPaths/Prefabs/P_Wall_PivotJoint.prefab` |
| Side-by-side gallery, including closed loops | `Assets/Scenes/MapPathWalls.unity` |
| MSFR source and database | `Assets/Art/MapPaths/Examples/path_walls.msfr1`, `path_walls.mdb` |
| Baked MSFR example | `Assets/Art/MapPaths/Examples/PathWalls_MSFR.prefab` |
| Geometry and source component | `Assets/Code/MapPaths/Runtime` |
| Baking tools and inspector | `Assets/Code/MapPaths/Editor` |

Instantiate either example prefab, assign a profile and edit `PathWallAuthoring.points` in the Inspector or through the Scene position handles. Positions are local, in metres, at one base elevation. Enable `closed` for an enclosure. Click **Bake Wall Meshes** and choose a unique `.asset` path for that layout. Editing the source does not regenerate meshes every frame. Do not choose another layout's mesh asset unless replacing that layout intentionally.

The generator owns the child named `Generated`; it preserves other children. Rebuilding updates named mesh subassets in place, retaining their identities. Old, unused subassets can remain after reducing the number of segments; they are not rendered. Generated geometry can be used without a runtime generation loop.

Use **Tools > KOCP > Map Paths > Build Two Wall Families and Gallery** to rebuild the maintained examples. It preserves existing profile settings and replaces the generated gallery. Production roots use unit scale; bake new dimensions rather than stretching finished walls.

## Dimensions and materials

Defaults are a 0.30 m wall body, 1.60 m overall wall height, 0.10 m coping height and 0.05 m coping overhang on each side. The pivot shaft radius is 0.34 m, with wider foot/capital rings. Its decorative capital projects slightly above the nominal wall height. The smooth centreline bend radius defaults to 1.20 m, sampled at at most 6 degrees per segment.

Height overrides regenerate the wall body while retaining coping thickness. Horizontal map scale applies to thickness, coping overhang, bend radius and pier radius, but not elevation or vertical wall height. The source coordinates are converted separately, once.

The original examples use shared `MapSurfaces` materials `Masonry_RedBrick` and `Concrete_Light`. The batch also uses `Masonry_LightBrick`, `Concrete_Dark`, `Stone_Rough` and `Stone_Sculpture`. The build entry generates only missing materials from the archived source recipes. Incremental surface builds retain manifest entries outside the selected material IDs. Existing material files are not regenerated merely to add the batch. Follow [map visual production](../standards/map-visual-quality.md) and [map prop production](../standards/map-prop-production-standard.md) for material maintenance.

Profiles can define a plinth, belt and beveled coping. A height override must leave room for these construction layers; an override that collapses a layer is rejected. The joint clearance and minimum bend radius use the widest trim layer, including the plinth.

Side UVs accumulate physical distance independently on the inner and outer surfaces; height is measured in metres. Top and end surfaces have nondegenerate metric mappings. Closed loops have one deliberate UV seam. Meshes contain normals and tangents. Pillar bevels and caps are geometry, not flat painted details.

## Corner and collision rules

Pivot walls trim the span ends into the circular shaft, with a small controlled embed to close the full wall width. Joint sockets describe the shaft surface along each adjoining direction; shaft and panel roots remain separate concepts. Very short spans that cannot fit their joints are rejected. An acute joint that would overlap outside the shaft requires a larger pier radius and reports its corner index.

Smooth walls reduce the requested radius when adjacent spans cannot fit it, limiting each corner trim to 45% of either neighboring segment. Reduction produces an explicit warning. If the resulting radius cannot keep the inside wall boundary positive, baking fails with the corner index. Exact reversals, nearly reversing turns, duplicate vertices, incompatible elevations, crossing paths and insufficient source-path clearance are rejected. T/X branches require separately authored junctions.

Closed paths generate perimeter walls with empty courtyards. Open paths have sealed end faces. Body, coping and joint shafts have static non-convex MeshColliders; decorative foot/capital rings do not add collision. There are no dynamic rigidbodies or destruction behavior. A gate is represented by a gap between separate open paths and a separate gate object.

## MSFR workflow and compatibility

The dedicated path-map baker reads the sibling package's `Document` parser and maps coordinates as `(x*scale,z,-y*scale)`. MDB `preview.width` must match the referenced profile's unscaled width; `height` can override the default wall height. Element identities and source boundary positions are retained in `MsfrInstance`.

The sample uses the existing `marker` mode plus the project metadata entry `kocp.pathProfile`, whose value is the profile asset path. No new MSFR mode or attribute was added. Select the `.msfr1` file in the Project window, then use **Tools > KOCP > Map Paths > Bake Selected MSFR Path Map** to produce a prefab.

This command accepts dedicated path maps, not mixed terrain/prop maps. It does not replace the standard `.msfr1` importer: importing the source through that importer produces marker holders, not these meshes. Use the baked prefab in the scene. The browser preview does not implement these profiles or show their exact rounded/column geometry. A shared importer hook and browser preview extension remain separate integration work; the sibling package has not been modified.

## Build and verification

Run these commands from the project root:

```powershell
powershell -File Tools/MapPaths/build.ps1 -Phase Build
powershell -File Tools/MapPaths/build.ps1 -Phase Test
powershell -File Tools/MapPaths/build.ps1 -Phase Capture
# Inspect the temporary review images before publishing.
powershell -File Tools/MapPaths/build.ps1 -Phase Publish
```

The isolated project is under `Temp/MapPathsValidation`. Review images are under its `output/MapPathsReview`; logs and NUnit results are under `Logs/MapPaths`. Publishing checks that protected source files have not changed, copies only the declared module, new assets, shared surface outputs and gallery, and retains the existing project render settings. Review images are disposable evidence; see [asset maintenance](../standards/asset-maintenance.md).

Batch captures are under the isolated project's `output/MapPathWallCatalog`: one labeled contact sheet per corner mode, twelve individual views, four corner details and a 75-degree gallery view. Requested user previews can be copied to workspace `output/MapPathWallCatalog` for review; they are not production prefab dependencies. Keep those requested previews available until the user has reviewed them.

Tests cover both corner types, open/closed walls, triangle winding and area, UV area and density, normals/tangents, empty courtyard collision, wall collision, joint sealing, circular radius/tangency, short-corner behavior, winding reversal, map scale, invalid paths, stable mesh subasset identities and MSFR baking.

The generator is for static walls at one elevation. It does not provide terrain draping, arbitrary holes, branching unions, dynamic destruction, automatic LOD, spatial mesh chunking or qualified lightmap UVs. Smooth turns are sampled arcs, not analytic curved collider surfaces. Long-map performance and complex near-contact offset geometry need additional scene-specific validation.
