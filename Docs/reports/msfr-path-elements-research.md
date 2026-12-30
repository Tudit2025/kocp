# MSFR path elements: Unity implementation and asset preparation

## Purpose and status

This research is grounded in the sibling `../msfr` package and the KOCP asset library. The first implementation now provides two brick-wall corner families: a dedicated pivot pier and a tangent rounded bend. See [path wall assets](../guides/map-path-wall-assets.md) for assets, authoring, validation and the dedicated MSFR baking workflow. The broader material inventory and shared importer/browser integration below remain proposals.

Use a hybrid generator: continuous cross-section extrusion for solid walls and curbs; panels, rails and discrete posts for fences. Preserve MSFR polylines as the authoritative layout. Unity Splines can be an optional authoring adapter, but is not required for the first implementation.

## Authoritative inputs

- `../msfr/MSFR1_SPEC.md`, sections 4.2, 4.3 and 5: geometry and MDB binding contracts.
- `../msfr/unity/com.msfr.core/Runtime/Geometry.cs`: `Build` and `Repeat` implementations.
- `../msfr/unity/com.msfr.core/Runtime/MapBuilder.cs`: instantiation, material resolution, metadata and collision policies.
- `../msfr/unity/com.msfr.core/Editor/MapImporter.cs`: asset dependencies and generated subassets.
- `../msfr/preview/msfr1-3d.js`: browser preview geometry, especially `_buildPolyline`.
- `Assets/Maps/MSFR/kocp.mdb`: existing point assets and terrain bindings.
- `Tools/MapProps/catalog.json`, `Assets/Art/MapProps/AssetCatalog.csv`, and `Assets/Editor/MapProps/ScenePropRecipes.cs`: existing recipes and dimensions.
- [Map prop production](../standards/map-prop-production-standard.md), [visual production](../standards/map-visual-quality.md), and [asset maintenance](../standards/asset-maintenance.md).

The inspected project uses Unity `6000.3.29f1`, URP `17.3.0`, and the local `com.msfr.core` package. Its manifest does not currently include `com.unity.splines`.

## Existing behavior and compatibility constraints

| Concern | Observed behavior | Consequence |
| --- | --- | --- |
| Layout | Absolute polyline vertices; no Bezier or SVG path commands | Keep authored corners; never silently smooth imported walls |
| Coordinates | Map `(x,y,z)` becomes Unity `(x*scale,z,-y*scale)` | Horizontal dimensions scale; elevation and wall height remain metres |
| Width | Comes from MDB `preview.width` | Do not introduce per-instance `width` attributes |
| Elevation | One `z` per polyline | Per-node terrain following is not represented by the current format |
| Open procedural path | One rectangular prism per segment | No shared corner join; overlapping interiors and corner gaps can occur |
| Closed procedural path | Entire polygon is extruded, ignoring line width | A closed enclosure becomes a filled solid, not a perimeter wall |
| Browser preview | Closed paths also use filled extrusion | Changing only Unity would make the two views disagree |
| UVs | All procedural faces use `(worldX,-worldZ)` | Vertical faces have degenerate UV area; unsuitable for wall textures and tangent-space normals |
| Repetition | Global distance sequence starts at zero; final endpoint excluded | No fitting of the last panel, corner posts or explicit endpoint caps |
| Repeated prefab orientation | Local +X follows the segment | Existing X-aligned recipes are directionally compatible; a generic +Z-forward spline setup is not interchangeable |
| Repeat scale | `step` is in world metres; prefab X/Z are multiplied by map scale | Fixed step and scaled prefab length can overlap or leave gaps when scale differs from one |
| Resource resolution | `procedural_mesh` resolves one Material; `spline_repeat` resolves a GameObject | A profile ScriptableObject cannot simply be substituted into the existing resource slot |
| Colliders | `box` creates one bounds box over the whole generated object | Concave paths and gates can become blocked; use deliberate collision geometry |

The existing `kocp_fence_BrickStraight`, `kocp_fence_MetalStraight` and `kocp_curb_Straight` MDB entries are `kind="point"`. Preserve those IDs and their existing placement behavior; introduce separate IDs for path assets.

The map visual standard refers to `Assets/Art/MapSurfaces/Library.json`. At inspection, only the shader directory was present under `MapSurfaces`; the manifest and generated materials were absent. `MapSurfaceLibrary.Load()` falls back to PixelMaterials where no map material exists. Production acceptance must resolve this explicitly through the existing surface builder; do not silently label fallback materials as the new PBR profile.

## Unity approach comparison

| Approach | Suitable use | Decision for KOCP |
| --- | --- | --- |
| Custom polyline cross-section extrusion | Walls, curbs, plinths, continuous rails | Primary approach: direct control of joins, metric UVs, multiple materials and collision |
| Panel placement with separate posts | Metal fences, wire fences, modular barriers | Primary companion approach: preserve rigid details and connection sockets |
| Unity Spline Extrude | General extrusion and optional authoring previews | Evaluate later; does not itself define KOCP corner, gate or MDB semantics |
| Unity Spline Instantiate | Repeated objects along a spline | Optional placement helper; still needs panel fitting and endpoint ownership rules |
| Deforming complete existing wall prefabs | Selected flexible ornaments | Avoid as the baseline: stretches bricks, posts, hinges and authored bevels |

Unity's [Spline Extrude 2.8 documentation](https://docs.unity.cn/Packages/com.unity.splines%402.8/manual/extrude-component.html) includes square, road and spline-profile cross sections, caps and collider refresh. These are useful building blocks, not evidence that sharp wall joins or KOCP material conventions are already handled. The [Spline Instantiate documentation](https://docs.unity.cn/Packages/com.unity.splines%402.9/manual/instantiate-component.html) describes prefab placement along splines. Package availability and compatibility must be checked against this project's Editor before adding either dependency.

## Proposed asset contract

Store reusable source profiles and components separately from generated map geometry. Proposed locations are `Assets/Art/MapPaths/Profiles`, `Assets/Art/MapPaths/Prefabs`, `Assets/Art/MapPaths/Meshes` and `Tools/MapPaths/catalog.json`; these are planned paths, not existing deliverables.

Each catalog entry should declare a stable asset ID, construction method, nominal dimensions, material IDs, collision policy and supported height range. A profile needs an ordered cross section, hard-edge boundaries, material assignments, cap definitions and UV orientation. A modular family needs connector sockets and nominal connector distance, distinct from its render bounds.

For a path module, use metres, Y up, local +X along the path, local Z across the path and unit root scale. Put its root at the start connector on the base plane; end connector is `(length,0,0)`. Existing point prefabs retain their ground-centre pivots. Create dedicated components or wrappers instead of modifying those point prefabs in place.

Split fences into post, panel, rail, cap and gate components. Do not repeat a whole two-post fence prefab at every nominal interval: shared endpoints would receive duplicate posts. Corner posts belong to the path joint, and panel bodies belong to the adjacent spans.

### First production set

Dimensions below are nominal starting targets inferred from existing recipes. They require profile and camera review; catalog bounding dimensions include caps and ornaments.

| Proposed ID | Family and initial dimensions | Reusable reference | New source assets required |
| --- | --- | --- | --- |
| `kocp_path_brick_wall` | 0.30 m body, 0.40 m cap width, 1.60 m overall height | `Park/P_fence_BrickStraight.prefab` | Body and coping profiles, sealed ends, corner handling, optional separate pier |
| `kocp_path_concrete_lowwall` | 0.40 m thick, 1.00 m high | `Zoo/P_enclosure_LowWall.prefab` | Bevelled profile, end cap, expansion-joint detail |
| `kocp_path_curb` | 0.20 m thick, 0.18 m high | `Ground/P_curb_Straight.prefab` | Curb profile, end and dropped transition components |
| `kocp_path_metal_fence` | 4.00 m nominal connector spacing, about 1.60 m overall height | `Park/P_fence_MetalStraight.prefab` | Independent posts and panels, rails, short-span solution, gate sockets |
| `kocp_path_wire_fence` | 4.00 m nominal spacing, about 2.10 m overall height | `Park/P_fence_WireStraight.prefab` | Independent frame, mesh infill, posts and caps; second batch |
| `kocp_path_court_fence` | 4.00 m nominal spacing, about 3.10 m overall height | `Sports/P_courtfence_Straight.prefab` | Tall posts, frame and top rail; second batch |

Reference prefab paths are relative to `Assets/Art/MapProps/Prefabs`. Metal and wire reference bounds are approximately 4.28 m long because of post details; this is not a 4.28 m connector pitch. Brick reference bounds are 4.10 m because of coping overhang. Use sockets and recipe dimensions to establish placement.

Reuse canonical material IDs such as `Masonry_RedBrick`, `Concrete_Light`, `PaintedMetal_Charcoal` and `Metal_Silver`. Resolve their production materials through the shared map surface library. Declare per-family mesh budgets after the first reference model; do not apply one arbitrary triangle budget to all generated path lengths.

## Proposed generation rules

### Continuous walls

1. Convert vertices to world metres once. Validate finite values, positive thickness, distinct adjacent points and the supported topology. Preserve source data and element IDs for diagnostics.
2. Build the two offset boundaries from segment tangents. Use a bounded miter at ordinary joints; use a bevel when the miter exceeds the profile limit. An initial miter limit of four half-widths is a tuning proposal, not an MSFR requirement.
3. Reject or explicitly split reversals, self-intersections and offsets that collapse on very short segments. Bevels alone do not resolve every inner-boundary intersection. Treat T/X junctions as explicit junction assets in the first version.
4. Sweep body and coping cross sections with shared joint positions and appropriate hard normals. Add start/end caps only on open runs. A closed perimeter must retain an empty interior and have no duplicated seam cap.
5. Give vertical faces metric UVs using accumulated surface distance horizontally and physical height vertically. Give coping, end caps and bevel faces their own nondegenerate metric mapping. Do not normalize each segment to 0..1. Decide and document a deliberate texture seam for closed loops whose perimeter is not a texture-period multiple.
6. Rebuild dimensions and UVs for height overrides. Keep coping thickness and post details fixed where the construction requires it; do not blindly scale the entire detailed assembly. Define valid minimum heights for each family.

### Modular fences

Place one post at each required endpoint/corner, then distribute panels inside each straight span. Set the nominal maximum span from the family. Fit the last span using a declared short panel or by regenerating the panel body and rail lengths; keep posts, bar thickness and hinges rigid. Never place a rigid panel across an arbitrary corner based only on its centre tangent.

For the first version, represent a gate by a gap between separate path elements and a point gate asset. Share the gate socket positions with neighboring wall endpoints. Door/window openings inside a continuous wall need a later, explicit opening model; `polyline` has no standard hole interval field.

Use the single MSFR `z` as the base plane. If a stepped wall is needed, author separate runs with explicit elevations and transition assets. Arbitrary terrain projection or per-vertex heights would change represented geometry and requires a defined format extension or a clearly separate authoring/baking workflow.

### Collision and rendering

Generate collision independently from bevels, screws, wire strands and coping detail. Use simplified static non-convex meshes or individual segment boxes plus intentional corner coverage; never a single enclosing box for an L/U-shaped wall. Preserve actual openings. Whether thin fencing blocks bullets is a gameplay contract to decide separately from visual geometry.

Bake static output during import or authoring, with stable subasset keys based on element ID, chunk and material. Regenerate only affected paths. Merge by shared material within spatial chunks, keeping gates or future destructible parts separate. An initial chunk length around 16 m is a profiling starting point, not a guaranteed optimum. Unity notes that [manually combined meshes lose independent culling](https://docs.unity3d.com/6000.0/Documentation/Manual/combining-meshes.html); avoid merging an entire map perimeter into one renderer. Shared materials alone do not establish one draw call.

## MSFR integration plan

The current allowed modes are `prefab`, `procedural_mesh`, `spline_repeat`, `terrain_mask` and `marker`. Do not add `spline_extrude`, `path_wall` or other invented mode values to production MDB files.

Keep default `procedural_mesh` behavior for existing filled regions. Introduce an explicit, opt-in project profile discriminator before implementing closed perimeter walls. One possible representation is asset metadata such as `<p k="kocp.pathProfile" v="brick_wall"/>`, which fits the existing metadata container but has no generator behavior today. This is a proposed KOCP convention, not an existing MSFR standard. Legacy readers may ignore it and still fill the interior; preview parity and consumer capability checks are therefore required before release.

Add a narrow generator dispatch extension to `MapBuilder` and a profile resolver to the import integration. Dispatch only recognized path profiles; leave unmarked assets on the existing branches. Resolve profile dependencies and every referenced material/mesh/prefab through importer dependency tracking. Register all generated meshes as imported subassets. `Options.resolve` and `Options.instantiate` alone cannot replace the procedural geometry branch; the current code has no custom geometry callback.

Implement compatible browser preview behavior for opt-in profiles, or make its unsupported state explicit. Keep color/width/height previews simple if needed, but never show a filled courtyard when Unity produces a hollow enclosure. Do not globally reinterpret every `closed="1"` polyline, because existing terrain and building regions depend on filled semantics.

Export path definitions separately or update the asset exporter deliberately: the existing point catalog export is not sufficient to infer new path profiles. Validate a round trip through MDB, map parsing, browser preview and Unity import. Until opt-in behavior is implemented, open `procedural_mesh` paths and simple `spline_repeat` items can serve as limited prototypes only.

## Workflow and acceptance

First build one brick-wall profile and one fence family in an isolated Unity project using the existing staging workflow. Establish the generator and corner rules before producing all variants. Resolve the missing shared map surface outputs in that isolated build, preserve GUIDs and compare source hashes before any copy-back.

The test map should cover a straight run, L shape, acute and obtuse corners, short segments, near reversal, closed rectangular enclosure, clockwise/counterclockwise loops, a gate gap, nonzero elevation and map scales 0.5/1/2. Add a long path that crosses chunk boundaries. Reject unsupported self-intersections with element-specific errors.

Acceptance requires:

- Measured thickness and height, matched sockets, no corner cracks, duplicate posts or interior fill in perimeter mode.
- Valid mesh channels, winding, bounds, tangents and nonzero triangle/UV areas; consistent texture density across lengths and height overrides.
- Clear collision openings and no collision over courtyard interiors; closed/open gate behavior tested separately.
- Equivalent layout, height and closure semantics between browser preview and Unity; unchanged existing filled-region imports.
- Deterministic regeneration and preserved references across reimport and Editor restart.
- Fresh close-view and 75-degree gameplay-camera renders, including shadows and the distant readability of wire details.
- Measured renderer counts, geometry, import cost and collision cost for representative map lengths. Runtime performance is not established by this research.

The research findings above were established by source inspection and Unity documentation. The implemented pivot-pier and rounded-wall subset, its tests and its integration limits are maintained in [path wall assets](../guides/map-path-wall-assets.md). The broader inventory, shared importer dispatch and browser preview proposal remain outside that subset. Unity Splines is not required by the current implementation.
