# Consumables

The v0.6 design DOCX defines eight throwables and seven medical items. The registry is `Assets/Game/Consumables/Resources/Consumables/Catalog.asset`; editable item definitions live in `Assets/Game/Consumables/Definitions`. All classes can use these items. Values marked provisional remain prototype tuning.

## Ownership

`ConsumableInventory` is now a typed view of the shared `ResourceBag`. Ammunition, batteries and consumables share capacity and placement rules; see [Unified backpack](backpack-system.md). Existing consumable effect and animation ownership is unchanged.

`ConsumableController` binds inventory to `ThrowSession` through `IThrowableStock`; there is no second grenade counter. Successful post-IK projectile release spends one item; failed/blocked release preserves it. Aiming is capped at 15 m horizontally from the actor, including existing serialized settings above that limit. `ThrowBallistics` solves the low arc analytically from the actual hand position at fixed initial speed `sqrt(|gravity| * range)` (about 12.13 m/s for 15 m at default gravity), without inherited actor velocity. Elevation never exceeds 45 degrees; 45 degrees reaches 15 m for equal-height endpoints, while the elevated hand requires a lower angle to reach the ground. The solver uses the smaller positive root of `|target - origin - gravity * t² / 2|² = speed² * t²`, with no iterative search. Preview and release share the launcher's velocity resolver. The first-contact preview retains Rigidbody fixed-step integration and sphere sweeps, and clips at the actor's range boundary even over empty space; clipping alone never invents an impact marker. Sphere radius and the physics time step can make first contact slightly earlier than the ideal point trajectory. Bouncing remains physical and the 2.5 s fuse starts at release.

Medical actions run through `InteractionModel`, the existing IK pipeline and `TransformPoseWriter`. The animation model owns timing/progress. Only non-cancelled completion can apply effects and spend an item. Chest handling, bandaging, injection and spraying use authored contact/approach targets. Slow movement uses `ICharacterSpeedModifier`; firing, reloading, equipping and holstering are blocked during an interaction. Repair, plating and first aid interrupt on damage by default; other items have editable interruption flags. Cancel, disable, death and explicit animation cancellation cannot complete treatment.

Health commands still go through `DamageableTarget` to its single `HealthState`. Plating supplies its application limit/duration without changing other sources' defaults. Spray creates a friendly healing area through `ProjectileEffectWorld`, without device durability or battery return. It lasts after its owner dies. Death drops include prepared items and exclude spent items. `ConsumablePickup.TryTake` supports partial pickup and world-space checks.

## Medical tuning

| Item | Use time | Effect | Price |
| --- | --- | --- | --- |
| Armor repair | 3 s | Repair 50 base armor; no healing | 4 |
| Armor plating | 2.4 s | Temporary armor up to 60, linear 8 s decay; no healing/base repair | 10 |
| First aid | 1.6 s | Restore up to 60 current health | 6 |
| Recovery injection | 1.2 s | 8 health/s for 8 s; hits do not cancel recovery | 5 |
| Healing spray | 1.4 s | 3 m friendly area, 8 immediate health and 8/s for 8 s | 12 |
| Cleansing injection | 1.1 s | Clear bleeding/poison, grant configured immunity, restore 10 health | 5 |
| Adrenaline | 1.1 s | Activate configured deferral, restore 10 health | 8 |

Repair's 3 s action, restoration amounts and recovery rate follow the design suggestions. Other action times and spray parameters are prototype choices. Cleansing and adrenaline retain Health's configuration: defaults 3 s immunity; 3 s deferral active, 10 s cooldown. Damage repayment remains 5 s. Pending damage is not already-lost health.

Throwable prices: HE/fragment 6; incendiary/concussion/EMP 8; smoke 5. Gas/pulse use provisional 8-point prices. HE, fragment, concussion and smoke retain bouncing prefabs; the other four do not bounce. EMP only affects devices; pulse applies reveal.

## Controls and scenes

`CharacterDemo` weapon mode and `ParkPrototype03` contain the integration and field supply beside each player start. Consumable stock begins empty; existing sandbox weapon reserve and skill battery are admitted to the shared bag once. CharacterDemo additionally offers an explicit F7 training refill. Existing F4 throwing training remains independent.

| Input | Behavior |
| --- | --- |
| B | Open/close the grid at the cursor; world time continues |
| V | Pick up nearby items that fit (Q/E retain camera orbit) |
| G | Prepare an available throwable in catalog order |
| H | Prepare cleansing for bleeding/poison, otherwise the more depleted actual health/base-armor branch; ties prefer health |
| Left click in grid | Prepare and close; retain the closing cursor position |
| Drag in grid | Move or partially merge a stack |
| Right click in grid | Choose a quantity and confirm the drop |
| Left click while prepared | Begin throw or treatment |
| Right click while prepared/using | Cancel; already released projectiles remain active |
| F7 (CharacterDemo only) | Fill each item up to two units within capacity |

HUD G/H slots show expected/prepared items and actual counts. With current health and base armor full, H does not select an item merely because future damage exists. Buffs/spray remain manually selectable. After use, held mouse input must be released before gunfire resumes.

Park hit-zone debug moves from G to F8 so preparing a throwable does not toggle debugging.

## Asset contract

HUD textures are 128 by 128 white RGBA silhouettes, transparent and antialiased. Draw with `ConsumableDefinition.Color`; there are no baked panels, text, lighting or painted detail. Grenades inherit projectile warning colors. Medical colors: repair `#64A9FF`, plating `#4DE7F2`, first aid `#39D991`, recovery `#A4EDB2`, spray `#35C4AE`, cleansing `#F4F0DA`, adrenaline `#F678AC`.

Eight grenade bodies/effects reference the projectile library. Seven new medical prefabs use metre-scale geometry, 12-sided cylinders, metric UVs and shared Props materials. `ConsumableTint` colors identification bands with property blocks, without private material copies. Completion particles use existing licensed particle materials; the spray area has an 8 s particle variant. Gameplay and HUD lifetimes remain independent of particles.

`Tools/Consumables/prepare_audio.py` produces 36 original deterministic 48 kHz mono PCM16 clips: two variations for 18 events. Peaks are limited to -16 dBFS; RMS targets -27 dBFS subject to that ceiling. `Sources.json` records provenance. Existing armor/medkit foley and cancellation UI sound retain their licenses under `Assets/Audio/Gameplay`. All playback uses `SoundPlaybackSystem` and its voice allocator. Waveform checks do not replace final in-scene listening/mix review.

## Build and checks

```powershell
python Tools/Consumables/prepare_audio.py
powershell -File Tools/Consumables/build.ps1 -CopyBack
python Tools/Architecture/verify_boundaries.py
```

Builds use `Temp/ConsumableValidation`. Copy-back covers only consumable asset/audio directories and the two integrated scenes, after source-hash checks and tests. Subsequent builds preserve definition tuning and existing model/effect prefabs. Edit assets to tune them; preserve metadata. The generator is the initial recipe. Disposable captures live under the stage's `output/consumables`; fresh logs/NUnit results live under `Logs/Consumables`.

Focused tests cover partial pickup, reentrancy, quick selection, all seven medical effects, armor-only behavior, cancellation, weapon arbitration, animation completion, throw payment, ballistic landing and death drops. Shared stock, rearrangement, resource death settlement and private multiplayer snapshots are implemented by [Unified backpack](backpack-system.md). Budget shopping and task cargo remain separate owners.
