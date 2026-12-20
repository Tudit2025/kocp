Character AI integration
========================

ParkPrototype03 contains three patrol enemies using existing character,
weapon, appearance, health and ragdoll components. AI patrols, hears shots,
recognizes targets, fires/reloads, seeks cover under threat and searches last
known positions. It does not create another character or weapon state.

Attach CharacterAiAdapter and set Faction, then add AiBrain with navigation/
perception and optional PatrolPoints/AiCoverPoint. A player can use the adapter
without AiBrain to supply identity/faction/sound while retaining input.
The scene needs navigation baked for the actor's current capsule dimensions.
The Attach AI to Existing Character menu composes these existing components.

Runtime depends on Vision/Spatial and IAiActor. Characters adapts concrete
movement/weapons; ParkDemo owns scene reset/help. AI obtains hit/eye positions
from existing target data, not hard-coded skeleton names. Command takeover
suspends ICharacterCommandSource components for the same Motor and restores
their prior enabled states, including repeated takeover/release. It must not
depend on player keyboard types. Shared definitions stay read-only.

Perception and fire permission
------------------------------
The shared view has a 120-degree forward fan and short rear arc, eye height
1.6 m, base maximum distance 15 m and rear distance 2 m. Park settings follow
player vision while each AI retains ViewDistanceRatio (default .9). Effective
distances are bounded by the shared maximum; zero ratio disables visual
perception. Hearing has an independent radius. Origin-inside-obstacle and
wall occlusion still apply to rear vision. AI samples candidate visibility;
the player display uses dense angular sampling.

Recognition/memory never authorizes blind fire. Losing visibility revokes fire
immediately. Current perception, aim alignment, faction, weapon restrictions
and final authorization all apply; an already-fired bullet follows the weapon
world's ray/occlusion rules rather than another AI damage implementation.

Reaction tuning
---------------
First sight .6 s; reacquisition .45; target switch .55; hearing .45; cover threat
.35. Each event samples variation ±.15 once. Visual recognition can add up to
.3 s for peripheral angle and .4 s for suppression. Recognition memory is 4 s.
Pending recognition cannot track a new target or fire. Continuous visibility
does not restart its timer; unrecognized brief exposure does not accumulate.
Repeated sounds merge without pushing the initial deadline. Threat relief
cancels pending cover response. Disable/death/reset clears processed memory
and pending reactions. ReactionSeed is independent of aim/shooting randomness.

Aim and shooting tuning
-----------------------
Defaults: observation delay .18 s, sample interval .08, smoothing .20, turn
limit 120 degrees/s. Bias is .07 m plus 1.15 degrees, smoothly varying every
.75 s; .9 s observation stabilizes but does not eliminate error. Prediction
uses delayed visible history, capped at .3 s/.9 m, never hidden live motion.
Chest/head switch settles for .3 s, head aim adds .35 s. Weapons still apply
their own movement, suppression, dispersion and recoil.

Default bursts last .45 s with 1.25 s pause; semi/burst requests use the adapter
interval .24 s. Shooting.Mode supports Mixed/UnaimedOnly/PreferAimed. Mixed
starts with one unaimed burst, then chooses unaimed with .65 probability per
burst. This is a strategy frequency, not a hit chance. Aim preparation is 1 s;
within 5 m, while moving or below .75 suppression multiplier, prefer unaimed.
Horizontal velocity over .05 m/s counts as moving. Restrictions can downgrade
a burst immediately without extending it or upgrading midway. Clear burst
preparation on target/zone switch, lost sight, reload, death or disable.
AimSeed/ShootingSeed allow reproducible independent streams; zero uses local
instance seeds. F9 exposes reaction and burst states, F8 resets the encounter.

Production and limits
---------------------
Tools/AI/build-and-test.ps1 builds/tests in isolation; -SkipBuild -TestFilter
selects current regressions. The incremental park AI menu changes its encounter
and navigation data. Test reaction timing, delayed tracking, no blind fire,
burst strategies and actual scene movement/combat. Footstep hearing, grass
concealment, team flanking, custom NavMeshLink actions and active ammunition
resupply are not provided. No-ammunition actors retreat.
