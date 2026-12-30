# Playable 4x4 looping landscape

`Assets/Scenes/RandomLoopMap.unity` is the default gameplay entry. It composes the
maintained `ParkPrototype03` player, weapons, animation, appearance, combat, AI,
consumables, vision, HUD, audio and ragdoll systems with sixteen 200 m authored tiles.
The four [source tiles](example-map-tiles.md) each appear four times, shuffled with
seed `20261225`, without rotation or scaling. The layout keeps square tiles but uses
staggered columns: columns 1 and 3 start 100 m further along Z than columns 0 and 2.
Each tile has six edge neighbors (above/below plus two half-edge neighbors on each
side). The looping world retains 800 x 800 m translation periods.

## Play

Use the existing gameplay controls: WASD movement, Shift running, mouse aiming and
weapon actions. Skills use 4?9 to select, J to prepare, left/right mouse for primary/
secondary deployment, and hold J for recall. Training replenishment is disabled.
F8 resets the existing encounter and player; F9 shows AI diagnostics. The original
three-guard encounter sits near the east boundary, with another patrol in each tile.
Existing field supply provides consumables; pickups and drops share the same world.

All four sides and corner crossings wrap. MapEntity owns relocation; MapCharacterBinding
preserves animation, AI navigation and ragdoll state. MapCameraAnchor, MapAudioBinding
and MapWeaponPresentation maintain the existing camera and presentation. Replica
objects contain visuals/collision only, never duplicate health, AI or inventory.
MapSkillBinding registers deployed devices and translates attached equipment with
its owner. Skill targeting, obstruction, healing and deployment use neutral WorldSpace
queries, including nearest periodic images and world isolation. Consumable throw targets
are resolved to the nearest image both when preparing and at release; terrain-aware
aiming replaces the old flat-plane assumption.

## Authored landscape and navigation

MapScene explicitly registers the saved terrain and gameplay actors. MapWorld uses
scene bounds and does not instantiate another copy of its saved 4x4 Layout recipe.
When the recipe matches the scene dimensions, MapWorld uses that recipe's actual
4x4 topology. TileOrigin, TileAt, TileLocalPoint and Neighbors share the same stagger
rule. Periodic staggered layouts require an even column count; rectangular layouts
and the independent 76 x 64 m park keep their existing behavior.

The authored odd columns span Z=100..900. Their final 100 m extends past the canonical
Z=800 coordinate cut; its periodic image fills Z=0..100. Wrapping still uses the
rectangular 800 m period, even where that coordinate cut passes through a tile.
The editable source footprint is therefore stepped, while gameplay has continuous
periodic coverage. No tile is cropped, duplicated as gameplay state or stretched.
The original source maps, ExampleTiles and ParkPrototype03 remain unchanged.

Derived TerrainData and TerrainLayers live in `Assets/Game/WorldMap/RandomLoop`.
An 8 m edge transition leads to a flat, grass-covered outer 1 m strip. Prop ground
offsets are preserved and texture periods divide 100 m so half-tile offsets retain texture phase. Roads fade into the apron;
the shuffle does not guarantee connected road networks. Grass batches follow grass
surface weights; an authored surface map drives existing footstep audio.

Navigation is baked continuously over a translated 3x3 neighborhood at 0.2 m voxel
resolution, retaining the production capsule dimensions, climb and slope settings.
It covers nearest-image destinations across every edge without agent-radius gaps.
Source collection includes the authored Z=800..900 half-row before repeating geometry.
Unity Terrain only offers one neighbor per side: vertical neighbors are linked, while
horizontal neighbor slots remain unset because staggered sides meet two different tiles.
The flat aprons and baked navigation provide the joins. Ground placement and grass sample
the containing tile in source-local coordinates. The baked footstep map is periodic, so
source-space hits in the overhanging half-row still resolve the correct surface.
AiNavigation retains a pending request while native navigation rebuilds its path
after a wrap, rather than treating the brief empty path as an unreachable target.
Navigation and footstep assets are owned by the RandomLoop/Gameplay folder.

## Reuse and regeneration

`RandomLoopMapBuilder.Build(seed)` generates only the reusable derived tiles and
Layout asset, preserving existing GUIDs. `LoopGameplayBuilder.Build(seed)` composes
the actual gameplay scene from the maintained park, rebuilds navigation and saves it.
The Tools > KOCP > World Map build/reshuffle commands invoke this gameplay builder.
The seed is recorded in the landscape root name and the saved Layout records every cell.
Regeneration owns the output scene: put additional authored encounter changes in the
builder or referenced prefabs before rebuilding.

Follow the [isolated workflow](../standards/asset-maintenance.md). Batch entry:
`Kocp.SceneReview.Editor.LoopGameplayBuilder.BuildBatch`, with `-force-d3d11`.
Publish only declared RandomLoop outputs and scene metadata after checking source hashes.
A cold external MSFR importer can run before its referenced prefabs; after the base
import completes, reimport those maps before building (see the existing TODO).

`RandomLoopMapTests` covers deterministic assets, terrain controls, seam paths and
real player/shield/camera crossings on all four sides and a corner. It also compares each
registered visible mesh's source identity and camera-relative position before/after wrapping
at 17 boundary/corner locations, using both 65-degree and 30-degree camera pitches.

MapScene binds the actual gameplay camera to replica demand. The 45 m observer window, centered on that camera in this scene, is now
a minimum, supplemented by the padded camera frustum. Immutable visual/contact snapshots are
preloaded during initialization and reused through a bounded inactive cache; approaching and
post-wrap neighborhoods are prepared incrementally before crossing. Cold initialization cost
and gameplay switching cost must be reported separately. Performance diagnostics and before/
after samples for this change live in Logs/ReplicaPerformance; they time explicit world-wrap,
physics synchronization and replica refresh, not the complete rendered frame.
`LoopGameplayIntegrationTests` exercises the saved scene's vision, gun obstruction,
six skills, pickups, first aid during seam movement, native projectiles, AI seam
steering, ragdoll and reset together.
The full Kocp suite and architecture checks are required for shared runtime and scene
inventory changes. Runtime captures and test reports belong under Logs/LoopGameplay.

The fractured visual fence follows the actual staggered tile edges and stepped authored
outline. Horizontal strips are 200 m long and shift 100 m in odd columns; shared vertical
sides are split into 100 m segments at T junctions. The 4x4 authored footprint has 20
horizontal and 43 unique vertical segments, without overlapping transparent faces.
These are visual markers only; tile edges do not block movement or independently trigger
wrapping. Runtime extends the same edge pattern periodically.
