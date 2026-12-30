# Procedural throwing

ThrowMotionModel owns the throw clock and trajectories. ProceduralAnimationController combines throwing with locomotion, kneeling, look and weapon poses. TransformPoseWriter remains the sole animation writer. ProceduralAnimator emits ThrowReleased after IK; ProceduralThrowAdapter forwards it to ThrowableLauncher/ThrowSession for spawning and inventory commit.

## Timing and ownership

Default phases are windup 0.24 s, swing 0.18 s, follow-through 0.16 s and recovery 0.30 s, with release near 0.42 s. Tune `AnimationProfile.Settings.Throwing`. Both hands are supported; paths scale with measured limb lengths. A frame crossing release first writes the release pose and consumes its one event before advancing follow-through.

Legs retain the existing gait/kneeling owner. When carrying a weapon, the other hand keeps its grip while the weapon lowers with the action. No second coroutine, movement implementation or bone writer is needed.

## Integration

Add ProceduralThrowAdapter, bind Animation/Launcher/Hand and optionally a collision-free HeldVisual. Input/AI calls `TryThrow(worldDirection)` once on the command edge. The adapter alone calls TryThrowFrom at release using the actual post-IK palm position and inherited actor velocity. For animation-only integration, call `BeginThrow(new ThrowRequest(direction, hand))` and select one ThrowReleased consumer.

Spawn success commits inventory/cooldown and starts the projectile fuse. Failed or blocked release keeps inventory. Holding/releasing the button does not submit a second throw. CancelThrow recovers smoothly; CancelThrow(true) cancels immediately for disable/reset/ragdoll. Cancellation before release spawns nothing; cancellation after release does not retract the projectile.

Interaction/reload ownership rejects new throws. Active throwing blocks fire, reload, equip and holster conflicts. IUpperBodyActionGate supplies optional external permission without a reverse dependency from animation to gameplay.

## Validation

CharacterDemo F4 enters throwing training. Test both hands, variable frame steps, unique release, pre/post-release cancellation, true limb reach, inherited velocity, inventory commit, weapon arbitration and disable/pool reuse. The trajectory display belongs only to PlayerVisualHints and predicts first collision, not the animated release's future endpoint or final bounce position.

Use `Tools/Throwables/build-and-test.ps1` for the isolated module workflow. Fresh visual capture uses `Kocp.Throwables.Editor.ThrowAnimationReview.ExportBatch` and `Tools/TacticalAnimation/render_throw_animation.py`; remove rendered media after review.
