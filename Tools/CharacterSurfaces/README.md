# Original character surface authoring

Run `python Tools/CharacterSurfaces/generate.py`, then `Tools/Appearance05/build.ps1 -CopyBack` to regenerate and validate the Unity assets. `verify.py` validates the delivered maps and references without Unity.

The generator uses NumPy and Pillow. Its fixed seed makes every pixel map reproducible. Profile parameters and diffuse palette are separate in `surfaces.json`. The palette retains the existing character material IDs for compatibility. See [the material contract](../../Docs/standards/character-pixel-surfaces.md) for channel layouts, density, rendering, batching and limitations.

Reference: VOIN official Steam screenshots, https://store.steampowered.com/app/2464530/VOIN/ . Observed direction only: pronounced pixels, limited shading ramps, readable material response. The screenshot is not a texture source and is not included in Unity assets.
