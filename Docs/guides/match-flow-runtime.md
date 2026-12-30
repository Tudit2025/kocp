# Match flow runtime

## Purpose and entry points

The flow system owns application transitions, the authoritative match clock, match phases, the participant roster/life transitions, and the score ledger. Combat, world geometry, resources, equipment, spawning and transport remain separate owners. It implements the control layer of [the flow proposal](../design/game-flow-proposal.md), not the complete Boss/zone/resource game.

Open **Tools > KOCP > Match Flow > Flow Simulation** to exercise the current exported rules with a complete synthetic four-squad roster. The window explicitly simulates authority facts; it does not spawn bots, apply damage, supply items or certify a playable 16-player match.

For scene composition, add `MatchFlowHost`, assign `Assets/Game/MatchFlow/Rules.json`, and explicitly supply participant bindings and observers. `CombatFlowParticipant` binds one authoritative player actor; `MatchFlowPanel` supplies a minimal frontend/results display; `ParkMatchHudBinding` feeds the existing park HUD's clock port. Set `BeginOnStart` or call `BeginConfigured`. A complete ready roster is required by the selected rules; one player plus ordinary PvE guards is not a valid four-squad roster. Production scenes are not silently rewritten or automatically opted into incomplete match gameplay.

The host's loading phase waits for explicit bindings in the composed scene. It does not load a scene, choose a network mode, or reset the environment on restart. A frontend/scene loader can drive `GameFlowController` with operation tickets and supply an `IMatchScope`; it must construct a fresh scene/world for a new match. Scene switching remains a caller responsibility rather than an implicit call to a sandbox reset.

## Dependencies and ownership

| Assembly | Responsibility | Dependencies |
| --- | --- | --- |
| `Kocp.MatchFlow` | Immutable rules/snapshots, application controller, session orchestration, private roster and score ledger | .NET only; `noEngineReferences=true` |
| `Kocp.MatchFlow.Unity` | Rule JSON adapter, explicit scene readiness/clock host, frontend/results panel | Core and Unity |
| `Kocp.MatchFlow.Integration` | Combat life notification and player command capability binding | Core, Unity host, Combat, PlayerControl |
| `Kocp.MatchFlow.Scenes` | Park HUD clock composition | Core, Unity host, SceneReview |
| `Kocp.MatchFlow.Editor` | Explicit rule simulation window | Core, Unity host, editor |

`MatchSession` is the sole public mutation facade. Its roster and score ledger are internal owners, not writable UI models. `GameFlowController` owns one `IMatchScope`; application state never owns another match clock. Scene scope disposal invalidates commands before unsubscribing bindings. Rejected late loading completions dispose their own scope; they cannot replace the current session.

Observers consume copied immutable snapshots and drained ordered notifications. Exceptions in presentation are isolated from authoritative mutations. Notifications are not a durable network log; a transport must distribute current snapshots and use its own reliable protocol. Do not call gameplay effects again when displaying a replicated snapshot.

## Rule export

Current sources are the consolidated workbooks under `Docs/数据表`. Export the selected mode:

```powershell
python Tools/MatchFlow/export_rules.py
python Tools/MatchFlow/export_rules.py --check
```

The exporter reads `MatchRule`, `RingPlan` and `ScoreEvent` from `01_对局与任务_数据表.xlsx`. Boss and occupancy points resolve through `bossScoreId/holdScoreId`; ordinary kill categories use the design's stable ScoreEvent IDs. Decimal values are exported as invariant strings and converted to `decimal`, avoiding binary-float score drift. Formula cells without cached values fail rather than becoming zero.

`MatchRuleDocument.CreateRules` constructs an immutable, validated copy. No fallback production values are embedded in the runtime. Validation covers roster bounds, finite bounded numeric ranges, positive duration, ascending unique ring orders, equal intervals and exactly one Boss unlock before the deadline. The current shared RingPlan has no per-mode foreign key; multiple different mode schedules require a table schema change first.

## Time, events and scoring

`AdvanceTo` takes absolute elapsed milliseconds and rejects backwards time. The Unity host derives it from unscaled monotonic time, so inventory/UI/timeScale changes do not pause the match. Scene adapters call `SynchronizeTime` before submitting authoritative facts; headless callers explicitly advance the same session first. Position membership supplied by a geometry adapter remains effective until its next update. Choose and document the geometry sampling cadence; the control layer does not infer physical crossing times.

Large advances split at every ring, preparation deadline and the match deadline. Occupancy integrates the preceding interval before boundary state changes. Boss unlock and Boss death are distinct. Score accrual ends at `[0, duration)`; facts at/after the deadline are rejected and results remain immutable. Decimal scores are ranked before display rounding; ties compare occupancy person-time, Boss kills, player kills and then share rank. Stable squad ID sorts equivalent display rows without breaking their tie.

The authority-only fact API supports player death, ordinary/elite enemy death, Boss defeat and frozen task rewards. Deaths are idempotent per participant life; enemy and task facts use stable instance IDs; the Boss transition can commit only once. These methods are not client RPCs. A server adapter must derive participant identity and rewards from authoritative combat/task owners, never forward client-selected score amounts or killer IDs.

`FlowEvent.Sequence` orders notifications within a session. `DrainEvents` is single-consumer: the host drains once and fans out the batch to observers. Other integrations must consume through that fan-out or read snapshots rather than draining a competing queue.

## Participant lifecycle and extension contracts

`Ready -> Grounded -> DeathSettlement -> AirbornePreparation -> AwaitingLandingPoint -> Insertion -> Grounded` uses a durable `LifeKey` containing match ID, participant ID and generation. A reserved insertion increments generation; cancelled insertion retries reserve another generation, invalidating prior asynchronous spawn completions. All states can end with the match; disconnect revokes commands without erasing squad scores.

Death starts the preparation deadline immediately and snapshots the integer compensation budget from actual scores. `CompleteDeathSettlement` is an acknowledgement from the death/resource owner after its transaction has committed. The flow does not duplicate inventory, recall a device, refund battery or drop items. A slow settlement does not restart the countdown. At preparation expiry, purchase/configuration and support capabilities end even if no landing point is valid. Only landing selection remains. `BeginInsertion` follows validation by the landing owner; `ConfirmLanded` follows successful actor/equipment/map/camera setup.

The existing Combat `TargetHit` does not carry durable killer provenance. `CombatFlowParticipant` therefore reports an unattributed death and never guesses a killer. Its default binding stops at `DeathSettlement` until a real settlement coordinator acknowledges it; it does not disguise a sandbox reset as reinforcement. When adding provenance, migrate this death adapter to the attributed fact route rather than adding a second independent death listener that awards score separately.

`BindInsertionActor` explicitly switches the combat/input references to a successfully prepared new life before `ConfirmLanded`. Keep the binding on a composition object whose lifetime spans actor replacement. Disabling a binding disconnects its participant but keeps the command restriction until its scope is released.

## Input and presentation integration

`IPlayerCommandPolicy` is a neutral capability contract in PlayerControl. Policies compose by intersection. `ControlsEnabled` retains the serialized/local input switch; `ControlsAvailable` combines it with lifecycle permission. Server-authoritative commands check `GroundCommandsAllowed` independently of local keyboard ownership. Releasing one policy cannot override another policy or a disabled local input source.

The local command sink and network actor action/drive paths check these permissions. Skill and consumable input read effective availability. Training refill/reset, park teleport/reset and the network sandbox Respawn action are refused while a match policy is installed. An adapter releases its own policy on scope disposal and suppresses held-fire carryover. Direct internal combat calls are still authority APIs, not a substitute for validated player commands.

`ParkCombatHud` remains the only writer of its displayed timer. Its optional `RemainingSecondsSource` is assigned by the scene observer and removed only by that owner; standalone sandbox timing remains available when no match is bound. The match panel uses frozen result rankings. It is a basic integration view, not the final visual design.

## Verification and current scope

```powershell
python Tools/Architecture/verify_boundaries.py
python Tools/Architecture/test_boundaries.py
python Tools/Networking/verify_policy.py
powershell -ExecutionPolicy Bypass -File Tools/Architecture/test.ps1 -Stage Temp/MatchFlowValidation
```

Focused tests use `-TestFilter Kocp.MatchFlow.Tests`; shared-runtime changes require the full `Kocp.` suite. Tests cover complete roster readiness, stale loading callbacks, scope disposal, ring ordering, time partition invariance, simultaneous squad occupancy, late Boss death, idempotent rewards, score ties, fixed compensation, slow settlement, expired support, failed insertion, generation checks, capability composition, combat adaptation and Unity host readiness/results.

Validation on 2026-12-29, Unity 6000.3.29f1, isolated in `Temp/MatchFlowValidation`:

- Architecture checks passed for 90 assemblies; all 19 boundary-policy tests, the network policy check and workbook export consistency check passed.
- Full-suite checkpoint: 1,017 tests, 1,004 passed, 13 failed (`Logs/Architecture/Results-20261229-121928.xml`). Twelve failure names exactly match `Results-20261228-004654.xml`: five weapon pose/pointer cases and seven map cases, recorded in [network validation](../reports/network-validation.md). The additional host test incorrectly invoked Unity lifecycle methods from EditMode; the fixture was corrected to exercise real PlayMode callbacks.
- Final-source focused regression: all 57 tests passed, comprising 28 MatchFlow tests and 29 Networking tests (`Logs/Architecture/Results-20261229-123819.xml`). This includes the corrected host fixture, disabling/re-enabling a participant binding, and discarding server input while lifecycle capabilities are revoked. Use `-TestFilter 'Kocp.MatchFlow.Tests;Kocp.Networking.Tests'` to repeat this check. The complete suite was not rerun after the final capability refinements and fixture corrections; the focused result does not certify the existing weapon/map failures as fixed.

Not supplied by this control-layer implementation: safe-zone geometry and damage, actual Boss AI/spawning, task gameplay, unified resource settlement/shopping, reinforcement flight/camera, preset/progression inventory, frontend scene loading, and new match-state RPC serialization. Existing networking continues to synchronize its existing gameplay; command-policy checks alone are not evidence that full match state is networked. These modules connect through the contracts above instead of becoming special cases inside the flow core. Follow [system boundaries](../standards/system-boundaries.md) and [asset maintenance](../standards/asset-maintenance.md) for integration and isolated validation.
