# Body05: stylized adult base body

Body05 retains the adult proportions established for the Thunder Tier One reference
direction, within KOCP's existing 3,600-triangle body budget. The delivered OBJ,
GLB and native Unity mesh all contain the same **3,562 triangles**, an 86.7% reduction
from the earlier 26,756-triangle authoring surface.

## Runtime asset specification

| Property | Delivered value |
| --- | --- |
| Height / head ratio | 1.80 m / 7.58 heads |
| Triangles | 3,562 / budget 3,600 |
| Geometric vertices | 1,783 |
| Render vertices | 10,686, split for metric per-face UVs |
| Rig | 22 project nodes, stable Prototype03 names and hierarchy |
| Skin weights | At most 3 normalized influences per vertex |
| Rendering | One SkinnedMeshRenderer, one shared M_Skin_Medium material |
| Shader | KOCP/Character Pixel Surface, neutral anatomical pixels and quantized lighting |
| Hand shapes in native Unity mesh | GripCurl_L and GripCurl_R, 25/50/75/100 frames |
| Surface | Bilaterally symmetric, closed manifold, no degenerate triangles |

The complete-outfit limit remains 6,000 visible triangles and at most nine material
groups. Appearance05 currently peaks at 5,742 triangles and one shared surface group.
See [the pixel material contract](../standards/character-pixel-surfaces.md) for the new surface system.

## Files

| File | Purpose |
| --- | --- |
| `Assets/Art/Characters/Body05/Body05.obj` | Static triangle surface, metre UVs and normals; metres, Y up, Z forward |
| `Assets/Art/Characters/Body05/Body05.glb` | Skinned glTF 2.0, 22 nodes, inverse binds and unlit skin material |
| `Assets/Art/Characters/Body05/Body05_Mesh.asset` | Native mesh with skin weights and progressive hand shapes |
| `Assets/Art/Characters/Body05/Body05_Avatar.asset` | Valid Unity Humanoid Avatar |
| `Assets/Art/Characters/Body05/Body05.prefab` | Independent prefab using the shared project skin material |
| `output/character-body05/index.html` | Offline inspection with flat color, diagnostic clay, triangle wireframe and four poses |

The OBJ is static. The GLB carries the body skeleton and skinning; progressive
GripCurl frames are native Unity authoring data and are not exported to GLB.
Metric UV triangles deliberately overlap; they are not a paintable skin atlas.
Existing Body05 asset GUIDs and native mesh subasset IDs are preserved by rebuilding.

## Geometry and proportions

The anatomical foundation uses pinned MakeHuman hm08 CC0 asset data with an adult
male target, 65% average-muscle and 35% maximum-muscle at average mass. It is rebound
to a straight-arm A pose, near-vertical legs and parallel feet, then scaled to 1.80 m.
The source anatomy is reduced in one half and mirrored, preserving the median seam,
chin, scalp, hand reach, sole contacts and foot extremities. The simplifier uses
normal and skin-weight attributes to retain surface shape and joint transitions.
Small zero-volume collapse remnants are removed before validating the closed mesh.

The 163-node source skeleton is collapsed into the existing 22-node project naming
contract. Weights are merged by anatomical region, trimmed to three and normalized.
Hand deformation uses the existing progressive HandCurlAuthoring convention instead
of individual finger bones. Face bones are consolidated into Head.

| Measurement | Value | Definition |
| --- | --- | --- |
| Height | 180.0 cm | Sole minimum to scalp maximum, preserved on low mesh |
| Head height | 23.75 cm | Scalp to locked median underside-of-chin landmark |
| Head-to-height ratio | 7.58 | Height divided by head height |
| Shoulder envelope | 49.86 cm | Source relaxed surface extent in the 1.42–1.48 m band |
| Shoulder joint spacing | 38.63 cm | Upper-arm joint heads |
| Pelvis envelope | 33.12 cm | Source surface extent in the 0.952–0.968 m band |
| Hip / knee / ankle height | 96.36 / 52.29 / 7.42 cm | Bind joint heads above the floor |
| Foot length / width | 25.12 / 9.41 cm | Revised low-mesh foot below 13 cm height |
| T-pose span | 184.63 cm | Full low-mesh horizontal span in inspection T pose |

Envelope measurements describe the source reference bands, not a new circumference
measurement on the simplified surface. These proportions describe this adult design;
they are not population averages. The detailed source stays in authoring inputs,
and is no longer delivered as the production Body05 mesh.

The foot correction compacts the forefoot, lifts the instep and medial arch, and
preserves heel/forefoot contact with the floor. It changes only vertices below
17 cm; ankle, knee and hip pivots are preserved, while toe pivots follow the
revised forefoot. The triangle topology and 3,562-triangle budget are unchanged.
Appearance05 shoes and boots use a supporting-line envelope with a 6 mm sole
margin, a raised toe box and a slight toe spring. Their footprint is 26.32 ×
10.61 cm. The old radial interpretation of support distances produced 17.11 cm
wide soles; it is no longer used. Laces follow the authored vamp surface.

Observational references are Thunder Tier One's customization screen and the
[THE FINALS combat boot image](https://www.thefinals.wiki/wiki/File:Rare_COMBAT_BOOTS-Snow.png).
These guide toe volume and silhouette, not physical measurements taken from
perspective images. See `Tools/CharacterBody05/References/Feet/sources.json`.
`output/foot05/Foot05_BeforeAfter.png` compares side/top geometry at an identical
scale; `output/appearance05/Foot05_Unity.png` shows the actual pixel materials.

## Inspection and validation

Open `output/character-body05/index.html` for geometry inspection. Its flat-color
export preview is separate from the current Unity pixel skin. View actual skin renders
in `output/appearance05/PixelSurface_Review.png` and interactive textured clothing in
`output/appearance05/index.html`. Use the diagnostic clay toggle to inspect anatomy and triangle wireframe
to inspect density. Front, side and back views share the same orthographic scale.
The guide is based on the measured head height. Available poses are relaxed standing,
bind A pose, T pose and bent elbows/knees. The underwear mask is a browser-only
rest-space color mask, not a garment or extra exported geometry.

Geometry and independent export checks verify the triangle budget, metric UV edge
lengths, symmetry, manifold edges, Euler characteristic, finite normals, positive
triangle areas, three-weight normalization, GLB inverse binds and OBJ/GLB agreement.
The browser checks four poses, six cameras, four inspection toggles and a 390-pixel
layout against actual WebGL pixel output.

The Unity build checks the native Humanoid Avatar, shared skin shader, bind-pose
agreement, finite T-pose and bent-joint vertices, and both progressive grip channels.
Native rest-skin maximum error is approximately 0.00000012 m. Static checks do not
certify every gameplay animation or clothing pose.

## Rebuild

Python with NumPy, Node.js with WebAssembly support and the pinned Unity editor are
required. All geometry processing runs locally; no package installation is needed.

```powershell
python Tools/CharacterBody05/build_body.py
python Tools/CharacterBody05/verify_asset.py
node Tools/CharacterBody05/review.mjs
powershell -NoProfile -File Tools/CharacterBody05/build_unity.ps1 -CopyBack
```

`fetch_sources.ps1` restores missing pinned MakeHuman inputs if needed. The generator
verifies source and vendored simplifier SHA-256 values. `stylize.py` handles the
budget, symmetry, rig consolidation and metric UV contract; `simplify.mjs` invokes
the pinned meshoptimizer 1.3.0 module. Its MIT license and hashes are retained in
`Tools/CharacterBody05/Vendor/meshoptimizer`.

Unity stages through `Tools/Unity/StageProject.ps1` in `Temp/Body05Authoring`. Copy-back
is limited to Body05 native assets and metadata, with concurrent-edit and GUID
checks. Logs, screenshots and verification reports are under `output/character-body05`.

## References and integration

[Thunder Tier One](https://store.steampowered.com/app/377300/Thunder_Tier_One/) guides
proportions and the relationship between anatomy and clothing volume. Its game meshes
and textures are not used. Observational screenshots and sources are retained in
`Tools/CharacterBody05/References`.

MakeHuman core asset data is pinned to revision
`a8bc2d54ff0ac92e78ff71431b1023eda42bf482` under CC0. The licenses and input hashes are
retained in `Tools/CharacterBody05/Sources/MakeHuman`. No MakeHuman application code
is imported. The meshoptimizer tool license is separate from the CC0 input assets.

Body05 has its own anatomical bind positions even though it uses the project's
22 node names. Appearance05 now supplies fitted upper/lower garments, shoes, headwear,
three armor levels and four backpack layer fits. The canonical wardrobe scene uses
Body05. See [the appearance standard](../standards/character-appearance-standard.md) for fitting,
coverage, budget, migration and rebuild contracts.

CharacterDemo and ParkPrototype03 test-scene actors now use Body05 and Appearance05.
The migration preserves existing controllers, AI and weapon components, resets bone
rest transforms/avatar, captures the rig again, refreshes hit-zone anchors and
ragdoll configuration, and regenerates static park previews with all pixel UV channels.
Run `Tools/Appearance05/migrate_scenes.ps1 -CopyBack` for the isolated migration and
scene PlayMode smoke checks. Gameplay player and park rebuild entry points also
select Body05. Historical standalone weapon demonstration scenes are not migrated.
