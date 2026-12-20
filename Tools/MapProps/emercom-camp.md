# Emercom camp assets

The 28 authored categories expand to 89 static prefabs in `Assets/Art/MapProps/Prefabs/Emercom`. Geometry uses `Meshes/SM_em_*`; current dimensions/materials/counts are indexed in EmercomReport and AssetCatalog. Catalog entries remain the complete variant list.

## Assembly dimensions

| ID | Authored size or contract |
| --- | --- |
| em_medtent | 6 x 8 m interior, ridge 3.35 m, door 1.8 m |
| em_commandtent | 4 x 6 m, ridge 3.05 m, door 1.6 m |
| em_canopy | 3 x 3 / 3 x 6 m; frame and sidewall variants |
| em_sleeptent | 4 x 4 m, ridge 2.85 m, door 1.6 m |
| em_corridor | 2 m width; 3 m straight, 2 x 2 m corner, 0.6 m connector |
| em_floor | 1 x 2 / 2 x 2 m; surface 0.18 m, ramp 1.8 m wide |
| em_entry | About 4 m clear width |
| em_sign | Camp/Medical/Command/Supply/Exit; standing/hanging |
| em_fence | 2.5 m post centres, about 2.05 m high |
| em_sandbag | Single, three/five-layer walls, corners/end |
| em_cot | About 0.7 x 2 m, bed height 0.58 m |
| em_stretcher | About 2.24 m deployed, raised height 0.75 m |
| em_medcart | 0.64 x 0.5 m, tray 0.9 m high |
| em_medcase | 0.55 x 0.38 / 0.9 x 0.55 m, open/closed |
| em_iv | About 1.95 m high, single/double |
| em_screen | Single panel about 0.74 x 1.8 m; triple variant |
| em_oxygen | Single cylinder / twin-cylinder trolley |
| em_furniture | Tables 1.8 / 1.1 m long, height about 0.78 m; chairs |
| em_board | Standing 1.5 m wide / desktop 0.85 m wide |
| em_generator | Open frame / enclosed |
| em_light | 2.6 / 4.5 m support height, two/four lamps |
| em_power | Box, 2 m cable segment, corner, cable ramp |
| em_pallet | About 1.2 x 1 m, empty/crates/covered |
| em_water | Tank, barrel, raised barrel |
| em_fuel | Jerrycan, drum, grouped pallet |
| em_sink | Single/double basin, frame and plumbing |
| em_toilet | About 1.22 x 1.22 m, open/closed |
| em_litter | Bag, bedroll, folded tarp, waste bag, tipped crate |

Tent dimensions exclude anchors/ropes, which extend about 1 m per side. Use the exported envelope for clearance. Most objects face -Z; corridor length is Z, and the corner exits +X. Tent origins are centred; door alignment limits corridor clearance. Tent floor surface is about 0.044 m; align furniture feet accordingly. Raised floors require coordinated tent anchors and ramps.

## Structure and limits

Tents separate Floor/Frame/Walls/Roof/doors/Anchors with real interior surfaces and roughly 2 m main entrance clearance. Open doors must not retain full blocking boxes. Roofs can be hidden independently; automatic cutaway belongs to gameplay. Lids, gates and folding panels retain useful pivots. Use shared pixel materials and static non-convex colliders. No medical, revival, loot, supply, power, water, lighting, driving or network logic is included. Ambulances, trucks, medical containers, decontamination passages and landing pads are future extensions.

Construction references are Alpinter HUB tents/field cots and Atlas Copco HiLight towers as recorded in the original brief; dimensions are project choices and no reference trademarks/textures are copied.

## Production

Run `python Tools/MapProps/build_emercom.py`, inspect the isolated result, then `--publish-only`. Start a later independent batch with `--new-baseline`. Keep receipts/hashes during the active batch. `Open Emercom Assembly (Unsaved)` provides an inspection scene. Run library/material validators, adding `--with-previews` after fresh rendering. Preserve unrelated props/materials and existing GUIDs; remove completed review captures afterward.
