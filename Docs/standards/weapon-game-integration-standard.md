# Weapon gameplay integration

The 21-entry weapon catalog combines the original 12 firearms with three sidearms and six heavy weapons. Current serialized definitions and code are authoritative for tuning. Use CharacterDemo for training and ParkPrototype03 for gameplay; see [scene ownership](system-boundaries.md).

## Data and state

Art prefabs/profiles live in `Assets/Art/Weapons`; `Assets/Game/Weapons/Definitions/WD_<id>.asset` binds gameplay settings to the same ID. `WeaponCatalog.asset` is the shared registry. WeaponDefinition, WeaponAssetProfile and catalogs are immutable runtime configuration.

`WeaponSystem` owns per-holder WeaponState, trigger mode, cooldown, ammunition, reload, cycling, stance loss, bloom and recoil. `WeaponReloadSession` is the sole reload commit owner. `GameWeaponController` composes character restrictions, equipment, pose and shot execution. `WeaponPoseDriver` moves visual parts; `CharacterMotor` moves the actor; `ProceduralAnimator` writes the skeleton. `WeaponLoadout` stores slot indices, not duplicate ammunition.

`IWeaponShotWorld` accepts a shot snapshot. `PhysicsWeaponShotWorld` handles muzzle obstruction, target/smoke filtering and actual-ray environment interception; `GunplayResolver` resolves candidates and commits results. DamageableTarget forwards all zones to one HealthState and one shared armor pool. See the [health contract](../../Assets/Code/Health/README.txt).

## Integration order

Submit commands, advance weapon time, refresh camera aiming after follow-camera movement, write the final animation pose, then resolve firing from the current muzzle. `RequestReload`, `RequestEquip`, `ToggleHolster`, `Suspend`, ActionReady and ProcessFire permission are the integration boundaries. Rejected fire must not query damage, spend rounds or emit shot feedback.

Equipped art stays at metre scale and has its colliders disabled on Ignore Raycast; queries also exclude the owning character. Resolve AimFrame, Muzzle, grip and reload targets before enabling fire. Follow [animation ownership](weapon-animation-standard.md), including anatomical right trigger hand and the legacy rig-slot mapping.

## Aim, dispersion and hit probability

The camera ray resolves the closest valid physical surface, excluding self and triggers; no hit uses the same ray's far point. There is no character-height aim plane. Player input uses locked relative mouse movement and a viewport-relative reticle. Each accepted shot can add cursor recoil once; recovery does not automatically recenter the cursor. Relocking clicks cannot fire.

Weapon definitions in version 6 express spread as the cone **half-angle in degrees**. The shipped values are **0.88°** for settled aim, **3.52°** for movement or unaimed fire, and **6.16°** at maximum spread. The angular offsets are twice the previous values for the same shot state and random seed. Each pellet samples a disk uniformly by area in angular-offset space around its nominal direction. The fixed shotgun fan spacing is unchanged. Dispersion, hit rolls and audio use separate random streams.

The HUD uses the same current half-angle as the next shot. At muzzle-to-aim distance `D`, the single-pellet cone intersects the plane normal to the aim axis in a circle of radius `D * tan(halfAngleDegrees * Deg2Rad)`. The ring uses the largest projected distance from the dot to the sampled rim, including the outer pellets of a fan. This accounts for camera zoom, perspective and viewport size. Surfaces at other depths can intercept a ray elsewhere. Camera settings never feed back into angular sampling. Launchers without angular dispersion show the dot alone.

For a zone at perpendicular distance d from the actual shot ray:

```text
H = max(0, (r1 - d) / (r1 - r0))
A = clamp01((2R - D) / R)
F = H * A
q = clamp01(F)
```

R is weapon range and D is distance to the candidate's upper chest. Keep H/F above one until final probability clamping; r0 may be negative. Zones behind the muzzle do not participate. Candidate weight sums determine ordering, followed by head/chest/abdomen/lower-body independent rolls; a pellet damages at most one zone. Stable IDs break ties. Accuracy, suppression and shooter status affect ray dispersion, not an additional probability multiplier. Target HitMultiplier is not part of this probability model.

Environment collision clips the actual pellet ray: zones beyond the nearest surface cannot receive damage or suppression. Do not add separate zone-centre or silhouette-cover probability tests. AimFrame-to-Muzzle near-wall checks, target eligibility and smoke filtering remain separate. AI authorizes whether to fire; an already-fired bullet is not re-filtered through AI perception.

Current Prototype03 outer radii are 0.245/0.42/0.4025/0.4375 metres and inner radii 0.025/0.04/0.035/0.04 metres. `CurrentCharacterBody.ConfigureHitZones` is the generation source; actual serialized zone values determine each target. The debug overlay reads those same values without changing them.

## Accuracy and feedback

Stationary aiming uses `aimedHalfAngleDegrees`. Unaimed fire and horizontal motion over 0.05 m/s use `unaimedHalfAngleDegrees`. Horizontal turn speed widens the cone by a fraction of the remaining range to `maxHalfAngleDegrees`. Stance and turn changes widen the cone immediately. Tightening and shot bloom share an exponential recovery rate in inverse seconds. Each accepted shot adds `bloomPerShotDegrees` once. Switching preserves the recovering state. The shooter stability multiplier interpolates between the maximum angle at zero stability and the recovered angle at full stability. The editor converts old tuning once and preserves the recovery time constant.

Shot resolution snapshots pre-shot spread and suppression, computes pellet directions, occlusion and rolls, commits damage and suppression, then spends one round and adds one shot's bloom and recoil. Shotguns use one combined suppression update and one shot event. Health handles armor and deferred damage separately.

`WeaponEffects` consumes accepted ShotFired events. Gunshot audio plays once per shot, not per pellet. `WeaponParticleWorld` shares bounded muzzle/casing/surface-impact emitters. Only a real SurfaceHit emits surface debris; AA-only hits do not invent a surface. `EjectsCasings` controls casing presentation. Particle depletion never alters damage or ammunition. Body/armor damage feedback is a separate combat presentation consumer.

## Reloads and projectiles

Rounds represents the current retained feed container; Reserve is spare ammunition. There is no extra chamber +1 slot. A removed magazine retains its rounds but cannot fire. Transfer `min(free capacity, reserve, permitted amount)` and commit each event once. Cancel/switch/disable retains committed ammunition and mechanism state. Re-selecting the same demo weapon must not refill it.

Magazine, tube, belt, cylinder, launcher and crossbow actions share the reload session. `WeaponProjectileWorld` adapts rockets/grenades to Projectiles; crossbows retain immediate AA impact with payload effects at confirmed impacts. Guided rockets follow the supplied aim point with bounded turn rate. Special ammunition is provided by the current projectile catalog; full inventory economy and network authority remain separate work.

## Production workflow

Complete art/profile validation first. Add a unique definition/catalog entry, valid feed markers, bounded numeric settings, equipment source/carry nodes and accepted-shot feedback. Capacity is 1–200, pellets 1–16, firing interval at least 0.04 s. Keep gameplay code out of art prefabs.

Use `Tools/Weapons/build-game.ps1 -CopyBack` or the narrower integration/supplemental commands documented in [weapon tools](../../Tools/Weapons/README.md). Use isolated staging and preserve action tuning, source hashes and GUIDs. Do not skip tests for delivery.

Verify actual equip/fire/hit/switch behavior, refused-fire silence, automatic/semi-auto gates, all reload branches, low-frame-rate event deduplication, safe interruption, disable/reuse, ammunition conservation, pose error and near-wall obstruction. [Combat traces](../../Tools/Combat/trace-guide.md) expose the actual ray and probability model without changing it. Screenshots and historical pass counts cannot substitute for current runtime tests.
