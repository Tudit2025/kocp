# Grass specimens

`P_weedblade_Single` has 22 triangles/66 exported vertices and bounds about 0.037 x 0.324 x 0.181 m. `P_weedshort_A` combines ten leaves into 220 triangles/660 vertices and bounds about 0.339 x 0.313 x 0.431 m. Both live under `Assets/Art/MapProps/Prefabs/Nature` and use shared Foliage_Green.

ScenePropWeeds creates closed tapered triangular sections along a cubic curve. Blade parameters define height, width, thickness, bend, tip droop, twist, section count, root and direction. ShortBlades uses seed 2719 without changing Unity global randomness. ScenePropWeedBuilder binds materials and exports assets/manifests; `Rebuild Weed Prototype` updates the two specimens incrementally.

Keep root scale one, metric UV0, no collider, receive shadows and disable shadow casting. The approximately 8 mm embedded roots are included in bounds. Verify topology, positive volume, normals/tangents, UV edge scale and top-down readability. These are static source assets; dynamic wind/interaction uses the separate Vegetation prefab. See [geometry standard](../../Docs/standards/ground-weed-production-standard.md) and [dynamic grass](../../Docs/guides/dynamic-grass-controller.md). Generate inspection images when needed and remove them after review.
