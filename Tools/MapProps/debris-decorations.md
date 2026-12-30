# Debris decoration assets

The 24 static props live under `Assets/Art/MapProps/Prefabs/Decoration`, with corresponding SM_debris meshes. DebrisScatterCatalog defines stable keys, footprints, surfaces, weights, slope limits and six placement presets. It is production metadata and must be retained.

Groups are paper (5), soft bags/wrappers/rag (4), containers (5), broken wood (3), metal/wire (3) and thin residue (4). The established batch totals 9,464 triangles, 76–1,200 per prop; verify current exported counts instead of assuming that historical total after edits.

Use metre scale, identity roots, a bottom-centre origin and local Y along the support normal. Thin paper/residue has real thickness; containers have inner walls. Validate closed shells, winding, nonzero area and positive volume. Reuse Cloth_Ivory/Tactical_Sand for paper/cardboard, existing polymer for bags/bottles, metal/painted metal for cans and scraps, and soil/asphalt/stone for residue. These are explicit palette substitutes, not dedicated paper/rust/oil shaders.

Prefabs contain only Transform/MeshFilter/MeshRenderer on Ignore Raycast, with no physics, scripts or lights. Residue receives but does not cast shadows. Placement uses unit scale, a default 2 mm surface offset, up to 3-degree slope for residue and 12 degrees for other pieces. Check the full footprint stays supported; these meshes do not conform to curved surfaces or table edges.

Presets are SparseStreet, WallCorner, WoodenStorage, MachineWaste, PropSurface and MixedHeap.
`DebrisSurfaceScatter` now provides a reusable deterministic Editor scatter consumer with
semantic regions, a support-probe callback, weighted pools and footprint exclusions.
`ParkDebrisBuilder` uses it for the playable park, merges native meshes into six-metre chunks
and registers those chunks through the existing periodic MapScene/MapEntity system. Its
production placements and recipe live in `Assets/Game/ParkVisualReview/Dressing/ParkDressing.json`.
See [ground surface composition](../../Docs/guides/ground-surface-system.md) for ownership, exclusions
and rebuild instructions. Runtime map postprocessing, arbitrary surface conformance and LOD
remain separate work. Review and production placement both use fixed seeds.

Run `python Tools/MapProps/build_debris.py`, inspect, then `--publish-only`; a later independent batch may use `--new-baseline`. Validate with `verify_assets.py`, `verify_debris.py` and the material verifier. `--with-previews` checks fresh images. Preserve current manifests, scatter recipes, source code and assets; discard completed gallery images and HTML. LOD, lightmap UVs and target-device budgets are not supplied by this batch.
