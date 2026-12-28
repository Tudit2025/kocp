# Periodic world map integration

The world uses XZ coordinates. Tile layouts use 200 x 200 unit tiles, indexed `x + z * width`, with one authoritative map. Existing scenes can set UseSceneBounds/SceneSize without scaling art. Wrapping supports negative coordinates, translated origins, corners and movement across multiple periods.
MapLayout.StaggeredColumns offsets odd columns by half a tile along Z; an even number of
columns preserves the same translation periods at the horizontal seam. TileAt/TileOrigin,
TileLocalPoint and Neighbors define containing squares and their six edge neighbors. This
is a square-tile offset layout, not hexagonal tile geometry. Rectangular layouts keep four
edge neighbors. Matching authored scene bounds use the layout's topology; arbitrary scene
rectangles retain a single-cell topology.

## Entry points and ownership

ParkPrototype03 uses origin `(-38,0,-32)` and a 76 x 64 m scene rectangle. MapScene explicitly lists static content and the four actors; it does not scan names or rebuild the park at runtime. Navigation bakes translated collision sources over a 3 x 3 neighborhood; character bindings preserve navigation and animation history across seams.

WorldMapDemo uses DemoLayout: 3 x 2 tiles and a 600 x 400 area. It exercises edge/corner movement, moving targets, replicas, camera continuity and deduplicated interaction. Its builder owns demonstration assets; make separate Layout/Tile assets for authored maps.

The four authored inputs in `Docs/msfr` have separate production tile definitions,
prefabs and a 2 x 2 example layout. See [example map tiles](example-map-tiles.md)
for source preparation, coordinate conversion, relief baking and scene assembly.

`RandomLoopMap` assembles derived seam-matched versions into a seeded 4 x 4,
800 x 800 m editable periodic scene and is the default gameplay entry. It composes
the production player, nineteen guards, combat, consumables, skills, vision and audio. See [random loop map](random-loop-map.md)
for gameplay integration, regeneration and the terrain edge treatment.

Spatial owns neutral queries/identity. WorldMap core owns topology, MapWorld, MapEntity, replica lifecycle and authoritative interaction forwarding. Combat and Gameplay adapters connect existing health, movement, AI, projectiles, sound and particle systems. Core does not reference those gameplay systems or Samples. There is no global map singleton; explicit Bind permits independent maps.

## Authoring and registration

1. Author tiles in `[0,200] x [0,200]` with identity rotation/scale and a lower-left local origin. Build a complete rectangular Layout with valid Tile references.
2. Place MapWorld with the layout or scene bounds. Its origin supports translation only and must remain fixed while running. Current authoritative tiles stay resident; no asynchronous streaming is supplied.
3. Register dynamic objects with MapEntity.Bind(world). Static roots disable wrapping. Nested entities own separate replicas and are excluded from their parent's snapshot.
4. Bind MapReplicaSystem to world/observer and an explicit View camera (MapScene does this automatically). ViewRadius is a minimum observer window; the camera frustum adds visible images beyond it. VisibilityPadding conservatively includes nearby shadow/VFX casters. Enable IncludeContactObservers to maintain native contacts around entities explicitly marked RequiresContactReplicas; SimulationRadius covers their body size, movement between refreshes and native ground probes. It is independent of WrapPosition and query range. The former IncludeDynamicObservers serialized setting migrates automatically, but wrapping entities no longer implicitly request contact neighborhoods. Excessive configurations above 4096 images per entity/query are rejected.
5. Call InvalidatePresentation after hierarchy/component/rig changes. Immutable static groups may disable DynamicPresentation; edits then require explicit invalidation.
6. Use MapCharacterBinding for current actors and MapThrowableBinding for native Rigidbody spawners. MapScene.Actors and these bindings explicitly request contact replicas. Supply projectile space before release validation/instance creation; pooled reuse must replace old space. Ragdoll wrapping and contact neighborhoods follow WrapAnchor while retaining body velocity. Query-driven ProjectileSimulation does not need native contact neighborhoods.

Every obstacle participating in map queries must be registered. An arbitrary unbound Collider is not authoritative map content.

## Query and interaction contract

Nearest returns the closest periodic image. Source/Component/BelongsTo resolve proxies to original nodes. SharesSpace isolates separate maps. RaycastAll queries translated authoritative geometry and returns visible-image points; OverlapSphere supplies image-aware ClosestPoint/ToSource. SphereCollisionQuery provides release and sweep behavior with self/proxy exclusion.

One attack transaction uses one MapInteraction to deduplicate by authoritative receiver; independent shotgun pellets use separate transactions. Replicas subtract their translation from hit/origin points before applying the original interaction; impulse/direction/attacker remain unchanged. Area effects choose the closest or strongest valid contact before committing. Do not register replicas as additional DamageableTarget, AI or projectile instances.

Periodic ray hits retain the original Collider but an image-space point. Convert that point back before sampling original-local material/geometry. Overlap results retain the exact image translation through SpatialCollider.ToSource. Save authoritative positions, not visible replica coordinates.

Static proxy colliders support native blocking and local native probes. Full cross-boundary rigidbody collision callbacks and automatic two-sided pushing are not forwarded; adapters must translate such interactions to effects on the original.

## Replica responsibilities and demand

| Requirement | Owner / representation | What needs maintenance |
| --- | --- | --- |
| Continuous appearance across a seam | Presentation image | Evaluated pose, renderer/material properties, lights, lines/trails and particle snapshots; native collider endpoints remain available for legacy local picking |
| CharacterController movement, stance/foot probes, native Rigidbody flight and ragdolls | Contact neighborhood around an explicitly registered demander | Nearby translated colliders, parent transforms, shape, enabled state, layer/filter settings and physical material |
| Hitscan, AI sight, vision occlusion, release/sweep queries and explosions | Spatial queries against translated authoritative geometry | Exact source identity and image-space hit coordinates; no presentation image is required |
| Pickup inventory, damage, armor, AI, ammunition and projectile fuse | Authoritative object only | One state and one interaction transaction; no duplicated controllers or registries |
| Sound / weapon effects / grass | Existing dedicated adapters and instance draws | Map the existing presentation; never replay a second logical event |

An object can be a visible or collidable target without requesting a neighborhood of its own.
Ground pickups retain wrapping, visible images and nearest-image pickup distance; they do not
request surrounding native collision images. Characters and native Rigidbody throwables do.
The park's contact demanders are therefore its four actors before native throwables spawn,
rather than the actors plus every consumable pickup. Custom native movers must explicitly
set RequiresContactReplicas; this does not depend on WrapPosition being enabled.

Presentation and contact demand use separate sets, keyed by the same authoritative entity
and periodic offset. Their union owns one endpoint per key. An image needed only for contact
is built from collider nodes and their parent transforms: it has no renderer, particles,
lights, audio, Animator, gameplay scripts or independent Rigidbody. It is not registered in
MapEntity.Images, which is a presentation list. When the camera needs that image it is
replaced by a full presentation snapshot; when only contact remains it becomes a collider
snapshot again. Structural-version changes, disable/destruction, rebinding and topology
rebuild invalidate the corresponding snapshots. Purpose transitions reuse separate visual/contact
snapshots from a bounded inactive cache; a cache miss builds the required snapshot. Inactive
snapshots have no active renderers/colliders and are removed from MapEntity.Images. They never
remain interaction endpoints. CacheCapacity defaults to 128 inactive endpoints, in addition to
currently demanded endpoints; zero disables caching. Invalid versions, source removal,
world rebinding, topology rebuild and shutdown release cached snapshots as well.

LateUpdate/Refresh evaluates both demand sets after gameplay and animation, then synchronizes
presentation once and prepares current contact poses. FixedUpdate/RefreshContacts reevaluates
only contact demand and copies transforms/collider state; it does not rerun material, light,
particle or custom IMapReplicaPresentation updates. Membership for the last presentation
frame is retained during physics ticks. Native contact candidates use collider bounds,
not decorative renderer bounds, and objects without enabled colliders are skipped. Static
bounds remain cached; mutable geometry uses the existing invalidation contract. Contact
selection derives box/mesh/terrain extents from current transforms and uses conservative
sphere/capsule/controller bounds, so a wrap or transform edit cannot leave membership
dependent on the previous PhysX pose. Unknown collider types fall back to native bounds.

Presentation combines the authored ViewRadius square with the explicitly bound camera's
complete frustum. Candidate periodic images use its XZ bounds and then a padded six-plane
AABB test; camera pose, aspect ratio, near/far clip and FOV are reevaluated every refresh.
ViewRadius remains the fallback for callers without a camera and a minimum around Observer (the gameplay camera in RandomLoopMap).
VisibilityPadding defaults to 8 m; unusually long shadows and custom VFX still require an
appropriate authored margin. Queries do not require extending visibility to weapon range. Contact radius must remain large enough for
native movement and body extent; disabling contacts is not a valid performance shortcut.

## Presentation lifecycle

Presentation replicas copy visual/native state and strip gameplay MonoBehaviours, Animator, rigidbodies, joints, audio sources and cameras before activation. Animation and particles evaluate only on the original. Structural changes rebuild snapshots; normal transforms, material properties and visibility synchronize. Source-side custom presentation bridges are cached at bind/rebuild; adding such components requires InvalidatePresentation. IMapReplicaFactory supplies presentation snapshots; contact-only images use the built-in collider hierarchy.

MapAudioBinding maps existing pooled voices near the listener without replaying sounds. MapWeaponPresentation maps existing weapon particle effects. ParkGrassField draws visible periodic images with translated instance matrices rather than cloning every clump. Grass deformation uses periodic coordinates. CombatVisionPresentation handles original/image visibility. Wrap after animation/fire and before the player visual snapshot.

World-space lines/trails/particle positions translate at a seam. Native world-space particle trail history must be cleared because its history cannot be translated through the current public API; local trails or TrailRenderer are alternatives. Custom native systems can implement IMapReplicaPresentation/factories. Disabling, destroying, rebinding or rebuilding releases active and cached replicas.

MapScene preloads one visual and (where applicable) one contact snapshot per immutable
static root during runtime initialization, subject to CacheCapacity. Meshes, materials and
TerrainData stay shared. This deliberately pays first construction before gameplay; it does
not asynchronously stream the authoritative map. PrewarmDistance (40 m) prepares approaching
images and possible post-wrap neighborhoods. PrewarmPerRefresh (1) limits optional preparation
to one snapshot per refresh; mandatory visible/contact demand is never delayed. Optional
prewarming skips the observer's crossing frame. Cache capacity protects currently demanded
keys during eviction and prewarming preferentially retains immutable snapshots. Arbitrary
teleports, very large camera changes or cache exhaustion may still require synchronous misses.

Cached immutable local-space hierarchies can change periodic offset by translating only their
root; world-space effects use full synchronization. Dynamic bounds reuse owned component lists
until explicit structural invalidation, and material synchronization reuses a list instead of
allocating sharedMaterials arrays for every renderer. Snapshot script removal groups scripts
by GameObject, matching RequireComponent's scope instead of a quadratic whole-tile scan.
CreatedCount/ReusedCount/DestroyedCount and CachedCount expose lifecycle diagnostics; counters
are cumulative for the system instance. The cache count bounds endpoints, not texture memory
or individual hierarchy complexity. There is no promise of constant frame time for arbitrary
content or an unlimited population.

## Build and validation

The park's `10 World Map/Fractured loop boundary` uses `MapBoundaryVisual` to draw
double-sided knee-height seam curtains (0.55 m, seeded height variation of 0.17 m).
The bottom stays on the true seam at the map origin plus GroundOffset (-0.035 m);
the top has a small lateral wave. This assumes a flat perimeter, as in the park.
The component owns two temporary meshes, releases them on disable, and submits
camera-culled periodic edges without colliders, rigidbodies, MapEntity registration,
shadows or navigation geometry. Each lattice edge is drawn once. Edit mode shows
all authored tile edges, including the outer perimeter; play mode extends the same
lattice across wrapping boundaries. RandomLoopMap uses staggered 200 m horizontal strips and 100 m vertical strips at
T junctions (20 horizontal and 43 unique vertical segments in its authored footprint).
Its flat tile aprons keep these internal curtains grounded. Rectangular 4x4 layouts
retain 40 unique 200 m edges. Arbitrary scene rectangles whose size does not match an authored
layout, such as the 76 x 64 m park, retain their single perimeter. Runtime candidate
selection includes the camera frustum as well as ImageRadius, then culls individual
strips. The shader period remains the full map size so wrapping preserves its pattern.

`M_FracturedBoundary.mat` derives from the existing fractured glass material and
keeps its world shard volume. PatternFlow moves the volume, Motion/Speed tilt the
facets, and PulseStrength/PulseSpeed animate the blue cracks. Whole volume repeats
across each map axis keep translated images aligned. The base glass/mirror assets
retain their settings; the shader's new flow/pulse defaults are zero. The park
camera explicitly requests opaque color and depth for refraction. Tune the saved
component and boundary material; reapplying the builder preserves existing tuning.

Use `Tools/WorldMap/build-boundary.ps1 -CopyBack` to apply only this visual change
in an isolated Unity project, render corner/animation views, run WorldMap tests,
and copy back the scene and boundary material after source hash checks. Captures
are disposable evidence under the stage's `output/WorldMapBoundary`. The editor
menu is `Tools > KOCP > World Map > Apply Fractured Boundary to Park`.

Use `Tools/WorldMap/integrate-and-test.ps1 -CopyBack` for park integration and `Tools/WorldMap/build-and-test.ps1 -CopyBack` for the lab. Both stage under Temp and copy only declared outputs after tests. Run the architecture verifier and Kocp.WorldMap.Tests. Verify all seams/corners, camera/navigation continuity, no-visible-replica shooting/occlusion, area deduplication, separate-map isolation, projectile space/pooling and visual teardown. Logs and captures are disposable run evidence.
