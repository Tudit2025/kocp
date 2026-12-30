# ModernTwin broadcast pole

Prefab: `Assets/Art/MapProps/Prefabs/Park/P_broadcast_ModernTwin.prefab`. Mesh: `Assets/Art/MapProps/Meshes/SM_broadcast_ModernTwin.asset`. The object has two opposing recessed horns, a dark mast and a guarded beacon. Dimensions are game design values, not measurements from a photograph.

The envelope is 0.716 x 4.800 x 1.246 m; the base is 0.5 x 0.5 m at Y=0. The established mesh has 7,948 visible triangles within a 3,500–8,000 budget, 17 renderers and four simplified static colliders. Keep identity root scale.

| Component | Pivot / direction |
| --- | --- |
| Body | Ground origin |
| SpeakerFront | `(0,3.79,-0.13)`, local -Z, 10 degrees down |
| SpeakerRear | `(0,3.55,0.13)`, local +Z, 10 degrees down |
| Beacon | `(0,4.33,0)` |

Use existing charcoal painted metal, ivory polymer, gunmetal/silver, hard black rubber, light concrete, yellow painted metal and warm-white emission. The yellow/emissive beacon substitutes for the reference's orange transparent cover; there is no orange-glass, flashing, audio or Light behavior.

ScenePropBroadcast and ScenePropBroadcastBuilder implement the targeted `Rebuild Modern Broadcast Pole` menu. Inspect horn wall thickness, rim, central driver, brackets, wiring, hatch and anchors in fresh views. The shape reference is the PUB warning-system photograph recorded at `https://mothership.sg/2024/09/alkaff-lake/`; it is not a texture input. Follow the [map standard](../../Docs/standards/map-prop-production-standard.md).
