# Project documentation

This directory describes the maintained project, its production contracts and its integration workflows. Read [system boundaries](system-boundaries.md) before changing module ownership and the canonical [project organization standard](asset-maintenance.md) before refactoring, regenerating or removing files. Maintained scenes and build roles are registered in `ProjectSettings/KocpSceneInventory.json`.

## Production standards

| Area | Standard | Production entry |
| --- | --- | --- |
| Shared materials | [Materials](materials-plan.md) | [Pixel material tools](../Tools/PixelMaterials/README.md) |
| Map objects | [Map props](map-prop-production-standard.md), [catalog](map-scene-objects.md) | [Map prop tools](../Tools/MapProps/README.md) |
| Path walls | [Wall assets and baking](map-path-wall-assets.md) | [Map path build](../Tools/MapPaths/build.ps1) |
| Grass | [Geometry](ground-weed-production-standard.md), [dynamic controller](dynamic-grass-controller.md) | [Vegetation tools](../Tools/Vegetation/README.md) |
| Ground surfaces | [Layered normals and map-tile binding](ground-surface-system.md) | [Ground build](../Tools/GroundSurfaces/build.ps1) |
| Characters | [Appearance](character-appearance-standard.md), [Body05](character-body05.md) | [Body build](../Tools/CharacterBody05/build_unity.ps1), [wardrobe build](../Tools/Appearance05/build.ps1) |
| Weapons | [Assets](weapon-asset-production-standard.md), [animation](weapon-animation-standard.md), [game integration](weapon-game-integration-standard.md) | [Weapon tools](../Tools/Weapons/README.md) |
| Networking | [Network code standard](network-code-standard.md), [runtime guide](networking-runtime.md) | [Scene validation](../Tools/Networking/validate-production.ps1) |
| Sound | [Gunshots](weapon-audio-standard.md), [footsteps](footstep-audio-system.md), [gameplay collection](gameplay-audio-collection.md) | Preparation scripts under `Tools/WeaponAudio`, `Tools/Footsteps`, `Tools/GameplayAudio` |

## Runtime integration

[Random loop map](random-loop-map.md) describes the default gameplay scene and its
periodic layout. [Example map tiles](example-map-tiles.md) documents the authored
MSFR sources, preparation tools and reusable tile assets.

[Networking runtime](networking-runtime.md) describes the pinned FishNet dependency,
command and simulation boundaries, scene sessions, authoritative gameplay replication,
the independent locomotion prediction sample and validation limits.

[Weapon tuning range](weapon-tuning-range.md) documents the separate designer player, shared gameplay implementation and editable workbook contract.

[Weapon attachments](weapon-attachments.md) describes static loadouts, parameter
resolution, model mounting and the separate loadout/gameplay HUD contracts.
[Procedural animation](procedural-animation-system.md) describes pose generation,
analytic IK, bone writing and the handoff to ragdoll physics.

[Skills](skill-system.md) documents the six-skill runtime prototype, independent
training scene, input ownership and current limitations. Its isolated build entry
is `Tools/Skills/build-runtime.ps1`; production park integration remains separate.

[Consumables](consumables.md) documents the v0.6 throwable/medical inventory, procedural use actions, silhouette HUD, effects and audio. Its isolated production entry is `Tools/Consumables/build.ps1`.

[World map](world-map-system.md), [ragdoll](character-ragdoll.md), [throw animation](procedural-throw-animation.md), [health](../Assets/Code/Health/README.txt), [projectiles](../Assets/Code/Projectiles/README.txt), [AI](../Assets/Code/AI/README.txt), [visual hints](../Assets/Code/PlayerVisualHints/README.txt), and [combat traces](../Tools/Combat/trace-guide.md) document ownership and extension points.

## Design inputs

[FishNet networking plan](fishnet-networking-plan.md) records the selected framework,
client/server ownership, prediction and periodic-map integration contracts, and
delivery gates. See the runtime guide for implemented foundations and remaining work.

[Match flow proposal](game-flow-proposal.md) maps the v0.6 squad-score match,
Boss objectives and airborne reinforcement rules to current runtime owners. It
defines proposed state machines, integration changes and delivery gates; it is
not evidence of an implemented match system.

The original v0.6 DOCX, `central-park-gameplay-v2.png`, and `Rifle Run.fbx` remain source references. They are not generated review media. [Design direction](design-direction.md) records the visual brief. Design proposals are not proof of implemented behavior; current code, serialized configuration and focused tests establish that behavior. `TODO` lists unresolved work without duplicating completed tasks.

Historical screenshots and test summaries are disposable. Generate fresh evidence for the revision being reviewed; do not cite an old pass count as current validation.
