# Pixel material tools

Read the [shared material standard](../../Docs/standards/materials-plan.md). `materials.json` owns colors, smoothness, normal strength and surface families; `sources.json` records downloaded source identity and hashes. Original source textures in `.cache` are production inputs and are retained.

For a full rebuild, restore missing sources with `python Tools/PixelMaterials/fetch_sources.py`, then run `Tools > KOCP > Pixel Materials > Rebuild Library and Gallery` in an isolated project. `Open Gallery` creates an unsaved inspection scene. The static metre-UV menu creates derived meshes and must not process skinned characters.

For clothing-only work, use `Tools/PixelMaterials/build_clothing.ps1 -CopyBack`; add `-CaptureRuntimePreview` when fresh visual evidence is needed. It updates shared clothing materials, wardrobe and saved character appearance without rebuilding gameplay configuration. Source/GUID checks protect concurrent edits.

Run `python Tools/PixelMaterials/verify_library.py` for production texture/importer/material checks. Add `--with-previews` after creating fresh gallery captures. Current build manifests remain because consumers read them; old gallery PNGs and test results do not. Generator-owned settings can overwrite manual edits, so edit the recipe or use an explicit custom asset outside that output.
