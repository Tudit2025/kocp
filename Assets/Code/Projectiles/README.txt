Projectile integration
======================

The maintained implementation derives from the original v0.6 design DOCX in
Docs. The catalog contains 27 recipes: eight grenades, four rockets, five
launcher rounds, five immediate crossbow payloads, three skill projectiles,
submunition and fragment. Parameters remain prototype tuning, not final
balance. CharacterDemo F4 selects throwing training; F6 opens its ammunition
library. Runtime help describes the active context's controls.

Ownership
---------
Runtime depends only on Spatial. ProjectileInstance owns lifecycle, immutable
launch/payload snapshots, position/velocity and an active registry.
ProjectileLaunchSettings holds Trigger/FuseSeconds/MaximumLifetime/ArmingSeconds
per instance. ProjectileProfile contains motion/visual/payload data, not a
running fuse. ProjectileRecipe combines a profile with next-launch settings.
ProjectileFuse is the only trigger clock; bounces do not restart it and repeated
contacts cannot resolve twice. ProjectileSimulation supplies ballistic,
straight/guided movement and continuous sphere sweeps.

Combat adapters resolve range, faction, occlusion, statuses, restoration,
areas and submunition chains through DamageableTarget/HealthState. Device
durability uses IProjectileDevice/ProjectileDevices, not another character
health bar. Presentation subscribes to instance events; visual pool exhaustion
does not cancel gameplay or HUD. HUD reads instance/area registries and true
active state, not particles. Projectile and lingering-area warnings use only
fixed-size outline boxes in the profile's stable type color, without labels,
icons, timers, progress bars or radius rings.

WeaponProjectileWorld supplies launch inputs. ThrowableProjectile adapts
Rigidbody movement/collisions. New payload grenades must not also carry the
legacy RadialDamageEffect, which would duplicate damage.

Recipes and visibility
----------------------
HE/fragment/concussion/smoke grenades can bounce; incendiary/gas/EMP/pulse
variants do not. Grenade recipes default to a 2.5-second timer; contact is an
independent instance option. Fragment weapons generate actual moving fragment
collisions. Cluster rockets split into six timed submunitions, each into twelve
contact fragments; the initial airburst is .65 s with contact insurance.
Healing rounds restore friendly health. EMP only affects skill devices.
Crossbow recipes preserve immediate AA damage and dispatch extra payloads at
confirmed character/environment impacts; a visual trail is not a second flying
damage bolt. Skill recipes provide motion/effects, not deployment AI.

SightVolumes supplies optical smoke to shared vision and gunplay eligibility;
it is not physical collision. Flying projectiles can pass through smoke.
Walls still block effects according to each effect's semantics. Instances and
areas retain their space identity for periodic queries and pooled reuse.

Assets and extension
--------------------
Assets/Game/Projectiles/Resources/Projectiles/Catalog.asset is the registry.
Profiles/Payloads are editable data; Resources/Projectiles/Throwables contains
throwable prefabs; Body prefabs and white transparent Icons are real assets.
Retain Kenney source archives/manifests/licenses and imported CC0 textures.
Visual references do not include copied commercial code, textures or prefabs.

Launch through ProjectileSimulation.Ensure().Launch(profile, settings, owner,
origin, velocity, aimPoint, mask, seed). Spawners set NextTriggerSettings for
the next instance. External movement can drive ProjectileInstance through
Move/Advance/Contact/Cancel. Replace BodyPrefab/TrailPrefab/ExplosionPrefab
without retaining third-party damage or self-destruction behavior. This is
local authority, not a networking protocol.

Workflow
--------
powershell -File Tools/Projectiles/build.ps1 -CopyBack
Builds/tests in Temp/ProjectileValidation and checks source hashes before
copy-back. Explicit builds regenerate defaults; preserve intentional custom
recipes outside the generated batch. Optional capture.ps1 records the existing
CharacterDemo Game View; package_review.py packages fresh evidence. Old review
pages, images and validation summaries are disposable. Architecture and
projectile tests establish current behavior; old pass counts do not.
