# Map prop authoring

The library contains static prefabs, components and shape variants under `Assets/Art/MapProps`. `catalog.json` owns stable IDs, categories, variants and budgets. `Assets/Editor/MapProps` owns deterministic geometry/export. Follow the [production standard](../../Docs/standards/map-prop-production-standard.md).

Use prefabs at unit scale. Full objects have a ground-centre origin; assembly pieces may retain shared coordinates. The shared MapSurfaces PBR profile resolves canonical PixelMaterials palette IDs; see [visual production](../../Docs/standards/map-visual-quality.md). Objects such as doors, vehicles, radios, lamps and supply crates provide static art, not gameplay implementations. Current non-convex colliders are for static scenery; debris and grass omit physics. LOD/lightmap/platform qualification is separate.

## Workflows

| Work | Entry |
| --- | --- |
| Full library | `Tools > KOCP > Map Props > Rebuild Library and Previews` |
| PBR visual upgrade | `python Tools/MapProps/build_visuals.py --phase before`, then `--phase build` |
| Broadcast pole | `Rebuild Modern Broadcast Pole`; [object contract](broadcast-modern-twin.md) |
| Grass specimens | `Rebuild Weed Prototype`; [specimen contract](weed-prototype.md) |
| Emercom camp | `python Tools/MapProps/build_emercom.py`; [camp contract](emercom-camp.md) |
| Debris | `python Tools/MapProps/build_debris.py`; [scatter contract](debris-decorations.md) |
| Static helicopter | `python Tools/MapProps/build_helicopter.py`; [asset contract](helicopter.md) |

The two Python batch workflows generate in isolated projects and use `--publish-only` to copy validated outputs back. Inspect fresh evidence first. `--new-baseline` starts a new independent batch; never use it to conceal concurrent changes within an existing batch.

`BuildReport.json` and `AssetCatalog.csv` remain maintained machine inputs/indexes. `detail-baseline-v1.json` is required for the historical quality floor; do not reset it. New items use explicit budgets instead of fabricated historical counts. Rebuilds preserve GUIDs/subassets and do not automatically remove retired catalog output; verify any removal separately.

Run `verify_assets.py`, `verify_debris.py` for debris, and `Tools/PixelMaterials/verify_library.py`. Each supports `--with-previews` for fresh render inspection. Optional `--baseline`/`--guid-baseline` on the library verifier compare supplied hashes. Existing review generators remain available; their HTML/PNG output is disposable. Before/after pages require freshly supplied comparison captures and are not guaranteed to work from a cleaned checkout alone.
