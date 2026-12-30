# Ragdoll integration

DamageableTarget emits incapacitation when its HealthState dies. RagdollDamageAdapter transfers the event to HumanoidRagdoll; nonlethal damage remains procedural hit animation. Health reset does not reposition the actor; the spawn flow owns that transform.

## Pose handoff

HumanoidRagdoll builds 15 rigidbodies, 14 constrained joints and simplified colliders once from semantic bind-pose data. While animated, bodies are kinematic and colliders disabled. Activation preserves the displayed pose, inherits velocity and applies one hit impulse. `ProceduralAnimator.PhysicsOwnsPose` blocks automatic and manual IK. Movement, input, weapon pose and root colliders are suspended and their previous enabled states restored on reset.

```csharp
ragdoll.Activate(currentVelocity, hitDirection.normalized * impulse, hitWorldPoint);
ragdoll.ResetToAnimation();
```

Values are world-space velocity in m/s and impulse in N*s. Repeated activation returns false without rebuilding or applying another impulse. StateChanged is a notification; Activate alone does not change health. When using DamageableTarget, ResetTarget restores health and animation through the adapter. Reset/pooling is not a get-up animation.

Add external root writers to SuspendBehaviours, excluding ragdoll and its damage adapter. The held weapon follows the anatomical trigger hand with its captured offset; there is no separate dropped-weapon simulation.

## Impulses and joints

HitImpact carries world impulse and point. Weapon base pellet damage times impactImpulsePerDamage supplies visual impulse; armor/head multipliers do not amplify it. Shotgun impulses are combined per target before damage, independent of which pellet kills. Explosion impulses follow their own range/visibility/deduplication rules. Explicit zero impulse means a natural collapse; legacy direction-only hits use the adapter fallback.

HumanoidRagdoll clamps incoming impulse (default 120 N*s) and inherited speed. Apply at the nearest body shape, projecting external points to its surface to avoid excessive leverage. Default total mass is 72 kg; these are presentation settings, not a physical ballistic model.

| Joint | Anatomical flexion range | Swing limits |
| --- | --- | --- |
| Torso | -20 to 40 | 30 / 25 |
| Neck | -35 to 45 | 60 / 30 |
| Shoulder | -65 to 110 | 95 / 75 |
| Elbow | 0 to 145 | 0 / 0 |
| Wrist | -45 to 55 | 25 / 25 |
| Hip | -25 to 115 | 45 / 35 |
| Knee | 0 to 145 | 0 / 0 |
| Ankle | -25 to 45 | 15 / 15 |

Limits are bind-relative degrees; CharacterJoint twist signs are inverted when assigned. Axes derive from model-space segments/anatomy, not legacy left/right names. Knee/elbow lateral and axial swing is locked. Hard limits, damping and limited projection stabilize the rig while preserving the activation pose until physics corrects it.

## Integration and acceptance

Configure through CharacterRagdollSetup. Use uniform positive scale before initialization, never resize while simulating. Environment colliders must interact with PhysicsLayer. Internal self-collisions are ignored; other actors/environment still collide. Bodies use 12 position/4 velocity iterations and speculative CCD. Offscreen skinning is enabled during physics and restored afterward.

Tests cover real physics stepping, joint limits, nonlethal/lethal transitions, standing/running/kneeling, weapon/reload interruption, impulse direction/clamping/zero, shotgun aggregation, duplicate events, disable/reset/pool reuse and retained component states. Capture with `Kocp.Weapons.Editor.RagdollReview.ExportBatch` in an isolated project when visual inspection is needed.

Active balance, get-up animation, network physics and corpse-budget management are outside this module. Runtime demonstrations share the four maintained project scenes; consult current input overlays for keys because the projectile library also uses function-key controls.
