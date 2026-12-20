# Character Design 04

Design study for the next character body and modular wardrobe. This is an offline
review prototype, not a replacement for Prototype03 or the Unity appearance catalog.

The maintained proposal is [the design specification](../../Docs/character-design04.md).
The generator reads the current Prototype03 authoring mesh without writing to it.

```powershell
python Tools/CharacterDesign04/build_preview.py
node Tools/CharacterDesign04/verify_preview.mjs
```

Open `output/character-design04/index.html` directly in a WebGL-capable browser.
The page embeds geometry and has no network dependencies. Drag to orbit, scroll to
zoom, select garments and compare the body. Shared material names identify proposed
Unity bindings; browser shading is a diagnostic approximation.

Sources are kept here; generated pages, captures and validation reports belong in
`output/character-design04`. The preview does not implement Unity cloth simulation,
ragdoll transfer, production blend shapes, or saved-game migration.
