# Static utility helicopter

`Assets/Art/MapProps/Prefabs/Urban/P_uh60_Parked.prefab` is a parked,
UH-60-inspired utility helicopter. Follow the [map prop standard](../../Docs/standards/map-prop-production-standard.md).
The authoritative recipe is `Assets/Editor/MapProps/ScenePropHelicopter.cs`;
`catalog.json` declares its 6,500–22,000 visible-triangle budget.

## Reference and dimensions

The reference is the conventional UH-60 silhouette: four main blades, twin upper
engine nacelles, swept tail pylon, canted four-blade tail rotor, stabilator and
two main wheels plus a tail wheel. This is an original stylized mesh, not an
engineering replica or a downloaded aircraft model.

Reference dimensions: [UH-60A fleet specifications](https://blackhawkheavylift.com/blackhawk-fleet)
and [US Coast Guard rescue aircraft reference](https://www.dco.uscg.mil/Portals/9/CG-5R/nsarc/Helicopter_Rescue_Techniques_NSARA_Manual_10-23-2013.pdf).
Authored fuselage length is 15.26 m, cabin exterior width 2.36 m, main rotor
approximately 16.36 m in diameter, tail rotor approximately 3.35 m in diameter,
and stabilator span 4.38 m. Overall height is approximately 5.13 m.
Rotor poses affect overall bounds; the published aircraft length with turning
rotors is not the fuselage length.

Use unit scale, Y up, nose toward -Z. The origin is on the ground at the centre
of the wheel-contact bounding rectangle. Main wheels lie at Z=-4.225 m and the
tail wheel at Z=4.225 m. MainRotor and TailRotor have shaft pivots; TailRotor's
local Y is the shaft axis, canted 20 degrees from horizontal. Door groups are
editable art components; the cabin is closed and is not qualified for entry or
opening-door animation. The body collider intentionally blocks its cabin.

All materials bind to the shared MapSurfaces library with metric UV0. The build
adds missing canonical paint, metal, rubber and glass entries through
`MapSurfaceLibrary.Build`; existing shared materials are preserved. Olive
uses `PaintedMetal_Olive` as a palette approximation of military drab;
`PaintedMetal_Charcoal`, `Metal_Gunmetal`, `Metal_Silver`, `Rubber_HardBlack`,
`Glass_BlueGrey`, `Glass_Clear` and `PaintedMetal_Yellow` supply the other parts.
No private materials or color overrides are created.

## Rebuild and verification

Run `python Tools/MapProps/build_helicopter.py`. This stages a small project via
`Tools/Unity/StageProject.ps1`, builds, checks geometry and runs the asset validator.
Inspect the fresh front, rear, side, top, gameplay and cabin renders in
`Temp/HelicopterValidation/output/HelicopterReview`. Then run the same command with
`--publish-only` to copy the mesh, prefab, metadata, merged catalog reports,
new shared materials and the updated surface-library manifest.
Source and protected-asset hashes must still match before publication.

The Unity menu `Tools > KOCP > Map Props > Rebuild Static Helicopter` supports
targeted authoring; use the isolated workflow for production. Full-library builds
dispatch the same recipe. Rebuilds preserve existing GUIDs and mesh subasset IDs.

Run `python Tools/MapProps/verify_assets.py` and
`python Tools/PixelMaterials/verify_library.py` after publication.
The prefab has simplified non-convex static collision, no Rigidbody, Animator,
flight scripts or rotor simulation. LOD, lightmap UVs and target-device performance
are not qualified. Review images are disposable and are not production assets.

The existing generic `helicopter` catalog entry and its four variants remain
separate. This asset uses stable ID `uh60`, variant `Parked`.
