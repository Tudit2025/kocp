Secondary and heavy weapon production
=====================================

Secondary IDs: glock18, m9a3, sw686.
Heavy IDs: m72, nlaw, chinalake, m32a1, r10, repeater.
The original 12 catalog entries retain their ordering. Repeater is an original
R10/TriStrike-inspired composite. Game dimensions are artistic envelopes.

Art: Assets/Art/Weapons/{Meshes,Prefabs,Profiles}.
Definitions: Assets/Game/Weapons/Definitions.
Runtime icons: Assets/Resources/CombatHud/Weapons, white RGBA 512 x 256.
Audio: Assets/Audio/Weapons/Slot23; retain SourceManifest and license.
Source pictures/catalog: Tools/Weapons/Slot23References.

Use WeaponLoadout for slot indices and WeaponSystem for ammunition.
WeaponBackCarry shows primary/heavy selections in a fixed chest frame and
hides the held selection. It owns no bones, health or ammunition.
Cylinder/Launcher/Crossbow actions use the existing reload transaction.
M72/NLAW reloads abstract a replacement launcher unit. Crossbows use immediate
AA impact/payloads; rockets/grenades use Projectiles. Special ammunition is
defined in the maintained projectile catalog, not in old review pages.

Production:
python Tools/WeaponAudio/prepare_slot23.py
powershell -File Tools/Weapons/build-slot23.ps1 -CopyBack

Slot23WeaponBuilder changes this batch and appends gameplay definitions;
existing action tuning and the original batch remain protected.
Optional fresh review: Slot23ReviewCapture.Run in isolated Unity, followed by
python Tools/Weapons/Slot23/build_review.py. KOCP_SLOT23_REVIEW selects capture
output. Remove completed review HTML, images and audition mixes afterward.

Canonical contracts: Docs/standards/weapon-asset-production-standard.md,
Docs/standards/weapon-animation-standard.md, Docs/standards/weapon-game-integration-standard.md.
