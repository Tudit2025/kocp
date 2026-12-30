# Body05 wardrobe authoring

The canonical contract is [character-appearance-standard.md](../../Docs/standards/character-appearance-standard.md).

`build_clothes.py` fits all 13 stable wardrobe choices to Body05 and writes the
maintained `clothes.json` authoring input. It uses Python/NumPy and the existing
Body05 skinning helpers. `build.ps1` stages a Unity build, validates 216 combinations,
runs compatibility and lifecycle tests, and optionally copies back declared assets.
`make_preview.py` and `review.mjs` create and inspect the offline wardrobe.

```powershell
python Tools/Appearance05/build_clothes.py
python Tools/CharacterSurfaces/generate.py
powershell -NoProfile -File Tools/Appearance05/build.ps1 -CopyBack
python Tools/Appearance05/make_preview.py
node Tools/Appearance05/review.mjs
```

Native results are in `Assets/Game/Appearance05` and
`Assets/Art/Characters/Appearance05`. The current scene is
`Assets/Scenes/AppearanceWardrobe.unity`. Temporary evidence is under
`output/appearance05`. Preserve asset metadata and existing source-body/material
identities. The Body05 base must be rebuilt before refitting if its anatomy changes.

The build also owns the shared character pixel surface library and material tokens.
Canvas, denim and tactical cloth can be selected independently of diffuse color;
the browser preview loads the authored pattern, normal, response and skin maps.
See [character-pixel-surfaces.md](../../Docs/standards/character-pixel-surfaces.md).

The foot correction is authored in `CharacterBody05/stylize.py` and the footwear
support-line contours in `build_clothes.py`. `review_feet.py` compares the current
source against a pre-change snapshot in `Temp/Foot05Before` (body.json and
clothes.json), and checks that the rest of the anatomy and leg pivots stayed fixed.
That snapshot and the generated comparison are disposable review evidence.
