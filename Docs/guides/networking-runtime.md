# Networking runtime

## Scope and ownership

FishNet 4.7.5 is pinned to `feab0ac48b503dda6db6b9bdebf5161f46850825`. Upstream license and third-party notices remain in the package; no Pro entitlement is assumed. Read the [network code standard](../standards/network-code-standard.md), [system boundaries](../standards/system-boundaries.md), and [maintenance standard](../standards/asset-maintenance.md) before extending this integration.

A global FishNet `NetworkGameWorld` coordinates explicit scene actor identities. `NetworkSceneBridge` retains authored scene composition, creates one player per ready connection and establishes authority or replica execution. Local play remains available before starting a session. Health, weapons, inventory, skills, movement and projectiles retain their existing state owners.

Implemented routes cover movement and pose, equipment, reload/ammunition, health/status, death/respawn, existing scene AI, skills/devices, consumables and private inventory, pickups, projectile flights/resolution/ongoing areas, appearance and sound. Gameplay compositions are RandomLoopMap, ParkPrototype03, CharacterDemo, WorldMapDemo, SkillTraining and WeaponTuningRange. The other four maintained scenes are authoring/comparison galleries; matching peers can join as spectators, but asset editing remains local authoring.

Production movement is server-authoritative with client interpolation. The independent `FishNetMotor` sample demonstrates prediction/reconciliation for locomotion only and deliberately rejects combat-bearing `ActorSimulation`. Never combine those two drivers on an actor. Lag compensation, predicted production movement, interest filtering, account services, matchmaking, dedicated-server deployment and future match/Boss rules are separate delivery gates. This integration synchronizes the existing standalone gameplay.

## Starting a session

Use **KOCP > Networking > Refresh content manifest** after changing gameplay code, catalogs or scenes (the production builder refreshes it automatically). Generated `Assets/Resources/Networking/Content.asset` and `World.prefab` enable the session panel in maintained scenes. Start **Host**, **Connect** or **Server** at the bottom of the game view. The default address is `127.0.0.1`, port 7770. Peers must load the same scene and matching content. **Disconnect** reloads local mode; a dead player can request **Respawn**.

Runtime initialization installs the panel without rewriting authored scene hierarchies. The production builder includes every scene in `ProjectSettings/KocpSceneInventory.json` explicitly, preserving the inventory's existing local build roles.

The player supports these arguments:

```text
-kocpMode Host|Server|Client -kocpAddress 127.0.0.1 -kocpPort 7770 -kocpScene Assets/Scenes/RandomLoopMap.unity
```

## Runtime contracts

`WeaponGameInput` submits movement and actions through `IPlayerCommandSink`. `LocalPlayerCommandSink` retains local training; `NetworkGameWorld` forwards network intent. Skill, consumable, appearance and lab adapters forward their existing UI/input requests through the same participant validation path. Camera and HUD sources bind to the owned player. Host submits through the same request route and does not replay its own observer effects.

Movement intent is sent at up to 30 Hz and snapshots at 10 Hz. The server runs the existing gameplay frame drivers once. Replicas disable automatic movement, health, weapon, skill, projectile and AI simulation. Ordered discrete requests validate actual sender, life, bounds and rate before existing module methods validate readiness/resources. Missing fresh input clears held commands after 250 ms. Respawn creates a new actor ID and generation; stale-life input cannot affect it. Reconnection creates a fresh participant rather than recovering an account.

Readiness checks scene path, protocol and generated content fingerprint. Public actor state goes to ready participants; private inventory, reserve ammunition and available battery go only to the owner. Protocol 2 includes the [unified backpack](backpack-system.md), stable stack commands and public resource pickups. A presence flag distinguishes absent private bag state from Unity JSON's default empty object. The current transport uses bounded compressed JSON over reliable FishNet RPCs. This is a correctness baseline, not a measured bandwidth-optimized transport.

WeaponTuningRange workbook hot reload is local authoring and is disabled during a session. Its external `WeaponParameters` files are outside the generated asset fingerprint: distribute identical parameters to every peer before entering this lab's network session. Runtime parameter editing and distribution are not synchronized.

One `NetworkObject` coordinates explicit actor IDs. Existing scene actors are matched by stable hierarchy paths; player clones use participant/generation identity. Existing NPCs simulate on the server. A future runtime NPC spawner needs an explicit registration/spawn contract; arbitrary newly created gameplay actors are not automatically discovered. Skill devices, flights, persistent areas and pickups have their own current-state projections.

Snapshots are read-only projections at existing owners. Restoring health, reload, inventory or skills must not replay damage, reload commits, resource payments or effects. Shot messages include actor/life, sequence, weapon and endpoints; receiving a shot only displays it. Sound and projectile resolution reuse existing presentation owners. Remote flights do not create a local projectile simulation. Persistent areas restore warning and smoke visibility for late join. Client ragdolls display authoritative poses; cloned initialized actors retain exactly one independently owned physics rig.

`CharacterMotionState` captures transform, actual/internal velocity, stance, grounded state and pending movement. `RestoreState` validates before mutation and preserves the CharacterController's enabled state. `ActorSimulation` is the independent explicitly scheduled sample adapter; replay must never call its authoritative damage/fire path.

`MapEntity.NotifyPositionChanged` invalidates spatial caches after corrections. Production interpolation chooses the nearest periodic image and wraps the result; explicit lab teleports increment a discontinuity counter and snap. Rebinding an owned player also updates periodic sound/effect observers. Server map replicas suppress rendering while retaining native contact neighborhoods. Prediction replay, historical hit queries and periodic observer filtering remain separate gates.

## Verification

See [network-validation.md](../reports/network-validation.md) for recorded evidence, existing regression failures and the limits of automated acceptance.

Run static checks and the full shared-runtime regression suite in an isolated stage:

```powershell
python Tools/Architecture/verify_boundaries.py
python Tools/Architecture/test_boundaries.py
python Tools/Networking/verify_policy.py
powershell -ExecutionPolicy Bypass -File Tools/Architecture/test.ps1 -Stage Temp/FishNetValidation
```

Build and test the gameplay scenes:

```powershell
& Tools/Networking/validate-production.ps1 -Scenes @('Assets/Scenes/CharacterDemo.unity', 'Assets/Game/Skills/SkillTraining.unity', 'Assets/Scenes/WorldMapDemo.unity', 'Assets/Scenes/ParkPrototype03.unity', 'Assets/Scenes/RandomLoopMap.unity', 'Assets/Scenes/WeaponTuningRange.unity')
```

The opt-in executable harness runs Server + two clients with delayed join, then Host + client. It drives movement/fire/reload/skill/consumable/throw requests where present, forces death and requests respawn, and rejects logged exceptions. Inspect `NetworkProductionSmoke` for the exact asserted gates and observations: submitting a request is not proof that every resource or visual effect succeeded. Use the network standard's behavioral matrix for detailed acceptance and manual rendering review.

`-SkipTests` skips the regression gate, not staging or compilation; use it only after reviewing current regression results. `-SkipBuild` reuses the previous executable and requires unchanged source. `-BuildLabel Name` writes to a separate subdirectory so an existing acceptance player can finish while a new build is prepared; use the same label with `-SkipBuild`. Logs and XML are disposable under `Logs`; staged generated assets/builds remain under `Temp`. Scripts stop only their own processes on failure and wait for the editor itself, not its shared licensing-service descendants.

The separate locomotion sample remains available through `Tools/Networking/validate.ps1`. It checks ownership and movement, not production combat. A regular Windows player with `-batchmode -nographics` is not a dedicated-server binary. Loopback tests do not certify RTT/loss tolerance, competitive shooting, rendering quality or intended population capacity.
