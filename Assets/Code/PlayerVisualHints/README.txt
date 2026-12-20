Player visual hints
===================

PlayerVisualHintSystem reads one IPlayerVisualStateSource snapshot per tick
(LateUpdate order 1200, after firing) and sends it to registered
IPlayerVisualHint views. Runtime depends only on Unity. Weapons, Combat,
Throwables, Projectiles and Vision are explicit adapters. Views never write
ammunition, health, perception or input state.

Bind(source), Register(hint), Unregister(hint) and Bind(null) manage ownership.
Rebinding clears old state immediately; invalid targets/disable hide views.
For external scheduling, disable AutomaticUpdate and call Tick once. Optional
snapshots must retain other fields when adapters wrap an existing source.

Crosshair and obstruction
-------------------------
PlayerCrosshairHint draws four outlined arms and a ring. WeaponPlayerVisualSource
projects the current spread cone onto a plane through the aim point perpendicular
to the central shot. RadiusPixels measures the farthest projected rim from the dot,
including the shotgun fan. Camera zoom, aim distance and viewport size all affect
the ring. Obstacles at other depths may intercept the shot elsewhere.

Crosshair color changes white to red as the half-angle grows. The centre independently
shows enemy red/friendly green/other white from the nearest eligible living
target and valid affiliation. Ignore self/triggers; walls and TargetVisibility
prevent hidden-target information leaks. Sprint, reload and launchers use DotOnly. Holster,
death, throwing, UI/input restrictions or invalid camera state hides the view.
WeaponPlayerVisualSource reads current state, including rotation loss/bloom/
suppression, without editing it. Cursor recoil changes the input reticle;
precision recovery does not automatically recenter the cursor.

PlayerAimObstructionHint draws only the red dashed segment from first nominal
environment obstruction to the resolved aim point. It uses the weapon world's
filters, clips to camera/viewport and allows a 2 cm endpoint tolerance. It
does not draw the clear muzzle segment or perform damage/dispersion sampling.
It clears whenever the corresponding aimed/firing view is inactive.

Health, selection and HUD
-------------------------
PlayerSelectionRingHint follows feet with a world offset and reuses a separate
marker object. Never assign the state-source/system host as that marker.
PlayerHealthHint reads health, shared armor, temporary armor and deferred debt;
it may draw automatically or through an existing layout. Zero health is valid
display data. EnemyMarkerHint draws a red downward triangle above each eligible
visible living enemy's animated head, without a health bar. It respects
affiliation/space/vision independently of debug help overlays.
PlayerCombatHud displays supplied slot/weapon/ammo state;
it does not invent skill, economy or objective data.

Vision
------
ScreenSpaceVisionHint uses a 120-degree forward fan with tangent sides and a
2 m rear arc, maximum distance 15 m and eye height 1.6 m. Rear range is bounded
by forward distance; zero rear restores a forward-only fan. Eye rays remain
subject to walls. The model accepts IPlayerVisionOcclusion; default queries
ignore self/triggers, grow buffers and reject an eye inside an obstacle.

Default RayCount is 1025 over 360 degrees, configurable 65–4097. Adjacent angles
use conservative occlusion distances. A noninteractive overlay RawImage draws
fixed-screen hatching (16-pixel spacing, 1-pixel line, default 16% opacity) with
transparent gaps; it neither changes world materials nor consumes clicks.
Projection uses the feet plane while occlusion uses eye height.

CombatVisionPresentation hides all renderers of wholly unseen characters but
keeps AI/physics/damage active. Partly visible actors retain their material;
PlayerVisionRendererFeature highlights camera-occluded portions dark red or
friendly green. Fully hidden actors do not render a reveal pass. The feature
also reconstructs surface positions from depth for distance fog, beginning
outside 15 m and fading by the configured range (default 25 m), before HUD.
It targets the bound camera and restores render state on unbind/disable.

Camera orbit/distance belongs to scene/input composition, not the hint model.
Current camera arms clamp to 10–15 m; Q/E orbit and the wheel changes distance.
Use current scene help for context-specific controls. Resources are reused
while hidden and released on disable/destroy.

Throw prediction and projectile views
------------------------------------
ThrowPreviewModel is the only predictor; PlayerThrowPreviewHint is the only
curve/contact renderer. Trajectory depends on snapshots/Spatial, not Throwables.
Use the validated launch snapshot: origin, velocity, gravity, sphere radius,
release-check origin, masks and fuse limit. Semi-implicit fixed-step prediction
matches the zero-damping Rigidbody convention and stops at the first sphere
collision using SphereCollisionQuery. Invalid/blocked release hides prediction.
No contact before fuse/MaxSteps means no invented landing ring. It does not
predict future hand motion, moving obstacles, bounces or final resting point.

ThrowablePlayerVisualSource reads IThrowableAimSource/IThrowableLaunchSource;
only spawners lacking the optional launch port use fallback values. Hide when
busy, empty, cooling down, unfocused or over HUD. Shared line material is not
destroyed with the view. Projectile HUD reads real instance/area active state
and type, not visual particle-pool occupancy. Warnings are fixed-size outline
boxes using each profile's type color; no labels, icons, timers or radius rings.

Validation
----------
Tools/PlayerVisualHints/test.ps1 stages tests. Cover snapshot consistency,
registration/rebinding/disable, invalid input, health lifecycle, affiliation,
occlusion, camera projection, shader readback, prediction radius/thin walls,
buffer growth, release obstruction, space reuse and view resource cleanup.
Captures are fresh evidence and can be removed after review.
