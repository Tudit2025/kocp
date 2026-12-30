# Weapon asset production standard

The current catalog contains the original 12 firearms and nine secondary/heavy prototypes. The original recipe is `Tools/Weapons/catalog.json`; supplemental recipes are in `Assets/Editor/Weapons/Slot23WeaponRecipes.cs`. Source references and their provenance remain production inputs, not surface textures.

## Art contract

Use `Assets/Art/Weapons/Prefabs/W_<id>.prefab`, `Meshes/SM_<id>.asset` and `Profiles/WP_<id>.asset`. Units are metres, root scale is one, +Z points toward the muzzle and +Y points up. Group the Visual hierarchy into meaningful components with separate moving-part pivots. Art prefabs provide geometry, simplified colliders, bindings and action data; they do not own ammunition, firing or Rigidbody simulation.

Build real volume, openings, trigger guards, muzzle walls, rails and stock frames. Major tubes use 24-sided sections and small pins 12; spend detail on silhouette and visible construction. Validate finite mesh channels, indices, nonzero area, normals, tangents, per-item budgets and original-batch adopted length tolerance of 3 mm. Equal reference image width does not mean equal physical length. Unseen surfaces reconstructed from one side view are artistic approximations.

Use existing PixelMaterials directly, principally PaintedMetal_Charcoal, PaintedMetal_Sand, Metal_Gunmetal and Polymer_Black. Follow [material density](materials-plan.md): metric UV0, 10/20 px/m albedo/normal. Do not create weapon surface materials, textures, shaders, vertex recoloring or property-block overrides. Model relief and lighting detail geometrically.

## Bindings and actions

Follow [weapon animation](weapon-animation-standard.md). Keep AimFrame separate from Muzzle. Grips are wrist targets with rotation. Moving-part markers follow their owning part. Magazine weapons provide socket/grip/extraction data; tube weapons provide LoadingPort; belt weapons provide FeedTray and cover handles. Shoulder-fired weapons provide StockContact; the three stockless sidearms may omit it.

`EjectsCasings` declares actual presentation behavior; revolvers, disposable launchers and crossbows do not invent an ejection port. Store Aim/Sprint/Reload profiles, hand curls, recoil and staged reload data. The current anatomical trigger hand is right, support hand left and shoulder right. Resolve legacy rig slot names through `WeaponHandRoles`, never by renaming skinning bones.

New profiles receive defaults; rebuilds preserve existing action tuning. Gameplay builders read art markers and must not silently alter grips. Preserve asset GUIDs and mesh subasset IDs.

## Sources and supplemental assets

Original side images are external reference inputs unless the catalog entry provides a repository-relative `referenceImage` (currently GAli's user-selected ARM image). The verifier's `--source` option selects the external directory for remaining entries. `Tools/Weapons/ReferenceHashes.json` records source identity. Adopted lengths, source URLs and uncertainties remain in the catalog and profiles. These are game art dimensions, not manufacturing specifications.

The supplemental IDs are glock18, m9a3, sw686, m72, nlaw, chinalake, m32a1, r10 and repeater. Repeater is an original composite concept. Reference images and provenance remain under `Tools/Weapons/Slot23References`. Supplemental HUD icons are direct mesh renders: white RGB, transparent alpha, 512 x 256, saved under `Assets/Resources/CombatHud/Weapons`; they are runtime assets and must be retained.

## Build and verify

Run `Tools/Weapons/build.ps1 -CopyBack` for the original batch or `Tools/Weapons/build-slot23.ps1 -CopyBack` for the supplemental batch. Both use isolated projects and narrow copy-back scopes. Run `python Tools/Weapons/verify_assets.py`; use `--source` when the external reference directory differs. `--with-previews` additionally verifies fresh renders and creates the HTML review.

Check shared-material hashes, source hashes, budgets, lengths, marker ownership, profile preservation and references. Review oblique, reverse, side and muzzle views plus actual equipped poses. Generated captures and old validation summaries are disposable. See [game integration](weapon-game-integration-standard.md) for live behavior.
