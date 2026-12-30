Throwable integration
=====================

ThrowSession owns per-actor inventory and cooldown. ThrowableDefinition is
shared immutable configuration. ThrowableLauncher accepts commands and commits
only after a successful IThrowableSpawner.TrySpawn. Runtime depends on Spatial
and Projectiles, not input, weapons or animation. RigidbodyThrowableSpawner
provides a bounded pool; ThrowableProjectile adapts physics and instance life.

Integration
-----------
Bind Launcher/Spawner/Owner and a definition/prefab. ProceduralThrowAdapter
connects the animation's single post-IK release event to TryThrowFrom; input
calls its TryThrow once, not the launcher again. HeldVisual is collision-free
and the flying body is independent of the character hierarchy. Disable
AutomaticTick before external ticking. Read Remaining/CanThrow/CooldownRemaining
for UI. CharacterDemo F4 provides training.

IThrowableLaunchSource exposes the validated ThrowableLaunchParameters used by
both launch and preview. It does not require a concrete Rigidbody spawner.
Current spawners provide radius, gravity, collision/release masks and actual
trigger settings. Only custom spawners without that interface use explicit
preview fallback settings. The visual adapter never deducts inventory or
starts a fuse. PlayerVisualHints alone predicts/draws first-collision curves.

Physics and lifecycle
---------------------
The Rigidbody path uses a centred non-trigger sphere, zero linear damping and
continuous collision. Gravity comes from the profile; straight motion has no
gravity and this path rejects guided movement. SphereCollisionQuery validates
release clearance and body-to-hand obstruction, excluding the owner and its
periodic proxies. Blocked/failed spawn leaves inventory intact and no live
projectile. Each launch resets owner, velocity, fuse and current map space.
SpaceProvider supplies space before validation and instance creation.

Spawned is a notification after success; subscriber exceptions are logged and
isolated so inventory still commits. Recycle callbacks disable/return the body;
disable restores collision-ignore pairs. A new pooled launch must never reuse
the previous map identity. Trigger/fuse timing belongs to Projectiles.

IThrowableEffect and IThrowableHitReceiver remain extension ports. The legacy
RadialDamageEffect uses nearest visible receiver surfaces, distance attenuation
and receiver deduplication. Do not attach it alongside a current shared Payload
that already resolves damage. New status/smoke/area effects belong to
Projectiles/Combat. DamageOwner/faction semantics remain explicit. Physical
colliders are required for overlap queries; virtual AA zones alone are not
explosion colliders. Trigger hit zones do not act as occluders.

Workflow
--------
Tools/Throwables/build-and-test.ps1 -CopyBack stages under Temp and copies only
its declared sample/module outputs, preserving tuned definitions/prefab data
and GUIDs. It does not require retaining old screenshots or test XML.
Verify spawn failure, inventory conservation, unique release, cooldown,
owner exclusion, thin walls, pooling, cancellation and periodic-space reuse.
See Docs/guides/procedural-throw-animation.md and PlayerVisualHints/README.txt.
Networking and persistent inventory are external responsibilities.
