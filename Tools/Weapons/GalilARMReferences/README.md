# Galil ARM production reference

## Purpose and authoritative input

The stable weapon ID `gali` represents the classic 5.56 mm IMI Galil ARM. The user-selected shape reference is [ab8c6e73-5914-45ca-a469-49877722d0f7.png](../../../Docs/ab8c6e73-5914-45ca-a469-49877722d0f7.png). Its SHA-256 and provenance are recorded in `sources.json`, the weapon reference manifest and the HUD manifest. The original reference is not a surface texture.

Follow the [weapon asset standard](../../../Docs/standards/weapon-asset-production-standard.md), [animation standard](../../../Docs/standards/weapon-animation-standard.md) and [asset maintenance contract](../../../Docs/standards/asset-maintenance.md).

## Visual and gameplay contract

Model the supplied configuration: brown wooden handguard with horizontal reliefs, dark receiver, extended open skeleton stock, long curved magazine, and **folded bipod and carry handle**. The handle stays folded as pictured; the earlier raised-handle proposal is superseded by the selected image. The two bipod legs and handle have their own component groups. Deployment animation is not implemented.

Use existing `M_Wood_Natural`, `M_PaintedMetal_Charcoal`, `M_Metal_Gunmetal` and `M_Polymer_Black` materials. Keep metric UVs, real openings and the original 0.979 m overall length. The IMI brochure lists 979 mm extended, 742 mm folded and a 460 mm barrel. The identification sheet's 987 mm overall figure is not used. Width and surfaces hidden in the reference are artistic estimates.

The long magazine is represented by 50 rounds and 150 reserve rounds in gameplay. This is the selected game configuration; the photograph alone does not establish capacity. The original brochure documents both 35- and 50-round magazines. Retain the existing damage, firing interval, recoil, spread and action tuning. The audio category is `Rifle556`, an existing approximate recording bank, not an exact Galil recording.

The model, profile and definition display `Galil ARM`; the HUD label is `GALIL ARM`. The 512 x 256 white/transparent HUD image is rendered from the actual mesh, facing the same direction as the other original weapon icons.

## Sources and reference use

| Source | Local file / online link | Use and limitations |
| --- | --- | --- |
| IMI manufacturer brochure, mirrored by UZI Talk | [Local PDF](imi-galil-brochure.pdf), [source](https://www.uzitalk.com/reference/literature/catalogs/IMI%20Galil%20Brochure.pdf) | Primary reference. PDF page 2 compares ARM, AR and SAR; page 3 lists scale and magazine variants. Redistribution license not established; retain as a research input, not a shipped texture. |
| Small Arms Survey, with technical assistance from the National Firearms Centre, Royal Armouries | [Local PDF](galil-identification.pdf), [source](https://www.smallarmssurvey.org/sites/default/files/SAS_weapons-assault-rifles-Galil.pdf) | Variant identification. The large overview picture is AR; use the explicitly labelled ARM front-end detail for the target. Do not confuse Vektor R4 with ARM. Redistribution license not established. |
| Podlesok86, Wikimedia Commons | [Photo and license](https://commons.wikimedia.org/wiki/File:Galil_ARM_5.56_mm.jpg) | 4032 x 3024 photo, ARM 5.56 mm with folded stock. CC0 1.0 per the file page. Useful supplemental material/shape reference, not the master extended-stock silhouette. Direct download returned HTTP 429; the photo is linked, not stored locally. |
| Modern Firearms | [Galil family article](https://modernfirearms.net/en/assault-rifles/israel-assault-rifles/galil-eng/) | Secondary cross-check for variant features and multiple photographs. Linked reference only. |
| Forgotten Weapons, Seth Cane | [Galil ARM article](https://www.forgottenweapons.com/rifles/galil-arm/) | Secondary context for wood handguard, folded bipod and 35/50-round magazine usage. Some field-photo captions are disputed in the comments; do not use every field photo as a definitive ARM reference. |

The source manifest records retrieval status and SHA-256 values for local downloads. Reference photographs are not surface textures. Preserve the original source captions and check each pictured configuration; search results also include civilian conversions and airsoft replicas.

## Production entry and outputs

Run from the project root:

```powershell
powershell -File Tools/Weapons/build-gali.ps1 -CopyBack
```

The script stages under `Temp/GalilARMBake`, runs `GalilArmAssetBuilder`, checks actual equipped/reload poses and ammunition conservation, runs the `Kocp.WeaponGameplay.Tests` namespace, and copies only declared GAli outputs after concurrent-edit and metadata checks. Omit `-CopyBack` for a staged review. Logs and test XML are under `Logs/GalilARM`; staged art views are under `Assets/Art/Weapons/Preview`, and equipped/reload captures are under the staged `output/GalilARMReview` directory.

Authoritative inputs are `WeaponRecipes.Galil`, `WeaponLibraryBuilder` material/binding logic and `Tools/Weapons/catalog.json`. `GalilArmAssetBuilder` binds the generated prefab/profile/icon and selected capacity/reserve/audio. `WeaponGameBuilder` contains the same capacity default for future fresh definitions. Existing definitions retain other tuned settings. `Tools/WeaponAudio/prepare_audio.py` and `Assets/Audio/Weapons/AudioCatalog.json` agree on the bank.

The replacement updates `SM_gali.asset`, `W_gali.prefab`, `WP_gali.asset`, `WD_gali.asset`, `Assets/Resources/CombatHud/Weapons/gali.png` and their catalog/report entries. Keep existing `.meta` files and mesh subasset IDs. Existing scene, loadout and catalog references continue to resolve through `gali` and the same GUIDs.

The original HUD batch preserves entries with `renderMethod: UnityMesh`; use this weapon build to regenerate GAli's icon. `prepare_workflows.py` uses the catalog's per-item `referenceImage`, preventing the obsolete external AR photograph from becoming GAli's source again. Other original weapons retain their external reference paths. `verify_assets.py` follows the same per-item override.

## Verification and limitations

Check the 3000-14000 triangle budget, 3 mm length tolerance, shared-material identity, all required markers, finite mesh channels and matching report data. Review side, reverse, oblique and muzzle views. The dedicated builder samples Ready/Aim/Walk/Sprint/Crouch poses and the complete empty reload, enforces a 4 cm wrist-error limit and checks the 50-round transfer. Existing gameplay tests cover firing gates, reload interruption and low-frame-rate transaction behavior.

Inspect the rendered HUD for its stock/trigger openings and alpha margins. Compare production hashes outside the declared outputs and confirm all original asset metadata and mesh subasset IDs survive. Source hashes, profile action tuning and unrelated weapon data must remain intact. Regenerate evidence for each revision; archived test counts and screenshots are not acceptance fixtures.
