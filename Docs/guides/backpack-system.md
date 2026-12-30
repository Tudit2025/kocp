# Unified backpack

## Purpose and entry points

The backpack implements planning document 11 and the resource portions of documents 04, 12 and 13. `ResourceBag` in Operations is the only carried-stock and grid owner. `BackpackController` composes it with weapons, consumables, skills and death settlement. The maintained consumable player input installs this composition in local gameplay; `NetworkActor` installs it before player replication. No scene or prefab rewrite is required.

In RandomLoopMap, ParkPrototype03 and CharacterDemo, press **B** to open or close the bag at the cursor. Drag stacks to move or merge them. Invalid placement leaves the original stack intact. Click a consumable to prepare it and close the bag; right-click a stack to enter a discard quantity. **V** picks up nearby resources and existing authored consumable supplies. Ground labels display item and remaining quantity. Closing preserves the pointer position, and the match clock continues.

## Rules and ownership

- `CharacterBase.bagColumns/bagRows` determines capacity. `Resource` defines rectangular footprints, stack limits, optional carry caps and quantity precision. The current bag is 6 by 5. Rotation is not specified by the planning document and is not offered.
- `ItemKey` distinguishes ammunition/battery resources from individual throwables and medical items. Resource rows describing item sizes are not item identities. `ConsumableItems` explicitly maps the existing asset IDs to planning IDs.
- `ConsumableInventory` is a typed view over the bag, with no separate grid or quantity ledger. HUD and quick selection read that same view; successful release/completion retains the existing payment transaction.
- Bound `WeaponState` instances read reserve ammunition from the bag. `WeaponReloadSession` remains the only reload commit owner; magazines remain weapon state and consume shared reserve at insertion. `BackpackController.AmmoId` explicitly maps maintained weapon families to the resource types. Unknown bullet weapons require an explicit mapping. Heavy weapon variants share resource 5.
- Bound `SkillSession` instances use resource 6. Costs preserve sub-cent accumulation; only successful effects incur payment. Recall credits the bag and spawns overflow. `Charge` accumulates fractional input, pauses at capacity and discards overflow without spawning items. A future zone facility must call it only for eligible players.
- Standalone weapon/skill simulations retain their isolated reserve/battery path for tests and authoring without a backpack. Once bound, those fields no longer own live stock or accept replicated reserve/battery writes.

Current sandbox starting reserves are admitted once from equipped slot definitions, capped by the bag rules, and the skill's starting battery is admitted once. Catalog magazine states remain available for training weapon selection; only equipped slots contribute loaded rounds to death drops, and all magazine states are cleared after settlement. Consumables remain supplied by the existing scene pickups and explicit training refill. This initialization does not implement reinforcement purchasing or invent a new match loadout policy.

## Transfers and death

`ResourceBag` checks whole grants atomically and supports partial pickup. `ResourcePickup` retains unaccepted quantities and uses nearest-image distance in the actor's periodic world. Drop commits only after successful world creation. Stable stack identities survive unrelated inventory changes, so continuous battery spending does not invalidate a drag. Removed identities are never reused within the bag lifetime.

Death cancels prepared actions, recalls the device, cancels reload and drops the bag plus loaded rounds in equipped slots. Recall overflow is also dropped. Quantities are grouped by item identity, and world drops are created before carried stock is removed. The controller suppresses the old consumable-only death drain and guards duplicate settlement. It raises `DeathSettled` after completion; a match composition can acknowledge `CompleteDeathSettlement` from that event. A death inside a resource transaction is deferred until the transaction completes. Weapons, armor, skill bodies and progression are never inventory items.

Task cargo and beacons belong to the task world and must be settled by their owner; they are intentionally not represented as backpack stacks. The task world, reinforcement UI, supply-cache interaction and Boss charging zone remain separate integrations. They can use `AddWhole`, partial `Add`, `Charge` and `ResourcePickup.Create` without introducing another inventory.

## Multiplayer

Protocol 2 adds backpack actions, private bag snapshots and resource world snapshots. The existing connection/life/sequence gate validates ownership before the server checks life capabilities, item identity, placement, amount and distance. Clients request moves, drops and pickups; they never commit these transfers locally. World stock is public; full bag contents, reserve ammunition and available battery are owner-only. Item quantities use invariant decimal strings on the wire. Applying a snapshot validates every stack before replacement and invokes no effects or payments.

Refresh the networking content manifest after code changes using **KOCP > Networking > Refresh content manifest** or the existing production builder. Both peers must use the same version.

## Verification

Follow [asset maintenance](../standards/asset-maintenance.md) for isolated validation:

```powershell
python Tools/Architecture/verify_boundaries.py
python Tools/Architecture/test_boundaries.py
python Tools/Networking/verify_policy.py
powershell -ExecutionPolicy Bypass -File Tools/Operations/check.ps1
powershell -ExecutionPolicy Bypass -File Tools/Architecture/test.ps1 -Stage Temp/BackpackValidation
```

`Kocp.Inventory.Tests` covers capacity, merging, stale handles, quantity precision, failed transactions, reload payment, skill refund overflow, charging, competing pickups, death, private wire snapshots and the default gameplay B-key overlay. With a rendering editor (without `-batchmode`), the scene test writes a disposable screenshot under the isolated stage's `output/Inventory`; batch execution can validate input without producing that screenshot. Full shared-runtime regressions remain required; a focused pass does not certify unrelated existing failures.
