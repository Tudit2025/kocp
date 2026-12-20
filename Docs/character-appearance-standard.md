# Body05 appearance standard

Body05 is the current wardrobe and dressed gameplay body: 1.80 m, 7.58 heads, 3,562 source triangles,
22 rig nodes and at most three normalized influences. Appearance05 fits the complete
wardrobe to its anatomical A-pose bind space. Existing Appearance03 assets remain
available for lower-level authoring and compatibility tests; their bind positions are incompatible with Body05.

## Authoritative assets and entry points

| Purpose | Path |
| --- | --- |
| Source body | `Assets/Art/Characters/Body05/Body05.prefab` |
| Body profile | `Assets/Game/Appearance05/BodyProfile05.asset` |
| Clothing catalog | `Assets/Game/Appearance05/AppearanceCatalog05.asset` |
| Dressed character | `Assets/Game/Appearance05/Character05_Appearance.prefab` |
| Generated geometry | `Assets/Art/Characters/Appearance05/Meshes` |
| Current interactive wardrobe | `Assets/Scenes/AppearanceWardrobe.unity` |
| Offline review | `output/appearance05/index.html` |

The scene uses the existing wardrobe UI and procedural animator with freshly
captured Body05 rig metrics. The retained `Prototype03Wardrobe` component name is a
serialized compatibility interface; its heading and persistence key use the catalog
body ID. ParkPrototype03 and CharacterDemo also use Body05/Appearance05, with refreshed
rig metrics, hit-zone anchors and ragdoll configuration. Their existing scene and prefab paths remain stable.

## Selection, fitting and budgets

Preserve the 13 stable item IDs, palette order and shared material GUIDs. There are
three uppers, three lowers with footwear, three headwear choices (including none),
three armor levels and one backpack. Choose one upper, lower and head item. Torso
additions use Front/Back/Waist occupancy; armor occupies Front and may coexist with
the Back backpack. Conflicting API/save selections are rejected atomically.

`Tools/Appearance05/build_clothes.py` is the fitting recipe. It derives a canonical
arm frame from Body05's actual joints, clips coverage boundaries, and transfers
rest-space positions, normals, weights and morph mappings from the source triangles.
Cuffs, collar, hems and hidden-body regions use the same clipped boundaries. Fitted
upper/lower surfaces have 8/12 mm clearance; turned edges overlap exposed skin.
Pockets, plackets, belt loops, knee panels, shoe soles/laces, cap brim, helmet fittings
and armor straps are separate geometric details. Shoes envelope the foot contour
rather than following separate toes.

The source Body05 mesh stays at 3,562 triangles. The catalog's coverage partition
has 4,730 triangles because it inserts exact clothing cut lines, without changing
the body surface. Covered triangles are omitted when composing the dressed mesh.
The 216 supported style combinations currently peak at **5,742 visible triangles**
and **1 shared material group**, within the **6,000 / 9** outfit budget. These are
measured composed totals, not the sum of all catalog meshes. Material verification
constructs an actual maximum-distinct-color selection for each style combination.

The backpack has four prebuilt fits: no armor, light, medium and heavy. Its bag
spacing and strap clearance follow the selected layer, with reduced clearance over
the shoulder. `AppearanceItem.fitVariants` declares the supporting item ID and mesh.
`ResolveMesh` selects it during composition. Variants share bind matrices and material
slots, are validated with the catalog, and do not add renderers or per-frame fitting.
Adding more overlapping layers requires explicit variant validation.

## Materials and renderer ownership

Follow the [character pixel surface contract](character-pixel-surfaces.md), which
supersedes the older flat-skin and baked-color character material rules. The shared
surface library separates neutral patterns, normal/response maps and surface parameters
from the diffuse palette. `ItemSelection.surface` selects the fabric independently of
the color index. Empty surface IDs preserve the original style default for old saves.
Submesh zero uses the selected fabric/color token; trim, metal hardware and soles retain
their own profiles. Composition writes surface/color IDs per vertex and uses one shared
pixel material. UV1/UV2 retain rest-space position/normal for stable triplanar sampling.
Skin uses the same shader with a neutral anatomical pixel atlas. The offline viewer loads
the actual maps with approximate lighting; Unity captures are the final render reference.

All mesh UV0 coordinates are metric in rest space. Body clipping retains all four
progressive frames of `GripCurl_L` and `GripCurl_R` through barycentric source mapping.
Clothing vertices have zero hand deformation. Do not apply the static UV replacement
tool to these skinned assets. Bind matrices must match BodyProfile05 exactly; matching
22 node names alone does not make Prototype03 geometry compatible.

`CharacterAppearance.Apply` combines the selected surfaces into one SkinnedMeshRenderer,
grouped by shared Material objects. Each material/pass still costs a draw. Identical
live outfits share cached meshes; the last owner releases them. Applying an unchanged
selection does not rebuild. Animation and layer fitting do not rebuild per frame.
Disable/destroy restores the serialized dressed mesh, materials and bounds.

## Persistence and API

Read `Selection` as a copy, modify it, then call `Apply`. Use `SaveJson` and
`TryLoadJson` for persistence. Current saves use version 2 and `bodyId=Body05`;
the preference key is `KOCP.Appearance.Body05.v2`.

BodyProfile05 explicitly lists Prototype03 in `migrateFromBodyIds`. Valid version 2
Prototype03 style/color selections migrate to Body05-fitted geometry, retaining
item IDs, skin, hair, fabric and footwear palette indices. Supported version 1 saves
with no body ID also migrate. Unknown bodies, unknown items, invalid colors and
occupancy conflicts keep the current visible outfit and selection on failure.
Migration never reuses another body's mesh. Legacy catalogs do not opt into the
reverse migration. When no Body05 preference exists, the wardrobe's load button may
read a supported legacy preference; saving writes the Body05 key.

Appearance owns visual selection and mesh composition. It does not change health,
armor values, ammunition, hit zones, body proportions or animation ownership.

## Rebuild and acceptance

From the repository root:

```powershell
python Tools/Appearance05/build_clothes.py
powershell -NoProfile -File Tools/Appearance05/build.ps1 -CopyBack
python Tools/Appearance05/make_preview.py
node Tools/Appearance05/review.mjs
```

The build stages in `Temp/Appearance05Bake` through the supported staging helper,
imports the recipe, validates all 216 combinations, creates the native catalog,
prefab and wardrobe scene, captures Unity views and runs Body05 plus Prototype03
compatibility tests. Source mapping is checked against the native Body05 mesh to
reject stale fitting data. Copy-back is restricted to Appearance05 assets, the
canonical wardrobe scene and new script metadata. Concurrent edits and existing
GUIDs are checked. Temporary reports, NUnit results, screenshots and browser output
belong under `output/appearance05`.

Acceptance covers bind matrices, metric UVs, three-weight normalization, exact
coverage totals, shared material identities, layer selection, budgets, valid/invalid
migration, cache ownership, progressive hand frames and enable/disable restoration.
Review standing, walking, running, kneeling and raised arms with each armor level.
The wardrobe scene is also exercised in Play Mode. Static pose checks and these
samples do not certify every future combat animation or garment combination.

For legacy authoring maintenance, `Tools/Appearance03/build.ps1 -CopyBack` still
regenerates Appearance03. Its builder preserves the canonical Body05 wardrobe scene
when Appearance05 exists. Current dressed gameplay builders select Body05 directly;
`Body05SceneTests` checks both CharacterDemo and ParkPrototype03 in Play Mode.
Body, clothing or rig changes still require procedural, weapon attachment, hit-zone
and ragdoll validation; passing the scene smoke checks does not replace those checks.


## Armor silhouette revision

Medium armor uses a CPC-inspired lightweight upper-body carrier: chest/back coverage,
wide cummerbund, padded shoulder straps and three distinct front magazine pouches.
Heavy armor uses an Osprey-inspired extended vest: larger torso coverage, collar,
deltoid guards, overlapping abdominal protection and additional side pouches.
Armor bodies and guards use the selected textile profile; only small buckles use metal.
The medium/heavy meshes contain 248/356 triangles. Backpack fit variants have been
spaced for their revised rear panels. This is a stylized interpretation, not a replica.

Visual references: [Ars Arma CPC](https://www.arsarma.ru/catalog/korsetnye_zhilety/a_korsetnyy_zhilet_cpc_mod_2/)
and [Osprey configurations](https://rngdsairsoft.blogspot.com/2017/03/osprey-mk4-body-armour.html).


## Geometry clearance maintenance

Large fitted panels include edge midpoints and a surface-projected center; smaller
panels also use projected center fans. Long straps are sampled at no more than
7.5 cm along the authoring path. Armor and cap corrections move coincident corners
together, then regenerate normals and metric UVs. Armor targets 14 mm clearance
from the base body, above the 8 mm fitted shirt shell; the cap targets 3 mm.

Run `python Tools/Appearance05/audit_clearance.py` after regenerating clothes.
It checks material-zero triangle centers against the reference body for armor,
headwear and backpacks. This is a rest-pose sampling check, not a proof of zero
triangle intersections for every arbitrary animation or accessory combination.
Unity tests cover supported outfits, binding, movement and finite deformation;
review the generated pose images for visual regressions.
