# Match flow and integration proposal

## Purpose and evidence

This is an implementation plan, not a description of a completed match system. Its match, objective and reinforcement contracts were reconciled with the updated design documents and six consolidated workbooks on 2026-12-29. The control layer has since been implemented; see [the runtime record](../guides/match-flow-runtime.md) for its boundaries and verification. The gameplay audit below records the source-review baseline before that implementation.

Authoritative inputs:

- Current design sources: `Docs/策划案/00–16` DOCX files and `Docs/数据表/01–06` XLSX workbooks. The v0.6 DOCX is historical context, not the current rule authority. Confirmed rules, current tuning and supplemental proposals remain distinct.
- [Zone, Boss and occupancy design](zone-boss-occupancy-design.md) maps the updated objective rules to current table fields and separately records proposed map geometry, hazard damage and Boss behavior.
- [System boundaries](../standards/system-boundaries.md) and [asset maintenance](../standards/asset-maintenance.md): state ownership, dependencies and production workflow.
- [Random loop gameplay](../guides/random-loop-map.md): current production entry and map composition.
- Current working-tree code, including uncommitted changes, was inspected. No new Unity execution or gameplay verification was performed for this proposal.

The recommended first delivery is an authority-owned match on RandomLoopMap, first exercised locally and then through the existing FishNet gameplay integration. It must exercise multiple squads, death, reinforcement, scoring and timeout. Existing combat networking and basic respawn are implemented foundations; replication of the new match rules remains additional work. Local authority is not evidence of network acceptance.

## Current implementation and gaps

The [flow control runtime](../guides/match-flow-runtime.md) now implements the application/session/participant control layer, clock, ledger and explicit adapter contracts described here. The table below is the pre-implementation gameplay audit; its whole-match gap now means missing end-to-end gameplay integration, not absence of those core classes. The new control layer does not imply completed resources, Boss content, reinforcement spawning or match replication.

| Area | Observed implementation | Required integration |
| --- | --- | --- |
| Entry and world | `Assets/Scenes/RandomLoopMap.unity`; seeded 4x4 staggered square layout with six neighbors per tile, 800x800 m periodic world | Add a match composition root and explicit map gameplay anchors; do not infer hex terrain from the design |
| Composition | `Assets/Editor/SceneReview/LoopGameplayBuilder.cs` derives the scene from ParkPrototype03 and writes the output scene | Add reproducible flow composition to the builder; manual scene-only additions would be lost on regeneration |
| Life | `DamageableTarget` owns HealthState, `Incapacitated`, `Reset`, `ResetTarget()` | Map actual death to a durable participant/life identity; introduce attributed death output |
| Damage attribution | Health supports integer `sourceId`; `DamageableTarget.ApplyHit()` does not forward an attacker identity and `TargetHit` does not expose it | Carry provenance through direct hits, statuses, deferred damage, devices and projectiles before implementing authoritative kill scoring |
| Reset | `ParkAiEncounter.ResetEncounter()` resets player and guards and refills reserves | Retain as a sandbox tool; implement individual reinforcement separately |
| Consumables | 6x5 inventory, partial pickup, successful-use transactions, death drain and pickups | Reuse operations; centralize death settlement ownership and extend resource inventory |
| Ammunition | `WeaponState` owns per-weapon rounds and reserve; reload commits go through `WeaponReloadSession` | Shared reserve by ammunition type, heavy ammunition, explicit drain and supply initialization |
| Skills | Six base skills and periodic map binding; `SkillSession` owns battery/deposit; death recalls devices | Inventory-backed battery; capture death refunds as drops; no default free full battery in a match |
| HUD | `ParkCombatHud.Synchronize()` writes a 25-minute display-only timer into `PlayerCombatHud.RemainingSeconds` | Replace match-mode clock source and add squad/zone/Boss/respawn views |
| Teams | `ICombatAffiliation` and AI factions; park player faction 0 and guards faction 1 | Explicit player squads versus PvE faction; AI control does not determine scoring category |
| Whole match | No match, scoring, safe-zone, Boss or reinforcement controller found in inspected runtime code | New rule owners and adapters below |

`Docs/guides/skill-system.md` still describes remote map replicas as a prototype limitation, while current `MapSkillBinding` and loop integration implement map support. Use current code for this capability. Other limitations such as battery stacks and full skill module progression remain relevant.

## Rules to preserve

- 4-6 squads, four player slots per squad. A debug fixture may be smaller; the acceptance fixture must exercise at least four squads. Bots occupying player slots follow player rules; the existing PvE guards do not become player slots automatically.
- Target match duration: 900 seconds. Scores already credited never decrease because of death, lost cargo or squad wipe. A squad wipe never eliminates a squad.
- Fixed contraction schedule independent of Boss damage/death. Suggested contractions: 120, 240, 360, 480, 600, 720 and 840 seconds. Activate Boss at contraction five; two contractions remain.
- Boss activation leaves the match in resource contest. Actual Boss death enables occupancy, heavy enhancement and wireless charging, and awards the final-hit squad the Boss bonus once.
- Each living, landed, eligible player independently earns occupancy points. Enemy presence does not block another squad's income. PvE, devices, decoys, corpses and periodic replicas do not count.
- If Boss survives until timeout, finish on existing scores without an occupancy phase. Boss death is never a match-end condition.
- Reinforcement remains available until timeout. Airborne players enter results with everyone else.
- Main weapon, sidearm and skill tiers and heavy enhancement persist per participant for the match. They reset for a new match and cannot be transferred as equipment drops.
- Reinforcement budget buys ammunition, batteries and consumables only. Fixed ordinary ammunition is 50% capacity per required ammunition type, counted once for shared types. No free consumables.
- Death drops remaining carried resources, loaded rounds and remaining device deposit refunds. Already released/consumed effects are not refunded. Mission cargo remains a separate world objective.

## Flow structure

Use separate application, match and participant state machines. A participant's death must not change the global match phase or load a different gameplay scene.

```mermaid
flowchart LR
    Boot --> Frontend
    Frontend --> Loading
    Loading --> Running
    Running --> Results
    Results --> Frontend
    Running --> Leaving
    Leaving --> Frontend
```

An initial vertical slice may auto-start from the current gameplay scene using the same loading/ready handshake. Frontend configuration later supplies the same request.

Match states: `Preparing -> ResourceContest -> Occupancy -> Finished`. `ResourceContest -> Finished` is also valid. Keep Boss state (`Locked`, `Active`, `Dead`) and zone schedule independent of match state. All three clocks must use one authority time source.

Participant states:

```mermaid
flowchart LR
    Grounded --> DeathSettlement
    DeathSettlement --> AirbornePreparation
    AirbornePreparation --> Insertion
    Insertion --> Grounded
```

Any participant state can enter `MatchEnded`. Current rules use immediate death, without a downed phase. Death starts the `MatchRule.respawnSec` timer (currently 25 seconds) concurrently with shopping, preset selection and target selection. At expiry, close shopping, refunds and air support. A valid landing point starts insertion; otherwise preserve the selected preset and remaining supplies in an explicit `AwaitingLandingPoint` substate, then start insertion as soon as a valid point is selected. The 25 seconds is the preparation countdown, not a guarantee of total death-to-landing duration.

## State ownership and proposed modules

All names below are proposed additions unless explicitly identified as existing.

| Owner | Mutable state | Inputs and outputs |
| --- | --- | --- |
| `GameFlowHost` | Application state and loaded session handle | Start/leave requests, scene readiness, results |
| `MatchSession` | MatchId, lifecycle, authority time and rule dispatch | Validated commands, ordered facts, immutable MatchSnapshot |
| `SquadRoster` | ParticipantId, SquadId, actor role, current LifeId and life state | Join/setup and actor binding; identity lookup |
| `ScoreLedger` | Score entries and totals, occupancy person-time, tie statistics | Idempotent score facts and final ScoreboardSnapshot |
| `ZoneDirector` | Schedule cursor and active safe-region definition | Authority time, map topology, zone change facts |
| `BossObjective` | Locked/active/dead state and credited death | Activation and attributed death; unlock facts |
| `OccupancyScoring` | Eligible participant membership and accumulated person-time | Authoritative positions/life state and time intervals |
| `ReinforcementSession` | Budget, purchases, preset choice, insertion reservation | Validated commands; one insertion manifest |
| `LoadoutProgression` | Four equipment-slot progress values per participant | Upgrade awards and preset application |
| `ResourceInventory` | Carried stacks, reserve ammunition and battery balance | Transactional reserve/commit/drain; existing consumable inventory migrates into this owner |
| `ContractDirector` | Contract instances, cargo ownership, completion and reward state | Interaction/combat facts and committed rewards |

These can be ordinary classes inside a small number of assemblies; do not create a MonoBehaviour or assembly for each row.

Proposed placement:

```text
Assets/Code/MatchFlow/Runtime/       Kocp.MatchFlow: engine-free rules and contracts
Assets/Code/MatchFlow/Unity/         Clock/scene driver and configuration assets
Assets/Code/MatchFlow/Integration/   Combat, map, resources and participant adapters
Assets/Code/MatchFlow/Presentation/  Snapshot-to-UI and camera/control handover
Assets/Code/MatchFlow/Tests/         Rules and scene integration tests
Assets/Code/Resources/Runtime/      Shared resource ownership, if extracted
Assets/Game/MatchFlow/              MatchRules and map gameplay profiles
```

Dependency direction is composition/presentation -> integration -> rule and existing runtime owners. Existing Health, Combat, WorldMap and WeaponGameplay must not depend on MatchFlow, SceneReview or Samples. Where existing sample input behavior is required in production, migrate reusable behavior to its owning runtime/input assembly and update both consumers. Register any new assemblies in the architecture verifier's allowed graph.

`GameFlowHost` survives scene transitions; the match graph is session-scoped and explicitly disposed. Do not retain player/camera references from a previous scene. Do not add mutable state to shared ScriptableObject definitions.

## Command, fact and time contracts

Proposed command envelope: `MatchId`, `ParticipantId`, `CommandId`, expected life/reinforcement revision and payload. The host validates sender identity, phase and capability before execution. UI never submits a score amount, grants itself items or directly chooses an authoritative state.

Proposed commands include `SelectPreset`, `PurchaseSupply`, `UseAirSupport`, `ConfirmInsertion` and `RequestLeave`. Proposed facts include `ActorDied`, `BossDefeated`, `ZoneChanged`, `ContractCompleted`, `ParticipantLanded` and `MatchFinished`. A typed queue owned by the session is sufficient; a global event bus is unnecessary.

`ActorDied` needs `MatchId`, `VictimActorId`, `VictimLifeId`, actor category, participant/squad identity when applicable, immutable damage provenance, authoritative time and canonical death position. Do not use `GetInstanceID()` or `DiagnosticLife` as the durable player identity. `DiagnosticLife` can assist local diagnostics only.

Score entries carry an idempotency key, reason, recipient squad, source reference, time and exact amount. Death keys include victim actor and life; task keys include task instance; occupancy keys include squad and authority interval. Duplicate delivery returns the original result without granting again. Death and drop deduplication are separate transactions linked to the same life.

Use integer time units and fixed-point scores (for example milliseconds and milli-points), preserving fractional remainders. The suggested 0.2 points/person/second becomes 200 milli-points/person/second. Integrate eligible time, not rendered frames; retain sub-unit remainder rather than rounding each sample. Publish a rounded UI view separately.

For the first authority implementation, integrate occupancy on fixed simulation intervals and document the sampling resolution. At any boundary, account for the preceding interval before changing eligibility; cap the final interval at 900 seconds. A late Boss kill earns only post-kill occupancy time.

Define the scoring interval as `[0, 900s)`. Process queued facts in authoritative time/sequence order; facts exactly at or after 900 do not score. Drain eligible pre-deadline facts, seal the ledger and publish one immutable result. Late projectiles and asynchronous callbacks cannot alter a sealed ledger.

The Unity host must establish explicit pre-simulation time stamping and post-simulation fact draining. Existing Update-driven systems do not become deterministic merely by adding MatchSession. Integrate the authority boundary with damage, zone pulses and occupancy; split long advances at scheduled events and the deadline. For networked play, the server must own this ordering and clock.

Opening a backpack, shopping, releasing the pointer or displaying menus does not stop match time. A sandbox-only pause is a separate mode. Do not use UI timers or `Time.timeScale = 0` to implement production match transitions.

## Concrete integration work

### Composition and readiness

Extend `LoopGameplayBuilder.Build()` through a dedicated editor composition helper. Serialize a flow host reference, map gameplay profile, participant registrations, Boss anchor, scoring area, valid insertion regions and initial resource/contract anchors. Keep the existing map layout generation and navigation bake.

Map readiness must confirm `MapScene.Initialize()`, navigation availability, actor ownership, required definitions and presentation bindings before starting the clock. Production must fail with a visible setup error if required data is missing; it must not start an incomplete match silently.

Use `MapEntity.Bind(world)` and the existing map gameplay bindings for dynamically spawned lives/devices/pickups. `MapScene.Actors` is an initial serialized list, not a complete dynamic participant registry. Remove participant bindings on despawn and invalidate old-life callbacks.

First integrate into RandomLoopMap. Preserve ParkPrototype03 as the composition/regression source. If a Bootstrap or Frontend scene is introduced, update `ProjectSettings/KocpSceneInventory.json`, EditorBuildSettings and builders together.

### Death attribution and scoring

Extend the Combat-owned damage contract to accept an immutable provenance token and emit an attributed death result. Keep damage arithmetic in Health. Health's existing integer source token may reference a match-independent provenance registry, but its lifetime must cover delayed effects after the shooter dies or the source object is destroyed.

Update the real damage producers: `GunplayResolver`, `ProjectileEffectWorld`, `ThrowableDamageAdapter` and `SkillActor`. Preserve attribution for burning/poison and deferred repayment. `TargetHit.Killed` alone cannot identify a killer. CombatTrace is optional diagnostics and must not become scoring input.

Current deferred repayment aggregates entries and chooses the largest contribution's source for a step. Explicitly settle the multi-source lethal-tick policy before treating this as final-hit attribution. Proposed first policy: deterministic chronological effect resolution with a stable source-sequence tie break; the contribution causing death receives credit. This is new work and must preserve total damage and repayment timing. Until implemented, omit ambiguous kill credit rather than infer an attacker from the latest direct hit.

Map combat faction to squad through one roster binding. Existing `CharacterAiAdapter` already implements `ICombatAffiliation`; update that source for player bots rather than attaching a competing team writer. Classify targets explicitly as player, ordinary PvE, elite, Boss or device. Boss awards only the Boss reward, never both elite and Boss rewards.

Current ScoreEvent values: player 10, ordinary PvE 1, elite 5, Boss 80. Player and Boss final-hit squad attribution are current design rules. No positive kill reward for suicide, same-squad kills or unattributed environment deaths. Resolve Boss and occupancy events through `MatchRule.bossScoreId/holdScoreId`, not hardcoded event numbers. Assists remain disabled until designed.

### Ordered death settlement

`Incapacitated` currently invokes several subscribers synchronously. `ConsumableController.Died()` drains inventory and creates pickups; `SkillActor.Died()` recalls into local battery. A new listener cannot safely enforce ordering over these independent writers.

Introduce one participant death-settlement coordinator and explicit, idempotent contribution methods on the existing owners. Migrate existing death handlers to this path for match participants; retain a single explicit sandbox composition for training. Do not leave both paths active for the same actor, and do not rely on event subscription order.

Settlement sequence:

1. Reserve the `(MatchId, ActorId, LifeId)` transaction, snapshot identity, canonical position and device durability, and mark the life ineligible for commands/occupancy.
2. Cancel prepared consumables, medical interactions, skill preparation and reload work. Reload cancellation on death must be forced through the owner so an uninterruptible stage cannot later commit. Already released effects remain in the world.
3. Extract unspent inventory, loaded rounds and shared reserves. Reclaim each live device deposit once at the snapshotted durability fraction, remove its gameplay capability, and send the refund directly to the death manifest rather than a capacity-clamped battery pool.
4. Detach mission cargo through ContractDirector. Retain equipment-slot growth and destroy/release life-local equipment ownership.
5. Commit an authoritative dropped-resource container and its immutable contents. Instantiate pickup visuals from that record; a failed visual spawn is retried without draining the player again. Do not lose stock between `Drain()` and a failed GameObject creation.
6. Complete the life transaction and enter airborne preparation. Score processing consumes the attributed death fact independently and once.

Include prepared-but-unused items in drops. Exclude spent ammunition, launched grenades and consumed battery. Existing owner-independent healing areas continue; recalled owned skill devices do not. Scene unload/new-match cleanup uses a distinct disposal reason and never awards kills, emits death drops or starts reinforcement.

### Resources and equipment

Migrate ammunition and batteries into a common ResourceInventory rather than mirroring amounts in a second ledger. Evolve/extract `ConsumableInventory` while keeping its partial-fit and commit semantics. Read bag dimensions through `ClassRule.baseId -> CharacterBase.bagColumns/bagRows` (currently 6x5); battery precision comes from the battery Resource row's `digits` (currently 2), alongside stack/carry limits.

Keep loaded rounds and mechanism state in `WeaponState`. Replace mutable per-weapon reserve storage with access to an ammunition-type pool; preserve `Reserve` as a read view if useful. `WeaponReloadSession` remains the only reload-transfer owner. Change its transfer transaction and all refill callers together. Add explicit life initialization and drain APIs; repeated `RefillReserve()` is not a reinforcement implementation.

`SkillSession` retains phase, cooldown, deposit and effect transactions, but pays/returns through a resource contract. Preserve the local training battery provider for the training host only. Match construction explicitly supplies stock; its current constructor's full 100 battery must not grant free match resources. On living recall, respect backpack capacity and explicitly handle overflow; proposed behavior is an overflow drop. Death refund bypasses backpack capacity and goes directly into the death manifest.

New `LoadoutProgression` stores independent participant progress per slot. Read `ProgressSlot.start/stageIds` and resolve the ordered entries through `GrowthStage`; current primary, sidearm and skill slots have three stages, while heavy has two. Heavy stage entries are configuration IDs 4 and 5, with kind 2 (standard) and 3 (enhanced); these IDs are not player tier numbers. Enhancement remains Boss-facility-only even though its stage cost is zero. Resolve the selected class through `ClassRule.heavyId -> HeavyWeapon` and preserve the heavy slot across class changes. Static attachments and six base skill effects do not establish runtime progression or the full module roster.

A surviving participant cannot use training pickups, skill-selection shortcuts or wardrobe controls to replace bound class equipment. Cosmetic selection remains separate from gameplay armor. Match input exposes authorized equipment-slot actions; training input retains catalog browsing.

### Reinforcement and insertion

Open one ReinforcementSession per death. Snapshot the actual score gap on entering reinforcement and compute `floor(base + min(bonusCap, perPoint * max(0, leaderScore - squadScore)))` from the selected MatchRule (currently 60, 60 and 0.25). Budget and prices are integer points. Unspent budget expires with this reinforcement and never becomes score.

Purchase validates phase, item category, budget, stack/capacity and footprint in one transaction. Air support consumes purchased stock only; successful dispatch commits before showing success. Keep free issue separate from purchased stock: free ammunition is carry-only while airborne, computed once per distinct required ordinary ammo type as `Resource.cap * MatchRule.freeShare`. Changing preset recalculates this entitlement and preserves remaining purchases; validate their combined footprint/caps. Reducing unused purchases refunds their paid cost before the preparation deadline; dispatched or consumed stock is never refundable. Merge matching ammo at landing and commit the final manifest once.

At selection and again at landing validate current safe zone, reachable ground, clearance and the selected enemy-distance/protection policy. Use periodic distance. If the target becomes invalid, return to target selection, preserving the preset and remaining supplies; do not consume a second budget or restart preparation. After the preparation deadline, waiting for a new landing point never reopens shopping, refunds or air support. Reject requests received at or after that deadline, even if a client UI is stale. Match finish cancels all remaining reinforcement states.

Spawn/rebind order: reserve LifeId -> create actor without commands -> apply preset and growth -> initialize health and exact supply manifest -> position and register map/combat bindings -> validate grounding -> bind camera/vision/audio/UI -> enter Grounded -> enable input. Abort an in-flight insertion when the match ends.

`DamageableTarget.ResetTarget()` restores a reusable life but does not relocate it or restore all other module state. A reusable actor requires forced cancellation, command clearing, ragdoll/navigation/animation reset, exact inventory replacement and observer rebinding. New life instances are also possible, but cannot retain previous-life asynchronous callbacks.

Do not invoke `ParkAiEncounter.ResetEncounter()` for an individual reinforcement: it revives unrelated guards and injects ammunition. Disable F8 encounter reset, Home player teleport, T target resets and training refills in match mode through explicit host capability, while retaining sandbox tools.

### Periodic safe zone, Boss and occupancy

The current map uses staggered square periodic tiles with six neighbors, while the updated design still describes hex tiles. Keep match rules independent of tile shape. First deliver a `MapGameplayProfile` referencing canonical regions/anchors on the existing map; a future hex map supplies the same zone/reachability queries. Do not rebuild terrain or NavMesh for every contraction.

Use WorldSpace/MapWorld nearest-image queries for geometric distance. Region membership uses canonical coordinates and wrapping topology. A region crossing the east/west seam is one region. Replicas cannot submit participation, damage death or score facts a second time.

Configure connected safe regions and preserve the Boss site plus approach paths in final contractions. Validate proposed mission targets and insertion anchors against current/next region reachability; tile adjacency alone does not establish navigability, and current shuffled roads do not guarantee a connected road network.

ZoneDirector changes safe-region membership and emits warning/contraction facts. A Combat adapter applies configured outside-zone damage with environment provenance. Armor/deferral interaction, warning lead time and damage escalation remain tunable decisions; do not silently choose armor bypass.

First Boss implementation can use the existing combat/AI owners with a dedicated profile and encounter activation adapter. Lock damage/interaction before activation if using the proposed traversable-site lock mode. Validate or recover unreachable Boss states; do not turn all nearby enemies into a Boss condition.

On a valid Boss death before the deadline, commit one objective transition that awards the bonus where attributable, enables occupancy and opens enhancement/charging for all squads. An environment Boss death still opens the area but awards no squad bonus under the proposed attribution policy. Stop refreshing ordinary contracts; existing reachable contracts may complete.

Occupancy iterates authoritative roster members, filters living/landed/action-capable players, and accumulates each squad independently. Ordinary slow, inventory use, reload and medical/interaction actions do not themselves mean loss of action capability. No landing invulnerability is included in the first proposal. Enhancement reads `Interaction.readSec/breakHit/retain` for its configured interaction (currently 3 seconds, hit interruption enabled, no retained progress), applies once per unenhanced heavy slot without budget cost or a shared stock limit. Charging reads `MatchRule.chargeRate`, writes battery into ResourceInventory within actual capacity and Resource precision, and never spawns or banks overflow. Neither facility becomes active merely because the Boss unlocked. The old BossFeature table is removed; do not create another independent source of facility values.

### HUD, input and observers

Add a match snapshot source to `ParkCombatHud`. In match mode, `Synchronize()` reads RemainingSeconds from that source; the existing 25-minute calculation remains only for a sandbox with no match binding. Do not add a second LateUpdate that competes to write the same field.

New match views show time, squad rank/score, zone warning, Boss state, teammate life states and this squad's scoring member count. Reinforcement views show retained slot progress, fixed supply, stock/space, spent and available budget, ready time and legal landing regions. Existing combat HUD continues reading existing health, weapon and consumable owners.

Use `WeaponGameInput.SetControlsEnabled(false)` for ground-control handover and existing owner-token `SetActionBlock(owner, active)` for interactions. Gate skill and consumable input providers too; blocking gun input alone is insufficient. A match-level command authorization check also covers AI and scripted callers. Returning to ground requires fresh button release before firing.

Explicitly rebind the camera target, MapCameraAnchor, replica observer, MapAudioBinding.Observer, MapWeaponPresentation.Observer and CharacterAudioListener.Target between ground and airborne modes. Airborne observation uses its own validated anchor and visibility policy, not the dead actor. Start with squad-visible/authorized observations; do not expose all enemy transforms merely because a spectator camera can see them.

At match finish, seal authority and reject new scoring, shopping, support and insertion commands. Stop new combat commands and cancel unfinished interactions. Presentation can finish brief death/projectile effects without mutating the result. Leaving disposes subscriptions, temporary world objects and pointer/action ownership before loading another session.

## First-version choices and deferred content

Current table defaults and rules, with first-delivery scope choices explicitly marked:

- 900-second match; the suggested seven-contraction schedule; Boss activation at 600 seconds.
- Immediate death; final-hit player credit; no assist, suicide, friendly-kill or environment-kill bonus.
- Tie order: occupancy person-time, Boss kills, player kills, then shared first place; no overtime.
- 25-second preparation countdown; purchases, refunds and air support stop at expiry, including while waiting for a new landing point. Proposed first version has no landing invulnerability; safe-zone/clearance/enemy-distance checks are implementation proposals.
- One supply-delivery contract and one clearance/confirmation contract first. Their kill reward and task reward are independent, each idempotent. Cargo does not occupy combat backpack cells.
- Fixed-region prototype zone progression on the current square world. Region geometry/damage values require playable tuning.

Later deliveries: complete nine-preset definitions and validation, all skill modules, remaining contracts and quiz content, richer Boss attacks, fixed defensive facilities, airborne support variants, production frontend, and new match-rule replication on the existing networking foundation. Missing content must remain visibly unavailable rather than showing selectable placeholders that silently fall back to another preset.

## Implementation order and completion gates

| Delivery | Scope | Completion gate |
| --- | --- | --- |
| 1. Match skeleton | Engine-free states/clock/ledger/roster; host readiness; snapshot HUD; match input capabilities | Scene starts one 900-second session, debug time can advance across boundaries, finish occurs once, results remain sealed; no gameplay score inferred from unattributed hits |
| 2. Death and resources | Provenance, shared resource ownership, ordered settlement, retained slot state, reinforcement and observer handover | Player/bot life can die, drop exactly once, prepare and land repeatedly; ammo/battery conservation verified; unrelated actors remain alive |
| 3. Objective loop | Four squads, attributed score, zone schedule, Boss activation/death, occupancy, heavy enhancement/charging | Full match works with Boss dead or alive at timeout; enemy squads score simultaneously; wipes do not eliminate |
| 4. Content and frontend | Initial contracts, valid presets, support, start/results UI, broader bot behavior | Playable end-to-end loop with real validated content; all disabled/deferred features documented |

For the first user-playable slice, deliveries 1-3 form the minimum. Delivery 1 by itself is only a flow harness. Existing guards can supply PvE pressure; squad bots need a participant command adapter and objective behavior rather than simply relabeling the 19 guards.

## Verification

Rule tests should run without Unity for phase transitions, deadline boundaries, score deduplication, multi-squad occupancy, wipe behavior, budget and exact transactions. Unity integration tests should exercise actual source adapters and the saved RandomLoopMap composition.

Required scenarios:

1. At 600 seconds Boss becomes active without occupancy; subsequent contractions still occur after an early Boss kill.
2. Four occupants earn exactly four times one occupant; two squads with four occupants each both earn. Replicas at edges/corners never increase counts.
3. Boss surviving until 900 ends normally. Boss death at 899.9 gives only remaining occupancy time; death at 900 does not change results.
4. Duplicate death, task and finish callbacks do not duplicate score, cargo, drops, budget or results.
5. Killing a player, ordinary guard, elite, device and Boss uses distinct categories. Deferred damage and posthumous grenade kills preserve attribution.
6. Death during reload, medical completion, grenade release, skill deployment/recall and wireless charging conserves resources under explicit ordering. Destroying a visual object cannot lose or duplicate its authoritative drop.
7. Preset changes after airborne spending cannot refund spent stock or grant fixed supply repeatedly; same-type weapons share one half-capacity allowance.
8. Heavy enhancement and all slot progress survive a change of class and reset only for a new match; upgrade does not inject ammo/battery/durability.
9. A landing point invalidated by a contraction cannot produce an invalid spawn, extra budget or duplicate life. Timeout during flight produces results only.
10. Ground/air/ground handover across map seams restores camera, listener, vision, pointer and commands without one-frame accidental gunfire.
11. Returning to frontend/restarting leaves no prior-session score listeners, devices, action locks or actor references. Training scene controls still work in training mode.
12. At least four squads of four slots complete a local simulation; frame time, population, projectiles and replica counts are measured before claiming 16-24-player performance readiness.
13. Preparation expiry with an invalid landing point preserves stock and selection but rejects purchases, refunds and support; a new valid point starts insertion without a second budget. Validate score references, enhancement timing, battery precision and ordered growth-stage IDs against the consolidated workbooks.

When implementing runtime/scene changes, use the isolated workflow in [asset maintenance](../standards/asset-maintenance.md), run architecture verification and tests, and the full Kocp suite required by [system boundaries](../standards/system-boundaries.md). Run scene/build-preservation checks when builders or scene inventory change. Existing TODO pose regressions must be reported separately from new failures; do not claim a clean suite from this design review.

For this proposal-only delivery, verification is limited to source inspection, document consistency, local reference checks and reviewing the document diff. No runtime behavior has been changed or tested.
