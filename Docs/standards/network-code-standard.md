# Network code standard

## Purpose and authoritative inputs

This is the implementation contract for networking in KOCP. It supplements [system boundaries](system-boundaries.md), [asset maintenance](asset-maintenance.md) and the [runtime guide](../guides/networking-runtime.md). The scene inventory remains `ProjectSettings/KocpSceneInventory.json`; networking must not maintain a competing list of production scenes.

## State ownership and dependency direction

- Health, weapon ammunition/reload, consumable stock, skill battery, movement and projectile lifetime retain their existing owners. Network classes translate requests, snapshots and presentation events. They must not implement another damage formula, reload transaction, inventory ledger or projectile simulation.
- Gameplay assemblies must not reference FishNet. FishNet lifecycle and RPC code belongs under `Assets/Code/Networking/FishNet` or `Assets/Code/Networking/Scenes`. `Integration` is framework-independent. `Scenes` is composition and may reference only explicitly allowlisted scene/input adapters; this exception does not permit a gameplay core to depend on Samples.
- Local mode is the default. Entering a network session establishes execution ownership explicitly. A replica disables automatic simulation before applying its first state. Host has one authoritative gameplay instance; receiving its own observer messages must not replay effects or overwrite authority.
- A replica snapshot is a read-only projection at the existing owner. Applying a snapshot must not call `Tick`, `ProcessFire`, a reload commit, `ApplyHit`, inventory payment, skill effects or projectile launch. Health snapshots do not emit damage transactions. A replica cannot be promoted to authority by toggling one flag; start a fresh authoritative life instead.

## Requests and identity

- Resolve the participant from the actual FishNet connection supplied to the RPC. This transport identity is not account authentication. Client payloads do not select an actor, damage recipient, amount of damage, ammunition result, cooldown result or successful hit.
- A gameplay request includes a monotonic sequence and a life identity. Input and discrete actions have independent sequences and rate limits. Reject duplicate sequences, prior lives, nonfinite vectors, oversized identifiers, invalid enum/index values and requests from connections that have not completed content readiness.
- Respawn creates a new generation and object identity. A delayed message from the previous generation cannot mutate the new actor. Disconnect removes that connection's player and stops its commands. Reconnection creates a new participant; this is not persistent account recovery.
- Sample device input per frame, consume pressed edges once, and stop held input after 250 ms without fresh input. Never send the same action through both a predicted stream and an RPC. Training supply/reset commands are not general gameplay requests. Explicit lab-only operations must be gated by the presence of that scene's lab adapter.
- Host input uses the same request sink and feature request adapters. The server executes the original gameplay methods after validating the request. Effects triggered internally by those methods must not recursively submit another network request.

## Durable state and presentation

- Durable state must be sufficient for late join: equipment slots, ammunition, reload stage, health/status, skill/device state, current prepared consumable, owner inventory, actors, active flights, persistent areas and pickups. Do not use a transient RPC as the sole record of an ongoing action or object.
- Public actor state and owner-only inventory have separate projections. Never broadcast the private inventory payload or reserve ammunition. The current scene implementation broadcasts public actors to ready participants; it does not claim distance-based interest culling.
- Events are self-contained and ordered. Include actor/life and event sequence where identity can be reused. A shot event identifies its equipment and endpoints. Receiving a shot only produces presentation; it never resolves another hit. Late join does not replay historical shots or explosions.
- Server-resolved physics and pose geometry remain authoritative. Client ragdolls, weapon parts and skill devices display authoritative transforms and collider enablement. Reparented weapon magazines use an explicit semantic marker rather than relying on a coincidental child index. Generated rig/equipment caches must retain explicit ownership when an initialized scene actor is cloned.
- Disable cloned local scene controllers before activation. A later `Start` must not restore local input or replace the server animation source. Bind camera composition only to the owned player. Headless frame steps must preserve acceleration: network authority uses zero CharacterController minimum movement distance, with a small-step movement regression.
- Reuse `SoundPlaybackSystem`, `WeaponEffects`, `DamageFeedbackWorld` and `ProjectileVisualWorld`. No network-specific voice allocator, projectile flight model or second effects pool. Presentation must remain independent of damage/resource success.
- Bound serialization sizes and decompressed size. State schemas use explicit serializable fields; engine objects, delegates, instance pointers and arbitrary component reflection are not network state. Content IDs resolve through the generated manifest/catalogs.

## Periodic maps and scenes

- One source object owns gameplay. Map images are local derivatives, never extra participants or damage stores. Clients do not simulate authoritative collisions, but preserve the geometry needed by aim/preview queries.
- Servers retain contact replicas when visual replicas are disabled. Periodic queries must use the existing world-space abstractions. Interpolation uses the nearest periodic image and returns to canonical coordinates; a new life or explicit teleport counter change snaps. Continuous wrapping must not increment that counter.
- Match scene path, protocol version and generated content fingerprint before accepting input. Refresh the manifest after changing content. Include all maintained scenes in the network build without changing the default local-build inventory roles.
- Scene authoring galleries remain authoring tools; asset edits are not multiplayer gameplay requests. Network sessions in galleries validate matching content and admit spectators. Gameplay scenes use their existing player template and authoritative modules.

## Verification

Run the static boundaries, network policy check, networking tests, affected module tests and full `Kocp.` regression suite in an isolated `Temp` project. Build using the pinned FishNet package. Preserve source GUIDs and tuned scene/prefab data.

Required behavioral checks include server plus two clients, Host plus client, late join, disconnect/reconnect, old-life requests, respawn, invalid/rate-limited input, owner-only inventory, firing/reload, skill devices, consumable use/drop/pickup, projectile release/resolution, and periodic movement. Add regression tests at the state owner for any new transaction. A compile pass or a connection handshake is not proof that these behaviors work.

Report evidence precisely. A regular player launched with `-batchmode -nographics` is not a dedicated-server binary. Server-current shooting is not lag compensation. State interpolation is not movement prediction. Do not claim measured bandwidth, latency tolerance or population limits without the corresponding measurements.
