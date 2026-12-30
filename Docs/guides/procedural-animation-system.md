# Procedural animation and analytic IK

`TwoBoneIKSolver` computes knees, elbows and limb endpoints analytically, solving
each three-joint chain once per frame. It does not simulate joint dynamics or
depend on Animator clips. Follow [system boundaries](../standards/system-boundaries.md) and
the [project organization standard](../standards/asset-maintenance.md).

## Pose pipeline

Character state and gameplay actions enter `ProceduralAnimator`, then
`ProceduralAnimationController.Evaluate`. Evaluation smooths state, advances action
clocks and builds `MotionContext`; gait and kneeling produce support targets;
body and look models compose the pelvis, torso and gaze; arm and weapon models
produce hand targets. External weapon, throw and interaction overrides resolve
ownership before final hand-shape smoothing.

The resulting `CharacterPose` goes to `TransformPoseWriter`: restore the reference
pose, write torso and shoulders, solve legs, write toes, solve arms, then apply
wrist constraints, forearm twist, hand shapes and weapon transforms. Throw-release
and footstep events follow pose writing.

## Ownership and coordinates

| Component | Contract |
| --- | --- |
| `HumanoidRigBinding` | Semantic bones, reference pose, dimensions and palm calibration; no per-frame bone-name lookup |
| `GaitPlanner` / `LegReach` | Shared gait phase, world-space foot locks, reach and landing events; IK does not decide when to step |
| `KneelingPoseModel` | Prepare handoff before gait update, apply kneeling after body targets, return current foot positions to gait on exit |
| `BodyPoseModel` / `PoseComposer` | Compose pelvis, spine, chest and shoulders in order without applying torso rotation twice |
| `UpperBodyModel` | Blend free arms and weapon holds; skip built-in weapon targets when an external `IWeaponPoseModifier` owns them |
| `WeaponPoseDriver` | Equipment and reload targets; move the whole weapon to satisfy grips under the [weapon animation contract](../standards/weapon-animation-standard.md) |
| `ThrowMotionModel` / `InteractionModel` | Override hand targets before final IK; smooth hand shapes once after ownership is resolved |
| `TwoBoneIKSolver` | Fixed-length analytic solution, clamped reach and stable fallback for collinear hints |
| `TransformPoseWriter` | Sole procedural bone writer; wrist limits and forearm twist preserve IK endpoints |
| `HumanoidRagdoll` / `RagdollPhysicsRig` | Explicit physics takeover suspends procedural evaluation and writing |

Core dimensions use model space; hand/foot positions and hints use world space.
The character root requires positive uniform scale. `CharacterPose` is reused by
the controller and must be consumed before the next `Evaluate` call.

## Binding and evaluation

Bind the four IK chains at initialization and cache both hands' reference-pose
calibration and inverse rotations. Bindings share the lifetime of the controller's
`SkeletonMetrics`. Rebuild the controller and writer after rebinding or recapturing
the reference pose.

Each chain reads its initial root, joint and endpoint once, then rereads positions
affected by parent rotation to preserve Unity hierarchy results. Bone lengths are
measured from current world positions to support runtime scaling.
`GetPositionAndRotation` combines reads from the same bone. Wrist constraints reuse
forearm rotation; free arms reuse composed hand positions; both wrists share the
current frame's inverse rotation and response coefficient. Caches do not cross
pose-generation stages where chest or shoulder changes could invalidate targets.

Limb errors are compared as squared distances before one final square root.
`MaximumLimbError` reports world-space distance. Gait, breathing, recoil, grip
contacts, reload/throw ownership, hints and wrist/twist limits retain their existing
contracts; these optimizations do not introduce another bone correction pass.

## Verification and limitations

`PoseWriterTests` exercises 30/60/120 FPS, four solves per frame, actual knee/elbow
positions, endpoints after wrist orientation, dynamic scale, turning, error metrics
and reference-pose restoration. Existing tests cover gait, kneeling, running,
throwing, interaction and ragdoll lifecycle. Run focused regressions in isolation:

```powershell
& Tools/Architecture/test.ps1 -Stage Temp/AnimationIKValidation -TestFilter 'Kocp.ProceduralAnimation.Tests;Kocp.WeaponGameplay.Tests.TacticalWeaponRegressionTests;Kocp.Throwables.Tests.ProceduralThrowTests'
```

[Open work](../TODO) records Body05 bcar stock contact, rambo reload spacing and hka
running elbow excursion constraints. Fix authored poses or shared reach constraints;
retain acceptance thresholds. Generate fresh test and visual evidence for the
revision under review rather than relying on historical microbenchmarks or reports.
