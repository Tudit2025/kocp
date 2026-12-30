Appearance03 legacy gameplay compatibility
=======================

Assets/Game/Appearance03 holds the catalog, body profile and character/player
prefabs. Assets/Art/Characters/Appearance03/Meshes holds generated clothing.
Current Body05 wardrobe authoring is Tools/Appearance05.
The maintained contract is Docs/standards/character-appearance-standard.md.

Use CharacterAppearance.Apply with a copied Selection. SaveJson/TryLoadJson
use v2 Prototype03 saves and migrate supported v1 item/color selections.
Invalid IDs, bodies, colors or conflicts leave the current outfit unchanged.
Appearance composes one skinned renderer and shares cached meshes; it does
not change armor values, weapon state or the source skeleton.

powershell -File Tools/Appearance03/build.ps1 -CopyBack

The command stages in Temp/Appearance03Bake, builds and runs appearance tests,
then copies only declared Appearance03 output and new script metadata.
Editor menu: Tools > KOCP > Appearance > Build Prototype03 Wardrobe.
Clothing defaults are current definitions, not an old wardrobe dependency.
AppearanceWardrobe now inspects Body05. CharacterDemo/ParkPrototype03 retain
Appearance03 for integrated play. Generate fresh screenshots as needed; remove old results.
