# Project documentation

This directory describes the maintained project, its production contracts and its integration workflows. Read [system boundaries](standards/system-boundaries.md) before changing module ownership and the canonical [project organization standard](standards/asset-maintenance.md) before refactoring, regenerating or removing files. Maintained scenes and build roles are registered in `ProjectSettings/KocpSceneInventory.json`.

## Document categories

| Directory | Purpose | Status |
| --- | --- | --- |
| [standards](standards/README.md) | Project maintenance, architecture and production contracts | Maintained requirements |
| [guides](guides/README.md) | Current systems, authoring tools and integration workflows | Implemented behavior and explicit limitations |
| [reports](reports/README.md) | Research, table audits and dated validation records | Evidence for a specific scope or revision; not maintenance policy |
| [design](design/README.md) | Design direction, proposals and integration plans | Proposed requirements; not proof of implementation |

Original planning documents remain under `策划案/`, workbooks under `数据表/`, map sources under `msfr/`, and UI source art under `UI/Source/`. These are source inputs, not reports. Keep new explanatory Markdown in the appropriate category and link it from that category's index.

## Production standards

| Area | Standard | Production entry |
| --- | --- | --- |
| Shared materials | [Materials](standards/materials-plan.md) | [Pixel material tools](../Tools/PixelMaterials/README.md) |
| Map objects | [Map props](standards/map-prop-production-standard.md), [catalog](guides/map-scene-objects.md) | [Map prop tools](../Tools/MapProps/README.md) |
| Path walls | [Wall assets and baking](guides/map-path-wall-assets.md) | [Map path build](../Tools/MapPaths/build.ps1) |
| Grass | [Geometry](standards/ground-weed-production-standard.md), [dynamic controller](guides/dynamic-grass-controller.md) | [Vegetation tools](../Tools/Vegetation/README.md) |
| Ground surfaces | [Layered normals and map-tile binding](guides/ground-surface-system.md) | [Ground build](../Tools/GroundSurfaces/build.ps1) |
| Characters | [Appearance](standards/character-appearance-standard.md), [Body05](guides/character-body05.md) | [Body build](../Tools/CharacterBody05/build_unity.ps1), [wardrobe build](../Tools/Appearance05/build.ps1) |
| Weapons | [Assets](standards/weapon-asset-production-standard.md), [animation](standards/weapon-animation-standard.md), [game integration](standards/weapon-game-integration-standard.md) | [Weapon tools](../Tools/Weapons/README.md) |
| Networking | [Network code standard](standards/network-code-standard.md), [runtime guide](guides/networking-runtime.md) | [Scene validation](../Tools/Networking/validate-production.ps1) |
| Sound | [Gunshots](standards/weapon-audio-standard.md), [footsteps](guides/footstep-audio-system.md), [gameplay collection](standards/gameplay-audio-collection.md) | Preparation scripts under `Tools/WeaponAudio`, `Tools/Footsteps`, `Tools/GameplayAudio` |

## Runtime integration

[Unified backpack](guides/backpack-system.md) owns carried ammunition, battery and consumable stock through ResourceBag, with drag/drop UI, world transfers, death settlement and private network snapshots.

[Loadout and match operations foundations](guides/operations-runtime.md) separates persistent out-of-match presets from in-match progression, supply and task state. It includes the temporary preset workshop and explicitly lists unfinished gameplay integration; the foundation is not completion of the non-quiz systems.

[Match flow runtime](guides/match-flow-runtime.md) describes the engine-free flow control
system, workbook export, Unity readiness host, command capability adapters and
explicit integration contracts. Its editor simulation exercises rules; full
objective, resource, insertion and match-networking gameplay remain separate owners.

[Random loop map](guides/random-loop-map.md) describes the default gameplay scene and its
periodic layout. [Example map tiles](guides/example-map-tiles.md) documents the authored
MSFR sources, preparation tools and reusable tile assets.

[Networking runtime](guides/networking-runtime.md) describes the pinned FishNet dependency,
command and simulation boundaries, scene sessions, authoritative gameplay replication,
the independent locomotion prediction sample and validation limits.

[Weapon tuning range](guides/weapon-tuning-range.md) documents the separate designer player, shared gameplay implementation and editable workbook contract.

[Weapon attachments](guides/weapon-attachments.md) describes static loadouts, parameter
resolution, model mounting and the separate loadout/gameplay HUD contracts.
[Procedural animation](guides/procedural-animation-system.md) describes pose generation,
analytic IK, bone writing and the handoff to ragdoll physics.

[Skills](guides/skill-system.md) documents the six-skill runtime prototype, independent
training scene, input ownership and current limitations. Its isolated build entry
is `Tools/Skills/build-runtime.ps1`; production park integration remains separate.

[Consumables](guides/consumables.md) documents the v0.6 throwable/medical inventory, procedural use actions, silhouette HUD, effects and audio. Its isolated production entry is `Tools/Consumables/build.ps1`.

[World map](guides/world-map-system.md), [ragdoll](guides/character-ragdoll.md), [throw animation](guides/procedural-throw-animation.md), [health](../Assets/Code/Health/README.txt), [projectiles](../Assets/Code/Projectiles/README.txt), [AI](../Assets/Code/AI/README.txt), [visual hints](../Assets/Code/PlayerVisualHints/README.txt), and [combat traces](../Tools/Combat/trace-guide.md) document ownership and extension points.

## Reports and investigations

The [planning-table alignment report](reports/planning-table-alignment-report.md) reviews all 28 sheets, their runtime owners, matching parameters, differences and missing capabilities. Its [data audit appendix](reports/planning-table-audit.md) preserves the inspected table values and workbook hashes.

The [report index](reports/README.md) also contains MSFR implementation research and historical network/HUD validation records. These records describe their own inspection scope; rerun checks before treating them as current evidence.

## Design inputs

[FishNet networking plan](design/fishnet-networking-plan.md) records the selected framework,
client/server ownership, prediction and periodic-map integration contracts, and
delivery gates. See the runtime guide for implemented foundations and remaining work.

[Match flow proposal](design/game-flow-proposal.md) maps the current squad-score match,
Boss objectives and airborne reinforcement rules to current runtime owners. It
defines proposed state machines, integration changes and delivery gates; it is
not evidence of an implemented match system.

[Zone, Boss and occupancy design](design/zone-boss-occupancy-design.md) records the
objective rules, proposed map/hazard/Boss tuning and the 2026-12-29 table mapping.
Current design inputs are the 17 DOCX files under `Docs/策划案` and six consolidated
XLSX workbooks under `Docs/数据表`; the former V0.7 module-delivery folder is no
longer the active source. Supplemental proposals are marked separately from
rules and values present in those inputs.

The original v0.6 DOCX, `central-park-gameplay-v2.png`, and `Rifle Run.fbx` remain source references. They are not generated review media. [Design direction](design/design-direction.md) records the visual brief. Design proposals are not proof of implemented behavior; current code, serialized configuration and focused tests establish that behavior. `TODO` lists unresolved work without duplicating completed tasks.

Historical screenshots and test summaries are disposable. Generate fresh evidence for the revision being reviewed; do not cite an old pass count as current validation.
