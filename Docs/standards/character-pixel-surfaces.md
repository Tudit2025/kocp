# Character pixel surfaces

Body05 and Appearance05 use `KOCP/Character Pixel Surface`. The visual direction is low polygon silhouettes, point-sampled pixel clusters, six diffuse light bands, restrained dithering, and a limited output color ramp. VOIN's [official screenshots](https://store.steampowered.com/app/2464530/VOIN/) informed the direction. All texture pixels here are original procedural artwork; no VOIN texture assets are used.

## Independent authoring layers

| Layer | Authored data | Changes independently |
| --- | --- | --- |
| Surface profile | Neutral pattern, independent tangent normal, response masks | Canvas, denim, tactical ripstop, webbing, leather, rubber, metal, skin, hair, sportswear |
| Surface response | Roughness, roughness variation, normal amplitude, specular amount, metal amount | Cloth remains matte while hardware can reflect light |
| Diffuse palette | 29 named RGB colors | Changing color does not replace or recolor a texture |
| Skin anatomy | Neutral 256 × 512 front/back pixel painting | Shared across light, medium, and dark skin tints |

The response texture stores roughness variation in R, metallic mask in G, and specular mask in B. Profile scalars are independent of the diffuse palette. Normal textures are generated from independent neutral height recipes, not from colored albedo. The profile ScriptableObjects deliberately have no color field.

`Tools/CharacterSurfaces/generate.py` and the generated `surfaces.json` are the authoring source. Change profile constants or pixel recipes there and rebuild. Generated profile assets and the packed parameter lookup are snapshots of this recipe; editing a snapshot alone does not update the lookup. `CharacterSurfaceBuilder.Build()` regenerates profile assets, material tokens, palette, and parameter lookup together.

The three primary garment fabrics are selectable independently of style and color in `AppearanceWardrobe.unity`. Helmets support metal and tactical cloth. Webbing, metal fasteners, and rubber soles keep their own profiles when garment color changes. Existing color indices and material GUIDs are retained. The former plaid color IDs remain stable color slots; their old baked plaid artwork is superseded by the selected neutral weave.

## Sampling and batching

Each surface has original 32 × 32 pattern, normal, and response maps. Garment tiles span 0.5 m (64 pixels/m); smaller details and skin span 0.25 m (128 pixels/m). This is a character-specific density, independent of the environment library's 10/20 pixels/m standard. All new maps use point filtering, no mipmaps, uncompressed RGB, and linear data import. The palette supplies sRGB diffuse color.

The three map atlases reserve sixteen 32-pixel rows in a 32 × 512 texture. A 4 × 16 float texture stores profile parameters; a 32 × 1 color texture stores the palette. These are shared by every registered material token. Skin additionally samples the neutral anatomical atlas.

UV0 retains the existing metric mesh contract. UV1 stores rest-space positions, UV2 stores rest-space normals, and UV3 contains surface and palette indices for the assembled outfit. Triplanar sampling in rest space follows skinning without swimming or triangle UV discontinuities. Normals perturb lighting using the deformed surface derivatives. Body grip morphs and all four backpack fits retain their existing data.

Appearance05 combines the visible geometry into one SkinnedMeshRenderer and one shared surface material/submesh. This means one material group per render pass, not one total GPU draw including shadows and depth. The current 216 style combinations peak at 5,742 visible triangles after the foot correction; the standalone body remains 3,562 triangles. Legacy catalogs retain their original material grouping and can use the updated shared tokens individually.

The shader receives main directional light, its shadows, ambient SH and fog; additional local lights are not evaluated in this version. Geometry edges are not screen-pixelated. The pixel style comes from authored maps and quantized lighting. The offline viewer uses these same map PNGs with approximate browser lighting; Unity captures are the visual reference.

## Rebuild and review

```powershell
python Tools/CharacterSurfaces/generate.py
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Appearance05/build.ps1 -CopyBack
python Tools/CharacterSurfaces/verify.py
python Tools/Appearance05/make_preview.py
node Tools/Appearance05/review.mjs
```

The build stages the project under `Temp/Appearance05Bake`, checks compilation and all style combinations, captures the actual Unity materials, and runs the relevant EditMode and PlayMode checks before copying back. It preserves existing GUIDs and rejects concurrent modifications to published assets.

Review `output/appearance05/PixelSurface_Review.png` for front/back skin, a face close-up, and the same ivory shirt rendered with canvas, denim and tactical fabric. `Appearance05_Review.png` covers full outfits and poses. `index.html` provides interactive fabric/color/style selection. Test coverage includes independent rendered normal/roughness/specular/metal responses, palette texture sharing, stable rest coordinates under skinning, save/load and invalid selections, all 216 style combinations, outline occlusion, and legacy catalogs.

The legacy pixel library generator recognizes these character-owned materials and preserves them. Rebuild this character recipe to change their surface properties; rebuilding the environment library does not restore the old baked colors or flat skin shader.
