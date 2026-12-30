# Geometric grass production

Grass uses real tapered leaf geometry, shared pixel materials and metric UVs. Preserve existing plant prefabs. The delivered static specimens are `P_weedblade_Single` and `P_weedshort_A`; the larger variant table below is a production target, not a claim that every variant exists.

The playable park also uses scene-owned instanced mesh variants. Its low mat, narrow tall
clump and seed heads are registered separately in `Tools/MapProps/catalog.json:sceneGrassVariants`.
See [ground surface composition](../guides/ground-surface-system.md) for their actual geometry budgets,
placement rules, capabilities and reproducible performance workload. They reuse the leaf
generator and existing dynamic grass material without changing the static specimen prefabs.

## Form and budgets

Use clustered roots, varied short/medium/long leaves, outward curves, tapered tips and visible gaps. Avoid uniform rods, radial flowers and hidden ground disks. Review at the gameplay camera plus 60/75/90-degree top views with a 1.8 m character standing, moving and kneeling.

| Type | Height / maximum span (m) | Leaves | LOD0 triangles | Target variants |
| --- | --- | --- | --- | --- |
| weedcrack | 0.08–0.20 / 0.10–0.30 | 3–6 | 48–120 | A, B |
| weedshort | 0.15–0.35 / 0.25–0.55 | 6–12 | 96–240 | A, B, C |
| weedwild | 0.30–0.60 / 0.40–0.80 | 12–20 | 192–400 | A, B, C |
| weedtall | 0.55–0.90 / 0.50–1.00 | 18–30 | 360–720 | A, B |

Count backs, thickness and caps. Thin closed triangular sections along a curved centreline give 10/16/22 triangles for two/three/four sections plus a tip. Avoid degenerate tips and coincident front/back planes. Start with leaf widths 0.015–0.04 m for short grass and 0.025–0.06 m for tall accents. Roots may penetrate 5–15 mm. Shape variation must be baked into geometry, not instance scale.

The current single leaf has 22 triangles/66 exported vertices; Short A has ten leaves, 220 triangles/660 vertices. These counts include face/UV splits. See [specimen notes](../../Tools/MapProps/weed-prototype.md).

## Surface and placement

Use existing Foliage_Green, Deep or YellowGreen materials, preferably one per clump and at most two. Follow [map props](map-prop-production-standard.md) and [materials](materials-plan.md). Keep UV0 metric; do not stretch each leaf to a 0–1 atlas. Root scale is one, Y up, origin at ground centre. No color overrides, dedicated grass textures or per-leaf colliders/bones.

Use deterministic scatter, local clusters and clear navigation/interaction zones. Starting densities are 0–2 clumps/m² for maintained lawns, 2–5 for verges/tree roots and 4–8 for small wild patches. Sample support height per clump and exclude paving, interiors, step risers and water. Short grass receives shadows and normally does not cast them. Concealment gameplay, if added, belongs to independent region data.

## Rendering and dynamics

Separate mesh generation, scatter, rendering and interaction. Use spatial batches with bounds that include leaf overhang and motion; 4 x 4 m is an initial tuning size, not a mandatory implementation. Shared material does not prove a single draw call. Verify the actual submission path and device cost.

LOD0 is required. Future LOD1 targets 35–55% of LOD0 by removing internal leaves/segments while preserving silhouette. Orthographic camera zoom and screen size, rather than distance alone, determine useful LOD policy. Report each actual LOD separately.

The [dynamic controller](../guides/dynamic-grass-controller.md) supplies existing wind and interactor deformation through a dedicated material retaining source textures. UV3/TEXCOORD2 stores leaf response; UV4 stores roots; UV2 remains reserved. Apply identical deformation to lighting/depth/shadow passes and expand bounds. Per-block interaction filtering remains unimplemented; view-frustum chunk culling is a separate capability.

## Acceptance

Register actual new variants and budgets in `Tools/MapProps/catalog.json`. Generate through ScenePropWeeds/ScenePropWeedBuilder, preserving old GUIDs. Run map/material validators, review root contact and top-down readability, and compare unrelated-asset hashes. For large scatter changes, profile fixed-seed 0/500/2,000-clump scenes after warmup for at least 300 frames, recording CPU/GPU time, draw calls, vertices, triangles, memory and shadow settings. Those workloads establish a budget, not a promised supported count.

Deliver prefab paths, dimensions, geometry counts, materials and actual collision/shadow/LOD/wind capabilities. Review media is disposable; keep the source recipes and runtime assets.
