# System boundaries and integration contracts

## Project entry points

`ProjectSettings/KocpSceneInventory.json` owns maintained scenes and their purposes. Five default-build scenes are mirrored in `ProjectSettings/EditorBuildSettings.asset`; other scenes support separate builds, training or authoring. Static and Unity checks read the same inventory. RandomLoopMap is the default gameplay entry; ParkPrototype03 remains the maintained composition source and regression scene.

| Scene | Purpose |
| --- | --- |
| `Assets/Scenes/RandomLoopMap.unity` | Integrated gameplay on a seeded 4x4 periodic landscape |
| `Assets/Scenes/ParkPrototype03.unity` | Playable wrapping park, player, three patrol AI, cover, vision, grass, combat and wardrobe |
| `Assets/Scenes/CharacterDemo.unity` | Character and weapon training; F4 switches to throwable training |
| `Assets/Scenes/AppearanceWardrobe.unity` | Body05 appearance inspection and saved outfit selection |
| `Assets/Scenes/WorldMapDemo.unity` | Tile assembly, seam movement, replicas and interaction forwarding |
| `Assets/Game/Skills/SkillTraining.unity` | Six-skill prototype using the CharacterDemo player and combat environment |
| `Assets/Scenes/WeaponTuningRange.unity` | Designer parameter tuning; separately built Windows player |
| `Assets/Scenes/MapPathWalls.unity` | Editable wall-family examples and closed-loop validation |
| `Assets/Scenes/MapPathWallCatalog.unity` | Comparison of the twelve maintained production wall assets |

Body05 and Appearance05 are the current wardrobe and dressed gameplay body/catalog in RandomLoopMap, ParkPrototype03 and CharacterDemo. Existing paths and component names containing Prototype03 or Appearance03 remain stable identities; they do not establish the actor's body. The lower-level weapon/procedural authoring inputs and compatibility tests still use Prototype03 assets. Older geometry helper modules under Tools are dependencies of the current authoring pipeline, not additional playable bodies. Ad-hoc resource inspection uses unsaved scenes. `Assets > KOCP > Preview Selected Prefab (Unsaved)` opens a temporary inspection scene.

## State ownership

| Module | Owned state and responsibility |
| --- | --- |
| MatchFlow | Application transitions, authority match clock/phases, participant life identity/capabilities and score ledger; engine-free core with explicit scene adapters |
| Operations | Workbook-derived immutable rules, preset validation, authoritative ResourceBag grid/stock, and progression, supply, interaction and task rule foundations |
| Inventory.Characters | Composes ResourceBag with existing weapon, consumable and skill owners; world resource pickups, death settlement and private inventory projections |
| Spatial | Space contracts, nearest images, query results and source identity; reusable sphere collision queries |
| WorldMap | Periodic geometry, authoritative entities, replica lifecycle and spatial queries |
| Health | One `HealthState` per life; health, shared armor, statuses, restoration and deferred damage; engine-free C# |
| Combat | `DamageableTarget` adapts hit zones, impulses and lifecycle events to Health; suppression remains here |
| CharacterMotion | `CharacterMotor` owns movement, rotation, gravity and standing clearance |
| Audio | `SoundVoicePool` owns voice allocation; `SoundPlaybackSystem` owns cues, variants and cooldowns |
| ProceduralAnimation | State-to-pose evaluation; `TransformPoseWriter` writes bones; ragdoll explicitly takes ownership |
| Appearance | Mesh/material composition and selection; never writes animation poses or gameplay armor |
| WeaponAssets | Art bindings, semantic markers and shared action profiles |
| WeaponGameplay | Per-owner weapon state, ammunition, reload sessions, firing and gunplay resolution |
| Projectiles | Instance lifecycle, launch settings, movement, fuse and payload snapshots; no character health |
| Throwables | Inventory, cooldown and successful-spawn transaction; validated launch parameters |
| Consumables | Item definitions, a typed ResourceBag view and quick selection; character adapters use Health, throw stock and existing animation ownership |
| Skills | Engine-free use session, battery and deposit accounting; character adapters own deployment and invoke existing Combat damage/healing |
| Vision | Shared visibility geometry and occlusion contracts; no AI decisions or UI state |
| PlayerVisualHints | One display snapshot per tick and independent read-only views |
| AI | Decisions, perception and navigation through `IAiActor` |
| Vegetation | Wind/interactor state and GPU uploads |
| GroundSurfaces | Shared ground shading and object-to-authoring surface coordinates; no gameplay or map ownership |
| MapPaths | Editable wall paths, profiles and mesh geometry; Editor owns baking and MSFR import |

Character, combat, audio, projectile and map adapters compose these modules. Player input and AI submit commands to the same movement and weapon owners. SceneReview and Samples assemble features; runtime modules must not depend on Samples, Editor, Tests or scene composition. The allowed assembly dependency graph is enforced by `Tools/Architecture/verify_boundaries.py` and the module asmdefs. Preserve `.meta` GUIDs and use `MovedFrom` when changing serialized type identity.

## Shared integration rules

`DamageableTarget` owns one HealthState. All hit zones share base and temporary armor. Apply zone multipliers once before health resolution. `ApplyHit` and `ResetTarget` change combat state; spawn transforms and camera resets belong to the scene or respawn flow. `HealthMovementAdapter` registers a generic speed modifier. UI reads snapshots and does not maintain another health bar state model.

`DamageFeedbackWorld.AttachScene` binds damage presentation at composition time; dynamic actors use `Attach`. Feedback subscribes to settled damage. Direct hits can emit body/armor particles; periodic damage must not replay an old bullet impulse. `TargetFallPresentation` is for practice targets; characters use `RagdollDamageAdapter`.

`WeaponLibraryBuilder` owns art geometry and markers. New profiles receive defaults; existing profiles preserve tuning. `WeaponGameBuilder` consumes the art and must not repair grips or overwrite shared action tuning. Reload ammunition commits belong only to `WeaponReloadSession`. Visual recoil and accuracy/cursor recoil are separate responsibilities.

`ThrowableLaunchParameters` is the shared validated launch/preview snapshot. Custom spawners can implement `IThrowableLaunchSource`. `SphereCollisionQuery` handles release overlap, swept collision and source/proxy exclusion. Do not merge weapon, explosion and visibility filtering semantics merely because all perform spatial queries.

`MapThrowableBinding` supplies space before release validation and instance creation. Reused projectiles receive the current space, never the pool's previous map. Spawn notifications isolate subscriber failures so presentation exceptions cannot leave a successful projectile without its inventory commit.

`SoundVoicePool` is the only voice allocation implementation. General cues and gunshots keep separate budgets and mixing settings. `CharacterAudioListener` follows a selected actor with fixed world orientation. Footsteps originate from animation contact events, not another movement clock.

## Extension and validation

Implement explicit interfaces for new input, AI, sound backends, effects and visual hints. Keep one writer for each state and lifecycle. New animation behavior enters the existing pose composition pipeline. New map replicas display authoritative state and never register as additional AI or damageable actors.

From the project root:

```powershell
python Tools/Architecture/verify_boundaries.py
python Tools/Architecture/test_boundaries.py
powershell -ExecutionPolicy Bypass -File Tools/Architecture/test-staging.ps1
powershell -ExecutionPolicy Bypass -File Tools/Architecture/test.ps1
powershell -ExecutionPolicy Bypass -File Tools/Architecture/verify-builds.ps1
```

Unity tests run in isolated projects and write fresh logs under `Logs/Architecture`. Tests and build preservation checks use the same default staging directory and must run sequentially unless given separate `-Stage Temp/<name>` paths. Static rules constrain known boundaries; they do not prove arbitrary new behavior. See [asset maintenance](asset-maintenance.md) for copy-back and output retention.
