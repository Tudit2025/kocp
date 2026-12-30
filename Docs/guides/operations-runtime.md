# Loadout and match operations foundations

## Scope and ownership

The current implementation is a foundation, **not completion of the requested non-quiz gameplay systems**. It adds a workbook-derived catalog, standalone preset workshop and engine-free business rules. The ResourceBag is now installed through the [unified backpack](backpack-system.md) in gameplay and replaces carried ammunition, consumable and battery stock. Other rules do not yet certify a playable task/module/support loop.

The source authority is the current planning documents 03, 04, 09, 10, 11, 13, 14 and 15 under `Docs/策划案`, with the six workbooks under `Docs/数据表`. Follow [system boundaries](../standards/system-boundaries.md) and [asset maintenance](../standards/asset-maintenance.md).

| State or operation | Scope | Lifetime and restrictions |
| --- | --- | --- |
| Class definitions and equipment whitelists | Shared immutable content | Used by both configuration and match validation |
| Three saved presets per class | Out of match | Persistent; every weapon stage's attachments and ordered skill modules are saved |
| Editing class, weapons, attachments and module order | Out of match | Must not mutate a living match participant |
| Choosing a saved preset | Before entry / in-match reinforcement | Read-only selection; equipment uses the participant's current match progression |
| Slot progression and heavy enhancement | In match | Survives death and preset/class changes; discarded with the match |
| Site upgrade components | In match, world site | Planning document 10 explicitly says these are used on site and never enter the backpack |
| Ammunition, battery, consumables and drops | In match | Shared resource accounting; loaded rounds remain owned by the weapon state |
| Supply shopping, refunds and air support | In match, reinforcement | Free and purchased ammunition are distinguished until landing; deadline closes purchases and support |
| Tasks, cargo, surveys and team reward claims | In match | Team/shared world state; changing tracking does not reset progress |
| Interaction sessions | In match | Authoritative target eligibility is checked again at completion |
| Device effects and module billing | In match | Shared body, durability and deployment deposit; per-module effect rules |

## Current code

`Kocp.Operations` has no Unity dependencies. `PlanningCatalog` is generated from all 28 sheets; `RuleRow` preserves absent fields separately from numeric zero. `LoadoutPreset` validates class restrictions, heavy rounds, module ownership and uniqueness, each stage's point budget, installation slots and cross-slot exclusion groups. `PresetBook` takes defensive copies. `PresetCodec` saves a bounded versioned numeric-ID format without match state.

`MatchProgress` advances the four slot types and differentiates paid site upgrades, free task upgrades and Boss-gated heavy enhancement. `ResourceBag` provides rectangular placement, merging, partial pickups, whole-grant capacity validation, quantity precision and success-only spending. It is the carried-stock owner used by the backpack composition; consumers retain only their own magazine, action and device state.

`ReinforcementSupplies` distinguishes free grants from purchased lots, retains purchase consumption when changing presets, refunds only whole unused purchase units, disallows air support from free grants and closes actions at the deadline. `Land` returns a merged manifest once. The caller must validate the actual life, landing point and match phase.

`WorldInteraction` implements direct/timed interactions, direct-hit cancellation and eligibility revalidation. Quiz entrances explicitly return `QuizRequired`. `ContractBoard` provides cargo ownership, clearance confirmation, elite attribution, shared surveys, bounty and escort facts, frozen difficulty-based scores, team claims and expiry checks. These APIs are authority ports, not client commands; they do not infer world position, arrival, kills or visibility.

`ModuleBilling` is only a scheduling/payment foundation with an effect preparation port. It does not implement the 24 gameplay effects. Its effect commit contract is synchronous and non-throwing. Sub-cent costs accumulate per module across successful simulation slices instead of being discarded every frame; inventory changes remain at the configured battery precision.

## Out-of-match workshop

Use **Tools > KOCP > Loadouts > Open Temporary Preset Workshop**, then enter Play mode. This creates an unsaved temporary scene and asks Unity to preserve any currently modified scene. No maintained scene or default build list is changed.

The workshop supports class/preset selection, each stage's attachment editing and planning-value preview, heavy ammunition selection, skill/module ordering, validation errors and persistent save/load. It uses a placeholder capsule. Data is stored under the `KOCP.Presets.v1.` PlayerPrefs prefix; no live match state is saved. The displayed probability-accuracy parameters are planning previews and do not claim to match the existing angular-spread combat implementation.

## Reproduction and checks

```powershell
python Tools/Operations/export_catalog.py
python Tools/Operations/export_catalog.py --check
powershell -ExecutionPolicy Bypass -File Tools/Operations/check.ps1
python Tools/Architecture/verify_boundaries.py
python Tools/Architecture/test_boundaries.py
powershell -ExecutionPolicy Bypass -File Tools/Architecture/test.ps1 -TestFilter Kocp.Operations. -Stage Temp/OperationsValidation
```

The standalone checks compile the same engine-free source files under .NET 8. Unity tests cover codec corruption/roundtrip, atomic team reward claims, free-versus-purchased support stocks, completion revalidation and all-class presets. Passing rule checks is not gameplay or network acceptance.

## Work still required for the requested complete delivery

- Connect task rewards, match entry/reinforcement grants and charging facilities to the existing unified backpack. Shared consumers, private snapshots, drag/drop, loaded-round death settlement and overflow drops are implemented there.
- Apply selected presets and progression to actual weapon attachments, ammunition variants, class armor and active devices; reconcile the planning accuracy model with the current combat model.
- Implement every skill module's actual targeting, effect, device-health adapter, projectile launch/interception, visual warning and source-scoped buff removal. Do not substitute a payment callback for an implemented effect.
- Bind task instances to map targets, cargo positions, enemy life IDs, escort motion and squad tracking/request UI. Add real world reward points and lifecycle cleanup. Terminal completion remains gated by the excluded quiz system.
- Bind interactions to world distance/line of sight, player capabilities, actual damage events and authoritative result transactions.
- Connect reinforcement selection, shopping, air support emissions, landing validation and death drops to MatchFlow and existing projectile/spawn owners. Support callbacks alone do not create air support.
- Exercise the temporary workshop visually and run playable in-match acceptance, including failure and multiplayer cases. No such acceptance is implied by the current foundations.
