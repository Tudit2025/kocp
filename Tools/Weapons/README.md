# Weapon production tools

Read the [asset](../../Docs/standards/weapon-asset-production-standard.md), [animation](../../Docs/standards/weapon-animation-standard.md), [gameplay](../../Docs/standards/weapon-game-integration-standard.md) and [audio](../../Docs/standards/weapon-audio-standard.md) standards. The catalog contains 12 original weapons and nine supplemental entries.

| Task | Command from project root |
| --- | --- |
| Original art batch | `powershell -File Tools/Weapons/build.ps1 -CopyBack` |
| Galil ARM replacement and HUD | `powershell -File Tools/Weapons/build-gali.ps1 -CopyBack` |
| Gameplay integration | `powershell -File Tools/Weapons/build-game.ps1 -CopyBack` |
| Unified training integration | `powershell -File Tools/Weapons/build-interaction-demo.ps1 -CopyBack` |
| Secondary/heavy batch | `powershell -File Tools/Weapons/build-slot23.ps1 -CopyBack` |
| Shared weapon particle assets | `powershell -File Tools/Weapons/build-particles.ps1 -CopyBack` |
| Art verification | `python Tools/Weapons/verify_assets.py` |

Commands stage under Temp and preserve declared source/GUID/tuning contracts. Inspect each command's parameters before changing staging paths. Do not rebuild art just to change gameplay. The external original reference folder is checked by verify_assets.py's `--source`; per-item `referenceImage` overrides use repository paths. Hashes are in ReferenceHashes.json. See the [Galil ARM reference](GalilARMReferences/README.md) for its user-selected input and single-weapon workflow. Supplemental references, catalogs and images are retained in Slot23References.

Art verification does not require archived screenshots. `--with-previews` requires fresh original-batch captures and generates review.html. `verify_game.py` and `verify_gunplay.py` are full post-build acceptance tools: they also require the fresh Unity XML/captures produced by their build workflows. Their old XML, HTML and JSON summaries are not repository fixtures.

CharacterDemo combines free play, outfit/action review, automatic reload stations and F4 throwable training. ParkPrototype03 is the gameplay entry. Use current runtime help for controls. Runtime HUD icons under Assets/Resources and original audio remain production assets.

WeaponParticles contains muzzle, casing and surface-impact emitters; tune its Library and prefab data. The particle build only updates its declared resources/markers and preserves existing tuning. Captures and audition mixes are disposable; recipes, generators, catalogs, source manifests and licenses remain.
