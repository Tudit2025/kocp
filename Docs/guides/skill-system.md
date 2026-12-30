# Skill prototype runtime

## Purpose and entry point

Open `Assets/Game/Skills/SkillTraining.unity` and enter Play mode. The training
scene is generated from CharacterDemo without changing that source scene or the
production park. It reuses the existing player, weapon owner, movement, health,
camera and practice targets. The blue capsule is an injured ally for healing.

Keys 4–9 select shield, hammer, station, turret, drone and hive. Tap J to prepare;
left/right click choose the primary/secondary use. Tap J again to cancel a
preparation or command an active device. Hold J for one second to recall.
F11 supplies training battery; F10 injures the blue ally again. Mouse release is
required after preparation, so the click that captures the pointer cannot use a
skill. WASD and ordinary gun controls remain those of CharacterDemo.

## State ownership

`Kocp.Skills` is engine-free. `SkillSession` owns preparation, active/cooling
states, battery, deposit and commit/refund accounting. Explicit commands and
Advance drive it; it has no keyboard, meshes, targets or scene dependencies.

`Kocp.Skills.Characters` holds immutable SkillDefinition assets and a SkillActor
world adapter. Definitions combine delivery modes with an effect type and costs.
The actor resolves placement, team/range/occlusion, follows or mounts devices,
and calls existing DamageableTarget damage/healing. Combat remains the only
health/durability owner. No mutable skill state lives on a shared definition.

`Kocp.Skills.Samples` maps player input to the same commands available to other
callers and displays training status. `WeaponGameInput.SetActionBlock` maintains
independent owner tokens in addition to the existing consumable action flag.
Ending one action cannot clear another owner's lock. Deployment consumes mouse
input for its entire activation frame; firing requires releasing it first.

## Implemented baseline

| Skill | Primary / secondary | Base effect |
| --- | --- | --- |
| Shield | Attached / ground | Physical blocker with independent durability; attached mode selects the sidearm and recalls on switching away |
| Hammer | Aimed nearby point / forward foot point | Short-range area damage, per-use battery and two-second recovery |
| Station | Manual service / ground | Heal an aimed injured ally or automatically heal nearby injured allies |
| Turret | Shoulder / ground | Automatic direct damage against visible enemies, with optional priority target |
| Drone | Follow / station point | Bounded-speed movement and automatic visible-enemy attack; J changes the ally or station point |
| Hive | Mounted / ground | Automatic short-range enemy attack |

Deployments validate range, ground, clearance and line of sight before committing
the deposit. Idle automatic devices do not spend effect battery. Healing spends
proportionally to actual missing health. When valid work cannot be paid, the
device recalls; a shield remains protective without effect battery. Recall
returns deposit times the current durability fraction exactly once and starts
two seconds of cooldown. Death/disable removes owned devices. Destroyed devices
refund zero. Preparation cancellation is free.

## Deliberate prototype limits

This remains one base effect per skill, without the full module roster. In composed
gameplay, [the backpack](backpack-system.md) now owns battery stacks, recall overflow
and death pickups; networking synchronizes the existing skill and private bag.
Standalone SkillSession tests retain isolated battery accounting. Effects
and attached positions are provisional. The hammer uses a nearby point, not a
queued unit-lock swing. Deployment is immediate placement, not an animated throw.
Automatic attacks use validated direct damage and brief line feedback rather
than the final weapon/projectile simulation. Hive does not yet implement arrows,
bleeding, decoys or interception; drone does not implement bombing, stealth,
repair or scouting. Hand visuals do not yet use calibrated character IK.

The current Combat adapter requires four hit centers; devices use four vertical
samples, multiplier one and one shared durability pool. The eventual single-zone
device contract remains separate work. Drone movement stops at an obstruction;
navigation around it is not implemented. Art meshes retain their original
individual renderers and need optimization before large-scale use.

## Build and verification

Run `powershell -ExecutionPolicy Bypass -File Tools/Skills/build-runtime.ps1 -CopyBack`.
The isolated `Temp/SkillRuntimeBuild` stage compiles the complete project, creates
six definitions and the training scene, and runs skill tests plus weapon pointer
regressions. It then enters Play mode, activates all six skills and captures fresh
runtime views under `output/Skills/Runtime`. Source hashes prevent copying over
concurrent edits. Only generated
Skills game assets and missing new metadata are copied back. Existing definition
tuning is preserved. Fresh logs and NUnit results are in `Logs/Skills/Runtime`.

The art recipes and their independent preview remain documented in
`Tools/Skills/README.md`. Regenerating runtime content does not regenerate art.
