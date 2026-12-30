Procedural character animation
==============================

Current reusable prefab: Assets/Game/ProceduralAnimation/Prefabs/Prototype03_Tactical.prefab.
Settings: Assets/Game/ProceduralAnimation/Profiles/TacticalProfile.asset.
Use CharacterDemo/AppearanceWardrobe/ParkPrototype03 or an unsaved tool scene
to inspect animation. Runtime does not depend on Samples, Input System or
Animation Rigging and does not move the character root.

Integration and ownership
-------------------------
Supply measured velocity, Grounded, Crouch, Sprint, Aim, Weapon and AimPoint
through AnimationInput via SetInput or IAnimationStateSource. Use actual motion
so a blocked actor does not walk in place. Optional LookPoint/LookWeight adds
independent gaze. SuggestedTurnDegrees informs the external root controller.
IGroundProbe provides support queries; HumanoidRigBinding captures semantic
bones/rest pose and measures limb lengths. Current movement is CharacterMotion,
not a duplicate Samples motor.

ProceduralAnimationController computes CharacterPose; TransformPoseWriter
restores reference pose and writes all IK/bones once. The order is motion
context, action/gait, breathing/look intent, body/reach, kneeling/feet, hit and
weapon body preparation, head compensation, arms, weapon targets, interaction
overrides and final output. IWeaponPoseModifier takes external weapon ownership;
PrepareBody precedes head/arm solving and ModifyPose supplies targets. Core
models do not directly write transforms. Weapons may animate their own parts.

Gait and body contracts
-----------------------
One gait phase drives support/swing/flight and contact notifications. GaitPlanner
and LegReach use measured thigh/shin lengths, knee-bend reserve, planted turn
limits and bounded landing retargeting. Support-foot release must not restart
global phase. Airborne endpoints follow root translation; preserve planted
toe contact during push-off when the rig supports it. Planted describes ankle
locking; LeftSupport/RightSupport also include toe support. FootPlanted occurs
once at swing completion after bone output.

RunCycle uses periodic/Hermite curves fitted from Docs/Rifle Run.fbx. Keep that
FBX as an authoring reference; runtime does not load its clip. Walking/crouch
gait and running have separate speed/lean/drop/lift settings. RunLean is an
absolute pose baseline, not added again to StandingLean. Reach constraints
remain authoritative over decorative stride amplitude. Visual flight does
not change motor gravity/Grounded.

KneelingPoseModel enters a right-knee-down/left-foot-supported rest by default,
probing knee/front/rear contacts. It hands current feet back to gait when
moving/turning; unreachable contacts retain low crouch. KneeClearance measures
joint-centre clearance, not visible skin gap. Teleports/airborne state clear
old contacts. BodyPoseModel.ApplyBalance merges final-foot feedback with the
same torso spring after lower-body solving; it does not move pelvis/feet to
hide reach errors. Detail toggles preserve base gait, kneeling and recoil.

Weapon, interaction and lifecycle
--------------------------------
Anatomical right hand triggers, left supports and right shoulder contacts.
Prototype03 legacy rig names are front-view names; WeaponHandRoles.ToRigSide
maps bind geometry without renaming bones. ReadyPitch defaults to 45 degrees;
stocked torso yaw is 30 degrees, stockless zero. Running long-gun carry uses
the same shoulder pivot and gait phase, with both grip weights retained.
WeaponCarryMotionModel supplies bounded carry rotation and fades under aiming,
reload/holster/detail suppression. See Docs/standards/weapon-animation-standard.md.

Fire(RecoilImpulse) changes visual recoil only; gameplay owns shots/ammunition.
RecoilModel scales its shared weapon/shoulder response once (current visual
multiplier 1.5). InteractionRequest controls reach/hand overrides and events;
the upper-body owner arbitrates interaction, grip and free swing. Hand curl
is independent of wrist rotation and written through progressive blend shapes.

ThrowMotionModel owns throw phases and emits one post-IK release; the adapter
owns only forwarding. HumanoidRagdoll takes PhysicsOwnsPose and suspends other
writers until reset. See Docs/guides/procedural-throw-animation.md and
Docs/guides/character-ragdoll.md for their complete transaction/lifecycle contracts.

Validation and tuning
---------------------
Change the existing profile/model for the owning behavior, not a second bone
driver. Check both anatomical sides, actual limb reach, variable timesteps,
standing/walk/run/crouch transitions, terrain, teleports, interaction, weapon
switch/reload, throwing and physics handoff. Tools/TacticalAnimation contains
reusable capture/analysis tools; generated frames, GIFs, JSON pose captures
and previous XML results are disposable. Build/test in isolation and preserve
source FBX, recipes, production meshes, profiles and .meta identities.
