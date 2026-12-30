# Dynamic grass controller

The maintained implementation uses GPU wind/bending and a CPU interactor model. Play ParkPrototype03 to inspect it. Assets are `Assets/Game/Vegetation/Prefabs/P_WeedShortDynamic.prefab` and `Materials/M_GrassDynamic.mat`; code is under `Assets/Code/Vegetation`.

## Ownership and data

GrassInteractionModel owns stable IDs, fixed slots, input validation, timeout and recovery. DynamicGrassController owns material binding, lifecycle and GPU upload. GrassBusConnection adapts IGrassEventSource; the shader performs world-space wind, radial/velocity bending and height filtering. No per-clump update script or CPU mesh deformation is required.

Each controller supports 64 slots including fading influences. A 65th interactor is rejected, not substituted; RejectedUpdates records rejected bus updates. Update the same ID, including stationary heartbeats, every frame or at least 10 Hz. After 0.5 seconds without an update, influence starts fading. Supply feet position, world velocity, radius, strength and height tolerance on Unity's main thread.

```csharp
grassController.Bind(busAdapter);
grassController.UpsertInteractor(new GrassInteractorState(
    actorId, feetWorldPosition, worldVelocity,
    radius: 0.65f, strength: 1f, heightTolerance: 0.55f));
grassController.RemoveInteractor(actorId);
grassController.Bind(null);
```

Teleports reset influence at the new position. Multiple actors combine under a bend limit; actors on another floor outside height tolerance do not bend the grass. Recovery fades weights and does not preserve long-lived tracks.

## Resource lifecycle

Configure the controller with the dynamic material and renderer group, or call Configure. It creates one runtime material for the group and reuses two 64-element upload arrays. Disable unsubscribes, clears influences, restores original materials and releases the runtime material; enable reconnects the retained event source. Groups do not compete over global shader state.

Automatic LateUpdate follows actor movement. For external scheduling, disable AutomaticUpdate and call Tick once. Offline editor capture must call ReleaseResources when finished. Default wind amplitude is 0.025 m, frequency 1.6 rad/s and gust strength 0.35.

The dynamic mesh preserves 220 triangles/660 vertices and metric UV0. UV3 contains leaf length/flexibility/phase/height; UV4 contains each leaf root. UV2 is reserved. Bounds add 0.5 m per side. Source pixel materials and textures remain unchanged. Lighting, depth, depth-normal and shadow passes share deformation; bent normals/tangents are an approximation.

## Limits and verification

`TODO(GRASS_BLOCK_INTERACTION)` marks future per-block interactor filtering. Current shader iteration reaches the final occupied slot; renderer groups are not spatial filters. ParkGrassField separately performs chunk visibility and instanced rendering. Neither the 64-slot capacity nor a demonstration count is a device performance guarantee.

Motion vectors, baked lightmap sampling and mobile-specific qualification are not implemented. Validate additional rendering paths before relying on them. Use `Tools > KOCP > Vegetation > Build Dynamic Grass Demo` and vegetation EditMode tests. Fresh fixed-camera captures can verify pressed/recovered/other-floor behavior. Generated frames, movies and validation summaries are temporary evidence; see [vegetation tools](../../Tools/Vegetation/README.md).
