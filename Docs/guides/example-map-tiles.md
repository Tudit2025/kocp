# Authored MSFR example tiles

The four design inputs in `Docs/msfr` are imported as reusable tiles under
`Assets/Game/WorldMap/ExampleTiles`. They follow the [world map contract](world-map-system.md).

| Source | Tile ID | Example layout cell (x,z) |
| --- | --- | --- |
| 宽步道侧坪.msfr1 | WideWalkSide | 0,0 |
| 森林地块.msfr1 | Forest | 1,0 |
| 疏树草坪.msfr1 | SparseLawn | 0,1 |
| 草土混合空地.msfr1 | MixedClearing | 1,1 |

Each tile has a prefab and `MapTileDefinition`. `ExampleLayout.asset` is a complete
2x2, 400x400 m assembly in row-major order. Assign it to a `MapWorld`, or place
`ExampleWorld.prefab` in a scene: the latter builds the four authoritative tiles at
runtime. For edit-time composition, place the individual tile prefabs at multiples
of 200 m. Use the existing MapScene registration workflow for authored scene instances;
do not also spawn the same layout over them. Create prefab variants or separate gameplay
roots for encounter edits; the builder owns and replaces the generated prefabs.

MSFR maps use `(x,height,-y)`. The wrapper translates the imported child by `(0,0,200)`
without scaling or rotating it, giving terrain bounds `[0,200]` on both XZ axes and
an identity wrapper transform. Each wrapper has a non-wrapping, immutable MapEntity;
MapWorld binds it and its collision geometry when building the layout.

## Source preparation and regeneration

Run `python Tools/WorldMap/prepare-example-tiles.py` with Python/Pillow and Node installed.
It uses the connected sibling package's `preview/msfr1-relief.js` kernel to bake the
editor-only relief metadata into 257x257 grayscale heightmaps. Each map receives an
independent MDB snapshot derived from `Assets/Maps/MSFR/kocp.mdb`, with baked height
range and shared texture/prefab references. The original design files and shared MDB
remain unchanged. Imported copies, databases and PNGs live under
`Assets/Maps/MSFR/ExampleTiles`; do not hand-edit these generated copies.

Unity does not execute `msfr_relief_v1`. Keeping that metadata in the imported copies
preserves provenance; their MDB heightmaps supply the actual geometry. Eight-bit height
quantization has a worst-case error below 8.4 mm for these inputs. Authored object
elevations are absolute, as in the MSFR preview, and are not resnapped to terrain.

Follow the [isolated asset workflow](../standards/asset-maintenance.md): stage with
`Tools/Unity/StageProject.ps1`, then run Unity with
`-executeMethod Kocp.WorldMap.Editor.ExampleTileBuilder.BuildBatch`.
The editor menu is **Tools > KOCP > World Map > Build Example Tiles**.
Run `Kocp.WorldMap.Tests` in the stage with `-force-d3d11` (the demo tests render
camera captures; do not use `-nographics`). Copy back only the generated
`Assets/Game/WorldMap/ExampleTiles` folder and its metadata, plus Unity-generated
metadata for the new MSFR source folder and builder, after confirming inputs are unchanged.
The builder preserves existing asset GUIDs on rebuild and checks source element counts,
terrain bounds, materials, ground collision and registration of all four layout cells.

The external MSFR importer still has the cold-import dependency ordering issue tracked
in `Docs/TODO`. With an empty Library, map import may precede referenced prefab import.
After Unity finishes importing those dependencies, reimport the affected `.msfr1` assets
before building the wrappers. This is a manual recovery for the existing package issue,
not a fix or an automatic retry in this project's builder.

## Scene assembly limits

These are scene-building assets, not a completed playable level. Player/AI spawn points,
navigation, objectives, lighting and observer/replica bindings belong to the concrete
gameplay scene. The 2x2 order is a sample arrangement, not a promise of matched roads,
height or surface masks along adjoining edges or the periodic perimeter. Review and
author those seams before using the assembled layout as a continuous playable world.
