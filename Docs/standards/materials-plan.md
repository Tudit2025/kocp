# Shared material standard

`Tools/PixelMaterials/materials.json` defines the 73 legacy palette IDs and world surface recipes. Character surfaces now use `Tools/CharacterSurfaces/surfaces.json` and the [character pixel surface contract](character-pixel-surfaces.md). Use the shared Scene, Character and Props material groups under `Assets/Art/PixelMaterials/Materials`. Do not create private copies for individual map props, weapons or clothing.

## Surface contract

| Property | Required value |
| --- | --- |
| World units | 1 Unity unit = 1 metre |
| Texture period | 3.2 metres |
| Albedo | 32 x 32, 10 pixels/metre, sRGB |
| Normal | 64 x 64, 20 pixels/metre, linear Normal Map |
| UV0 | One UV unit per metre along the surface |
| Material tiling | 0.3125 on both axes |
| Import | Point, Repeat, mipmaps enabled, anisotropy disabled, uncompressed |

Use `PixelMaterialMetricUV` for static geometry. Recompute metric UVs after changing baked dimensions. The static UV replacement menu must not process skinned characters; their UVs are authored in rest space with valid skinning. Surface density is measured at the highest detail mip and does not imply seamless plaid across every curved seam.

Natural materials use the archived Poly Haven source set documented in `Tools/PixelMaterials/sources.json`. Downsample albedo in linear space before palette mapping. Resize OpenGL normal data separately and renormalize; do not derive normal maps from albedo brightness. Procedural cloth, stripes, webbing and other patterns use deterministic rules and independent height functions.

## Explicit exceptions

Map props use the shared [map visual profile](map-visual-quality.md) under `Assets/Art/MapSurfaces`. It retains palette IDs and metric UVs while using archived 1K source surfaces, material-specific texture periods, filtered normals and procedural reflectance variation. This supersedes the pixel density rule for MapProps only; the original library remains unchanged.

Authored ground may use the shared [layered ground system](../guides/ground-surface-system.md): existing pixel albedo plus 512 x 512 trilinear, mipmapped normals, RNM detail, macro variation and an authored soil/dryness mask. Its assets live under `Assets/Art/GroundSurfaces`; the original pixel library stays generator-owned and unchanged. The ground builder also binds the same variation mask to the existing dynamic grass material.

Characters use the shared [pixel surface system](character-pixel-surfaces.md): neutral fabric patterns, independent normals and response masks, separate diffuse palette, and quantized lighting. It supersedes the baked-color clothing and flat-skin rules. Existing material GUIDs and palette IDs are retained; textures are shared by profile and density is 64/128 pixels per metre. Body05 uses a neutral anatomical pixel atlas. Emissive surfaces use `KOCP/Pixel Emissive`; visible emission does not supply scene lighting.

`Effects/M_CharacterOutline.mat` is one shared screen effect, default pale red and 2 pixels wide. It is not a clothing surface or a per-character material. Dynamic grass may use a deformation material under `Assets/Game/Vegetation`, retaining the original textures and surface parameters. Particle and fractured-glass materials belong to their explicitly separate rendering systems.

## Maintenance

Update the shared recipe, regenerate only the affected group, preserve GUIDs and verify dimensions, importer settings, references and material parameters. Generation can overwrite hand edits to generated settings; retain intentional custom assets outside generator-owned output. Supply-crate tier colors remain a design decision. Consumable identification colors are recorded in [consumables](../guides/consumables.md); bands use property blocks on shared Props materials, without private variants.

See [material tools](../../Tools/PixelMaterials/README.md) for commands and [asset maintenance](asset-maintenance.md) for disposable captures.
