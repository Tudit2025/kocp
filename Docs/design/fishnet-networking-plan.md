# FishNet networking integration plan

## Purpose and status

FishNet is the selected networking framework. This document defines the target client/server separation for the existing GameObject-based project. The [runtime guide](../guides/networking-runtime.md) records the pinned dependency, implemented command/simulation boundaries and locomotion integration. These foundations do not establish a completed production multiplayer conversion or a working dedicated-server build.

Target server-authoritative gameplay with dedicated server, client and host modes. Preserve local training through the same gameplay owners. Start with the public FishNet distribution; the selection does not authorize purchase of Pro or hosting services. Pin an exact release or commit after verifying Unity 6000.3.29f1 compatibility in an isolated project.

## Authoritative inputs

- [System boundaries](../standards/system-boundaries.md): state ownership and assembly dependencies.
- [Project maintenance](../standards/asset-maintenance.md): staging, serialized identities and validation.
- [Periodic map](../guides/world-map-system.md): source entities, contact replicas and periodic queries.
- [Match flow proposal](game-flow-proposal.md): future match and participant lifecycle; not implemented networking.
- Current `WeaponGameInput`, `CharacterMotor`, `GameWeaponController`, `DamageableTarget` and `MapReplicaSystem` implementations.

## Execution and ownership contracts

| Context | Authoritative simulation | Presentation | Input |
| --- | --- | --- | --- |
| Dedicated server | All authoritative actors and world systems | Required gameplay pose/hit geometry only | Validated remote commands and AI |
| Client, owned actor | Movement prediction only initially | Local feedback and reconciled state | Local devices |
| Client, remote actor | No authoritative gameplay writes | Interpolated snapshots | None |
| Host | One authoritative simulation per actor | Local client presentation | Local devices through the same validation path |
| Local training | Local authority using existing gameplay owners | Local presentation | Local devices and training actions |

The network integration layer uses FishNet object initialization and ownership checks (`IsServerInitialized`, `IsClientInitialized`, `IsOwner`) in the appropriate lifecycle callbacks. Server and client roles are not mutually exclusive. Ownership can change: input, camera and subscriptions must rebind and clean up accordingly. Do not make permanent role decisions in `Awake`.

Health, ammunition, inventory, cooldowns, AI decisions, damage and match results have one authoritative writer. A client prediction buffer is a provisional simulation copy, not another authoritative owner. Client display state reads snapshots instead of independently advancing health effects or ammunition transactions.

Retain existing module directories. Proposed additions, only as concrete consumers require them:

```text
Assets/Code/Networking/Contracts/     Commands, snapshots and identity contracts
Assets/Code/Networking/Integration/   Adapters to existing gameplay owners
Assets/Code/Networking/FishNet/       FishNet lifecycle, RPCs and replication
Assets/Code/Networking/Presentation/ Snapshot/event consumers
```

FishNet adapters call integration adapters and gameplay owners; gameplay cores do not reference FishNet. Put neutral interfaces in their natural owning module where possible. Update architecture allowlists with actual assemblies, and preserve engine-independent Health and Skills. Avoid making every proposed class a new assembly.

## Input, time and replication

- Extract input submission from `WeaponGameInput` into a concrete command sink contract. Local training submits directly; a network sink serializes commands. The existing `ICharacterCommandSource` only identifies a controlled motor and is not a command protocol.
- Sample devices per render frame; retain edge actions until consumed by a simulation tick. Carry tick/sequence and life identity. Validate sender ownership, finite values, action bounds, alive state, rate, cooldown and resources. Ignore expired inputs; stop held movement/fire after a bounded missing-input interval or disconnect.
- Use FishNet prediction/replicate and reconcile mechanisms for predicted movement. Reserve `ServerRpc` for discrete requests that are not already delivered by the prediction stream; never submit one action through both paths.
- Use synchronized state or explicit snapshots for durable data and late join. Use `ObserversRpc` for transient observer events and `TargetRpc` for a specific client's response. RPC payloads must not assume a separate synchronized value has already arrived; include required event data or a revision reference.
- Inventory details and private participant state go only to authorized recipients. Public actor state and match data have explicit observer policies.
- Introduce one network tick driver. Extract explicit simulation and state capture/restore from `CharacterMotor`; the legacy `Update` driver must be inactive when network simulation owns the actor. Apply the same single-driver rule to weapon, health, AI and projectile updates as each is integrated.
- Reconciliation must restore all motion state that affects replay, including horizontal/vertical velocity, position, rotation, stance and relevant movement modifiers. A CharacterController and PhysX are not assumed deterministic. Validate moving contacts and correction behavior experimentally.
- Keep local training through the same simulation methods. In host mode do not independently run a second local prediction driver over the authoritative actor.

## Weapon and combat migration

`GameWeaponController` currently requires animation, equipment markers and visual prefabs during initialization. Its action readiness depends on pose recovery, and firing samples the weapon after animation. Merely disabling animation on the server would break the current contract.

Retain `WeaponSystem` and `WeaponReloadSession` as their state owners. Separate authoritative action timing, fire geometry and damage from visual equipment/pose feedback. The first server implementation may retain required pose evaluation and hit anchors without rendering or audio. A later lightweight pose implementation must preserve verified shooting geometry and timing.

Authoritative server code computes the muzzle, shot direction constraints, spread, resource use and hit resolution. Client commands express intent, not trusted damage, target selection or arbitrary muzzle positions. Training refill/reset commands must not become public gameplay RPCs.

Predicted cosmetic feedback uses an action identity scoped to participant/life/sequence. Confirmation reconciles that feedback; replay and host delivery cannot duplicate sound, particles, projectile creation, reload commits or damage. Keep authoritative commits outside presentation callbacks and replay-only paths.

Initially validate one hitscan weapon and server-current hit detection. This milestone is not latency-compensated shooting. FishNet's documented raycast rollback feature requires Pro; no Pro entitlement is assumed. Before competitive acceptance, explicitly resolve licensed rollback integration or a separately implemented and tested history-query path. In either case, periodic geometry, moving hit zones, bounded shot timestamps, occlusion and life changes require project-specific handling.

## Periodic world and identity

- One source actor owns one FishNet `NetworkObject`. Periodic display/contact images are local derivatives, never additional network actors, AI or health owners.
- Server worlds retain topology, authoritative spatial queries and contact neighborhoods. Removing rendering must not disable `MapReplicaSystem` contact maintenance.
- The map snapshot includes layout identity/version, seed where applicable, topology and content compatibility. A seed alone does not prove identical authored assets. Confirm map readiness before enabling actor commands.
- Synchronize canonical positions with winding/discontinuity information as needed. Interpolate and reconcile through periodic space; distinguish a continuous seam crossing from a teleport or respawn.
- Refresh contact neighborhoods at the simulation positions needed by prediction and replay, not only at the last render-frame position. Account for `CharacterController.Move` queries as well as fixed-step native physics.
- Implement observer distance using the existing periodic topology. Near-seam players must remain visible to one another. Extend history-based hit queries to periodic images without applying damage twice to their source.
- Keep participant/life identity separate from connection IDs and network object IDs. Respawn and reconnect must not let old commands mutate a new life. Reconnection policy is future work, not supplied merely by using FishNet.

## Delivery workflow

1. Stage the project under `Temp` using the maintained Unity tooling. Import and pin FishNet, record its license and dependency source, and verify client/server compilation before production integration.
2. Add a reproducible network test composition and lifecycle/ownership adapters. Verify dedicated server plus two clients and host plus a remote client. Integrate new maintained scenes through the scene inventory and builders.
3. Extract tick-driven movement and capture/restore, then connect FishNet prediction and correction. Verify local training and periodic seam movement before adding weapon traffic.
4. Integrate one weapon, authoritative reload/damage/death, state snapshots and deduplicated presentation. Add server-only AI, late join and disconnect cleanup.
5. Resolve and test the lag-compensation path. Extend validated contracts to projectiles, throwables, consumables and skills, then integrate future match rules.

## Verification and limitations

The current scene implementation is documented in [networking runtime](../guides/networking-runtime.md) and governed by the [network code standard](../standards/network-code-standard.md). It uses one global FishNet world object with explicit actor IDs, generations and compressed snapshots, retaining existing server frame drivers. Production movement currently interpolates authoritative state; the separate locomotion sample supplies the prediction experiment. Per-actor NetworkObjects, production prediction, observer filtering and compensated history queries below are target architecture work, not claims about the current implementation.

For implementation, run architecture verification and boundary tests plus affected Unity tests in isolation. Shared runtime or scene-inventory changes require the full `Kocp.` suite per the maintenance standard. Build both client and dedicated-server targets from the pinned dependency set.

Exercise direct connections with two players, host, late join, disconnect, ownership transfer, death and respawn. Test simulated RTT of 0/80/150 ms, jitter and packet loss, recording actual correction size, tick cost, bandwidth and duplicate-transaction counts rather than claiming unmeasured performance.

Specifically cover diagonal/corner seam crossings, firing across seams, stance/ground checks during replay, contact-only server replicas, observer re-entry, delayed commands from an old life, and prediction replay that emits no duplicate gameplay effects. Test at the intended match population after the two-player slice passes.

Use the runtime guide and fresh validation output to establish implementation status. Transport benchmarks, production combat networking, dedicated-server deployment and hosting/matchmaking remain separate delivery gates.

## FishNet references

- [Server/client identification](https://fish-networking.gitbook.io/docs/guides/features/server-and-client-identification/executing-on-server-or-client)
- [NetworkBehaviour lifecycle](https://fish-networking.gitbook.io/docs/guides/features/networked-gameobjects-and-scripts/network-behaviour-guides)
- [Prediction configuration](https://fish-networking.gitbook.io/docs/guides/features/prediction/configuring-networkobject)
- [RPC contracts](https://fish-networking.gitbook.io/docs/guides/features/network-communication/remote-procedure-calls)
- [Observers](https://fish-networking.gitbook.io/docs/guides/features/observers)
- [Raycast lag compensation and Pro requirement](https://fish-networking.gitbook.io/docs/guides/features/lag-compensation/raycast)
