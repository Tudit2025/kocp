# Weapon animation contract

Weapon animation consumes semantic markers, shared profiles and action events. Weapon logic owns ammunition and fire permission; the animation pipeline owns pose output.

## Coordinates and hand roles

Weapon roots use metres, identity scale, +Z forward and +Y up. Every marker has position and rotation. Grips target the wrist, with +Z toward the fingers and +Y as the palm normal; the rig adapter converts world targets to bone axes.

`WeaponHandRoles` defines anatomical right trigger hand, left support hand and right shoulder. Anatomical +X is right. Prototype03's historical Left rig slots lie on anatomical right; `ToRigSide` resolves bind-pose shoulder positions. Do not swap bones, weights or serialized names to compensate. Inspect both front and back views independently of slot names.

## Required data

| Marker/data | Purpose |
| --- | --- |
| AimFrame | Aiming reference and local +Z baseline |
| Muzzle | Shot/effect origin and direction |
| PrimaryGrip / SupportGrip | Trigger/support wrist targets; support required for two-handed weapons |
| StockContact | Shoulder placement for stocked weapons |
| MagazineSocket / MagazineGrip | Installed magazine pose, extraction and hand carry |
| LoadingPort / FeedTray | Tube/belt loading targets |
| ActionHandles / movingParts | Stage targets, axes, travel and rotation |

`WeaponAssetProfile` stores Aim/Sprint/Reload poses, hand weights, elbow hints, transitions, recoil and reload stages. No LowReady asset pose is required: `AnimationSettings.ReadyPitch` controls the default 45-degree shoulder-ready lowering. Aiming or firing intent raises the gun; sprinting, reloading and throwing use their own ownership.

Grips and StockContact are solved at original weapon scale (`MatchCharacterSize=false`). Move the whole weapon into arm reach; do not clamp wrist targets to hide an unreachable grip. The current stocked-weapon torso yaw is 30 degrees; stockless pistols use zero. Revalidate when replacing the rig or handedness.

The stock pocket sits in front of the anatomical right shoulder joint. Stocked reload tilts pivot about that same pocket; the profile's chest-relative reload offset must not move the butt across the chest. Standalone and equipped poses share the arm reach constraint. During reload this constraint follows the active weapon marker, including extraction travel and action handles; a body-space pouch target does not constrain weapon placement.

MagazineGrip is a wrist frame, not the magazine centre. The current rig's palm centre lies 65 mm along the canonical hand +Z axis. Magazine grips place that palm against the left face, with the palm normal into the magazine. Fingers point up for bottom-fed magazines and down for top-fed magazines; the repeating crossbow rolls its top magazine towards the support hand during reload. Both weapon generators use `WeaponLibraryBuilder.ConfigureMagazineGrip`; `WeaponGripCalibration.CalibrateBatch` updates only existing magazine wrist markers, preserving prefab identities.

## Pose and event order

Prepare body rotation, solve head/arms, apply the external weapon pose modifier and interaction overrides, then perform one IK/bone write. `SetWeapon` updates bindings without resetting gait. `TransformPoseWriter` remains the animation writer; ragdoll takes explicit ownership.

Accepted shots submit one RecoilImpulse to the shared RecoilModel. `VisualRecoilMultiplier` scales displacement, rotation, limits and shoulder response once. Accuracy/cursor recoil remains in weapon gameplay. `primaryHandCurl`, `supportHandCurl` and stage `handCurl` control progressive GripCurl blend shapes independently of grip transforms; smooth once after resolving ownership.

## Reload transactions

Stages declare duration, hand role, target, path, weights, weapon tilt, event time and interruptibility. Character equipment supplies AmmunitionSource and AmmunitionCarry. Preserve world pose while reparenting a magazine. `WeaponReloadSession` commits each stage event at most once, including low-frame-rate crossings.

AmmunitionSource is authored in the character's rest frame on the anatomical support side (negative X). The pose driver resolves legacy side placement and transforms this reference through the current torso pose, so crouching and leaning do not leave the pouch target in its standing position. AmmunitionCarry remains a visual parent; it does not own rounds.

Magazine reloads detach/request/insert and optionally cycle. Tube reloads repeat shell request/insertion. Belt reloads open/request/seat/close. Cylinder, Launcher and Crossbow profiles add OpenAction, CloseAction, LoadCylinder or LoadRound through the same session. Manual cycling reads CycleAction hand/target data, not a hard-coded weapon ID.

Interruptible stages stop immediately; noninterruptible commits complete once before safe recovery. Never undo committed rounds or restore ammunition on switch/disable. Visual completion does not commit ammunition. Disable releases pose ownership and restores moving-part hierarchy while preserving gameplay state.

## Back carry and acceptance

`WeaponBackCarry` renders the primary and heavy selections in the chest bind frame without writing bones. Hide the matching copy while equipped; disable all carry colliders. Weapon +Z aligns with torso +Y and weapon -Y points backward. Fixed offsets are primary `(-0.18,-0.07,-0.11)` and heavy `(0.18,-0.06,-0.11)` metres; Z locates the nearest model surface. Tilt defaults to zero and is limited to ±10 degrees. The same offsets apply to every outfit.

Verify ready, aimed, walking, running, kneeling, full/partial/empty reload, cancellation, cycling, switching and ragdoll. Wrist error must remain within 4 cm along the complete action, not only in a still image. Check shoulder side, reach, curls, material identity and ammunition conservation. See [weapon tools](../../Tools/Weapons/README.md).

`TacticalWeaponRegressionTests` checks every catalog weapon against anatomical shoulder/torso axes, including standing and crouched empty reloads and actual palm-to-magazine distance. `ShoulderReloadReview.ExportBatch` renders front, rear and side views and records complete reload traces in `output/ShoulderReload` (override with `KOCP_HAND_REVIEW_OUTPUT`). Inspect those views as well as marker errors; marker agreement alone cannot validate an incorrectly authored contact.

## Weapon switching

`WeaponSystem` owns Lowering → Raising and the single equipment handoff. Shared asset profiles
provide `lowerWeaponSeconds` (0.18 s) and `raiseWeaponSeconds` (0.24 s), clamped to 0.05–2 s.
The outgoing weapon remains selected until lowering completes. Repeated selection during an
active transition is ignored. Reload cancellation and hand recovery finish before lowering;
fire, reload and other upper-body actions remain blocked through raising. Startup equipment
is immediate. Suspend cancels pending transitions without undoing ammo or a completed handoff.

`WeaponPoseDriver` consumes the shared phase weight, releases shoulder contact, lowers the
weapon and blends wrists toward the existing free-arm targets before raising the next gun.
It uses the existing pose composition and bone writer; gait is not reset. The held mesh is
hidden at the fully lowered handoff, and back carry follows actual held visibility.

The crosshair snapshot exposes `Busy` during reload, hand recovery and switching. Its view
draws a rotating open arc around the target dot, hides the spread arms/ring while busy and
restores them when ready. Dot target colors are retained. No text is displayed; UI owns no
weapon timers or gameplay state. Death, throwing, disable and deselection retain existing
crosshair visibility rules.
